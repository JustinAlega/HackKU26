using Godot;
using System;
using System.Threading.Tasks;

public partial class MarketView : Control
{
    private Label _priceLabel;
    private Label _holdingsLabel;
    private Button _buyButton;
    private Button _sellButton;
    
    private float _currentRate = 0.50f; // $0.50 per CHD

    public override void _Ready()
    {
        _priceLabel = GetNode<Label>("VBoxContainer/PriceLabel");
        _holdingsLabel = GetNode<Label>("VBoxContainer/HoldingsLabel");
        _buyButton = GetNode<Button>("VBoxContainer/HBoxContainer/BuyButton");
        _sellButton = GetNode<Button>("VBoxContainer/HBoxContainer/SellButton");

        // One-way economy: Cash -> CHD conversion is disabled.
        _buyButton.Disabled = true;
        _buyButton.Text = "Buy (Disabled)";
        
        _sellButton.Pressed += OnSellPressed;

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
        _sellButton.Disabled = GameState.Instance.ChdBalance <= 0;
    }

    private async void OnSellPressed()
    {
        // For simplicity, we convert 1 CHD at a time.
        float amountToSell = 1.0f;
        
        if (GameState.Instance.ChdBalance >= amountToSell)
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
            
            _sellButton.Text = "Sell 1 CHD";
            UpdateUI();
        }
    }
}

