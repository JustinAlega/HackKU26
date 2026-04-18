using Godot;
using System;

public partial class MarketView : Control
{
    private Label _priceLabel;
    private Label _holdingsLabel;
    private Button _buyButton;
    private Button _sellButton;
    
    private float _currentPrice = 0.50f; // $0.50 per XRP
    private Random _random = new Random();

    public override void _Ready()
    {
        _priceLabel = GetNode<Label>("VBoxContainer/PriceLabel");
        _holdingsLabel = GetNode<Label>("VBoxContainer/HoldingsLabel");
        _buyButton = GetNode<Button>("VBoxContainer/HBoxContainer/BuyButton");
        _sellButton = GetNode<Button>("VBoxContainer/HBoxContainer/SellButton");

        _buyButton.Pressed += OnBuyPressed;
        _sellButton.Pressed += OnSellPressed;

        // Simulate price movement
        GetTree().CreateTimer(2.0f).Timeout += UpdatePrice;
        UpdateUI();
    }

    private void UpdatePrice()
    {
        float change = (float)(_random.NextDouble() * 0.1 - 0.05); // +/- 5 cents
        _currentPrice = Math.Max(0.1f, _currentPrice + change);
        _priceLabel.Text = $"Current Price: ${_currentPrice:F2} XRP/USD";
        
        UpdateUI();
        GetTree().CreateTimer(2.0f).Timeout += UpdatePrice;
    }

    private void UpdateUI()
    {
        _holdingsLabel.Text = $"Holdings: {GameState.Instance.MockXRP:F2} Mock XRP";
        _buyButton.Disabled = GameState.Instance.Cash < _currentPrice;
        _sellButton.Disabled = GameState.Instance.MockXRP <= 0;
    }

    private void OnBuyPressed()
    {
        if (GameState.Instance.Cash >= _currentPrice)
        {
            GameState.Instance.AddCash(-(long)_currentPrice);
            GameState.Instance.MockXRP += 1.0f;
            UpdateUI();
        }
    }

    private void OnSellPressed()
    {
        if (GameState.Instance.MockXRP >= 1.0f)
        {
            GameState.Instance.MockXRP -= 1.0f;
            GameState.Instance.AddCash((long)_currentPrice);
            UpdateUI();
        }
    }
}
