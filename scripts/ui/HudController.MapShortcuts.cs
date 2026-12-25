using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private PopupMenu? _mapMenu;
    private CityData? _menuCity;
    private sealed record MapShortcut(Key Key, string Label, Action Run, string? DisabledReason = null);

    private bool MapReady() => Visible && _mapController?.IsVisibleInTree() == true &&
        !_isEndTurnTransitionUiActive && !_isResolvingEndTurn && !_eventPresentationUiSuppressed &&
        !_gameEnded && _authorityBlockDialog == null && _endTurnReview == null &&
        _battleArchive == null && _battleReportDialog == null && _storyDialog == null && _questDialog == null &&
        _factionOutcomeDialog?.Visible != true && _turnManager?.World != null && _localization != null &&
        !VisibleDialogs().Any() && GetViewport().GuiGetFocusOwner() is not (LineEdit or TextEdit) &&
        !GetViewport().GuiIsDragging() && !GetViewport().GetEmbeddedSubwindows().Any(w => w.Visible && w != _mapMenu);

    private IEnumerable<MapShortcut> MapShortcuts(WorldState world, CityData? city)
    {
        var player = _turnManager!.GetPlayerFactionId();
        if (city != null)
        {
            void WithCity(Action action)
            {
                if (_selectedCity?.Id != city.Id)
                {
                    if (OpenCommandForms().Count > 0)
                    {
                        AddLog(_localization!.T("city.finish_forms"), isPlayerRelated: true);
                        return;
                    }
                    _mapController!.SelectCityById(city.Id);
                }
                action();
            }
            yield return new(Key.C, "map.center", () => WithCity(() => _mapController!.CenterOnCity(city.Id)));
            yield return new(Key.V, "ui.view", () => WithCity(MainHudOpenView));
            if (MapShortcutRules.CanCommand(world, city, player))
            {
                MapShortcut Order(Key key, string label, CommandType type, Action open) =>
                    new(key, label, () => WithCity(open), MapShortcutRules.Unavailable(world, city, player, type));
                yield return Order(Key.I, "ui.internal_affairs", CommandType.InternalAffairs, MainHudOpenInternalAffairs);
                yield return new(Key.M, "ui.military", () => WithCity(MainHudOpenMilitary));
                yield return Order(Key.G, "ui.move", CommandType.Move, MainHudOpenMove);
                yield return Order(Key.A, "ui.attack", CommandType.Attack, MainHudOpenAttack);
                yield return Order(Key.T, "ui.merchant", CommandType.Merchant, MainHudOpenMerchant);
                yield return new(Key.P, "ui.personnel", () => WithCity(MainHudOpenPersonnel));
                yield return Order(Key.D, "ui.diplomacy", CommandType.Diplomacy, MainHudOpenDiplomacy);
            }
        }
        else
        {
            foreach (var forward in new[] { false, true })
            {
                var target = CityPanelRules.AdjacentOwnedCity(world, player, _selectedCity, forward);
                if (target != null)
                    yield return new(forward ? Key.Pagedown : Key.Pageup, forward ? "city.next" : "city.prev",
                        () => MainHudFocusOwnedCity(target.Id));
            }
            if (MainCityRules.FindMainCity(world, player) is { } home)
                yield return new(Key.Home, "ui.return_main_city", () => MainHudFocusOwnedCity(home.Id));
        }
        yield return new(Key.S, "ui.strategic_map.title", MainHudOpenStrategicMap);
        yield return new(Key.Q, "quest.title", () => OpenQuests());
        yield return new(Key.R, "ui.monthly_report_title", OpenMonthlyReportHistory,
            HasMonthlyReportHistory() ? null : "ui.monthly_empty");
        yield return new(Key.B, "ui.archive.title", () => OpenBattleHistory());
    }

    internal void ShowMapMenu(CityData? city, Vector2 position)
    {
        if (!MapReady() || _mapMenu?.Visible == true) return;
        if (_mapMenu == null)
        {
            _mapMenu = new PopupMenu { Name = "MapShortcuts" };
            AddChild(_mapMenu);
            _mapMenu.AddThemeStyleboxOverride("panel", CreateMonthlyReportPanelStyle());
            _mapMenu.AddThemeColorOverride("font_color", new Color(0.96f, 0.86f, 0.65f));
            _mapMenu.AddThemeConstantOverride("v_separation", 10);
            _mapMenu.IdPressed += id => RunMapShortcut((Key)id, _menuCity);
            // A standalone popup has no MenuButton to dispatch accelerators.
            _mapMenu.AllowSearch = false;
            _mapMenu.WindowInput += input =>
            {
                if (input is InputEventKey { Pressed: true, Echo: false } key &&
                    _mapMenu.Visible && _mapMenu.ActivateItemByEvent(key))
                    _mapMenu.SetInputAsHandled();
            };
        }
        _menuCity = city;
        var locale = _localization!;
        _mapMenu.Clear();
        _mapMenu.AddSeparator(city == null ? locale.T("map.navigation") : locale.GetCityName(city));
        foreach (var item in MapShortcuts(_turnManager!.World!, city))
        {
            if (item.Key == Key.S) _mapMenu.AddSeparator();
            _mapMenu.AddItem(locale.T(item.Label), (int)item.Key, item.Key);
            if (item.DisabledReason == null) continue;
            var index = _mapMenu.ItemCount - 1;
            _mapMenu.SetItemDisabled(index, true);
            _mapMenu.SetItemTooltip(index, locale.T(item.DisabledReason));
        }
        _mapMenu.ResetSize();
        _mapMenu.Position = (Vector2I)position;
        _mapMenu.Popup();
    }

    private bool RunMapShortcut(Key key, CityData? city)
    {
        if (!MapReady() || _turnManager?.World is not { } world ||
            (city != null && world.GetCity(city.Id) != city)) return false;
        var shortcut = MapShortcuts(world, city).FirstOrDefault(item => item.Key == key);
        if (shortcut == null) return false;
        if (shortcut.DisabledReason != null) AddLog(_localization!.T(shortcut.DisabledReason), isPlayerRelated: true);
        else shortcut.Run();
        return true;
    }
}
