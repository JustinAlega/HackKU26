using Godot;
using System;
using System.Linq;

public partial class MinigameHost : Control
{
    private Control _gameContainer;
    private Label _titleLabel;
    private float _shiftHours;
    private long _shiftBasePay;
    private float _shiftBurnout;

    private Node _currentGame;

    public override void _Ready()
    {
        _gameContainer = GetNode<Control>("Panel/Margin/VBox/GameContainer");
        _titleLabel = GetNode<Label>("Panel/Margin/VBox/Title");
        Visible = false;
    }

    public void StartMinigame(float hours, long basePay, float burnoutCost)
    {
        _shiftHours = hours;
        _shiftBasePay = basePay;
        _shiftBurnout = burnoutCost;
        
        Visible = true;
        LoadRandomGame();
    }

    private void LoadRandomGame()
    {
        // Clear old game if any
        if (_currentGame != null)
        {
            _currentGame.QueueFree();
            _currentGame = null;
        }

        string[] games = new string[] 
        {
            "res://Scenes/Work/Minigames/MinigameOsu.tscn",
            "res://Scenes/Work/Minigames/MinigameDebugger.tscn",
            "res://Scenes/Work/Minigames/MinigameCrash.tscn"
        };
        
        int r = GD.RandRange(0, 2);
        
        var packed = GD.Load<PackedScene>(games[r]);
        if (packed == null) 
        {
            GD.PrintErr("Missing minigame scene!");
            FinishGame(1.0f); // Default payload
            return;
        }

        _currentGame = packed.Instantiate();
        _gameContainer.AddChild(_currentGame);

        if (_currentGame.HasSignal("game_finished"))
        {
            _currentGame.Connect("game_finished", Callable.From<float>(FinishGame));
        }
        else
        {
            GD.PrintErr($"Minigame {games[r]} missing game_finished signal! Available signals: {string.Join(", ", _currentGame.GetSignalList().Select(x => x["name"].ToString()))}");
            FinishGame(1.0f);
        }
    }

    private void FinishGame(float multiplier)
    {
        Visible = false;

        if (_currentGame != null)
        {
            _currentGame.QueueFree();
            _currentGame = null;
        }
        
        long finalPay = (long)(_shiftBasePay * multiplier);
        GD.Print($"Minigame completed with multiplier {multiplier}. Final payload: {finalPay}");
        
        GameState.Instance.TryStartShift(_shiftHours, finalPay, _shiftBurnout);
    }
}
