using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

// This layer only presents the conversation. The underlying decision owns all game effects.
internal partial class StoryStage : ColorRect
{
    private StoryDialogue.Scene _scene = null!;
    private LocalizationService _text = null!;
    private Action _finish = null!;
    private PanelContainer _left = null!, _right = null!;
    private Label _speaker = null!, _words = null!, _count = null!, _history = null!;
    private Button _auto = null!, _next = null!, _log = null!;
    private int _index;
    private double _elapsed;
    private bool _playing;
    private bool _decision;
    private TextureRect _picture = null!;
    private Texture2D _background = null!;
    private Texture2D _opening = null!;
    private Button? _previous;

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

    private static PanelContainer Portrait(Control parent, string name, Texture2D? image)
    {
        var frame = new PanelContainer { Name = name, CustomMinimumSize = new(316, 316),
            SizeFlagsVertical = SizeFlags.ShrinkEnd };
        frame.AddThemeStyleboxOverride("panel", Frame("151313ed", 6, 2));
        parent.AddChild(frame);
        frame.AddChild(new TextureRect { Texture = image, MouseFilter = MouseFilterEnum.Ignore,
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
        _scene = scene;
        _text = text;
        _finish = finish;
        Name = "StoryStage";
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
        headingText.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headingText.ClipText = true;
        if (GameAudioController.Instance?.BeginStoryMusic(this, scene.Bgm) == false)
            Caption(heading, text.IsTraditionalChinese ? "配樂無法載入，沿用目前音樂　" : "Track unavailable · keeping current music    ", 16, "ffcc94");
        _count = Caption(heading, "", 20, "cdb991");

        var art = new Control { SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        layout.AddChild(art);
        string path = StoryDialogue.BackgroundPath(scene.Picture);
        _background = GD.Load<Texture2D>(path);
        _picture = new TextureRect { Name = "StoryBackground", Texture = scene.Illustration == 0 ? _background :
            GD.Load<Texture2D>(StoryDialogue.Illustrations[scene.Illustration - 1]) ?? _background,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore };
        _opening = _picture.Texture;
        art.AddChild(_picture);
        _picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var speakers = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        art.AddChild(speakers);
        speakers.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 24);
        _left = Portrait(speakers, "StoryRuler", portrait(scene.Ruler));
        speakers.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _right = Portrait(speakers, "StoryAdviser", scene.Adviser > 0 ? portrait(scene.Adviser) : null);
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
        Caption(actions, text.T("dialogue.keys"), 17, "c6b697").SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _log = ActionButton(actions, "StoryLog", "log", ToggleLog);
        _auto = ActionButton(actions, "StoryAuto", "auto", () =>
        {
            _playing = !_playing;
            _auto.Text = text.T(_playing ? "dialogue.pause" : "dialogue.auto");
        });
        ActionButton(actions, "StorySkip", replay ? "exit" : "skip", Finish);
        if (replay) _previous = ActionButton(actions, "StoryPrevious", "previous", () =>
        {
            if (_index > 0) { _index--; ShowLine(); }
        });
        _next = ActionButton(actions, "StoryNext", "next", Advance, true);
        ShowLine();
    }

    private void ShowLine()
    {
        var line = _scene.Lines[_index];
        bool narration = line.OfficerId == 0;
        _picture.Texture = narration ? _opening : _background;
        if (_previous != null) _previous.Disabled = _index == 0;
        _speaker.Text = line.Speaker;
        _words.Text = line.Text;
        _words.VisibleCharacters = 0;
        _elapsed = 0;
        _count.Text = $"{_index + 1}   /   {_scene.Lines.Length}";
        _left.Visible = !narration && _left.GetChild<TextureRect>(0).Texture != null;
        _right.Visible = !narration && _right.GetChild<TextureRect>(0).Texture != null;
        _left.Modulate = line.OfficerId == _scene.Ruler ? Colors.White : new Color("858182");
        _right.Modulate = line.OfficerId == _scene.Adviser ? Colors.White : new Color("858182");
        _next.Text = _text.T(_index + 1 < _scene.Lines.Length ? "dialogue.next" :
            _decision ? "dialogue.decide" : "dialogue.finish");
    }

    private void ToggleLog()
    {
        var panel = _history.GetParent<ScrollContainer>().GetParent<Control>();
        panel.Visible = !panel.Visible;
        _auto.Disabled = _next.Disabled = panel.Visible;
        _log.Text = _text.T(panel.Visible ? "dialogue.back" : "dialogue.log");
        if (_previous != null) _previous.Disabled = panel.Visible || _index == 0;
        if (panel.Visible)
            _history.Text = string.Join("\n\n", _scene.Lines.Take(_previous != null ? _scene.Lines.Length : _index + 1)
                .Select(l => l.Speaker + "　" + l.Text));
    }

    private void Advance()
    {
        if (_next.Disabled) return;
        if (_words.VisibleCharacters < _words.GetTotalCharacterCount())
        {
            _words.VisibleCharacters = _words.GetTotalCharacterCount();
            _elapsed = 0;
        }
        else if (_index + 1 < _scene.Lines.Length) { _index++; ShowLine(); }
        else Finish();
    }

    public override void _ExitTree() => GameAudioController.Instance?.EndStoryMusic(this);

    private void Finish()
    {
        if (!Visible) return;
        Hide();
        SetProcess(false);
        GameAudioController.Instance?.EndStoryMusic(this);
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
            if (_words.VisibleCharacters == length) _elapsed = 0;
        }
        else if (_playing && _elapsed >= 2.4) Advance();
    }

    public override void _Input(InputEvent input)
    {
        if (!IsVisibleInTree() || input is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode is Key.Space or Key.Enter or Key.KpEnter) Advance();
        else if (key.Keycode == Key.Escape && _next.Disabled) ToggleLog();
        else return;
        GetViewport().SetInputAsHandled();
    }
}
