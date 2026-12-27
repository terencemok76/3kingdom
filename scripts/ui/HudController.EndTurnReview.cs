using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private Control? _endTurnReview;
    private bool _skipRoutineTurnReview;

    private string? ReviewFormName(Action action)
    {
        string? key = action == OnDevelopPressed ? "ui.internal_affairs"
            : action == OnRecruitPressed ? "ui.military"
            : action == OnMovePressed ? "ui.move"
            : action == OnSearchPressed ? "command.civil.investigate_people"
            : action == OnMerchantPressed ? "ui.merchant"
            : action == OnDiplomacyPressed ? "ui.diplomacy"
            : action == OnSpyPressed ? "ui.spy"
            : action == OnPersonnelPressed ? "ui.personnel"
            : action == OnCivilPressed ? "ui.civil"
            : action == OnAttackPressed ? "ui.attack" : null;
        return key == null ? null : _localization!.T(key);
    }

    private string ReviewOrder(WorldState world, PendingCommandData order)
    {
        var locale = _localization!;
        var name = order.Type switch
        {
            CommandType.InternalAffairs => locale.T("ui.internal_affairs"),
            CommandType.Move => locale.T(order.IsTraveling ? "turn.travel" : "ui.move"),
            CommandType.Merchant => locale.T("ui.merchant"),
            CommandType.Diplomacy when CourtOfferingRules.IsOffering(order.DiplomacyActionType) =>
                locale.T("offering." + order.DiplomacyActionType) + " " + (order.GoldToSend + order.FoodToSend),
            CommandType.Diplomacy => locale.T("ui.diplomacy"),
            CommandType.Attack => locale.T("ui.attack"),
            CommandType.HireOfficer => locale.T("command.personnel.hire_officer"),
            CommandType.ContactOfficer => locale.T("turn.contact"),
            _ => GetCommandName(order.Type)
        };
        if (order.TargetCityId > 0 && order.TargetCityId != order.SourceCityId && world.GetCity(order.TargetCityId) is { } target)
            name += " → " + locale.GetCityName(target);
        else if (order.TargetFactionId > 0)
            name += " → " + locale.GetFactionName(world, order.TargetFactionId);
        if (order.IsAwaitingPrebattleSupport) name += " (" + locale.T("turn.support") + ")";
        return name;
    }

    private void CloseTurnReview()
    {
        _endTurnReview?.Hide();
        _endTurnReview?.QueueFree();
        _endTurnReview = null;
    }

    private List<string> OpenCommandForms()
    {
        var forms = _commandDrafts.Keys.Select(ReviewFormName).OfType<string>().ToList();
        if (_activeCommand != null && ReviewFormName(_activeCommand) is { } current &&
            VisibleDialogs().Any(root => root == _selectOfficerDialog || (_floatingDialogs.TryGetValue(root, out var dialog) &&
                dialog is not (AdvisorDialogController or OfficerDetailDialogController or StrategicMapDialogController))))
            forms.Add(current);
        return forms;
    }

    private bool TryReviewEndTurn()
    {
        var world = _turnManager!.World!;
        var locale = _localization!;
        var rows = EndTurnReview.Collect(world, _turnManager.GetPlayerFactionId());
        var forms = OpenCommandForms();
        var forecast = StoryExperience.Options(world).Alerts ? StabilityForecast.For(world, _turnManager.GetPlayerFactionId()) : null;
        if (forecast is not { AtRisk: true, TooLate: false } &&
            !EndTurnReview.ShouldShow(rows, forms.Count > 0, _skipRoutineTurnReview)) return false;

        var overlay = new ColorRect
        {
            Name = "EndTurnReview", Color = new Color(0, 0, 0, 0.52f),
            AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false
        };
        _endTurnReview = overlay;
        var center = new CenterContainer { AnchorRight = 1, AnchorBottom = 1 };
        overlay.AddChild(center);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(820, 480) };
        panel.AddThemeStyleboxOverride("panel", CreateMonthlyReportPanelStyle());
        center.AddChild(panel);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 12);
        panel.AddChild(body);
        var controls = new List<Control>();
        var gold = new Color(0.95f, 0.83f, 0.57f);
        var warning = new Color(1f, 0.63f, 0.42f);
        Label Line(Control parent, string text, Color color, int size = 18)
        {
            var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
            label.AddThemeColorOverride("font_color", color);
            label.AddThemeFontSizeOverride("font_size", size);
            parent.AddChild(label);
            return label;
        }
        Button ActionButton(Control parent, string key, Action pressed)
        {
            var button = new Button { Text = locale.T(key), CustomMinimumSize = new Vector2(134, 38) };
            if (MainHudViewButton != null) CopyButtonTheme(MainHudViewButton, button);
            controls.Add(button);
            button.Pressed += pressed;
            parent.AddChild(button);
            return button;
        }
        Line(body, locale.T("turn.review") + "    " + locale.FormatYearMonth(world.Year, world.Month), gold, 23);
        Line(body, locale.Format("turn.summary", rows.Sum(r => r.Idle.Count), rows.Sum(r => r.Orders.Count),
            rows.Sum(r => r.Paused.Count)), Colors.White, 20);
        if (forms.Count > 0) Line(body, locale.Format("turn.forms", string.Join(" · ", forms.Distinct())), warning);

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        body.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(list);
        if (forecast is { AtRisk: true, TooLate: false })
        {
            Line(list, StabilityTitle(forecast) + "\n" + StabilityAdvice(forecast), warning);
            if (forms.Count == 0)
                ActionButton(list, "quest.title", () =>
                {
                    CloseTurnReview();
                    CloseMonthlyEconomyReport();
                    OpenQuests(forecast.Quest.Id);
                }).Name = "ReviewStability";
        }
        foreach (var row in rows)
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", CreateMonthlyReportCardStyle());
            list.AddChild(card);
            var strip = new HBoxContainer();
            strip.AddThemeConstantOverride("separation", 14);
            card.AddChild(strip);
            var info = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            strip.AddChild(info);
            var heading = locale.GetCityName(row.City);
            if (row.City.PrefectAuthorizationType is PrefectAuthorizationType.Half or PrefectAuthorizationType.Full)
                heading += "  ·  " + locale.T(row.City.PrefectAuthorizationType == PrefectAuthorizationType.Full
                    ? "ui.prefect_authorization.full" : "ui.prefect_authorization.half");
            Line(info, heading, gold, 20);
            if (row.AuthorityBlocked) Line(info, locale.T("turn.authority_blocked"), warning);
            foreach (var job in row.Paused)
            {
                var jobKey = job.JobType == InternalAffairsJobType.WaterControl ? "disaster_prevention" : job.JobType.ToString().ToLowerInvariant();
                var text = locale.T("command.internal_affairs." + jobKey);
                if (world.GetOfficer(job.OfficerId) is { } officer) text += " · " + locale.GetOfficerName(officer);
                Line(info, locale.Format("turn.paused", text), warning);
            }
            foreach (var order in row.Orders)
            {
                var risk = EndTurnCityReview.LacksFood(order);
                Line(info, locale.Format(risk ? "turn.no_food" : "turn.orders", ReviewOrder(world, order)),
                    risk ? warning : new Color(0.71f, 0.84f, 0.77f));
            }
            if (row.Idle.Count > 0)
                Line(info, locale.Format("turn.idle", row.Idle.Count, string.Join(locale.IsTraditionalChinese ? "、" : ", ",
                    row.Idle.Select(locale.GetOfficerName))), Colors.White);

            // Selecting a different city clears command drafts. Return to the forms first.
            if (forms.Count == 0)
                ActionButton(strip, "turn.goto", () =>
                {
                    CloseTurnReview();
                    CloseMonthlyEconomyReport();
                    _mapController?.FocusCityById(row.City.Id);
                }).SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        }

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 12);
        body.AddChild(footer);
        var skip = new CheckBox { Text = locale.T("turn.skip"), TooltipText = locale.T("turn.skip_hint"),
            ButtonPressed = _skipRoutineTurnReview, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        ConfigureMonthlyReportCheckbox(skip);
        footer.AddChild(skip);
        controls.Add(skip);
        var back = ActionButton(footer, "turn.back", CloseTurnReview);
        ActionButton(footer, "turn.confirm", () =>
        {
            if (_endTurnReview != overlay || _turnManager.World != world) return;
            _skipRoutineTurnReview = skip.ButtonPressed;
            CloseTurnReview();
            CommitEndTurn();
        });
        GetNode<Control>("Root").AddChild(overlay);
        // Keep keyboard navigation inside the review, including the scrollable city list.
        for (var i = 0; i < controls.Count; i++)
        {
            var control = controls[i];
            var previous = control.GetPathTo(controls[(i + controls.Count - 1) % controls.Count]);
            var next = control.GetPathTo(controls[(i + 1) % controls.Count]);
            control.FocusPrevious = control.FocusNeighborTop = control.FocusNeighborLeft = previous;
            control.FocusNext = control.FocusNeighborBottom = control.FocusNeighborRight = next;
        }
        back.GrabFocus();
        return true;
    }
}
