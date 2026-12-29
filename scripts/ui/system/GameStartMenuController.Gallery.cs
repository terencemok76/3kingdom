using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private sealed record PortraitProfile(int CharId, string Signature, SourceNote? Reference);
    private sealed record SourceNote(string Note, string Url);

    private Button _galleryButton = null!;
    private PanelContainer? _gallery;
    private LineEdit _query = null!;
    private CheckBox _hideNames = null!;
    private OptionButton _range = null!;
    private ItemList _portraits = null!;
    private TextureRect _largePortrait = null!;
    private Label _position = null!, _name = null!, _subtitle = null!, _design = null!, _note = null!;
    private Button _reveal = null!, _previous = null!, _next = null!;
    private readonly List<OfficerData> _roster = new();
    private readonly List<OfficerData> _matches = new();
    private Dictionary<int, PortraitProfile> _profiles = new();
    private int _index;
    private bool _shuffled;

    private void OpenGallery()
    {
        if (_root == null || _localization == null) return;
        GetNode<Control>("Root/CenterContainer").Hide();
        if (_gallery == null)
        {
            _roster.AddRange(WorldRepository.LoadGalleryRoster().OrderBy(o => o.Id));
            var json = FileAccess.GetFileAsString("res://data/person/officer_portrait_profiles.json");
            _profiles = (JsonSerializer.Deserialize<List<PortraitProfile>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new()).ToDictionary(p => p.CharId);
            BuildGallery(_localization);
        }
        _gallery!.Show();
        RefreshGallery();
        _query.GrabFocus();
    }

    private void CloseGallery()
    {
        if (_gallery == null) return;
        _gallery.Hide();
        _gallery.QueueFree();
        _gallery = null;
        _shuffled = false;
        _matches.Clear();
        _roster.Clear();
        _profiles.Clear();
        GetNode<Control>("Root/CenterContainer").Show();
    }

    public override void _Input(InputEvent input)
    {
        if (!Visible || !input.IsActionPressed("ui_cancel") ||
            GetViewport().GetEmbeddedSubwindows().Any(window => window.Visible)) return;
        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit)
            GetViewport().GuiReleaseFocus();
        else if (_portraitOverlay != null) CloseOverlay(ref _portraitOverlay);
        else if (_familyOverlay != null) CloseOverlay(ref _familyOverlay);
        else if (_surfaces != null) CloseSurfaces();
        else if (_battlePrototypeDialogCenter?.Visible == true) HideBattlePrototypeDialog();
        else if (_optionDialogCenter?.Visible == true) HideOptionDialog();
        else if (_fame != null) BackFromFame();
        else if (_gallery != null) CloseGallery();
        else if (_lordPanel?.Visible == true) SetVisibleScreen(MenuScreen.Story);
        else if (_storyPanel?.Visible == true || _loadPanel?.Visible == true) SetVisibleScreen(MenuScreen.Main);
        else return;
        GetViewport().SetInputAsHandled();
    }

    private void BuildGallery(LocalizationService language)
    {
        static T Add<T>(Node parent, string name, T child) where T : Control
        {
            child.Name = name;
            parent.AddChild(child);
            return child;
        }
        static Label Caption(Node parent, string name, int size, string color = "f4dfb7")
        {
            var label = Add(parent, name, new Label { HorizontalAlignment = HorizontalAlignment.Center });
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", new Color(color));
            return label;
        }
        Button ActionButton(Node parent, string name, string key, Action? action = null)
        {
            var button = Add(parent, name, new Button
            {
                Text = language.T(key), CustomMinimumSize = new Vector2(114, 42)
            });
            ApplyButtonTheme(button);
            if (action != null) button.Pressed += action;
            return button;
        }
        static StyleBoxFlat Frame(string color, int padding)
        {
            var frame = new StyleBoxFlat { BgColor = new Color(color), BorderColor = new Color("997642") };
            frame.SetBorderWidthAll(2);
            frame.SetCornerRadiusAll(7);
            frame.SetContentMarginAll(padding);
            return frame;
        }

        _gallery = Add(_root!, "OfficerGallery", new PanelContainer());
        _gallery.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _gallery.OffsetLeft = _gallery.OffsetTop = 28;
        _gallery.OffsetRight = _gallery.OffsetBottom = -28;
        _gallery.AddThemeStyleboxOverride("panel", Frame("201c19", 22));
        var layout = Add(_gallery, "Layout", new VBoxContainer());
        layout.AddThemeConstantOverride("separation", 14);
        var bar = Add(layout, "Toolbar", new HBoxContainer());
        bar.AddThemeConstantOverride("separation", 12);
        Caption(bar, "Title", 27).Text = language.T("ui.gallery");
        _query = Add(bar, "Search", new LineEdit
        {
            PlaceholderText = language.T("ui.gallery.search"), ClearButtonEnabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(200, 42)
        });
        _range = Add(bar, "Range", new OptionButton());
        _range.AddItem(language.T("ui.gallery.all"));
        _range.AddItem("1 – 212");
        _range.AddItem("213 – 450");
        var size = Add(bar, "Size", new OptionButton());
        foreach (var pixels in new[] { 64, 96, 160 }) size.AddItem($"{pixels} px", pixels);
        size.Select(1);
        _hideNames = Add(bar, "HideNames", new CheckBox { Text = language.T("ui.gallery.hide") });
        var shuffle = ActionButton(bar, "Shuffle", "ui.gallery.shuffle");
        shuffle.Pressed += () =>
        {
            _shuffled = !_shuffled;
            if (_shuffled)
            {
                for (var i = _roster.Count - 1; i > 0; i--)
                {
                    var other = Random.Shared.Next(i + 1);
                    (_roster[i], _roster[other]) = (_roster[other], _roster[i]);
                }
            }
            else _roster.Sort((a, b) => a.Id.CompareTo(b.Id));
            shuffle.Text = language.T(_shuffled ? "ui.gallery.sort" : "ui.gallery.shuffle");
            RefreshGallery();
        };
        ActionButton(bar, "Back", "ui.back", CloseGallery);

        var body = Add(layout, "Body", new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        body.AddThemeConstantOverride("separation", 18);
        _portraits = Add(body, "Portraits", new ItemList
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MaxColumns = 0,
            SameColumnWidth = true, IconMode = ItemList.IconModeEnum.Top, MaxTextLines = 2
        });
        ApplyItemListTheme(_portraits);
        _portraits.AddThemeConstantOverride("h_separation", 8);
        _portraits.AddThemeConstantOverride("v_separation", 10);
        _portraits.AddThemeConstantOverride("icon_margin", 5);
        var frame = Add(body, "Detail", new PanelContainer { CustomMinimumSize = new Vector2(370, 0) });
        frame.AddThemeStyleboxOverride("panel", Frame("141210", 18));
        var info = Add(frame, "Info", new VBoxContainer());
        info.AddThemeConstantOverride("separation", 9);
        _position = Caption(info, "Position", 16, "cfb383");
        _largePortrait = Add(info, "Portrait", new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        });
        _name = Caption(info, "OfficerName", 27);
        _subtitle = Caption(info, "Subtitle", 16, "cfb383");
        _reveal = ActionButton(info, "Reveal", "ui.gallery.reveal", () => ShowOfficer(true));
        Add(info, "Divider", new HSeparator());
        _design = Caption(info, "Design", 17);
        _note = Caption(info, "Reference", 16, "ceb994");
        foreach (var label in new[] { _design, _note })
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.HorizontalAlignment = HorizontalAlignment.Left;
        }
        var nav = Add(info, "Navigation", new HBoxContainer());
        _previous = ActionButton(nav, "Previous", "ui.gallery.previous", () => SelectOfficer(_index - 1));
        _next = ActionButton(nav, "Next", "ui.gallery.next", () => SelectOfficer(_index + 1));
        _previous.SizeFlagsHorizontal = _next.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        _query.TextChanged += _ => RefreshGallery();
        _range.ItemSelected += _ => RefreshGallery();
        _hideNames.Toggled += _ => RefreshGallery(_index);
        _portraits.ItemSelected += i => { _index = (int)i; ShowOfficer(false); };
        size.ItemSelected += _ => ResizeThumbnails(size.GetSelectedId());
        ResizeThumbnails(96);
    }

    private void ResizeThumbnails(int pixels)
    {
        _portraits.FixedIconSize = new Vector2I(pixels, pixels);
        _portraits.FixedColumnWidth = Math.Max(_localization!.IsTraditionalChinese ? 84 : 126, pixels + 8);
        if (_matches.Count > 0) _portraits.EnsureCurrentIsVisible();
    }

    private string DisplayName(OfficerData officer) =>
        _localization!.IsTraditionalChinese ? officer.NameZhHant : officer.Name;

    private void RefreshGallery(int selected = 0)
    {
        _matches.Clear();
        _portraits.Clear();
        var term = _query.Text.Trim();
        foreach (var officer in _roster)
        {
            if ((_range.Selected == 1 && officer.Id > 212) || (_range.Selected == 2 && officer.Id <= 212)) continue;
            if (term.Length > 0 && !officer.Name.Contains(term, StringComparison.OrdinalIgnoreCase) &&
                !officer.NameZhHant.Contains(term) && officer.Id.ToString() != term &&
                !(_profiles.GetValueOrDefault(officer.Id)?.Signature.Contains(term) ?? false)) continue;
            _matches.Add(officer);
            _portraits.AddItem(_hideNames.ButtonPressed ? "?" : DisplayName(officer), BuildOfficerPortraitTexture(officer.Id));
        }
        SelectOfficer(Math.Clamp(selected, 0, Math.Max(0, _matches.Count - 1)));
    }

    private void SelectOfficer(int index)
    {
        _index = index;
        if (_matches.Count > 0)
        {
            _portraits.Select(index);
            _portraits.EnsureCurrentIsVisible();
        }
        ShowOfficer(false);
    }

    private void ShowOfficer(bool revealed)
    {
        var language = _localization!;
        _previous.Disabled = _index <= 0;
        _next.Disabled = _index + 1 >= _matches.Count;
        _position.Text = _matches.Count == 0 ? "0 / 0" : $"{_index + 1} / {_matches.Count}";
        _reveal.Visible = _matches.Count > 0 && _hideNames.ButtonPressed && !revealed;
        _subtitle.Text = _design.Text = _note.Text = "";
        if (_matches.Count == 0)
        {
            _name.Text = language.T("ui.gallery.empty");
            _largePortrait.Texture = null;
            return;
        }
        var officer = _matches[_index];
        _largePortrait.Texture = BuildOfficerPortraitTexture(officer.Id);
        _name.Text = _reveal.Visible ? "?" : DisplayName(officer);
        if (_reveal.Visible) return;
        _subtitle.Text = $"#{officer.Id:D3}   ·   {(language.IsTraditionalChinese ? officer.Name : officer.NameZhHant)}";
        var profile = _profiles.GetValueOrDefault(officer.Id);
        _design.Text = $"{language.T("ui.leadership")} {officer.Leadership}     {language.T("ui.strength")} {officer.Strength}     {language.T("ui.intelligence")} {officer.Intelligence}\n" +
            $"{language.T("ui.politics")} {officer.Politics}     {language.T("ui.charm")} {officer.Charm}";
        if (profile == null) return;
        if (language.IsTraditionalChinese)
            _note.Text = profile.Signature + (profile.Reference == null ? "" :
                $"\n{profile.Reference.Url.Split("wiki/").Last().Replace("/", " ")} · {profile.Reference.Note}");
    }
}
