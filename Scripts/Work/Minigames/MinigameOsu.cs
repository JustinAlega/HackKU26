using Godot;
using System;

public partial class MinigameOsu : Control
{
    [Signal]
    public delegate void game_finishedEventHandler(float multiplier);

    private Control _spawnArea;
    private Label _scoreLabel;
    private Label _timeLabel;

    private int _hits = 0;
    private int _misses = 0;
    private int _totalSpawned = 0;
    private const int MaxTargets = 15;
    
    private float _timeRemaining = 12.0f;
    private float _spawnTimer = 0.5f;
    private float _spawnInterval = 0.6f;

    private PackedScene _targetScene;

    public override void _Ready()
    {
        _spawnArea = GetNode<Control>("SpawnArea");
        _scoreLabel = GetNode<Label>("UI/ScoreLabel");
        _timeLabel = GetNode<Label>("UI/TimeLabel");

        _targetScene = GD.Load<PackedScene>("res://Scenes/Work/Minigames/OsuTarget.tscn");
        
        if (GameState.Instance != null && GameState.Instance.Burnout >= 75.0f)
        {
            _spawnInterval = 0.35f;
        }

        UpdateUI();
    }

    public override void _Process(double delta)
    {
        _timeRemaining -= (float)delta;
        if (_timeRemaining <= 0)
        {
            EndGame();
            return;
        }

        _spawnTimer -= (float)delta;
        if (_spawnTimer <= 0 && _totalSpawned < MaxTargets)
        {
            SpawnTarget();
            _spawnTimer = _spawnInterval;
        }

        UpdateUI();
    }

    private void SpawnTarget()
    {
        _totalSpawned++;
        var target = _targetScene.Instantiate<OsuTarget>();
        
        // Positions relative to top-left of SpawnArea
        // SpawnArea is inside MinigameOsu (Full Rect) which is inside GameContainer (sized by Host)
        // With Host at 800x650, subtract margins and target size (60x60)
        float w = 740; 
        float h = 540;
        float x = GD.Randf() * w;
        float y = GD.Randf() * h;
        
        target.Position = new Vector2(x, y);
        
        if (GameState.Instance != null && GameState.Instance.Burnout >= 75.0f)
        {
            target.TimeToLive = 0.85f;
        }
        
        target.TargetHit += OnTargetHit;
        target.TargetMissed += OnTargetMissed;

        _spawnArea.AddChild(target);
    }

    private void OnTargetHit()
    {
        _hits++;
        UpdateUI();
        CheckWinCondition();
    }

    private void OnTargetMissed()
    {
        _misses++;
        UpdateUI();
        CheckWinCondition();
    }

    private void CheckWinCondition()
    {
        if (_hits + _misses >= MaxTargets)
        {
            EndGame();
        }
    }

    private void UpdateUI()
    {
        _scoreLabel.Text = $"Hits: {_hits}/{MaxTargets}";
        _timeLabel.Text = $"Time: {Mathf.Max(0, _timeRemaining):F1}s";
    }

    private void EndGame()
    {
        SetProcess(false);
        
        float acc = MaxTargets == 0 ? 0 : (float)_hits / MaxTargets;
        // Base 1.0, max 1.5
        float multiplier = 1.0f + (acc * 0.5f);
        
        EmitSignal(SignalName.game_finished, multiplier);
    }
}
