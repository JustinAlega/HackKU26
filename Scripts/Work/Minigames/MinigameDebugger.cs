using Godot;
using System;
using System.Linq;

public partial class MinigameDebugger : Control
{
    [Signal]
    public delegate void game_finishedEventHandler(float multiplier);

    private Label _scrambledLabel;
    private LineEdit _inputEdit;
    private Label _timeLabel;

    private string _targetWord;
    private float _timeRemaining = 12.0f;
    private bool _gameOver = false;
    
    private string[] _wordBank = new string[] 
    {
        "ROCKET", "CRYPTO", "SERVER", "WALLET", "BLOCKCHAIN", 
        "HACKATHON", "LEDGER", "DEBUGGER", "TOKEN", "CHAD"
    };

    private string[] _hardWordBank = new string[] 
    {
        "POLYMORPHISM", "ENCAPSULATION", "CRYPTOGRAPHY", "SERIALIZATION", 
        "CONCURRENCY", "ARCHITECTURE", "ASYNCHRONOUS"
    };

    public override void _Ready()
    {
        _scrambledLabel = GetNode<Label>("VBox/ScrambledWord");
        _inputEdit = GetNode<LineEdit>("VBox/InputEdit");
        _timeLabel = GetNode<Label>("TimeLabel");

        _inputEdit.TextChanged += OnTextChanged;
        
        StartGame();
    }

    private void StartGame()
    {
        var bank = (GameState.Instance != null && GameState.Instance.Burnout >= 75.0f) ? _hardWordBank : _wordBank;
        _targetWord = bank[GD.RandRange(0, bank.Length - 1)];
        
        string scrambled = string.Join("", _targetWord.OrderBy(x => GD.Randf()));
        // Ensure it doesn't accidentally match
        while (scrambled == _targetWord && _targetWord.Length > 1) 
        {
            scrambled = string.Join("", _targetWord.OrderBy(x => GD.Randf()));
        }

        _scrambledLabel.Text = scrambled;
        _inputEdit.GrabFocus();
    }

    public override void _Process(double delta)
    {
        if (_gameOver) return;

        _timeRemaining -= (float)delta;
        if (_timeRemaining <= 0)
        {
            _timeRemaining = 0;
            EndGame(false);
        }
        else
        {
            _timeLabel.Text = $"Time: {_timeRemaining:F1}s";
        }
    }

    private void OnTextChanged(string newText)
    {
        if (_gameOver) return;

        if (newText.ToUpper() == _targetWord)
        {
            EndGame(true);
        }
    }

    private async void EndGame(bool win)
    {
        _gameOver = true;
        _inputEdit.Editable = false;

        if (win)
        {
            _scrambledLabel.Modulate = new Color(0.2f, 0.8f, 0.2f);
            _scrambledLabel.Text = _targetWord + " FIXED!";
        }
        else
        {
            _scrambledLabel.Modulate = new Color(0.8f, 0.2f, 0.2f);
            _scrambledLabel.Text = _targetWord + " (FAILED)";
        }

        // Wait a second to show result
        await ToSignal(GetTree().CreateTimer(1.5f), "timeout");
        
        float multiplier = win ? 1.50f : 1.0f;
        EmitSignal(SignalName.game_finished, multiplier);
    }
}
