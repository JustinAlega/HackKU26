using Godot;
using System;

public partial class WorkView : Control
{
    private Button _halfDayBtn;
    private Button _fullDayBtn;
    private Button _overtimeBtn;
    private Button _sleep4Btn;
    private Button _sleep8Btn;
    private Button _sleep12Btn;
    private Button _closeBtn;
    private ColorRect _workingOverlay;
    private Label _workingOverlayLabel;

    public override void _Ready()
    {
        Visible = false;

        _halfDayBtn = GetNode<Button>("Panel/Margin/VBox/Grid/HalfDayBtn");
        _fullDayBtn = GetNode<Button>("Panel/Margin/VBox/Grid/FullDayBtn");
        _overtimeBtn = GetNode<Button>("Panel/Margin/VBox/Grid/OvertimeBtn");
        
        _sleep4Btn = GetNode<Button>("Panel/Margin/VBox/Grid/Sleep4Btn");
        _sleep8Btn = GetNode<Button>("Panel/Margin/VBox/Grid/Sleep8Btn");
        _sleep12Btn = GetNode<Button>("Panel/Margin/VBox/Grid/Sleep12Btn");
        
        _closeBtn = GetNode<Button>("Panel/Margin/VBox/Header/CloseBtn");
        _workingOverlay = GetNode<ColorRect>("WorkingOverlay");
        _workingOverlayLabel = GetNode<Label>("WorkingOverlay/Label");

        _halfDayBtn.Pressed += () => StartShift(4f, 200, 25f);
        _fullDayBtn.Pressed += () => StartShift(8f, 500, 50f);
        _overtimeBtn.Pressed += () => StartShift(12f, 1000, 80f);
        
        _sleep4Btn.Pressed += () => StartShift(4f, 0, -25f, "SLEEPING...");
        _sleep8Btn.Pressed += () => StartShift(8f, 0, -50f, "SLEEPING...");
        _sleep12Btn.Pressed += () => StartShift(12f, 0, -80f, "SLEEPING...");
        
        _closeBtn.Pressed += Close;

        // Listen for shift completion to unlock UI
        if (GameState.Instance != null)
        {
            GameState.Instance.ShiftCompleted += OnShiftCompleted;
        }
        else
        {
            CallDeferred(nameof(DeferredInit));
        }
    }

    private void DeferredInit()
    {
        if (GameState.Instance != null)
        {
            GameState.Instance.ShiftCompleted += OnShiftCompleted;
        }
    }

    public void Open()
    {
        Visible = true;
        _workingOverlay.Visible = false;
        
        bool canHalf = GameState.Instance.CanTakeShift(25f);
        bool canFull = GameState.Instance.CanTakeShift(50f);
        bool canOver = GameState.Instance.CanTakeShift(80f);

        _halfDayBtn.Text = canHalf ? "Half Day (4 hrs)\n+25 Burn  | +$200" : "MAX BURNOUT";
        _fullDayBtn.Text = canFull ? "Full Day (8 hrs)\n+50 Burn  | +$500" : "MAX BURNOUT";
        _overtimeBtn.Text = canOver ? "Overtime (12 hrs)\n+80 Burn  | +$1000" : "MAX BURNOUT";
        _halfDayBtn.Disabled = !canHalf;
        _fullDayBtn.Disabled = !canFull;
        _overtimeBtn.Disabled = !canOver;
    }

    public void Close()
    {
        Visible = false;
    }

    private void StartShift(float hours, long basePay, float burnoutCost, string overlayMsg = "WORKING...")
    {
        long finalPay = (long)(basePay * GameState.Instance.RewardMultiplier);

        if (!GameState.Instance.TryStartShift(hours, finalPay, burnoutCost))
            return;

        _workingOverlayLabel.Text = overlayMsg;
        _workingOverlay.Visible = true;
        GetNode<Control>("Panel").Visible = false;
    }

    private void OnShiftCompleted(long payout)
    {
        // When shift is done, close the view
        Close();
        GetNode<Control>("Panel").Visible = true; // reset for next time
    }
}
