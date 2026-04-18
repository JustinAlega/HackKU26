using Godot;
using System;

public partial class GameState : Node
{
    public static GameState Instance { get; private set; }

    [Export] public long Cash { get; set; } = 1000;
    [Export] public string PlayerName { get; set; } = "Junior Dev";
    [Export] public int Level { get; set; } = 1;
    [Export] public float RewardMultiplier { get; set; } = 1.0f;
    [Export] public float MockXRP { get; set; } = 0.0f;
    
    public string IssuerAddress { get; set; } = "rPYStZ2X8kixHAXeCoaf9QkS5xXT8ExfV1";
    public string TokenCode { get; set; } = "CHD";
    
    public System.Collections.Generic.List<string> Certifications { get; set; } = new System.Collections.Generic.List<string>();

    /// <summary>Item IDs the player owns (e.g. "desk"). Can contain duplicates for stacked items.</summary>
    public System.Collections.Generic.List<string> Inventory { get; set; } = new System.Collections.Generic.List<string>();

    [Signal] public delegate void InventoryChangedEventHandler();

    public string WalletAddress { get; set; } = "";
    public string WalletSeed { get; set; } = ""; // Note: For demo purposes only

    public override void _Ready()
    {
        Instance = this;
        GD.Print("GameState initialized.");
    }

    public void AddCash(long amount)
    {
        Cash += amount;
        EmitSignal(SignalName.CashChanged, Cash);
    }

    /// <summary>
    /// Attempt to purchase an item by ID. Returns true if successful.
    /// Deducts cash, adds to inventory, and emits both signals.
    /// </summary>
    public bool TryBuyItem(string itemId)
    {
        if (!ItemRegistry.Instance.Items.TryGetValue(itemId, out var def))
        {
            GD.PrintErr($"TryBuyItem: unknown item '{itemId}'");
            return false;
        }

        if (Cash < def.Price)
        {
            GD.Print($"Not enough cash to buy {def.DisplayName} (need ${def.Price})");
            return false;
        }

        Cash -= def.Price;
        Inventory.Add(itemId);
        EmitSignal(SignalName.CashChanged, Cash);
        EmitSignal(SignalName.InventoryChanged);
        GD.Print($"Purchased: {def.DisplayName} for ${def.Price}");
        return true;
    }

    [Signal] public delegate void CashChangedEventHandler(long newAmount);
}
