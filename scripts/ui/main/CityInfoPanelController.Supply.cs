using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

internal sealed partial class CityInfoPanelController
{
    private Button? _previousCity, _nextCity;
    private VBoxContainer? _citySupply;
    private Button? _work, _rations, _storage;
    private static readonly Color SupplyNormal = new(0.94f, 0.83f, 0.59f);
    private static readonly Color SupplyCaution = new(1f, 0.72f, 0.32f);
    private static readonly Color SupplyWarning = new(1f, 0.49f, 0.36f);

    private void InitializeCityShortcuts(Container commands)
    {
        Button Add(Container parent, string name, Action click)
        {
            var button = new Button { Name = name, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                ClipText = true, CustomMinimumSize = new Vector2(0, parent == commands ? 38 : 34) };
            _context.ApplyCommandButtonTheme(button);
            button.Pressed += click;
            parent.AddChild(button);
            return button;
        }
        _previousCity = Add(commands, "PreviousOwnedCity", () => CycleCity(false));
        _nextCity = Add(commands, "NextOwnedCity", () => CycleCity(true));
        if (_context.CityStatsPanel is not { } stats || stats.GetParent() is not VBoxContainer panel) return;
        _citySupply = new VBoxContainer { Name = "CitySupply", Visible = false };
        panel.AddChild(_citySupply);
        panel.MoveChild(_citySupply, stats.GetIndex() + 1);
        var budget = new HBoxContainer();
        _citySupply.AddChild(budget);
        _work = Add(budget, "WorkCost", () =>
        {
            if (_context.DevelopButton?.Disabled == false) _context.OpenInternalAffairs();
        });
        _rations = Add(budget, "GarrisonUpkeep", () =>
        {
            if (_context.MerchantButton?.Disabled == false) _context.OpenMerchant();
            else SelectDataTab(_selectedDataTab == CityInfoDataTab.Resources ? CityInfoDataTab.Overview : CityInfoDataTab.Resources);
        });
        _storage = Add(_citySupply, "StorageStatus", () =>
        {
            if (_context.SelectedCity is not { } city) return;
            var tab = HasDamage(city) ? CityInfoDataTab.Construction : CityInfoDataTab.Resources;
            SelectDataTab(_selectedDataTab == tab ? CityInfoDataTab.Overview : tab);
        });
    }

    private static bool HasDamage(CityData city) =>
        StorageConditionRules.Facilities.Any(p => StorageConditionRules.Health(city, p) < 100);

    private void CycleCity(bool forward)
    {
        if (_context.World is { } world && CityPanelRules.AdjacentOwnedCity(world, _context.PlayerFactionId,
            _context.SelectedCity, forward) is { } city) _context.FocusOwnedCity(city.Id);
    }

    private void RefreshCityShortcuts(WorldState world, CityData? city, LocalizationService locale)
    {
        var player = _context.PlayerFactionId;
        void Show(Button button, string text, string hint, Color color)
        {
            button.Text = text;
            button.TooltipText = hint;
            button.AddThemeFontSizeOverride("font_size", locale.IsTraditionalChinese ? 16 : 13);
            button.AddThemeColorOverride("font_color", color);
        }
        void Navigation(Button? button, bool forward)
        {
            if (button == null) return;
            var target = CityPanelRules.AdjacentOwnedCity(world, player, city, forward);
            button.Visible = target != null;
            if (target != null)
                Show(button, locale.T(forward ? "city.next" : "city.prev"),
                    locale.Format("city.focus", locale.GetCityName(target)), SupplyNormal);
        }
        Navigation(_previousCity, false);
        Navigation(_nextCity, true);
        if (_citySupply == null || _work == null || _rations == null || _storage == null) return;
        _citySupply.Visible = false;
        if (city == null || CityPanelRules.Budget(world, city, player) is not { } budget) return;
        _citySupply.Visible = true;
        _work.Disabled = world.IsBattleResolutionPhase;
        Show(_work, budget.MissingGold > 0 ? locale.Format("city.work_short", budget.MissingGold)
                : locale.Format("city.work", budget.WorkCost),
            locale.Format("city.work_hint", budget.Gold, budget.WorkCost),
            budget.MissingGold > 0 ? SupplyWarning : SupplyNormal);
        var action = city.HasMerchant && !world.IsBattleResolutionPhase ? "ui.merchant" :
            _selectedDataTab == CityInfoDataTab.Resources ? "ui.city_tab_overview" : "ui.city_tab_resources";
        Show(_rations, budget.MissingFood > 0 ? locale.Format("city.food_short", budget.MissingFood)
                : budget.LowFood ? locale.Format("city.low_food", budget.Food / budget.Upkeep)
                : locale.Format("city.upkeep", budget.Upkeep),
            locale.Format("city.food_hint", budget.Food, budget.Upkeep) + "\n" + locale.Format("city.open", locale.T(action)),
            budget.MissingFood > 0 ? SupplyWarning : budget.LowFood ? SupplyCaution : SupplyNormal);

        var notices = new System.Collections.Generic.List<string>();
        var damaged = HasDamage(city);
        foreach (var project in StorageConditionRules.Facilities)
        {
            var health = StorageConditionRules.Health(city, project);
            if (health < 100) notices.Add(locale.Format("city.health", locale.StorageName(project), health));
        }
        var full = false;
        foreach (var product in Enum.GetValues<MarketProductType>())
        {
            if (!CityPanelRules.NearCapacity(city, product)) continue;
            var atLimit = MarketRules.GetAmount(city, product) >= MarketRules.GetCapacity(city, product);
            var notice = locale.Format("city.storage", locale.T("ui.monthly_report_" + product.ToString().ToLowerInvariant()),
                locale.T(atLimit ? "ui.storage_full" : "ui.storage_near_full"));
            if (atLimit && !damaged && !full) notices.Insert(0, notice);
            else notices.Add(notice);
            full |= atLimit;
        }
        _storage.Visible = notices.Count > 0;
        if (!_storage.Visible) return;
        var destination = damaged ? CityInfoDataTab.Construction : CityInfoDataTab.Resources;
        var key = _selectedDataTab == destination ? "ui.city_tab_overview" : damaged ? "ui.city_tab_construction" : "ui.city_tab_resources";
        Show(_storage, notices[0] + (notices.Count > 1 ? $"  +{notices.Count - 1}" : ""),
            string.Join("\n", notices) + "\n" + locale.Format("city.open", locale.T(key)),
            damaged || full ? SupplyWarning : SupplyCaution);
    }
}
