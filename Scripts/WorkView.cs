using Godot;
using System;

public partial class WorkView : Control
{
    private Button _halfDayBtn;
    private Button _fullDayBtn;
    private Button _overtimeBtn;
    private Button _endDayBtn;
    private Button _closeBtn;
    private ColorRect _workingOverlay;
    private Label _workingOverlayLabel;

    public override void _Ready()
    {
        Visible = false;

        _halfDayBtn = GetNode<Button>("Panel/Margin/VBox/ShiftList/HalfDayBtn");
        _fullDayBtn = GetNode<Button>("Panel/Margin/VBox/ShiftList/FullDayBtn");
        _overtimeBtn = GetNode<Button>("Panel/Margin/VBox/ShiftList/OvertimeBtn");
        _endDayBtn = GetNode<Button>("Panel/Margin/VBox/ShiftList/EndDayBtn");

        _closeBtn = GetNode<Button>("Panel/Margin/VBox/Header/CloseBtn");
        _workingOverlay = GetNode<ColorRect>("WorkingOverlay");
        _workingOverlayLabel = GetNode<Label>("WorkingOverlay/Label");

        _halfDayBtn.Pressed += () => StartShift(4f, 200, 25f);
        _fullDayBtn.Pressed += () => StartShift(8f, 500, 50f);
        _overtimeBtn.Pressed += () => StartShift(12f, 1000, 80f);
        _endDayBtn.Pressed += OnEndDayPressed;

        _closeBtn.Pressed += Close;

        // Listen for shift completion or new day to refresh visibility
        if (GameState.Instance != null)
        {
            GameState.Instance.ShiftCompleted += OnShiftCompleted;
            GameState.Instance.DayStarted += OnDayStarted;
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
            GameState.Instance.DayStarted += OnDayStarted;
        }
    }

    private void OnDayStarted(int day)
    {
        RefreshButtons();
    }

    public override void _ExitTree()
    {
        if (GameState.Instance != null)
        {
            GameState.Instance.ShiftCompleted -= OnShiftCompleted;
            GameState.Instance.DayStarted -= OnDayStarted;
        }
    }

    public void Open()
    {
        Visible = true;
        _workingOverlay.Visible = false;
        GetNode<Control>("Panel").Visible = true;
        RefreshButtons();
    }

    public void Close()
    {
        Visible = false;
    }

    private void RefreshButtons()
    {
        bool hasWorked = GameState.Instance.HasWorkedToday;
        float currentHour = GameState.Instance.ClockTimeInHours;

        // Validation for each shift
        UpdateShiftButton(_halfDayBtn, 4f, 25f, 200, hasWorked, currentHour);
        UpdateShiftButton(_fullDayBtn, 8f, 50f, 500, hasWorked, currentHour); 
        UpdateShiftButton(_overtimeBtn, 12f, 80f, 1000, hasWorked, currentHour);

        _endDayBtn.Disabled = GameState.Instance.IsShiftInProgress;
    }

    private void OnEndDayPressed()
    {
        if (GameState.Instance.IsShiftInProgress) return;
        GameState.Instance.EndDay();
        RefreshButtons();
    }

    private void UpdateShiftButton(Button btn, float hrs, float burnout, long pay, bool hasWorked, float currentHour)
    {
        if (hasWorked)
        {
            btn.Disabled = true;
            btn.Text = "SHIFT COMPLETE";
            return;
        }

        bool tooLate = (currentHour + hrs > 25.0f);
        bool tooBurned = (GameState.Instance.Burnout + burnout > 100.0f);

        if (tooLate)
        {
            btn.Disabled = true;
            btn.Text = "TOO LATE TO START";
        }
        else if (tooBurned)
        {
            btn.Disabled = true;
            btn.Text = "MAX BURNOUT";
        }
        else
        {
            btn.Disabled = false;
            btn.Text = $"{hrs} hr Shift  |  +${pay}";
        }
    }

    private void StartShift(float hours, long basePay, float burnoutCost)
    {
        // Apply multipliers
        long finalPay = (long)(basePay * GameState.Instance.RewardMultiplier);

        _workingOverlayLabel.Text = "WORKING...";
        _workingOverlay.Visible = true;
        GetNode<Control>("Panel").Visible = false; 
        
        // Use the new TryStartShift method
        bool success = GameState.Instance.TryStartShift(hours, finalPay, burnoutCost);
        if (!success)
        {
            _workingOverlay.Visible = false;
            GetNode<Control>("Panel").Visible = true;
            RefreshButtons();
        }
    }

    private void OnShiftCompleted(long payout)
    {
        _workingOverlay.Visible = false;
        GetNode<Control>("Panel").Visible = true; 
        RefreshButtons();
    }
}
