using Godot;
using System;

public partial class MainHUD : CanvasLayer
{
    private Label _cashLabel;
    private Label _chdLabel;
    private Label _levelLabel;
    private Label _timeLabel;
    private ProgressBar _burnoutBar;
    private Label _nameLabel;
    private Button _saveQuitBtn;
    private TextureRect _avatarPortrait;

    public override void _Ready()
    {
        _cashLabel = GetNode<Label>("Header/PillContainer/CashPill/HBox/Amount");
        _chdLabel  = GetNode<Label>("Header/PillContainer/CHDPill/HBox/Amount");
        _levelLabel= GetNode<Label>("Header/PillContainer/LevelPill/HBox/Label");
        _timeLabel = GetNode<Label>("Header/PillContainer/TimePill/HBox/Amount");
        _burnoutBar= GetNode<ProgressBar>("PortraitMargin/VBox/BurnoutContainer/BurnoutBar");
        _nameLabel = GetNode<Label>("PortraitMargin/VBox/ProfileBox/HBox/NameLabel");
        _saveQuitBtn = GetNode<Button>("TopLeft/SaveQuitBtn");
        _avatarPortrait = GetNode<TextureRect>("PortraitMargin/VBox/ProfileBox/HBox/TextureRect");
        _saveQuitBtn.Pressed += OnSaveAndQuitPressed;
        UpdateSaveButtonState();

        // Wait a small frame for GameState singleton if needed
        CallDeferred(nameof(InitConnections));
    }

    private void UpdateSaveButtonState()
    {
        int s = GameState.Instance.ActiveSaveSlot;
        _saveQuitBtn.Disabled = s is < 1 or > 3;
 }

    private async void OnSaveAndQuitPressed()
    {
        int slot = GameState.Instance.ActiveSaveSlot;
        if (slot is < 1 or > 3) return;

        var main = GetTree().CurrentScene as Main;
        if (main == null) return;

        _saveQuitBtn.Disabled = true;
        _saveQuitBtn.Text = "Saving...";

        var room = main.GetNode<IsometricRoom>("IsometricRoom");
        var data = GameState.Instance.BuildSaveData(room);
        bool ok = await SaveApi.SaveSlotAsync(slot, data);

        _saveQuitBtn.Text = "Save & menu";
        UpdateSaveButtonState();

        if (!ok)
        {
            if (SaveApi.UseBackend)
                GD.PrintErr("Save failed — backend POST did not succeed. Check server and HACKKU_SAVE_API.");
            else
                GD.PrintErr("Save failed — could not write local save file.");
            return;
        }

        GetTree().ChangeSceneToFile("res://Scenes/Intro.tscn");
    }

    public void RefreshAll()
    {
        if (GameState.Instance == null) return;
        UpdateCash(GameState.Instance.Cash);
        UpdateTime(GameState.Instance.CurrentDay, GameState.Instance.ClockTimeInHours);
        UpdateBurnout(GameState.Instance.Burnout);
        UpdateOtherStats();
        _nameLabel.Text = GameState.Instance.PlayerName;
        UpdateSaveButtonState();
    }

    private void InitConnections()
    {
        if (GameState.Instance == null) return;

        GameState.Instance.CashChanged += UpdateCash;
        GameState.Instance.ChdBalanceChanged += UpdateChd;
        GameState.Instance.TimeChanged += UpdateTime;
        GameState.Instance.BurnoutChanged += UpdateBurnout;

        // Initialize display
        UpdateCash(GameState.Instance.Cash);
        UpdateChd(GameState.Instance.ChdBalance);
        UpdateTime(GameState.Instance.CurrentDay, GameState.Instance.ClockTimeInHours);
        UpdateBurnout(GameState.Instance.Burnout);
        UpdateOtherStats(); // initial display for the others
    }

    public override void _ExitTree()
    {
        if (GameState.Instance != null)
        {
            GameState.Instance.CashChanged -= UpdateCash;
            GameState.Instance.ChdBalanceChanged -= UpdateChd;
            GameState.Instance.TimeChanged -= UpdateTime;
            GameState.Instance.BurnoutChanged -= UpdateBurnout;
        }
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

    private void UpdateChd(float newBalance)
    {
        _chdLabel.Text = $"{newBalance:N2} CHD";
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
        
        if (_avatarPortrait != null)
        {
            if (burnout >= 75f) 
                _avatarPortrait.Texture = GD.Load<Texture2D>("res://Sprites/level1chud.png");
            else if (burnout >= 50f) 
                _avatarPortrait.Texture = GD.Load<Texture2D>("res://Sprites/level2sub3.png");
            else if (burnout >= 25f) 
                _avatarPortrait.Texture = GD.Load<Texture2D>("res://Sprites/level3chadlite.png");
            else 
                _avatarPortrait.Texture = GD.Load<Texture2D>("res://Sprites/level4chad.png");
        }
    }
}
