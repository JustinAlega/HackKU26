using Godot;
using System;

public partial class IsometricItem : Sprite2D
{
    [Export] public string ItemName { get; set; } = "Furniture";

    // Base grid size for rotation 0 (NW). When rotated 90/270 degrees X and Y swap.
    [Export] public Vector2I BaseGridSize { get; set; } = new Vector2I(1, 1);

    // Current effective grid footprint (accounts for rotation)
    public Vector2I GridSize => (_rotationIndex % 2 == 0)
        ? BaseGridSize
        : new Vector2I(BaseGridSize.Y, BaseGridSize.X);

    public bool IsPreview { get; private set; } = false;

    // Textures for each rotation: 0=NW, 1=NE, 2=SE, 3=SW
    private Texture2D[] _rotationTextures = new Texture2D[4];
    private int _rotationIndex = 0;

    public int RotationIndex
    {
        get => _rotationIndex;
        set
        {
            _rotationIndex = ((value % 4) + 4) % 4;
            UpdateTexture();
        }
    }

    private Tween _bounceTween;

    public override void _Ready()
    {
        Centered = false;
        UpdateTexture();
    }

    /// <summary>
    /// Set all four rotation textures at once.
    /// Order: NW (0°), NE (90°), SE (180°), SW (270°)
    /// </summary>
    public void SetRotationTextures(Texture2D nw, Texture2D ne, Texture2D se, Texture2D sw)
    {
        _rotationTextures[0] = nw;
        _rotationTextures[1] = ne;
        _rotationTextures[2] = se;
        _rotationTextures[3] = sw;
        UpdateTexture();
    }

    /// <summary>
    /// Set a single texture for all rotations (fallback / simple items).
    /// </summary>
    public void SetTexture(Texture2D tex)
    {
        for (int i = 0; i < 4; i++) _rotationTextures[i] = tex;
        UpdateTexture();
    }

    private void UpdateTexture()
    {
        var tex = _rotationTextures[_rotationIndex];
        if (tex != null)
        {
            Texture = tex;
            Offset = new Vector2(-tex.GetSize().X / 2, -tex.GetSize().Y + 16);
        }
    }

    public void Rotate90CW()
    {
        RotationIndex += 1;
    }

    public void PlayBounce()
    {
        if (IsPreview) return;

        if (_bounceTween != null && _bounceTween.IsRunning())
            _bounceTween.Kill();

        _bounceTween = CreateTween();
        _bounceTween.SetTrans(Tween.TransitionType.Back);
        _bounceTween.SetEase(Tween.EaseType.Out);
        _bounceTween.TweenProperty(this, "scale", new Vector2(1.1f, 0.9f), 0.1f);
        _bounceTween.TweenProperty(this, "scale", new Vector2(1.0f, 1.0f), 0.2f);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseEvent && mouseEvent.Pressed && mouseEvent.ButtonIndex == MouseButton.Left)
        {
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
            SelfModulate = isValid
                ? new Color(0.5f, 1.0f, 0.5f, 0.6f)
                : new Color(1.0f, 0.3f, 0.3f, 0.6f);
        }
        else
        {
            SelfModulate = new Color(1, 1, 1, 1);
        }
    }
}

