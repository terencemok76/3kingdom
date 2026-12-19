using System;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

internal sealed class MerchantDialogController : FloatingOverlayController
{
    private readonly MerchantUiContext _context;
    private OptionButton? _tradeModeOption;
    private Tree? _marketTable;
    private SpinBox? _amountSpinBox;
    private Button? _amountMaxButton;
    private Label? _summaryLabel;
    private Button? _confirmButton;
    private bool _signalsConnected;
    private MarketProductType _selectedProduct = MarketProductType.Food;

    public MerchantDialogController(MerchantUiContext context)
        : base(context, "res://scenes/ui/merchant/MerchantDialog.tscn")
    {
        _context = context;
    }

    public void Initialize()
    {
        InitializeOverlay();
    }

    public void Hide() => HideOverlay();

    public void Show()
    {
        if (_context.SelectedCity == null || !_context.SelectedCity.HasMerchant)
        {
            return;
        }

        RefreshText();
        Populate();
        ShowOverlay();
    }

    public void RefreshText()
    {
        if (_context.Localization == null || !EnsureOverlayReady())
        {
            return;
        }

        var city = _context.SelectedCity;
        var cityName = city == null ? string.Empty : _context.Localization.GetCityName(city);
        var canTrade = CanTradeAt(city);
        var canViewMerchantInfo = CanViewMerchantInfo(city);
        SetOverlayTitleText(!canViewMerchantInfo || city?.HasMerchant == true
            ? _context.Localization.Format("fmt.merchant.title.available", cityName)
            : _context.Localization.Format("fmt.merchant.title.unavailable", cityName));
        SetLabelText("TradeModeRow/TradeModeLabel", _context.Localization.T("ui.trade_mode"));
        SetLabelText("FoodRow/FoodLabel", _context.Localization.T("ui.trade_amount"));
        if (_amountMaxButton != null)
        {
            _amountMaxButton.Text = _context.Localization.T("ui.max");
        }
        if (_confirmButton != null)
        {
            _confirmButton.Text = _context.Localization.T("ui.confirm_merchant");
        }

        if (city == null || !canViewMerchantInfo)
        {
            ShowMerchantUnavailable("ui.merchant.foreign_city");
            return;
        }

        if (!city.HasMerchant)
        {
            ShowMerchantUnavailable("ui.merchant.unavailable");
            return;
        }

        SetMerchantControlsEnabled(canTrade);
        RefreshTradeModeOptionTexts();
        PopulateMarketTable();
        UpdateSummary();
    }

    public void RefreshSelectedCity()
    {
        RefreshIfOpen();
    }

    public void RefreshIfOpen()
    {
        if (IsOverlayVisible) RefreshText();
    }

    protected override void OnOverlayContentReady(VBoxContainer root)
    {
        _tradeModeOption = root.GetNodeOrNull<OptionButton>("TradeModeRow/TradeModeOption");
        _marketTable = root.GetNodeOrNull<Tree>("MarketTable");
        _amountSpinBox = root.GetNodeOrNull<SpinBox>("FoodRow/FoodSpinBox");
        if (_amountSpinBox != null)
        {
            _amountSpinBox.UpdateOnTextChanged = true;
        }
        _amountMaxButton = root.GetNodeOrNull<Button>("FoodRow/AmountMaxButton");
        _summaryLabel = root.GetNodeOrNull<Label>("SummaryLabel");
        _confirmButton = root.GetNodeOrNull<Button>("ConfirmRow/ConfirmButton");
        ApplyInputThemes();
        ApplyButtonThemes();

        if (_signalsConnected)
        {
            return;
        }

        if (_tradeModeOption != null)
        {
            _tradeModeOption.ItemSelected += _ => OnTradeModeChanged();
        }

        if (_marketTable != null)
        {
            _marketTable.ItemSelected += OnMarketItemSelected;
        }

        if (_amountSpinBox != null)
        {
            _amountSpinBox.ValueChanged += _ => UpdateSummary();
            if (_amountSpinBox.GetLineEdit() is LineEdit amountLineEdit)
            {
                amountLineEdit.TextChanged += _ => Callable.From(RefreshTradePreview).CallDeferred();
                amountLineEdit.FocusExited += RefreshTradePreview;
            }
        }

        if (_confirmButton != null)
        {
            _confirmButton.Pressed += OnConfirmPressed;
        }

        if (_amountMaxButton != null)
        {
            _amountMaxButton.Pressed += SetAmountToMaximum;
        }

        _signalsConnected = true;
    }

    private void ApplyButtonThemes()
    {
        if (_confirmButton != null)
        {
            _context.ApplyCommandButtonTheme(_confirmButton);
        }

        if (_amountMaxButton != null)
        {
            _context.ApplyCommandButtonTheme(_amountMaxButton);
        }
    }

    private void ApplyInputThemes()
    {
        if (_amountSpinBox?.GetLineEdit() is not LineEdit lineEdit)
        {
            return;
        }

        lineEdit.Editable = true;
        lineEdit.AddThemeColorOverride("font_color", new Color(0.93f, 0.9f, 0.84f, 1.0f));
        lineEdit.AddThemeColorOverride("font_placeholder_color", new Color(0.72f, 0.68f, 0.62f, 0.9f));
        lineEdit.AddThemeColorOverride("caret_color", new Color(0.95f, 0.83f, 0.56f, 1.0f));
    }

    private void Populate()
    {
        if (_tradeModeOption == null || _context.Localization == null)
        {
            return;
        }

        SetMerchantControlsEnabled(true);

        _tradeModeOption.Clear();
        AddTradeOption("ui.buy", MerchantTradeMode.BuyFood);
        AddTradeOption("ui.sell", MerchantTradeMode.SellFood);
        _tradeModeOption.Select(0);

        PopulateMarketTable();

        UpdateAmountRange();
        UpdateSummary();
    }

    private void ShowMerchantUnavailable(string messageKey)
    {
        if (_context.Localization == null)
        {
            return;
        }

        SetMerchantControlsEnabled(false);
        if (_amountSpinBox != null)
        {
            _amountSpinBox.Value = 0;
        }
        if (_confirmButton != null)
        {
            _confirmButton.Disabled = true;
        }
        if (_summaryLabel != null)
        {
            _summaryLabel.Text = _context.Localization.T(messageKey);
        }
        if (_marketTable != null)
        {
            _marketTable.Clear();
            _marketTable.Columns = 1;
            _marketTable.SetColumnTitle(0, _context.Localization.T("ui.market_product"));
            _marketTable.CreateItem().SetText(0, _context.Localization.T(messageKey));
        }
    }

    private void SetMerchantControlsEnabled(bool enabled)
    {
        if (_tradeModeOption != null)
        {
            _tradeModeOption.Disabled = !enabled;
        }
        if (_amountSpinBox != null)
        {
            _amountSpinBox.Editable = enabled;
        }
        if (_amountMaxButton != null)
        {
            _amountMaxButton.Disabled = !enabled;
        }
    }

    private bool CanTradeAt(CityData? city) => city?.HasMerchant == true && CanControlCity(city);

    private bool CanControlCity(CityData? city) =>
        city != null && city.OwnerFactionId == _context.TurnManager?.GetPlayerFactionId();

    private bool CanViewMerchantInfo(CityData? city)
    {
        var world = _context.TurnManager?.World;
        var playerFactionId = _context.TurnManager?.GetPlayerFactionId() ?? -1;
        return city != null && world != null &&
               (world.ViewAllInformationEnabled ||
                MarketRules.CanFactionViewMerchantInfo(world, playerFactionId, city));
    }

    private void AddTradeOption(string localeKey, MerchantTradeMode tradeMode)
    {
        if (_tradeModeOption == null || _context.Localization == null)
        {
            return;
        }

        _tradeModeOption.AddItem(_context.Localization.T(localeKey));
        _tradeModeOption.SetItemMetadata(_tradeModeOption.ItemCount - 1, (int)tradeMode);
    }

    private void RefreshTradeModeOptionTexts()
    {
        if (_tradeModeOption == null || _context.Localization == null)
        {
            return;
        }

        var selectedTradeMode = IsSelling(GetSelectedTradeMode()) ? MerchantTradeMode.SellFood : MerchantTradeMode.BuyFood;
        _tradeModeOption.Clear();
        AddTradeOption("ui.buy", MerchantTradeMode.BuyFood);
        AddTradeOption("ui.sell", MerchantTradeMode.SellFood);

        for (var index = 0; index < _tradeModeOption.ItemCount; index += 1)
        {
            var metadata = _tradeModeOption.GetItemMetadata(index);
            if (metadata.VariantType == Variant.Type.Int && metadata.AsInt32() == (int)selectedTradeMode)
            {
                _tradeModeOption.Select(index);
                return;
            }
        }

        if (_tradeModeOption.ItemCount > 0)
        {
            _tradeModeOption.Select(0);
        }
    }

    private void OnTradeModeChanged()
    {
        UpdateAmountRange();
        UpdateSummary();
    }

    private void RefreshTradePreview()
    {
        UpdateSummary();
        UpdateConfirmAvailability();
    }

    private void SetAmountToMaximum()
    {
        if (_amountSpinBox == null)
        {
            return;
        }

        _amountSpinBox.Value = _amountSpinBox.MaxValue;
        RefreshTradePreview();
    }

    private void PopulateMarketTable()
    {
        if (_marketTable == null || _context.Localization == null || _context.SelectedCity == null)
        {
            return;
        }

        var city = _context.SelectedCity;
        if (CanTradeAt(city))
        {
            MarketRules.EnsureMarketInitialized(city);
        }
        _marketTable.Clear();
        _marketTable.Columns = 6;
        var headers = new[] { "ui.market_product", "ui.market_buy", "ui.market_sell", "ui.market_previous", "ui.market_change", "ui.market_price_reason" };
        for (var index = 0; index < headers.Length; index += 1)
        {
            _marketTable.SetColumnTitle(index, _context.Localization.T(headers[index]));
            _marketTable.SetColumnCustomMinimumWidth(index, index switch
            {
                0 => 82,
                5 => 88,
                _ => 60
            });
            _marketTable.SetColumnTitleAlignment(index, index switch
            {
                0 => HorizontalAlignment.Left,
                5 => HorizontalAlignment.Center,
                _ => HorizontalAlignment.Right
            });
        }

        var root = _marketTable.CreateItem();
        var commercePreview = string.Empty;
        if (CanTradeAt(city) && _context.TurnManager?.World is { } world)
        {
            var bonus = CommerceBonus.Calculate(world, city);
            commercePreview = _context.Localization.Format("fmt.merchant_supply_preview", bonus.Governor,
                bonus.Specialist, bonus.Treaties, MarketRules.FacilityBonus(city));
        }
        foreach (var product in Enum.GetValues<MarketProductType>())
        {
            var row = _marketTable.CreateItem(root);
            var current = MarketRules.GetDisplayBuyUnitPrice(city, product);
            var previous = MarketRules.GetPreviousBuyPrice(city, product);
            row.SetMetadata(0, (int)product);
            row.SetText(0, _context.Localization.GetProductName(product));
            row.SetText(1, current.ToString());
            row.SetText(2, MarketRules.GetDisplaySellUnitPrice(city, product).ToString());
            row.SetText(3, previous > 0 ? previous.ToString() : "-");
            row.SetText(4, previous <= 0 ? "-" : current == previous ? "0" : current > previous ? $"↑{current - previous}" : $"↓{previous - current}");
            row.SetText(5, _context.Localization.T(MarketRules.GetDisplayPriceReasonKey(city, product)));
            if (commercePreview.Length > 0)
            {
                row.SetTooltipText(0, commercePreview);
                if (city.MarketPriceFactors.TryGetValue(product, out var factors))
                {
                    var breakdown = _context.Localization.Format("fmt.market_price_factors", factors.BasePrice,
                        factors.Supply, factors.Reserves, factors.Demand, factors.Disruption, factors.BeforeLimit, current);
                    row.SetTooltipText(1, breakdown);
                    row.SetTooltipText(5, breakdown);
                }
            }
            row.SetTextAlignment(0, HorizontalAlignment.Left);
            row.SetTextAlignment(1, HorizontalAlignment.Right);
            row.SetTextAlignment(2, HorizontalAlignment.Right);
            row.SetTextAlignment(3, HorizontalAlignment.Right);
            row.SetTextAlignment(4, HorizontalAlignment.Right);
            row.SetTextAlignment(5, HorizontalAlignment.Center);
        }
    }

    private void OnMarketItemSelected()
    {
        var selected = _marketTable?.GetSelected();
        if (selected == null || _tradeModeOption == null)
        {
            return;
        }

        var metadata = selected.GetMetadata(0);
        if (metadata.VariantType != Variant.Type.Int)
        {
            return;
        }

        _selectedProduct = (MarketProductType)metadata.AsInt32();
        var mode = IsSelling(GetSelectedTradeMode()) ? MerchantTradeMode.SellFood : MerchantTradeMode.BuyFood;
        for (var index = 0; index < _tradeModeOption.ItemCount; index += 1)
        {
            if (_tradeModeOption.GetItemMetadata(index).AsInt32() == (int)mode)
            {
                _tradeModeOption.Select(index);
                break;
            }
        }

        UpdateAmountRange();
        UpdateSummary();
    }

    private void UpdateAmountRange()
    {
        if (_amountSpinBox == null || _tradeModeOption == null || _context.SelectedCity == null)
        {
            return;
        }

        var tradeMode = GetSelectedTradeMode();
        var city = _context.SelectedCity;
        if (!CanTradeAt(city))
        {
            _amountSpinBox.MinValue = 0;
            _amountSpinBox.MaxValue = 0;
            _amountSpinBox.Value = 0;
            UpdateConfirmAvailability();
            return;
        }

        MarketRules.EnsureMarketInitialized(city);
        var product = GetProduct(tradeMode);
        var isSelling = IsSelling(tradeMode);
        var maxAmount = isSelling
            ? MarketRules.GetMaxSale(city, product)
            : Math.Min(MarketRules.GetMerchantStock(city, product), Math.Min(MarketRules.GetAvailableCapacity(city, product), city.Gold / MarketRules.GetBuyUnitPrice(city, product)));

        _amountSpinBox.MinValue = 0;
        _amountSpinBox.MaxValue = maxAmount;
        _amountSpinBox.Step = 1;
        _amountSpinBox.Value = maxAmount <= 0 ? 0 : 1;
        _amountSpinBox.Value = Mathf.Clamp(_amountSpinBox.Value, 0, maxAmount);
        UpdateConfirmAvailability();
    }

    private void UpdateSummary()
    {
        if (_summaryLabel == null || _amountSpinBox == null || _context.Localization == null)
        {
            return;
        }

        var amount = (int)_amountSpinBox.Value;
        var tradeMode = GetSelectedTradeMode();
        var city = _context.SelectedCity;
        if (city == null)
        {
            return;
        }

        var product = GetProduct(tradeMode);
        var isSelling = IsSelling(tradeMode);
        var goldAmount = amount * (isSelling ? MarketRules.GetDisplaySellUnitPrice(city, product) : MarketRules.GetDisplayBuyUnitPrice(city, product));
        _summaryLabel.Text = _context.Localization.Format(
            isSelling ? "fmt.merchant_sell_total_preview" : "fmt.merchant_buy_total_preview",
            MarketRules.GetAmount(city, product),
            MarketRules.GetCapacity(city, product),
            MarketRules.GetDisplayMerchantStock(city, product),
            goldAmount);
        if (isSelling && CanTradeAt(city))
            _summaryLabel.Text += "\n" + _context.Localization.Format("fmt.merchant_purchase_limit",
                _context.Localization.GetProductName(product), MarketRules.GetRemainingPurchases(city, product),
                MarketRules.GetPurchaseLimit(city, product));
        UpdateConfirmAvailability();
    }

    private void UpdateConfirmAvailability()
    {
        if (_confirmButton == null || _amountSpinBox == null || _context.SelectedCity == null)
        {
            return;
        }

        var city = _context.SelectedCity;
        if (!CanTradeAt(city))
        {
            _confirmButton.Disabled = true;
            return;
        }

        var tradeMode = GetSelectedTradeMode();
        var product = GetProduct(tradeMode);
        var amount = (int)_amountSpinBox.Value;
        var isSelling = IsSelling(tradeMode);
        var isValid = amount > 0;
        if (isSelling)
        {
            isValid &= amount <= MarketRules.GetMaxSale(city, product);
        }
        else
        {
            var totalCost = (long)amount * MarketRules.GetBuyUnitPrice(city, product);
            isValid &= amount <= MarketRules.GetMerchantStock(city, product) &&
                       amount <= MarketRules.GetAvailableCapacity(city, product) &&
                       totalCost <= city.Gold;
        }

        _confirmButton.Disabled = !isValid;
    }

    private void OnConfirmPressed()
    {
        if (_amountSpinBox == null)
        {
            return;
        }

        var city = _context.SelectedCity;
        var result = _context.ExecuteMerchantCommand((int)_amountSpinBox.Value, GetSelectedTradeMode());
        if (result.Success)
        {
            if (city != null)
            {
                _context.UiEventHub.PublishCityStateChanged(city.Id, city.OwnerFactionId);
            }
            HideOverlay();
        }
    }

    private MerchantTradeMode GetSelectedTradeMode()
    {
        if (_tradeModeOption == null || _tradeModeOption.ItemCount == 0 || _tradeModeOption.Selected < 0)
        {
            return MerchantTradeMode.BuyFood;
        }

        var metadata = _tradeModeOption.GetItemMetadata(_tradeModeOption.Selected);
        var isSelling = metadata.VariantType == Variant.Type.Int &&
                        (MerchantTradeMode)metadata.AsInt32() == MerchantTradeMode.SellFood;
        return MarketRules.TradeMode(_selectedProduct, isSelling);
    }

    private static bool IsSelling(MerchantTradeMode tradeMode) => tradeMode is MerchantTradeMode.SellFood or MerchantTradeMode.SellHorse or MerchantTradeMode.SellMetal or MerchantTradeMode.SellWood or MerchantTradeMode.SellStone or MerchantTradeMode.SellParts;

    private MarketProductType GetProduct(MerchantTradeMode tradeMode) => _selectedProduct;

    private void SetLabelText(string nodeName, string text)
    {
        var label = GetOverlayContentNode<Label>(nodeName);
        if (label != null)
        {
            label.Text = text;
        }
    }
}
