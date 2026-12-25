using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private Button _picture = null!, _kin = null!;
    private int _portraitId;
    private CustomRelative[] _relatives = Array.Empty<CustomRelative>();
    private PanelContainer? _portraitOverlay, _familyOverlay;

    private int DefaultPortrait(WorldState world) => _startMode.Selected == 0
        ? (_sexChoice.Selected == 1 ? 476 : 451)
        : world.GetFaction(_startTarget.GetSelectedId())?.RulerOfficerId ?? 451;

    private void ShowPicture(Button button, int id)
    {
        button.Icon = BuildOfficerPortraitTexture(id);
        button.ExpandIcon = true;
        button.CustomMinimumSize = new Vector2(210, 68);
        button.Text = $"{_localization!.T("custom.portrait")}  #{id}";
    }

    private VBoxContainer OpenOverlay(string name, out PanelContainer? overlay)
    {
        (_familyOverlay as Control ?? GetNode<Control>("Root/CenterContainer")).Hide();
        overlay = new PanelContainer { Name = name };
        _root!.AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        overlay.OffsetLeft = overlay.OffsetTop = 40;
        overlay.OffsetRight = overlay.OffsetBottom = -40;
        var frame = new StyleBoxFlat { BgColor = new Color("19171c"), BorderColor = new Color("ac9059") };
        frame.SetBorderWidthAll(2);
        frame.SetCornerRadiusAll(9);
        frame.SetContentMarginAll(24);
        overlay.AddThemeStyleboxOverride("panel", frame);
        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 16);
        overlay.AddChild(layout);
        return layout;
    }

    private void CloseOverlay(ref PanelContainer? overlay)
    {
        if (overlay == null) return;
        overlay.Hide();
        overlay.QueueFree();
        overlay = null;
        (_familyOverlay as Control ?? GetNode<Control>("Root/CenterContainer")).Show();
    }

    private Button PickerAction(Container parent, string name, string key, Action action)
    {
        var button = new Button { Name = name, Text = _localization!.T(key), CustomMinimumSize = new(155, 46) };
        parent.AddChild(button);
        ApplyButtonTheme(button);
        button.Pressed += action;
        return button;
    }

    private void PickPortrait(WorldState world, int current, int original, Action<int> select)
    {
        if (_portraitOverlay != null) return;
        var text = _localization!;
        var layout = OpenOverlay("PortraitChooser", out _portraitOverlay);
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 16);
        layout.AddChild(bar);
        bar.AddChild(new Label { Text = text.T("custom.portrait") });
        var query = new LineEdit { Name = "PortraitQuery", ClearButtonEnabled = true,
            PlaceholderText = text.T("custom.search"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        bar.AddChild(query);
        var filter = new OptionButton { Name = "PortraitFilter", CustomMinimumSize = new(200, 48) };
        foreach (var key in new[] { "custom.all", "custom.new", "custom.male", "custom.female" })
            filter.AddItem(text.T(key));
        bar.AddChild(filter);
        var count = new Label { CustomMinimumSize = new(115, 0) };
        bar.AddChild(count);
        var body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 20);
        layout.AddChild(body);
        var list = new ItemList { Name = "PortraitChoices", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            IconMode = ItemList.IconModeEnum.Top, SameColumnWidth = true, MaxColumns = 0,
            FixedIconSize = new(100, 100), FixedColumnWidth = 135, MaxTextLines = 2 };
        body.AddChild(list);
        ApplyItemListTheme(list);
        list.AddThemeConstantOverride("v_separation", 10);
        var side = new VBoxContainer { CustomMinimumSize = new(320, 0), Alignment = BoxContainer.AlignmentMode.Center };
        side.AddThemeConstantOverride("separation", 18);
        body.AddChild(side);
        var preview = new TextureRect { CustomMinimumSize = new(320, 320),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        side.AddChild(preview);
        var caption = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        side.AddChild(caption);
        var officers = world.Officers.ToDictionary(o => o.Id);
        string Title(int id) => officers.TryGetValue(id, out var person) ? text.GetOfficerName(person)
            : text.T(id <= 475 ? "custom.male" : "custom.female");
        var chosen = current;
        void Preview(int id)
        {
            chosen = id;
            preview.Texture = BuildOfficerPortraitTexture(id);
            caption.Text = id == 0 ? "—" : $"#{id}  {Title(id)}";
        }
        void Accept()
        {
            if (chosen == 0) return;
            select(chosen);
            CloseOverlay(ref _portraitOverlay);
        }
        var ok = PickerAction(side, "AcceptPortrait", "ui.confirm", Accept);
        void Refresh()
        {
            list.Clear();
            var term = query.Text.Trim();
            var selected = -1;
            for (var n = 0; n < 500; n++)
            {
                int id = (n + 450) % 500 + 1;
                officers.TryGetValue(id, out var officer);
                var female = officer == null ? id >= 476 : officer.Sex == "Female";
                if (filter.Selected == 1 && id <= 450 || filter.Selected == 2 && female || filter.Selected == 3 && !female) continue;
                if (term.Length > 0 && id.ToString() != term.TrimStart('#') &&
                    officer?.Name.Contains(term, StringComparison.OrdinalIgnoreCase) != true &&
                    officer?.NameZhHant.Contains(term, StringComparison.OrdinalIgnoreCase) != true) continue;
                var index = list.AddItem(officer == null ? $"#{id}" : Title(id), BuildOfficerPortraitTexture(id));
                list.SetItemMetadata(index, id);
                list.SetItemTooltip(index, $"#{id}  {Title(id)}");
                if (id == chosen) selected = index;
            }
            count.Text = $"{list.ItemCount} / 500";
            ok.Disabled = list.ItemCount == 0;
            if (ok.Disabled) { Preview(0); return; }
            selected = Math.Max(0, selected);
            list.Select(selected);
            list.EnsureCurrentIsVisible();
            Preview(list.GetItemMetadata(selected).AsInt32());
        }
        PickerAction(side, "ResetPortrait", "custom.reset", () =>
        {
            filter.Select(0);
            query.Text = "";
            chosen = original;
            Refresh();
        });
        PickerAction(side, "CancelPortrait", "ui.cancel", () => CloseOverlay(ref _portraitOverlay));
        list.ItemSelected += i => Preview(list.GetItemMetadata((int)i).AsInt32());
        list.ItemActivated += i => { Preview(list.GetItemMetadata((int)i).AsInt32()); Accept(); };
        filter.ItemSelected += _ => Refresh();
        query.TextChanged += _ => Refresh();
        Refresh();
    }

    private void EditFamily(WorldState world)
    {
        var text = _localization!;
        var layout = OpenOverlay("FamilyEditor", out _familyOverlay);
        layout.Alignment = BoxContainer.AlignmentMode.Center;
        var title = new Label { Text = text.T("custom.kin_title") };
        title.AddThemeFontSizeOverride("font_size", 28);
        title.AddThemeColorOverride("font_color", new Color("ffda76"));
        layout.AddChild(title);
        layout.AddChild(new Label { Text = text.T("custom.kin_hint"), AutowrapMode = TextServer.AutowrapMode.WordSmart });
        layout.AddThemeConstantOverride("separation", 10);
        string[] statKeys = { "leadership", "strength", "intelligence", "politics", "charm", "combat" };
        Label Caption(string key) => new Label { Text = text.T(key), Modulate = new Color("ffda76") };
        var rows = new Func<CustomRelative>[4];
        for (int i = 0; i < rows.Length; i++)
        {
            var kin = _relatives.ElementAtOrDefault(i);
            var panel = new PanelContainer();
            var frame = new StyleBoxFlat { BgColor = new Color("242126") };
            frame.SetCornerRadiusAll(6);
            frame.SetContentMarginAll(10);
            panel.AddThemeStyleboxOverride("panel", frame);
            layout.AddChild(panel);
            var section = new VBoxContainer();
            panel.AddChild(section);
            var grid = new HBoxContainer();
            grid.AddThemeConstantOverride("separation", 14);
            section.AddChild(grid);
            grid.AddChild(Caption("custom.kin_name"));
            var input = new LineEdit { Name = $"KinName{i}", Text = kin?.Name ?? "", MaxLength = 16,
                PlaceholderText = $"{text.T("custom.kin_name")} {i + 1}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClearButtonEnabled = true };
            grid.AddChild(input);
            grid.AddChild(Caption("custom.sex"));
            var sex = new OptionButton { Name = $"KinSex{i}", CustomMinimumSize = new(155, 0) };
            sex.AddItem(text.T("custom.male"));
            sex.AddItem(text.T("custom.female"));
            sex.Select(kin?.Female == true ? 1 : 0);
            grid.AddChild(sex);
            grid.AddChild(Caption("custom.year"));
            var year = new SpinBox { Name = $"KinYear{i}", MinValue = world.Year, MaxValue = 9999,
                Value = kin?.Year ?? world.Year, CustomMinimumSize = new(180, 0) };
            grid.AddChild(year);
            grid.AddChild(Caption("custom.debut_age"));
            var age = new SpinBox { Name = $"KinAge{i}", MinValue = CustomRelative.MinAge,
                MaxValue = CustomRelative.MaxAge, Value = kin?.Age ?? CustomRelative.MinAge,
                CustomMinimumSize = new(110, 0) };
            grid.AddChild(age);
            int initial = 452 + i;
            int portrait = kin?.PortraitId ?? initial;
            var button = new Button { Name = $"KinPicture{i}" };
            grid.AddChild(button);
            ApplyButtonTheme(button);
            ShowPicture(button, portrait);
            int DefaultId() => initial + (sex.Selected == 1 ? 25 : 0);
            bool chosen = kin != null;
            sex.ItemSelected += _ =>
            {
                if (chosen) return;
                portrait = DefaultId();
                ShowPicture(button, portrait);
            };
            button.Pressed += () => PickPortrait(world, portrait, DefaultId(), id =>
            {
                chosen = true;
                portrait = id;
                ShowPicture(button, id);
            });
            var attributes = new HBoxContainer();
            attributes.AddThemeConstantOverride("separation", 12);
            section.AddChild(attributes);
            var values = kin?.Stats;
            var stats = new SpinBox[statKeys.Length];
            for (int j = 0; j < stats.Length; j++)
            {
                attributes.AddChild(Caption("ui." + statKeys[j]));
                stats[j] = new SpinBox { Name = $"KinStat{i}_{j}", MinValue = CustomRelative.MinStat,
                    MaxValue = CustomRelative.MaxStat, Value = values?[j] ?? CustomRelative.Budget / stats.Length,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    CustomMinimumSize = new(95, 40) };
                attributes.AddChild(stats[j]);
            }
            var points = new Label { Name = $"KinPoints{i}" };
            attributes.AddChild(points);
            void RefreshPoints()
            {
                int total = stats.Sum(s => (int)s.Value);
                points.Text = $"{total} / {CustomRelative.Budget}";
                points.Modulate = new Color(total > CustomRelative.Budget ? "ff8877" : "ffda76");
            }
            foreach (var stat in stats) stat.ValueChanged += _ => RefreshPoints();
            AddRandomStatsButton(attributes, $"RandomKinStats{i}", stats, () => CustomRelative.Budget, RefreshPoints);
            RefreshPoints();
            rows[i] = () => new CustomRelative(input.Text.Trim(), sex.Selected == 1, (int)year.Value, portrait,
                (int)age.Value, (int)stats[0].Value, (int)stats[1].Value, (int)stats[2].Value,
                (int)stats[3].Value, (int)stats[4].Value, (int)stats[5].Value);
        }
        var error = new Label { Modulate = new Color("ffb597") };
        layout.AddChild(error);
        var actions = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        layout.AddChild(actions);
        PickerAction(actions, "CancelFamily", "ui.cancel", () => CloseOverlay(ref _familyOverlay));
        PickerAction(actions, "AcceptFamily", "ui.confirm", () =>
        {
            var relatives = rows.Select(get => get()).Where(k => k.Name.Length > 0).ToArray();
            if (CustomRulerStart.ValidateRelatives(world, _rulerName.Text, relatives) is { } problem)
            {
                error.Text = text.T(problem);
                return;
            }
            _relatives = relatives;
            CloseOverlay(ref _familyOverlay);
            UpdateCustomPreview(world);
        });
    }
}
