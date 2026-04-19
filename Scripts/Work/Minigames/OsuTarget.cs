using Godot;
using System;

public partial class OsuTarget : Control
{
    [Signal] public delegate void TargetHitEventHandler();
    [Signal] public delegate void TargetMissedEventHandler();

    private Panel _innerCircle;
    private Panel _outerRing;
    private Button _clickButton;

    public float TimeToLive { get => _timeToLive; set => _timeToLive = value; }
    private float _timeToLive = 1.5f;
    private float _lifeTimer = 0f;
    
    private float _startScale = 2.5f;

    public override void _Ready()
    {
        _innerCircle = GetNode<Panel>("Inner");
        _outerRing = GetNode<Panel>("Outer");
        _clickButton = GetNode<Button>("ClickBtn");

        _clickButton.Pressed += OnClicked;

        // Circular shape approximation via corner radius (ColorRect lacks radius without StyleBox, but we can just use StyleBoxFlat on Panels. Let's assume standard rectangular or styled nodes)
        // Wait, for simplicity in a hackathon, we can just use simple squares, or StyleBoxFlat.
        _outerRing.Scale = new Vector2(_startScale, _startScale);
    }

    public override void _Process(double delta)
    {
        _lifeTimer += (float)delta;
        
        float progress = _lifeTimer / _timeToLive;
        if (progress >= 1.0f)
        {
            EmitSignal(SignalName.TargetMissed);
            QueueFree();
            return;
        }

        float currentScale = Mathf.Lerp(_startScale, 1.0f, progress);
        _outerRing.Scale = new Vector2(currentScale, currentScale);
        
        float alpha = Mathf.Lerp(1.0f, 0.0f, progress);
        _outerRing.Modulate = new Color(1, 1, 1, alpha);
    }

    private void OnClicked()
    {
        EmitSignal(SignalName.TargetHit);
        QueueFree();
    }
}
