using Godot;
using System;

public partial class MainHUD : CanvasLayer
{
    private Label _cashLabel;
    private Label _chdLabel;
    private Label _levelLabel;
    private Label _timeLabel;
    private ProgressBar _burnoutBar;

    public override void _Ready()
    {
        _cashLabel = GetNode<Label>("Header/PillContainer/CashPill/HBox/Amount");
        _chdLabel  = GetNode<Label>("Header/PillContainer/CHDPill/HBox/Amount");
        _levelLabel= GetNode<Label>("Header/PillContainer/LevelPill/HBox/Label");
        _timeLabel = GetNode<Label>("Header/PillContainer/TimePill/HBox/Amount");
        _burnoutBar= GetNode<ProgressBar>("PortraitMargin/VBox/BurnoutContainer/BurnoutBar");

        // Wait a small frame for GameState singleton if needed
        CallDeferred(nameof(InitConnections));
    }

    private void InitConnections()
    {
        if (GameState.Instance == null) return;

        GameState.Instance.CashChanged += UpdateCash;
        GameState.Instance.TimeChanged += UpdateTime;
        GameState.Instance.BurnoutChanged += UpdateBurnout;

        // Initialize display
        UpdateCash(GameState.Instance.Cash);
        UpdateTime(GameState.Instance.CurrentDay, GameState.Instance.ClockTimeInHours);
        UpdateBurnout(GameState.Instance.Burnout);
        UpdateOtherStats(); // initial display for the others
    }

    private void UpdateOtherStats()
    {
        _chdLabel.Text   = $"{GameState.Instance.ChdBalance:N2} CHD";
        _levelLabel.Text = $"LVL {GameState.Instance.Level}";
    }

    private void UpdateCash(long newAmount)
    {
        _cashLabel.Text = $"${newAmount:N0}";
    }

    private void UpdateTime(int day, float timeInHours)
    {
        int hour24 = Mathf.FloorToInt(timeInHours) % 24;
        int minute = Mathf.FloorToInt((timeInHours % 1f) * 60f);

        int hour12 = hour24 % 12;
        if (hour12 == 0) hour12 = 12;
        string amPm = hour24 < 12 ? "AM" : "PM";

        _timeLabel.Text = $"Day {day} - {hour12:D2}:{minute:D2} {amPm}";
    }

    private void UpdateBurnout(float burnout)
    {
        _burnoutBar.Value = burnout;
    }
}
