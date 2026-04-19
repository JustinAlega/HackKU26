using Godot;
using System;

public partial class MinigameCrash : Control
{
    [Signal]
    public delegate void game_finishedEventHandler(float multiplier);

    private Label _multiplierLabel;
    private Button _cashOutBtn;
    
    private float _currentMultiplier = 0.50f;
    private float _crashPoint = 0.5f;
    private bool _crashed = false;
    private bool _cashedOut = false;
    private float _speed = 0.15f; // multiplier per second mostly exponential

    public override void _Ready()
    {
        _multiplierLabel = GetNode<Label>("VBox/MultiplierLabel");
        _cashOutBtn = GetNode<Button>("VBox/CashOutBtn");

        _cashOutBtn.Pressed += OnCashOut;

        // Random crash point between 0.50 and 2.00
        _crashPoint = 0.50f + (GD.Randf() * 1.50f);
        
        UpdateUI();
    }

    public override void _Process(double delta)
    {
        if (_crashed || _cashedOut) return;

        // Exponential increase
        _speed += (float)delta * 0.15f; 
        _currentMultiplier += (float)delta * _speed;

        if (_currentMultiplier >= _crashPoint)
        {
            _currentMultiplier = _crashPoint;
            Crash();
        }

        UpdateUI();
    }

    private void OnCashOut()
    {
        if (_crashed || _cashedOut) return;
        _cashedOut = true;
        _cashOutBtn.Disabled = true;
        _multiplierLabel.Modulate = new Color(0.2f, 0.8f, 0.2f); // Green
        _multiplierLabel.Text = $"{_currentMultiplier:F2}x (CASHED OUT)";

        EndGame(_currentMultiplier);
    }

    private void Crash()
    {
        _crashed = true;
        _cashOutBtn.Disabled = true;
        _multiplierLabel.Modulate = new Color(0.8f, 0.2f, 0.2f); // Red
        _multiplierLabel.Text = $"{_crashPoint:F2}x (CRASHED!)";

        // Punishment for crashing -> 0.5x base multiplier
        EndGame(0.50f);
    }

    private void UpdateUI()
    {
        if (!_crashed && !_cashedOut)
        {
            _multiplierLabel.Text = $"{_currentMultiplier:F2}x";
        }
    }

    private async void EndGame(float multiplier)
    {
        // Wait a small moment to let user see result
        await ToSignal(GetTree().CreateTimer(1.5f), "timeout");
        EmitSignal(SignalName.game_finished, multiplier);
    }
}
