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
    private Label _startInfo = null!, _startError = null!, _budget = null!;

    private void OpenCustomRuler()
    {
        if (_customForm != null || _localization is not { } text ||
            LoadScenarioPreview(_selectedScenarioPath) is not { } world) return;
        var body = _lordPanel!.GetNode<HBoxContainer>("Body");
        body.GetNode<Control>("Details").Hide();
        _customButton.Hide();
        _lordSectionLabel!.Text = text.T("custom.title");
        var form = _customForm = new VBoxContainer { Name = "CustomRulerForm", CustomMinimumSize = new(520, 0) };
        body.AddChild(form);
        body.MoveChild(form, 0);
        form.AddThemeConstantOverride("separation", 14);

        Label Heading(string key)
        {
            var label = new Label { Text = text.T(key) };
            label.AddThemeColorOverride("font_color", new Color("ffda76"));
            label.AddThemeFontSizeOverride("font_size", 21);
            form.AddChild(label);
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

        Heading("custom.identity");
        _rulerName = Field(form, new LineEdit { Name = "RulerName", MaxLength = 16,
            PlaceholderText = text.T("custom.name_hint"), ClearButtonEnabled = true });
        var identity = Row();
        _sexChoice = Field(identity, new OptionButton { Name = "RulerSex" });
        _sexChoice.AddItem(text.T("custom.male"));
        _sexChoice.AddItem(text.T("custom.female"));
        identity.AddChild(new Label { Text = text.T("ui.age") });
        _rulerAge = Field(identity, new SpinBox { Name = "RulerAge", MinValue = CustomRulerStart.MinAge,
            MaxValue = CustomRulerStart.MaxAge, Value = 25 });

        _budget = Heading("custom.stats");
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
        _startTarget.ItemSelected += _ => UpdateCustomPreview(world);
        if (!world.Cities.Any(c => c.OwnerFactionId == 0 && c.OfficerIds.Count == 0))
        {
            _startMode.SetItemDisabled(0, true);
            _startMode.Select(1);
        }
        PopulateCustomTargets(world);
        _rulerName.GrabFocus();
    }

    private void PopulateCustomTargets(WorldState world)
    {
        _startTarget.Clear();
        _previewMap.ChoosingVacantCity = _startMode.Selected == 0;
        if (_previewMap.ChoosingVacantCity)
        {
            foreach (var city in world.Cities.Where(c => c.OwnerFactionId == 0 && c.OfficerIds.Count == 0))
                _startTarget.AddItem(_localization!.GetCityName(city), city.Id);
        }
        else
        {
            foreach (var faction in world.Factions)
                _startTarget.AddItem(_localization!.GetFactionName(world, faction.Id), faction.Id);
            var index = _startTarget.GetItemIndex(_selectedLordFactionId);
            if (index >= 0) _startTarget.Select(index);
        }
        UpdateCustomPreview(world);
    }

    private void SelectVacantStart(int cityId) => SelectCustomTarget(true, cityId);

    private void SelectCustomTarget(bool vacant, int id)
    {
        if (_customForm == null || vacant != (_startMode.Selected == 0)) return;
        var index = _startTarget.GetItemIndex(id);
        if (index < 0 || LoadScenarioPreview(_selectedScenarioPath) is not { } world) return;
        _startTarget.Select(index);
        UpdateCustomPreview(world);
    }

    private CustomRulerStart CustomDraft() => new(_rulerName.Text, _sexChoice.Selected == 1,
        (int)_rulerAge.Value, _startMode.Selected == 0, _startTarget.GetSelectedId(),
        (int)_stats[0].Value, (int)_stats[1].Value, (int)_stats[2].Value,
        (int)_stats[3].Value, (int)_stats[4].Value, (int)_stats[5].Value);

    private void UpdateCustomPreview(WorldState world)
    {
        if (_customForm == null || _localization is not { } text) return;
        var draft = CustomDraft();
        _budget.Text = text.Format("custom.stats", draft.Total, CustomRulerStart.Budget);
        _budget.AddThemeColorOverride("font_color", new Color(draft.Total > CustomRulerStart.Budget ? "ff907a" : "ffda76"));
        var problem = draft.Validate(world);
        _startError.Text = problem == null ? "" : text.T(problem);
        _lordConfirmButton!.Disabled = problem != null;
        var id = draft.TargetId;
        var city = draft.FoundFaction ? world.GetCity(id) : MainCityRules.FindMainCity(world, id);
        _previewMap.ShowSelection(world, text, draft.FoundFaction ? -1 : id, city?.Id ?? -1);
        if (city == null) { _startInfo.Text = ""; return; }
        var cities = draft.FoundFaction ? new[] { city } : world.Cities.Where(c => c.OwnerFactionId == id).ToArray();
        _startInfo.Text = (draft.FoundFaction ? text.T("custom.found_hint")
                : text.Format("custom.take_hint", text.GetFactionName(world, id))) + "\n" +
            text.Format("custom.resources", text.GetCityName(city), cities.Length,
                draft.FoundFaction ? 1 : world.GetFaction(id)!.OfficerIds.Count + 1,
                cities.Sum(c => c.Troops), cities.Sum(c => c.Gold), cities.Sum(c => c.Food));
    }

    private void ConfirmCustomRuler()
    {
        if (_localization == null) return;
        var world = _worldRepository?.LoadScenario(_selectedScenarioPath, SelectedMode);
        var problem = world == null ? "ui.story_load_failed" : CustomDraft().Apply(world);
        if (problem != null) { _startError.Text = _localization.T(problem); return; }
        CloseCustomRuler();
        CustomGameConfirmed?.Invoke(world!);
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
