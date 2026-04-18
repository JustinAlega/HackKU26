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

    [Signal] public delegate void CashChangedEventHandler(long newAmount);
}
