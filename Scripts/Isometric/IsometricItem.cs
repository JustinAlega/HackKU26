using Godot;
using System;

public partial class IsometricItem : Sprite2D
{
    [Export] public string ItemName { get; set; } = "Furniture";
    [Export] public Vector2I GridSize { get; set; } = new Vector2I(1, 1);
    public bool IsPreview { get; private set; } = false;

    private Tween _bounceTween;

    public override void _Ready()
    {
        Centered = false;
        UpdateOffset();
    }

    private void UpdateOffset()
    {
        if (Texture != null)
        {
            // Center horizontal, align bottom to grid
            Offset = new Vector2(-Texture.GetSize().X / 2, -Texture.GetSize().Y + 16);
        }
    }

    public void SetTexture(Texture2D tex)
    {
        Texture = tex;
        UpdateOffset();
    }

    public void PlayBounce()
    {
        if (IsPreview) return; // Don't bounce while dragging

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

    public void SetPreview(bool active, bool isValid = true)
    {
        IsPreview = active;
        if (active)
        {
            SelfModulate = isValid ? new Color(0.5f, 1.0f, 0.5f, 0.6f) : new Color(1.0f, 0.3f, 0.3f, 0.6f);
        }
        else
        {
            SelfModulate = new Color(1, 1, 1, 1);
        }
    }
}
