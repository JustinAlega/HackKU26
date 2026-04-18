using Godot;
using System;

public partial class EducationView : Control
{
    private ItemList _certList;
    private Button _buyButton;
    private Label _infoLabel;

    private struct CertData
    {
        public string Name;
        public long Price;
        public float Multiplier;
    }

    private CertData[] _availableCerts = new CertData[]
    {
        new CertData { Name = "XRP Fundamentals", Price = 500, Multiplier = 1.2f },
        new CertData { Name = "Advanced GDScript", Price = 1200, Multiplier = 1.5f },
        new CertData { Name = "Fullstack XRPL Engineer", Price = 3000, Multiplier = 2.0f },
        new CertData { Name = "PhD in Blockchain Lore", Price = 10000, Multiplier = 5.0f }
    };

    public override void _Ready()
    {
        _certList = GetNode<ItemList>("VBoxContainer/ItemList");
        _buyButton = GetNode<Button>("VBoxContainer/BuyButton");
        _infoLabel = GetNode<Label>("VBoxContainer/InfoLabel");

        foreach (var cert in _availableCerts)
        {
            _certList.AddItem($"{cert.Name} (${cert.Price})");
        }

        _buyButton.Pressed += OnBuyPressed;
        _certList.ItemSelected += (index) => UpdateInfo((int)index);
    }

    private void UpdateInfo(int index)
    {
        var cert = _availableCerts[index];
        _infoLabel.Text = $"Boost rewards by {cert.Multiplier}x. Cost: ${cert.Price}";
        _buyButton.Disabled = GameState.Instance.Cash < cert.Price || GameState.Instance.Certifications.Contains(cert.Name);
    }

    private void OnBuyPressed()
    {
        int index = _certList.GetSelectedItems()[0];
        var cert = _availableCerts[index];

        if (GameState.Instance.Cash >= cert.Price)
        {
            GameState.Instance.AddCash(-cert.Price);
            GameState.Instance.Certifications.Add(cert.Name);
            GameState.Instance.RewardMultiplier *= cert.Multiplier;
            
            GD.Print($"Purchased {cert.Name}! New Multiplier: {GameState.Instance.RewardMultiplier}");
            UpdateInfo(index);
            _certList.SetItemText(index, $"{cert.Name} (OWNED)");
        }
    }
}
