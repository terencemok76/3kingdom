using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

// This layer only presents the conversation. The underlying decision owns all game effects.
internal partial class StoryStage : ColorRect
{
    private StoryDialogue.Scene _scene = null!;
    private LocalizationService _text = null!;
    private Action _finish = null!;
    private PanelContainer _left = null!, _right = null!;
    private Label _leftName = null!, _rightName = null!;
    private Label _speaker = null!, _words = null!, _count = null!, _history = null!;
    private Button _auto = null!, _next = null!, _log = null!, _restart = null!;
    private int _index;
    private double _elapsed;
    private bool _playing;
    private bool _decision;
    private TextureRect _picture = null!;
    private Texture2D _background = null!;
    private Texture2D _opening = null!;
    private Button? _previous;
    private readonly List<int> _visited = new();
    private Func<int, Texture2D?> _portrait = null!;
    private GridContainer _paths = null!;
    private string _music = "";
    private int _leftId, _rightId;
    internal StoryConversation? Conversation { get; private set; }
    private bool HasChoices => _scene.Lines[_index].Direction?.Choices is { } choices &&
        Enumerable.Range(0, choices.Length).Any(i => Conversation?.Available(_index, i, out _) != false);

    // Freeze the route for the gallery. Hidden branches must not be exposed by replay.
    internal StoryDialogue.Scene Recording()
    {
        if (Conversation == null) return _scene;
        if (_scene.OrderAtEnd)
            return _scene with { Start = null, Lines = _scene.Lines.Select(l => l with { Direction = null }).ToArray() };
        var replies = Conversation.Replies;
        return _scene with { Start = null, Lines = _visited.Select(i =>
        {
            var line = _scene.Lines[i];
            var reply = replies.FirstOrDefault(r => r.Line == i + 1);
            return line with { AudioLine = i + 1, Text = line.Text + (reply == null ? "" : "\n→ " + reply.Label),
                Direction = line.Direction! with { Choices = null, Next = null } };
        }).ToArray() };
    }

    private static StyleBoxFlat Frame(string color, int margin, int border = 1)
    {
        var style = new StyleBoxFlat { BgColor = new Color(color), BorderColor = new Color("b39761") };
        style.SetBorderWidthAll(border);
        style.SetContentMarginAll(margin);
        style.SetCornerRadiusAll(5);
        return style;
    }

    private static Label Caption(Control parent, string value, int size, string color)
    {
        var label = new Label { Text = value, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color(color));
        parent.AddChild(label);
        return label;
    }

    private static PanelContainer Portrait(Control parent, string name, out Label plate)
    {
        var column = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkEnd, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(column);
        column.AddThemeConstantOverride("separation", 6);
        plate = Caption(column, "", 23, "ffda87");
        plate.Name = name + "Name";
        plate.HorizontalAlignment = HorizontalAlignment.Center;
        plate.MouseFilter = MouseFilterEnum.Ignore;
        plate.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        plate.AddThemeStyleboxOverride("normal", Frame("151313ed", 5));
        var frame = new PanelContainer { Name = name, CustomMinimumSize = new(316, 316) };
        frame.AddThemeStyleboxOverride("panel", Frame("151313ed", 6, 2));
        column.AddChild(frame);
        frame.AddChild(new TextureRect { MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
        return frame;
    }

    private Button ActionButton(Control parent, string name, string key, Action action, bool primary = false)
    {
        var button = new Button { Name = name, Text = _text.T("dialogue." + key),
            CustomMinimumSize = new(132, 48), FocusMode = FocusModeEnum.None };
        button.AddThemeFontSizeOverride("font_size", 19);
        button.AddThemeStyleboxOverride("normal", Frame(primary ? "dfc183" : "292629", 9));
        button.AddThemeStyleboxOverride("hover", Frame(primary ? "fae1a7" : "574633", 9));
        foreach (string prop in new[] { "font_color", "font_hover_color" })
            button.AddThemeColorOverride(prop, new Color(primary ? "251707" : "f2dfb9"));
        parent.AddChild(button);
        button.Pressed += action;
        return button;
    }

    internal void Present(StoryDialogue.Scene scene, LocalizationService text, string title,
        Func<int, Texture2D?> portrait, Action finish, bool decision = true, bool replay = false)
    {
        _decision = decision;
        _portrait = portrait;
        Conversation = scene.Start?.Invoke();
        _index = (Conversation?.Next(1) ?? 1) - 1;
        _scene = scene;
        _text = text;
        _finish = finish;
        Name = "StoryStage";
        if (_index < 0)
        {
            SetProcess(false);
            Callable.From(Finish).CallDeferred();
            return;
        }
        _visited.Add(_index);
        Color = new Color("0c0c10");
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var layout = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(layout);
        layout.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 42);
        layout.AddThemeConstantOverride("separation", 0);
        var header = new PanelContainer();
        header.AddThemeStyleboxOverride("panel", Frame("211e1b", 14));
        layout.AddChild(header);
        var heading = new HBoxContainer();
        header.AddChild(heading);
        var headingText = Caption(heading, title, 26, "ffe0a1");
        headingText.Name = "StoryHeading";
        headingText.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headingText.ClipText = true;
        _music = scene.Lines[_index].Direction?.Bgm ?? scene.Bgm;
        if (GameAudioController.Instance?.BeginStoryMusic(this, _music) == false)
            Caption(heading, text.IsTraditionalChinese ? "配樂無法載入，沿用目前音樂　" : "Track unavailable · keeping current music    ", 16, "ffcc94");
        GameAudioController.Instance?.SetStoryBackdrop(this, scene.Lines[_index].Direction?.Backdrop is int b
            ? (StoryDialogue.Background)b : scene.Picture);
        _count = Caption(heading, "", 20, "cdb991");

        var art = new Control { SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        layout.AddChild(art);
        string path = StoryDialogue.BackgroundPath(scene.Picture);
        _background = GD.Load<Texture2D>(path);
        _picture = new TextureRect { Name = "StoryBackground", Texture = scene.Illustration == 0 ? _background :
            GD.Load<Texture2D>(StoryDialogue.Illustrations[scene.Illustration - 1]) ?? _background,
            // The stage is roughly 3:1. Preserve faces and skyline in 16:9 art as well as panoramic scenes.
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore };
        _opening = _picture.Texture;
        art.AddChild(_picture);
        _picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var speakers = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        art.AddChild(speakers);
        speakers.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 24);
        _left = Portrait(speakers, "StoryRuler", out _leftName);
        speakers.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _right = Portrait(speakers, "StoryAdviser", out _rightName);
        // Leave room for both nameplates when choices increase the dialogue box height.
        void FitPortraits()
        {
            float side = Mathf.Clamp(art.Size.Y - 48 - _leftName.GetCombinedMinimumSize().Y - 6, 48, 316);
            _left.CustomMinimumSize = _right.CustomMinimumSize = new Vector2(316, side);
        }
        art.Resized += FitPortraits;
        FitPortraits();
        var transcript = new PanelContainer { Name = "StoryTranscript" };
        art.AddChild(transcript);
        transcript.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        transcript.AddThemeStyleboxOverride("panel", Frame("111015ee", 36));
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        transcript.AddChild(scroll);
        _history = Caption(scroll, "", 22, "f3e6cf");
        _history.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _history.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        transcript.Hide();

        var footer = new PanelContainer();
        footer.AddThemeStyleboxOverride("panel", Frame("18171b", 24));
        layout.AddChild(footer);
        var box = new VBoxContainer();
        footer.AddChild(box);
        box.AddThemeConstantOverride("separation", 10);
        _speaker = Caption(box, "", 28, "ffda87");
        _speaker.Name = "StorySpeaker";
        _words = Caption(box, "", 25, "f6eddb");
        _words.Name = "StoryLine";
        _words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _words.CustomMinimumSize = new(0, 106);
        _words.VerticalAlignment = VerticalAlignment.Top;
        _paths = new GridContainer { Name = "StoryPaths", Columns = 2, Visible = false };
        box.AddChild(_paths);
        foreach (var control in new Control[] { art, _words, _speaker, _left, _right })
        {
            control.MouseFilter = MouseFilterEnum.Stop;
            control.GuiInput += input =>
            {
                if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && !transcript.Visible)
                    Advance();
            };
        }
        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 12);
        box.AddChild(actions);
        var hint = Caption(actions, text.T("dialogue.keys"), 17, "c6b697");
        hint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _log = ActionButton(actions, "StoryLog", "log", ToggleLog);
        _auto = ActionButton(actions, "StoryAuto", "auto", () =>
        {
            _playing = !_playing;
            _auto.Text = text.T(_playing ? "dialogue.pause" : "dialogue.auto");
        });
        ActionButton(actions, "StorySkip", replay ? "exit" : "skip", Finish);
        if (replay) _previous = ActionButton(actions, "StoryPrevious", "previous", () =>
        {
            if (_visited.Count > 1)
            {
                _visited.RemoveAt(_visited.Count - 1);
                _index = _visited[^1];
                Conversation?.Rewind(_index);
                ShowLine();
            }
        });
        _restart = ActionButton(actions, "StoryRestart", "restart", RestartStory);
        _next = ActionButton(actions, "StoryNext", "next", Advance, true);
        ShowLine();
    }

    private void RestartStory()
    {
        // The first visible cue may follow hidden conditional lines.
        _index = _visited[0];
        _visited.RemoveRange(1, _visited.Count - 1);
        Conversation?.Rewind(_index);
        var opening = _scene.Lines[_index];
        _music = opening.Direction?.Bgm ?? _scene.Bgm;
        GameAudioController.Instance?.BeginStoryMusic(this, _music);
        if (opening.Direction == null)
            GameAudioController.Instance?.SetStoryBackdrop(this, _scene.Picture);
        ShowLine();
    }

    private void ShowLine()
    {
        var line = _scene.Lines[_index];
        bool narration = line.OfficerId == 0;
        _picture.Texture = narration ? _opening : _background;
        if (_previous != null) _previous.Disabled = _visited.Count == 1;
        _speaker.Text = line.Speaker;
        _words.Text = line.Text;
        _words.VisibleCharacters = 0;
        _elapsed = 0;
        _count.Text = $"{_index + 1}   /   {_scene.Lines.Length}";
        foreach (Node old in _paths.GetChildren()) { _paths.RemoveChild(old); old.QueueFree(); }
        _paths.Hide();
        _next.Disabled = _auto.Disabled = false;
        if (line.Direction != null) Direct(line);
        else ShowCast(narration ? 0 : _scene.Ruler, narration ? 0 : _scene.Adviser, line.OfficerId);
        if (line.Artwork != null) _picture.Texture = GD.Load<Texture2D>(line.Artwork) ?? _background;
        GameAudioController.Instance?.PlayStoryLine(this, _scene.AudioKey, line.AudioLine > 0 ? line.AudioLine : _index + 1,
            line.Text, line.Alternate, _text);
        int next = line.Direction?.Next ?? _index + 2;
        _next.Text = _text.T(HasChoices || next > 0 && next <= _scene.Lines.Length ? "dialogue.next" :
            _decision ? "dialogue.decide" : "dialogue.finish");
    }

    // Reconstruct only the route taken. Returning to a fork must also restore its cast and music.
    private void Direct(StoryDialogue.Line line)
    {
        int left = 0, right = 0;
        var background = _scene.Picture;
        string music = _scene.Bgm;
        foreach (int i in _visited)
        {
            var cue = _scene.Lines[i];
            if (cue.Direction is not { } d) continue;
            if (d.Backdrop is int b) background = (StoryDialogue.Background)b;
            music = d.Bgm ?? music;
            if (d.ClearLeft || left == cue.OfficerId) left = 0;
            if (d.ClearRight || right == cue.OfficerId) right = 0;
            if (cue.OfficerId > 0)
            {
                if (d.Right) right = cue.OfficerId;
                else left = cue.OfficerId;
            }
        }
        GameAudioController.Instance?.SetStoryBackdrop(this, background);
        if (_music != music)
        {
            if (GameAudioController.Instance?.BeginStoryMusic(this, music) == false)
                GD.PushWarning("Unavailable story music: " + music);
            _music = music;
        }
        int cg = line.Direction!.Illustration ?? (_index == 0 && line.OfficerId == 0 &&
            line.Direction.Backdrop == null ? _scene.Illustration : 0);
        _picture.Texture = cg > 0 ? GD.Load<Texture2D>(StoryDialogue.Illustrations[cg - 1]) :
            GD.Load<Texture2D>(StoryDialogue.BackgroundPath(background));
        ShowCast(left, right, line.OfficerId);
    }

    private void ShowCast(int left, int right, int speaker)
    {
        void ShowActor(PanelContainer frame, Label plate, int actor, ref int prior)
        {
            var image = frame.GetChild<TextureRect>(0);
            if (actor > 0 && actor != prior)
            {
                image.Texture = _portrait(actor);
                // Replays use the recorded speaker name, including custom rulers.
                plate.Text = _scene.Lines.FirstOrDefault(l => l.OfficerId == actor)?.Speaker ?? "";
            }
            prior = actor;
            frame.Visible = actor > 0 && image.Texture != null;
            frame.GetParent<Control>().Visible = frame.Visible;
            plate.Visible = frame.Visible && plate.Text.Length > 0;
            plate.AddThemeColorOverride("font_color", new Color(actor == speaker ? "ffda87" : "d6c9b3"));
            frame.Modulate = actor == speaker ? Colors.White : new Color("858182");
        }
        ShowActor(_left, _leftName, left, ref _leftId);
        ShowActor(_right, _rightName, right, ref _rightId);
    }

    private void RevealChoices()
    {
        if (_paths.Visible || !HasChoices || _scene.Lines[_index].Direction?.Choices is not { } options) return;
        int from = _index;
        _playing = false;
        _auto.Text = _text.T("dialogue.auto");
        _next.Disabled = _auto.Disabled = true;
        for (int i = 0; i < options.Length; i++)
        {
            int selected = i;
            string hint = "";
            if (Conversation?.Available(from, selected, out hint) == false) continue;
            var option = options[i];
            var button = ActionButton(_paths, "StoryPath" + i, "next", () =>
            {
                if (_index == from && _paths.Visible && Visible &&
                    Conversation?.Pick(from, selected, option.Label) != false) Go(option.To);
            }, true);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.TooltipText = hint;
            button.Text = option.Label + (Conversation?.IsDecision(from, selected) == true ?
                (_text.IsTraditionalChinese ? "（決策）" : " (decision)") : "");
        }
        _paths.Show();
    }

    private void Go(int number)
    {
        number = Conversation?.Next(number) ?? number;
        if (number <= 0 || number > _scene.Lines.Length) { Finish(); return; }
        _visited.Add(_index = number - 1);
        _auto.Disabled = false;
        ShowLine();
    }

    private void ToggleLog()
    {
        var panel = _history.GetParent<ScrollContainer>().GetParent<Control>();
        panel.Visible = !panel.Visible;
        _paths.Visible = !panel.Visible && _paths.GetChildCount() > 0;
        _auto.Disabled = _next.Disabled = panel.Visible || _paths.Visible;
        _restart.Disabled = panel.Visible;
        _log.Text = _text.T(panel.Visible ? "dialogue.back" : "dialogue.log");
        if (_previous != null) _previous.Disabled = panel.Visible || _visited.Count == 1;
        if (panel.Visible)
            _history.Text = string.Join("\n\n", (_previous != null && _scene.Lines[0].Direction == null ?
                _scene.Lines.AsEnumerable() : _visited.Select(i => _scene.Lines[i]))
                .Select(l => l.Speaker + "　" + l.Text));
    }

    private void Advance()
    {
        if (_next.Disabled) return;
        if (_words.VisibleCharacters < _words.GetTotalCharacterCount())
        {
            _words.VisibleCharacters = _words.GetTotalCharacterCount();
            _elapsed = 0;
            RevealChoices();
        }
        else if (HasChoices) RevealChoices();
        else Go(_scene.Lines[_index].Direction?.Next ?? _index + 2);
    }

    public override void _ExitTree() => GameAudioController.Instance?.EndStoryAudio(this);

    internal void ExitReplay()
    {
        if (_previous != null) Finish();
    }

    private void Finish()
    {
        if (!Visible) return;
        Hide();
        SetProcess(false);
        GameAudioController.Instance?.EndStoryAudio(this);
        _finish();
        QueueFree();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || _next.Disabled) return;
        _elapsed += delta;
        int length = _words.GetTotalCharacterCount();
        if (_words.VisibleCharacters < length)
        {
            _words.VisibleCharacters = Math.Min(length, (int)(_elapsed * (_text.IsTraditionalChinese ? 22 : 48)));
            if (_words.VisibleCharacters == length) { _elapsed = 0; RevealChoices(); }
        }
        else if (_playing && _elapsed >= 2.4 && GameAudioController.Instance?.Speaking(this) != true) Advance();
    }

    public override void _Input(InputEvent input)
    {
        if (_index < 0 || !IsVisibleInTree() || input is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode is Key.Space or Key.Enter or Key.KpEnter) Advance();
        else if (key.Keycode == Key.Escape && _history.GetParent<ScrollContainer>().GetParent<Control>().Visible) ToggleLog();
        else return;
        GetViewport().SetInputAsHandled();
    }
}
