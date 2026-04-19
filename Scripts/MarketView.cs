using Godot;
using System;
using System.Threading.Tasks;

public partial class MarketView : Control
{
    private Label _priceLabel;
    private Label _holdingsLabel;
    private Button _buyButton;
    private Button _sellButton;
    private Button _chadShirtBtn;
    private SpinBox _amountSpinBox;
    private float _currentRate = 3.00f; // $3.00 per CHD

    public override void _Ready()
    {
        _priceLabel = GetNode<Label>("Panel/Margin/VBox/PriceLabel");
        _holdingsLabel = GetNode<Label>("Panel/Margin/VBox/HoldingsLabel");
        _buyButton = GetNode<Button>("Panel/Margin/VBox/HBoxContainer/BuyButton");
        _sellButton = GetNode<Button>("Panel/Margin/VBox/HBoxContainer/SellButton");
        
        var closeBtn = GetNode<Button>("Panel/Margin/VBox/Header/CloseBtn");
        closeBtn.Pressed += () => Visible = false;

        _amountSpinBox = GetNode<SpinBox>("Panel/Margin/VBox/AmountHBox/AmountSpinBox");
        _amountSpinBox.ValueChanged += (v) => UpdateUI();

        // One-way economy: Cash -> CHD conversion is disabled.
        _buyButton.Disabled = true;
        _buyButton.Text = "Buy (Disabled)";
        
        _sellButton.Pressed += OnSellPressed;

        _chadShirtBtn = GetNode<Button>("Panel/Margin/VBox/MptContainer/ChadShirtBtn");
        _chadShirtBtn.Pressed += OnBuyChadShirtPressed;

        // Start rate fetching loop
        CallDeferred(nameof(StartRateUpdates));
    }

    private async void StartRateUpdates()
    {
        while (IsInsideTree())
        {
            await FetchRate();
            await Task.Delay(5000); // Poll every 5 seconds
        }
    }

    private async Task FetchRate()
    {
        if (XRPLManager.Instance != null)
        {
            _currentRate = await XRPLManager.Instance.Backend_GetConversionRate();
            _priceLabel.Text = $"Current Rate: ${_currentRate:F2} USD/CHD";
            UpdateUI();
        }
    }

    private void UpdateUI()
    {
        _holdingsLabel.Text = $"Holdings: {GameState.Instance.ChdBalance:F2} CHD";
        float val = _amountSpinBox != null ? (float)_amountSpinBox.Value : 1.0f;
        _sellButton.Disabled = GameState.Instance.ChdBalance < val || val <= 0;
        
        if (_chadShirtBtn != null)
        {
            _chadShirtBtn.Disabled = GameState.Instance.ChdBalance < 2000;
        }
    }

    private async void OnSellPressed()
    {
        float amountToSell = (float)_amountSpinBox.Value;
        
        if (GameState.Instance.ChdBalance >= amountToSell && amountToSell > 0)
        {
            _sellButton.Disabled = true; // prevent double clicks
            _sellButton.Text = "Converting...";
            
            bool success = await XRPLManager.Instance.ExecuteChdToCashConversion(amountToSell);
            
            if (success)
            {
                GD.Print("Conversion successful.");
            }
            else
            {
                GD.PrintErr("Conversion failed.");
            }
            
            _sellButton.Text = "Sell CHD";
            UpdateUI();
        }
    }

    private async void OnBuyChadShirtPressed()
    {
        if (GameState.Instance.ChdBalance >= 2000)
        {
            _chadShirtBtn.Disabled = true;
            _chadShirtBtn.Text = "Purchasing...";
            
            bool success = await XRPLManager.Instance.BuyMptItem("chadbody", 2000);
            
            if (success)
            {
                GD.Print("Successfully purchased chadbody MPT!");
                // Here we would swap out the sprite visually
            }
            else
            {
                GD.PrintErr("MPT Purchase failed.");
            }
            
            _chadShirtBtn.Text = "Buy Chad Body Shirt\nCost: 2,000 CHD";
            UpdateUI();
        }
    }
}

