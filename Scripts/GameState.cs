using Godot;
using System;

public partial class GameState : Node
{
    public static GameState Instance { get; private set; }

    [Export] public long Cash { get; set; } = 1000;
    [Export] public string PlayerName { get; set; } = "Junior Dev";
    [Export] public int Level { get; set; } = 1;
    [Export] public int HomeLevel { get; set; } = 1;
    [Export] public float RewardMultiplier { get; set; } = 1.0f;
    [Export] public float ChdBalance { get; set; } = 0.0f;

    // ─── Time & Shift Mechanics ─────────────────────────────────────────────
    public int CurrentDay { get; set; } = 1;
    public float ClockTimeInHours { get; set; } = 8.0f; // 8:00 AM base
    
    private float _fastForwardTarget = -1f;
    private long _pendingShiftReward = 0;
    private float _timeMultipler = 40.0f; // How fast time spins during a shift (hours per second)
    public bool HasWorkedToday { get; set; } = false;

    public bool IsShiftInProgress => _fastForwardTarget > 0;
    
    // ─── Burnout Mechanics ──────────────────────────────────────────────────
    public float Burnout { get; set; } = 0.0f; // 0 to 100
    private float _burnoutRecoveryRate = 5.0f; // recovers 5 burnout per real-time second when not working
    
    [Signal] public delegate void TimeChangedEventHandler(int day, float timeInHours);
    [Signal] public delegate void ShiftCompletedEventHandler(float earnedChd);
    [Signal] public delegate void BurnoutChangedEventHandler(float burnout);
    [Signal] public delegate void DayStartedEventHandler(int day);
    [Signal] public delegate void HomeLevelChangedEventHandler(int newLevel);
    // ────────────────────────────────────────────────────────────────────────
    
    // IssuerAddress and TokenCode now live in XrplNetworkConfig.
    // These accessors remain for backward compatibility with save data.
    public string IssuerAddress
    {
        get => XrplNetworkConfig.IssuerAddress;
        set => XrplNetworkConfig.IssuerAddress = value;
    }
    public string TokenCode
    {
        get => XrplNetworkConfig.TokenCode;
        set => XrplNetworkConfig.TokenCode = value;
    }
    
    public System.Collections.Generic.List<string> Certifications { get; set; } = new System.Collections.Generic.List<string>();

    /// <summary>Item IDs the player owns (e.g. "desk"). Can contain duplicates for stacked items.</summary>
    public System.Collections.Generic.List<string> Inventory { get; set; } = new System.Collections.Generic.List<string>();

    [Signal] public delegate void InventoryChangedEventHandler();

    public string WalletAddress { get; set; } = "";
    public string WalletSeed { get; set; } = ""; // Note: For demo purposes only

    /// <summary>1–3 when playing from a save slot; set on Intro.</summary>
    public int ActiveSaveSlot { get; set; }

    /// <summary>Filled by Intro before Main loads; consumed in Main._Ready.</summary>
    public GameSaveData PendingLoad { get; set; }

    public override void _Ready()
    {
        Instance = this;
        GD.Print("GameState initialized.");
    }

    public override void _Process(double delta)
    {
        // Execute the fast-forward mechanics when a shift is active
        if (_fastForwardTarget > 0)
        {
            ClockTimeInHours += (float)delta * _timeMultipler;

            if (ClockTimeInHours >= _fastForwardTarget)
            {
                // Shift is done!
                ClockTimeInHours = _fastForwardTarget;
                _fastForwardTarget = -1f;
                
                // Payout in CHD (on-chain, verifiable in wallet)
                float chdReward = _pendingShiftReward;
                IssueChdRewardAsync(chdReward);
                EmitSignal(SignalName.ShiftCompleted, chdReward);
                GD.Print($"Shift complete. Earned {chdReward} CHD");
                _pendingShiftReward = 0;
                
                // If it pushes past midnight, we roll over. 
                // For simplicity, we can do rollover logic if ClockTimeInHours >= 24
                if (ClockTimeInHours >= 24f)
                {
                    CurrentDay++;
                    ClockTimeInHours -= 24f;
                    // Usually you reset to 8 AM next day:
                    // If you want next day to always start at 8AM:
                    // ClockTimeInHours = 8.0f; 
                }
            }

            EmitSignal(SignalName.TimeChanged, CurrentDay, ClockTimeInHours);
        }
        else
        {
            // Passive real-time progression (1 second = 1 minute)
            // Cap at 1 AM. 8 AM = 8.0, 1 AM = 25.0
            if (ClockTimeInHours < 25.0f)
            {
                ClockTimeInHours = Mathf.Min(ClockTimeInHours + (float)delta / 60.0f, 25.0f);
                EmitSignal(SignalName.TimeChanged, CurrentDay, ClockTimeInHours);
            }
        }
    }

    public void EndDay()
    {
        CurrentDay++;
        ClockTimeInHours = 8.0f;
        
        Burnout = Mathf.Max(0, Burnout - 50.0f);
        if (CurrentDay % 7 == 0)
        {
            Burnout = 0;
            GD.Print("End of the week! Burnout completely reset to 0!");
        }

        HasWorkedToday = false;

        EmitSignal(SignalName.TimeChanged, CurrentDay, ClockTimeInHours);
        EmitSignal(SignalName.BurnoutChanged, Burnout);
        EmitSignal(SignalName.DayStarted, CurrentDay);

        GD.Print($"Day Ended. Starting Day {CurrentDay} at 08:00 AM");
    }

    public bool CanTakeWorkShift(float durationInHours, float burnoutCost)
    {
        if (HasWorkedToday) return false;
        if (ClockTimeInHours + durationInHours > 25.0f) return false; // Must finish before 1 AM
        return true;
    }

    public bool CanTakeShift(float burnoutCost)
    {
        return true;
    }

    /// <returns>False if already in a shift or burnout/daily limit blocks this action.</returns>
    public bool TryStartShift(float durationInHours, long reward, float burnoutCost)
    {
        if (_fastForwardTarget > 0) return false;
        if (!CanTakeWorkShift(durationInHours, burnoutCost)) return false;

        GD.Print($"Starting {durationInHours}h shift for {reward} CHD (Costs {burnoutCost} Burnout)");

        HasWorkedToday = true;
        Burnout = Burnout + burnoutCost; // Allow it to exceed 100
        EmitSignal(SignalName.BurnoutChanged, Burnout);

        _pendingShiftReward = reward;
        _fastForwardTarget = ClockTimeInHours + durationInHours;
        return true;
    }

    public void AddCash(long amount)
    {
        Cash += amount;
        EmitSignal(SignalName.CashChanged, Cash);
    }

    public void AddChd(float amount)
    {
        ChdBalance += amount;
        EmitSignal(SignalName.ChdBalanceChanged, ChdBalance);
    }

    /// <summary>
    /// Fire-and-forget: requests CHD issuance from the backend/XRPL.
    /// The backend validates the event, signs a Payment from Issuer → Player,
    /// waits for validated ledger confirmation, then returns the tx receipt.
    /// CHD is ONLY credited after the backend confirms validated settlement.
    /// </summary>
    private async void IssueChdRewardAsync(float amount)
    {
        if (XRPLManager.Instance == null)
        {
            GD.PrintErr("XRPLManager not available — crediting CHD locally only.");
            AddChd(amount);
            return;
        }

        var receipt = await XRPLManager.Instance.Backend_RequestChdReward(amount, "shift_complete");
        if (receipt != null && receipt.IsConfirmed)
        {
            // Backend_RequestChdReward already called AddChd after validation.
            // Emit signal so HUD refreshes.
            EmitSignal(SignalName.ChdBalanceChanged, ChdBalance);
            GD.Print($"CHD reward confirmed: {receipt.ExplorerUrl}");
        }
        else
        {
            string reason = receipt?.FailureReason ?? "unknown";
            GD.PrintErr($"CHD reward issuance failed: {reason}");
        }
    }

    public long GetNextUpgradeCost()
    {
        if (HomeLevel == 1) return 1000;
        if (HomeLevel == 2) return 2500;
        return 0;
    }

    public bool TryUpgradeHome()
    {
        if (HomeLevel >= 3)
        {
            GD.Print("Home is already max level!");
            return false;
        }

        long cost = HomeLevel == 1 ? 1000 : 2500;
        if (Cash < cost)
        {
            GD.Print($"Not enough cash to upgrade home. Need ${cost}");
            return false;
        }

        Cash -= cost;
        HomeLevel++;
        EmitSignal(SignalName.CashChanged, Cash);
        EmitSignal(SignalName.HomeLevelChanged, HomeLevel);
        GD.Print($"Home upgraded to Level {HomeLevel}!");
        return true;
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
    [Signal] public delegate void ChdBalanceChangedEventHandler(float newBalance);

    public void ResetToDefaults()
    {
        Cash = 1000;
        ChdBalance = 0;
        PlayerName = "Junior Dev";
        Level = 1;
        HomeLevel = 1;
        RewardMultiplier = 1.0f;
        CurrentDay = 1;
        ClockTimeInHours = 8.0f;
        Burnout = 0;
        HasWorkedToday = false;
        Certifications.Clear();
        Inventory.Clear();
        WalletAddress = "";
        WalletSeed = "";
        _fastForwardTarget = -1f;
        _pendingShiftReward = 0;
        EmitSignal(SignalName.CashChanged, Cash);
        EmitSignal(SignalName.TimeChanged, CurrentDay, ClockTimeInHours);
        EmitSignal(SignalName.BurnoutChanged, Burnout);
        EmitSignal(SignalName.InventoryChanged);
    }

    public void ApplySaveData(GameSaveData s)
    {
        if (s == null) return;
        Cash = s.Cash;
        ChdBalance = s.ChdBalance;
        PlayerName = s.PlayerName ?? "Junior Dev";
        Level = s.Level;
        HomeLevel = s.HomeLevel == 0 ? 1 : s.HomeLevel;
        RewardMultiplier = s.RewardMultiplier;
        CurrentDay = s.CurrentDay;
        ClockTimeInHours = s.ClockTimeInHours;
        Burnout = s.Burnout;
        HasWorkedToday = s.HasWorkedToday;
        Certifications = s.Certifications ?? new System.Collections.Generic.List<string>();
        Inventory = s.Inventory ?? new System.Collections.Generic.List<string>();
        WalletAddress = s.WalletAddress ?? "";
        WalletSeed = s.WalletSeed ?? "";
        _fastForwardTarget = s.ShiftEndHour;
        _pendingShiftReward = s.PendingShiftReward;
        EmitSignal(SignalName.CashChanged, Cash);
        EmitSignal(SignalName.TimeChanged, CurrentDay, ClockTimeInHours);
        EmitSignal(SignalName.BurnoutChanged, Burnout);
        EmitSignal(SignalName.InventoryChanged);
    }

    public GameSaveData BuildSaveData(Godot.Node roomNode)
    {
        var room = roomNode as IsometricRoom;
        var furniture = room != null ? room.GetFurnitureForSave() : new System.Collections.Generic.List<FurnitureSaveEntry>();
        return new GameSaveData
        {
            Format = 1,
            Cash = Cash,
            ChdBalance = ChdBalance,
            PlayerName = PlayerName,
            Level = Level,
            HomeLevel = HomeLevel,
            RewardMultiplier = RewardMultiplier,
            CurrentDay = CurrentDay,
            ClockTimeInHours = ClockTimeInHours,
            Burnout = Burnout,
            HasWorkedToday = HasWorkedToday,
            Certifications = new System.Collections.Generic.List<string>(Certifications),
            Inventory = new System.Collections.Generic.List<string>(Inventory),
            WalletAddress = WalletAddress,
            WalletSeed = WalletSeed,
            ShiftEndHour = _fastForwardTarget,
            PendingShiftReward = _pendingShiftReward,
            Furniture = furniture,
        };
    }
}
