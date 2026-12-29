using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

internal sealed partial class DiplomacyDialogController
{
    private Button _tribute = null!, _grain = null!, _sendOffering = null!, _cancelOffering = null!;
    private VBoxContainer _offeringForm = null!;
    private Label _stock = null!, _quantity = null!, _envoyLabel = null!, _estimate = null!, _conditions = null!;
    private OptionButton _amount = null!, _envoy = null!;
    private DiplomacyActionType _offeringType;
    private int _offeringCity;

    private void BuildOfferings(VBoxContainer root)
    {
        Button ButtonFor(Control parent, string name)
        {
            var button = new Button { Name = name, CustomMinimumSize = new(0, 38), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            _context.ApplyCommandButtonTheme(button);
            parent.AddChild(button);
            return button;
        }
        var actions = new HBoxContainer();
        _courtPanel.AddChild(actions);
        _tribute = ButtonFor(actions, "CourtTribute");
        _grain = ButtonFor(actions, "CourtGrain");
        _tribute.Pressed += () => OpenOffering(DiplomacyActionType.CourtTribute);
        _grain.Pressed += () => OpenOffering(DiplomacyActionType.CourtGrain);
        _offeringForm = new VBoxContainer { Visible = false, Name = "OfferingForm", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _offeringForm.AddThemeConstantOverride("separation", 12);
        root.AddChild(_offeringForm);
        Label Line(string name, string color)
        {
            var label = new Label { Name = name, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new(455, 0) };
            label.AddThemeColorOverride("font_color", new Color(color));
            label.AddThemeFontSizeOverride("font_size", 18);
            _offeringForm.AddChild(label);
            return label;
        }
        OptionButton Picker(string name)
        {
            var picker = new OptionButton { Name = name, CustomMinimumSize = new(0, 40), FitToLongestItem = false };
            _offeringForm.AddChild(picker);
            picker.ItemSelected += _ => PreviewOffering();
            return picker;
        }
        _stock = Line("OfferingStock", "ffda86");
        _quantity = Line("OfferingQuantity", "f3e7d3");
        _amount = Picker("OfferingAmount");
        _envoyLabel = Line("OfferingEnvoyLabel", "f3e7d3");
        _envoy = Picker("OfferingEnvoy");
        _estimate = Line("OfferingPreview", "a8d8bd");
        _conditions = Line("OfferingConditions", "cfc4b3");
        _conditions.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        _sendOffering = ButtonFor(_offeringForm, "OfferingConfirm");
        _sendOffering.Pressed += SendOffering;
        _cancelOffering = ButtonFor(_offeringForm, "OfferingBack");
        _cancelOffering.Pressed += () => SetCourtVisible(true);
    }

    private void OpenOffering(DiplomacyActionType type)
    {
        if (_context.Localization is not { } t || _context.TurnManager?.World is not { } world ||
            _context.SelectedCity is not { } city) return;
        _offeringCity = city.Id;
        _offeringType = type;
        _courtPanel.Hide();
        _offeringForm.Show();
        _amount.Clear();
        for (int i = 1; i <= CourtOfferingRules.MaxUnits; i++)
        {
            int value = CourtOfferingRules.Unit(type) * i;
            _amount.AddItem(value.ToString(), value);
        }
        _envoy.Clear();
        foreach (int id in DiplomacyUiHelpers.GetAvailableOfficerIds(_context.TurnManager, city))
            _envoy.AddItem(t.GetOfficerName(world.GetOfficer(id)!), id);
        RefreshOfferingText();
        UpdateDialogSize();
        Callable.From(UpdateOverlayLayoutNow).CallDeferred();
    }

    private void RefreshOfferingText()
    {
        if (_context.Localization is not { } t || _context.TurnManager?.World is not { } world) return;
        SetOverlayTitleText(t.T("offering." + _offeringType));
        _quantity.Text = t.T("offering.quantity");
        _envoyLabel.Text = t.T("offering.envoy");
        _conditions.Text = t.T("offering.hint");
        _sendOffering.Text = t.T("offering.confirm");
        _cancelOffering.Text = t.T("offering.back");
        for (int i = 0; i < _envoy.ItemCount; i++)
            if (world.GetOfficer(_envoy.GetItemId(i)) is { } officer)
                _envoy.SetItemText(i, t.GetOfficerName(officer));
        PreviewOffering();
    }

    private CommandRequest? PreviewOffering()
    {
        _sendOffering.Disabled = true;
        if (_context.Localization is not { } t || _context.TurnManager is not { World: { } world } manager ||
            _context.SelectedCity is not { } city || city.Id != _offeringCity) return null;
        int player = manager.GetPlayerFactionId();
        _stock.Text = t.Format("offering.city", t.GetCityName(city), city.Gold, city.Food);
        int gold = _offeringType == DiplomacyActionType.CourtTribute ? _amount.GetSelectedId() : 0;
        int food = _offeringType == DiplomacyActionType.CourtGrain ? _amount.GetSelectedId() : 0;
        int envoy = _envoy.GetSelectedId();
        var error = CourtOfferingRules.Quote(world, player, city, envoy, _offeringType, gold, food, out var offer);
        if (error != null || offer == null)
        {
            _estimate.Text = t.T(error ?? "offering.unavailable");
            return null;
        }
        var standing = ImperialCourtRules.Standing(world, player)!;
        _estimate.Text = t.Format("offering.preview", standing.Favor, standing.Favor + offer.Favor,
            standing.Merit, standing.Merit + offer.Merit);
        var court = world.ImperialCourt!;
        _estimate.Text += "\n" + t.Format("finance.preview", court.Treasury + gold, court.Granary + food);
        if (food > 0 && DynamicEdicts.Delivery(world, player) is { } aid)
            _estimate.Text += "\n" + t.Format("edict.delivery", System.Math.Min(food, aid.Goal - aid.Current));
        _sendOffering.Disabled = false;
        return new CommandRequest { Type = CommandType.Diplomacy, DiplomacyActionType = _offeringType,
            ActorFactionId = player, SourceCityId = city.Id, OfficerIds = new() { envoy }, GoldToSend = gold, FoodToSend = food };
    }

    private void SendOffering()
    {
        if (PreviewOffering() is not { } request || _context.CommandResolver is not { } resolver) return;
        var result = resolver.ExecutePlayerOrder(request);
        _estimate.Text = _context.GetLocalizedResultMessage(result);
        _context.AddLog(_estimate.Text, isPlayerRelated: true);
        if (!result.Success) return;
        HideOverlay();
        _context.UiEventHub.PublishCityStateChanged(request.SourceCityId, request.ActorFactionId);
    }
}
