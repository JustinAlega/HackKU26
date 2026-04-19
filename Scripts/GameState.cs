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
    /// <summary>Fired after weekly effects apply when resting into a new week (day multiple of 7).</summary>
    [Signal] public delegate void NightCardShownEventHandler(string title, string body, bool isGood);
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

    // ─── Loan shark (optional 2-day note when cash is below $250) ───────────────
    public bool LoanActive { get; private set; }
    public long LoanAmount { get; private set; }
    /// <summary>Sleeping so that CurrentDay reaches this value while still in debt triggers default.</summary>
    public int LoanDueDay { get; private set; }

    private const long LoanSharkBrokeBelow = 250L;
    private const long LoanSharkTargetCash = 251L;

    /// <summary>True when the player may take the optional shark loan (broke, not already in debt).</summary>
    public bool IsLoanSharkOfferAvailable => !LoanActive && Cash < LoanSharkBrokeBelow;

    /// <summary>Cash the shark adds on accept (difference to reach target balance). Meaningful when offer is available.</summary>
    public long LoanSharkOfferAdvance => System.Math.Max(0L, LoanSharkTargetCash - Cash);

    [Signal] public delegate void LoanSharkShownEventHandler(string title, string body);
    [Signal] public delegate void LoanDefaultedEventHandler();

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

        // Strict > so morning of loanDueDay (often same as week rollover) still runs night card first.
        if (LoanActive && LoanAmount > 0 && LoanDueDay > 0 && CurrentDay > LoanDueDay)
        {
            GD.PrintErr($"Loan shark default — day {CurrentDay} > due {LoanDueDay}.");
            EmitSignal(SignalName.LoanDefaulted);
            return;
        }
        
        Burnout = Mathf.Max(0, Burnout - 50.0f);
        if (CurrentDay % 7 == 0)
        {
            Burnout = 0;
            GD.Print("End of the week! Burnout completely reset to 0!");
            RollWeeklyNightCard();
        }

        HasWorkedToday = false;

        EmitSignal(SignalName.TimeChanged, CurrentDay, ClockTimeInHours);
        EmitSignal(SignalName.BurnoutChanged, Burnout);
        EmitSignal(SignalName.DayStarted, CurrentDay);

        GD.Print($"Day Ended. Starting Day {CurrentDay} at 08:00 AM");
    }

    /// <summary>30% good / 70% bad weekly event after full burnout reset.</summary>
    private void RollWeeklyNightCard()
    {
        bool good = GD.Randf() < 0.3f;
        string title;
        string body;

        if (good)
        {
            int roll = (int)(GD.Randi() % 3);
            switch (roll)
            {
                case 0:
                    AddCash(300);
                    title = "Night Card — Lucky Break";
                    body = "A reimbursement cleared overnight. +$300.";
                    break;
                case 1:
                    RewardMultiplier = Mathf.Min(RewardMultiplier + 0.08f, 2.0f);
                    title = "Night Card — Flow State";
                    body = "Work clicked this week. Pay multiplier +8% (max 2×).";
                    break;
                default:
                    AddChd(0.5f);
                    title = "Night Card — Airdrop";
                    body = "Wallet ping: +0.50 CHD.";
                    break;
            }
        }
        else
        {
            int roll = (int)(GD.Randi() % 3);
            switch (roll)
            {
                case 0:
                    Cash = System.Math.Max(0L, Cash - 200);
                    EmitSignal(SignalName.CashChanged, Cash);
                    title = "Night Card — Bill Shock";
                    body = "Unexpected bills. -$200 (not below $0).";
                    break;
                case 1:
                    Burnout += 28f;
                    title = "Night Card — Burnt Out";
                    body = "The week left a mark. +28 burnout.";
                    break;
                default:
                    RewardMultiplier = Mathf.Max(RewardMultiplier - 0.08f, 0.7f);
                    title = "Night Card — Rough Patch";
                    body = "Motivation dipped. Pay multiplier -8% (min 0.7×).";
                    break;
            }
        }

        EmitSignal(SignalName.NightCardShown, title, body, good);
        GD.Print($"[Night Card] {(good ? "GOOD" : "BAD")}: {title}");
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

    /// <summary>Repay the active loan in full if you have enough cash.</summary>
    public bool TryRepayLoan()
    {
        if (!LoanActive || LoanAmount <= 0) return false;
        if (Cash < LoanAmount) return false;

        Cash -= LoanAmount;
        ClearLoanDebt();
        EmitSignal(SignalName.CashChanged, Cash);
        GD.Print("[Loan Shark] Loan repaid.");
        return true;
    }

    private void ClearLoanDebt()
    {
        LoanActive = false;
        LoanAmount = 0;
        LoanDueDay = 0;
    }

    /// <summary>Player opts in via UI. Tops cash to $251; debt is due after two more day starts if not repaid.</summary>
    public bool TryAcceptLoanSharkOffer()
    {
        if (!IsLoanSharkOfferAvailable) return false;

        long advance = LoanSharkTargetCash - Cash;
        if (advance <= 0) return false;

        LoanActive = true;
        LoanAmount = advance;
        LoanDueDay = CurrentDay + 2;
        Cash += advance;
        EmitSignal(SignalName.CashChanged, Cash);
        EmitSignal(
            SignalName.LoanSharkShown,
            "Loan Shark",
            $"You're under ${LoanSharkBrokeBelow}. He fronts you ${advance:N0} (now at ${LoanSharkTargetCash}). " +
            $"You owe ${LoanAmount:N0}. Repay anytime from the bar — if you sleep past day {LoanDueDay} still in debt, it's over.");
        GD.Print($"[Loan Shark] Accepted loan ${advance}, default if day > {LoanDueDay} while in debt.");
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
        ClearLoanDebt();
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
        LoanActive = s.LoanActive;
        LoanAmount = s.LoanAmount;
        LoanDueDay = s.LoanDueDay;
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
            LoanActive = LoanActive,
            LoanAmount = LoanAmount,
            LoanDueDay = LoanDueDay,
        };
    }
}
