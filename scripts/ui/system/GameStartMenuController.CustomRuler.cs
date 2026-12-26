using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    public event Action<WorldState>? CustomGameConfirmed;
    private Button _customButton = null!;
    private VBoxContainer? _customForm;
    private OptionButton _startMode = null!, _startTarget = null!, _sexChoice = null!;
    private LineEdit _rulerName = null!;
    private SpinBox _rulerAge = null!;
    private readonly SpinBox[] _stats = new SpinBox[6];
    private int[] _startingOfficers = Array.Empty<int>();
    private CustomRulerStart? _founderDraft;
    private Action? _returnToWorkshop;
    private ScenarioWorkshop? _rulerWorkshop;
    private Label _startInfo = null!, _startError = null!, _budget = null!;

    private void OpenCustomRuler()
    {
        if (_customForm != null || _localization is not { } text ||
            LoadScenarioPreview(_selectedScenarioPath) is not { } world) return;
        var body = _lordPanel!.GetNode<HBoxContainer>("Body");
        _startingOfficers = CustomRulerStart.DrawStartingOfficers(world);
        _founderDraft = null;
        _relatives = Array.Empty<CustomRelative>();
        _portraitId = 451;
        body.GetNode<Control>("Details").Hide();
        _customButton.Hide();
        _lordSectionLabel!.Text = text.T("custom.title");
        var form = _customForm = new VBoxContainer { Name = "CustomRulerForm", CustomMinimumSize = new(520, 0) };
        body.AddChild(form);
        body.MoveChild(form, 0);
        form.AddThemeConstantOverride("separation", 9);

        Label Heading(string key, Container? parent = null)
        {
            var label = new Label { Text = text.T(key) };
            label.AddThemeColorOverride("font_color", new Color("ffda76"));
            label.AddThemeFontSizeOverride("font_size", 21);
            (parent ?? form).AddChild(label);
            return label;
        }
        HBoxContainer Row()
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            form.AddChild(row);
            return row;
        }
        static T Field<T>(Container parent, T field) where T : Control
        {
            field.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            field.CustomMinimumSize = new(0, 42);
            field.AddThemeFontSizeOverride("font_size", 18);
            parent.AddChild(field);
            return field;
        }
        Label Note()
        {
            var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            label.AddThemeFontSizeOverride("font_size", 18);
            form.AddChild(label);
            return label;
        }

        var identityTitle = Row();
        Heading("custom.identity", identityTitle).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var saved = (_rulerWorkshop ?? ScenarioWorkshop.Read())?.Ruler;
        var preset = new Button { Name = "LoadRulerPreset", Text = text.IsTraditionalChinese ? "載入範本" : "Load preset",
            Visible = saved != null };
        identityTitle.AddChild(preset);
        ApplyButtonTheme(preset);
        _rulerName = Field(form, new LineEdit { Name = "RulerName", MaxLength = 16,
            PlaceholderText = text.T("custom.name_hint"), ClearButtonEnabled = true });
        var identity = Row();
        _sexChoice = Field(identity, new OptionButton { Name = "RulerSex" });
        _sexChoice.AddItem(text.T("custom.male"));
        _sexChoice.AddItem(text.T("custom.female"));
        identity.AddChild(new Label { Text = text.T("ui.age") });
        _rulerAge = Field(identity, new SpinBox { Name = "RulerAge", MinValue = CustomRulerStart.MinAge,
            MaxValue = CustomRulerStart.MaxAge, Value = 25 });

        var artwork = Row();
        _picture = Field(artwork, new Button { Name = "RulerPicture" });
        _kin = Field(artwork, new Button { Name = "FamilyButton" });
        ApplyButtonTheme(_picture);
        ApplyButtonTheme(_kin);
        bool picked = false;
        _sexChoice.ItemSelected += _ =>
        {
            if (picked || _startMode.Selected != 0) return;
            _portraitId = DefaultPortrait(world);
            ShowPicture(_picture, _portraitId);
        };
        _picture.Pressed += () => PickPortrait(world, _portraitId, DefaultPortrait(world), id =>
        {
            if (_startMode.Selected == 0) picked = true;
            _portraitId = id;
            UpdateCustomPreview(world);
        });
        _kin.Pressed += () => EditFamily(world);
        var allocation = Row();
        _budget = Heading("custom.stats", allocation);
        _budget.Name = "RulerBudget";
        _budget.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        AddRandomStatsButton(allocation, "RandomRulerStats", _stats,
            () => CustomDraft().StatBudget(world), () => UpdateCustomPreview(world));
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 8);
        form.AddChild(grid);
        string[] keys = { "leadership", "strength", "intelligence", "politics", "charm", "combat" };
        for (var i = 0; i < keys.Length; i++)
        {
            grid.AddChild(new Label { Text = text.T("ui." + keys[i]) });
            _stats[i] = Field(grid, new SpinBox { Name = "Stat" + i, Value = 70,
                MinValue = CustomRulerStart.MinStat, MaxValue = CustomRulerStart.MaxStat });
            _stats[i].ValueChanged += _ => UpdateCustomPreview(world);
        }

        Heading("custom.start");
        var start = Row();
        _startMode = Field(start, new OptionButton { Name = "StartMode" });
        _startMode.AddItem(text.T("custom.found"));
        _startMode.AddItem(text.T("custom.take"));
        _startTarget = Field(start, new OptionButton { Name = "StartTarget", FitToLongestItem = false });
        _startInfo = Note();
        _startError = Note();
        _startError.AddThemeColorOverride("font_color", new Color("ffb597"));
        _rulerName.TextChanged += _ => UpdateCustomPreview(world);
        _startMode.ItemSelected += _ => PopulateCustomTargets(world);
        _startTarget.ItemSelected += _ => LoadTarget(world);
        if (!world.Cities.Any(c => c.OwnerFactionId == 0 && c.OfficerIds.Count == 0))
        {
            _startMode.SetItemDisabled(0, true);
            _startMode.Select(1);
        }
        PopulateCustomTargets(world);
        void Restore()
        {
            if (saved == null) return;
            if (saved.Validate(world) is { } issue) { _startError.Text = text.T(issue); return; }
            _startMode.Select(saved.FoundFaction ? 0 : 1);
            PopulateCustomTargets(world);
            _startTarget.Select(_startTarget.GetItemIndex(saved.TargetId));
            if (saved.FoundFaction)
            {
                _startingOfficers = saved.StartingOfficers.ToArray();
                _relatives = saved.Relatives.ToArray();
            }
            _portraitId = saved.PortraitId;
            picked = true;
            SetFields(saved.Name, saved.Age, saved.Female, saved.FoundFaction,
                saved.Leadership, saved.Strength, saved.Intelligence, saved.Politics, saved.Charm, saved.Combat);
            UpdateCustomPreview(world);
        }
        preset.Pressed += Restore;
        if (_rulerWorkshop != null) Restore();
        _rulerName.GrabFocus();
    }

    private void AddRandomStatsButton(Container parent, string name, SpinBox[] fields,
        Func<int> budget, Action refresh)
    {
        var button = PickerAction(parent, name, "custom.random_stats", () =>
        {
            int remaining = budget();
            int min = (int)fields[0].MinValue, max = (int)fields[0].MaxValue;
            if (remaining < min * fields.Length || remaining > max * fields.Length) return;

            // Draw in a different order each time, reserving a feasible sum for the remaining fields.
            var order = Enumerable.Range(0, fields.Length).ToArray();
            Random.Shared.Shuffle(order);
            for (int i = 0; i < order.Length; i++)
            {
                int left = order.Length - i - 1;
                int value = Random.Shared.Next(Math.Max(min, remaining - left * max),
                    Math.Min(max, remaining - left * min) + 1);
                fields[order[i]].SetValueNoSignal(value);
                remaining -= value;
            }
            refresh();
        });
        button.CustomMinimumSize = new(124, 40);
    }

    private void PopulateCustomTargets(WorldState world)
    {
        if (_previewMap.ChoosingVacantCity && _startMode.Selected != 0)
            _founderDraft = CustomDraft();
        _startTarget.Clear();
        _previewMap.ChoosingVacantCity = _startMode.Selected == 0;
        if (_previewMap.ChoosingVacantCity)
        {
            foreach (var city in world.Cities.Where(c => c.OwnerFactionId == 0 && c.OfficerIds.Count == 0))
                _startTarget.AddItem(_localization!.GetCityName(city), city.Id);
            if (_founderDraft is { } saved)
            {
                _portraitId = saved.PortraitId;
                _startTarget.Select(_startTarget.GetItemIndex(saved.TargetId));
                SetFields(saved.Name, saved.Age, saved.Female, true, saved.Leadership, saved.Strength,
                    saved.Intelligence, saved.Politics, saved.Charm, saved.Combat);
            }
        }
        else
        {
            foreach (var faction in world.Factions)
                _startTarget.AddItem(_localization!.GetFactionName(world, faction.Id), faction.Id);
            var index = _startTarget.GetItemIndex(_selectedLordFactionId);
            if (index >= 0) _startTarget.Select(index);
        }
        LoadTarget(world);
    }

    private void SetFields(string name, int age, bool female, bool founding, params int[] stats)
    {
        _rulerName.Text = name;
        _rulerAge.Editable = founding;
        _rulerAge.MinValue = founding ? CustomRulerStart.MinAge : 0;
        _rulerAge.MaxValue = founding ? CustomRulerStart.MaxAge : 150;
        _rulerAge.Value = age;
        _sexChoice.Disabled = !founding;
        _sexChoice.Select(female ? 1 : 0);
        for (int i = 0; i < stats.Length; i++)
        {
            _stats[i].MinValue = founding ? CustomRulerStart.MinStat : 1;
            _stats[i].MaxValue = founding ? CustomRulerStart.MaxStat : 100;
            _stats[i].SetValueNoSignal(stats[i]);
        }
    }

    private void LoadTarget(WorldState world)
    {
        if (_startMode.Selected != 0 && world.GetFaction(_startTarget.GetSelectedId()) is { } faction &&
            world.GetOfficer(faction.RulerOfficerId) is { } ruler)
        {
            _portraitId = ruler.EffectivePortraitId;
            SetFields(_localization!.GetOfficerName(ruler), world.Year - ruler.BirthYear, ruler.Sex == "Female",
                false, ruler.Leadership, ruler.Strength, ruler.Intelligence, ruler.Politics, ruler.Charm, ruler.Combat);
        }
        UpdateCustomPreview(world);
    }

    private void SelectVacantStart(int cityId) => SelectCustomTarget(true, cityId);

    private void SelectCustomTarget(bool vacant, int id)
    {
        if (_customForm == null || vacant != (_startMode.Selected == 0)) return;
        var index = _startTarget.GetItemIndex(id);
        if (index < 0 || LoadScenarioPreview(_selectedScenarioPath) is not { } world) return;
        if (_startTarget.Selected == index) return;
        _startTarget.Select(index);
        LoadTarget(world);
    }

    private CustomRulerStart CustomDraft() => new(_rulerName.Text, _sexChoice.Selected == 1,
        (int)_rulerAge.Value, _startMode.Selected == 0, _startTarget.GetSelectedId(),
        (int)_stats[0].Value, (int)_stats[1].Value, (int)_stats[2].Value,
        (int)_stats[3].Value, (int)_stats[4].Value, (int)_stats[5].Value, _startingOfficers,
        _portraitId, _startMode.Selected == 0 ? _relatives : Array.Empty<CustomRelative>());

    private void UpdateCustomPreview(WorldState world)
    {
        if (_customForm == null || _localization is not { } text) return;
        var draft = CustomDraft();
        ShowPicture(_picture, _portraitId);
        _kin.Visible = draft.FoundFaction;
        _kin.Text = text.Format("custom.kin", _relatives.Length);
        var limit = draft.StatBudget(world);
        _budget.Text = text.Format(draft.FoundFaction ? "custom.stats" : "custom.edit_stats", draft.Total, limit);
        _budget.AddThemeColorOverride("font_color", new Color(draft.Total > limit ? "ff907a" : "ffda76"));
        var problem = draft.Validate(world);
        _startError.Text = problem == null ? "" : text.T(problem);
        _lordConfirmButton!.Disabled = problem != null;
        var id = draft.TargetId;
        var city = draft.FoundFaction ? world.GetCity(id) : MainCityRules.FindMainCity(world, id);
        _previewMap.ShowSelection(world, text, draft.FoundFaction ? -1 : id, city?.Id ?? -1);
        if (city == null) { _startInfo.Text = ""; return; }
        var cities = draft.FoundFaction ? new[] { city } : world.Cities.Where(c => c.OwnerFactionId == id).ToArray();
        _startInfo.Text = (draft.FoundFaction ? text.Format("custom.found_hint",
                string.Join(text.IsTraditionalChinese ? "、" : ", ", _startingOfficers.Select(i => text.GetOfficerName(world.GetOfficer(i)!))))
                : text.Format("custom.take_hint", text.GetFactionName(world, id))) + "\n" +
            text.Format("custom.resources", text.GetCityName(city), cities.Length,
                draft.FoundFaction ? 1 + _startingOfficers.Length + _relatives.Count(k => k.Year == world.Year)
                    : world.GetFaction(id)!.OfficerIds.Count,
                cities.Sum(c => c.Troops), cities.Sum(c => c.Gold), cities.Sum(c => c.Food));
    }

    private void ConfirmCustomRuler()
    {
        if (_localization == null) return;
        if (_rulerWorkshop != null)
        {
            var draft = CustomDraft();
            if (LoadScenarioPreview(_selectedScenarioPath) is not { } preview || draft.Validate(preview) != null) return;
            var previous = _rulerWorkshop.Ruler;
            _rulerWorkshop.Ruler = draft;
            if (!_rulerWorkshop.Save())
            {
                _rulerWorkshop.Ruler = previous;
                _startError.Text = _localization.IsTraditionalChinese ? "範本儲存失敗" : "Could not save preset";
                return;
            }
            LeaveRulerWorkshop();
            return;
        }
        var world = _worldRepository?.LoadScenario(_selectedScenarioPath, SelectedMode);
        var problem = world == null ? "ui.story_load_failed" : CustomDraft().Apply(world);
        if (problem != null) { _startError.Text = _localization.T(problem); return; }
        CloseCustomRuler();
        CustomGameConfirmed?.Invoke(world!);
    }

    private void LeaveRulerWorkshop()
    {
        var back = _returnToWorkshop;
        _returnToWorkshop = null;
        _rulerWorkshop = null;
        SetVisibleScreen(MenuScreen.Main);
        _lordConfirmButton!.Text = _localization!.T("ui.start_campaign");
        _lordBackButton!.Text = _localization.T("ui.back");
        back?.Invoke();
    }

    private void CloseCustomRuler()
    {
        if (_customForm == null) return;
        _customForm.GetParent().RemoveChild(_customForm);
        _customForm.QueueFree();
        _customForm = null;
        _previewMap.ChoosingVacantCity = false;
        _lordPanel!.GetNode<Control>("Body/Details").Show();
        _customButton.Show();
        _lordSectionLabel!.Text = _localization!.T("ui.select_lord");
        _lordConfirmButton!.Disabled = _selectedLordFactionId <= 0;
        RefreshLordSummary();
    }
}
