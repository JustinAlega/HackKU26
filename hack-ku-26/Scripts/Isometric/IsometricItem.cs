using Godot;
using System;

public partial class IsometricItem : Sprite2D
{
    [Export] public string ItemName { get; set; } = "Furniture";
    [Export] public Vector2I GridSize { get; set; } = new Vector2I(1, 1);

    private Tween _bounceTween;

    public override void _Ready()
    {
    }

    public void PlayBounce()
    {
        if (_bounceTween != null && _bounceTween.IsRunning())
            _bounceTween.Kill();

        _bounceTween = CreateTween();
        _bounceTween.SetTrans(Tween.TransitionType.Back);
        _bounceTween.SetEase(Tween.EaseType.Out);
        
        // Squish down and bounce up
        _bounceTween.TweenProperty(this, "scale", new Vector2(1.1f, 0.9f), 0.1f);
        _bounceTween.TweenProperty(this, "scale", new Vector2(1.0f, 1.0f), 0.2f);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseEvent && mouseEvent.Pressed && mouseEvent.ButtonIndex == MouseButton.Left)
        {
            // Check if the click is within the sprite's bounds
            if (GetRect().HasPoint(ToLocal(GetGlobalMousePosition())))
            {
                PlayBounce();
                GD.Print($"Clicked on {ItemName}");
                GetViewport().SetInputAsHandled();
            }
        }
    }
}
