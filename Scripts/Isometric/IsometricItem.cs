using Godot;
using System;

public partial class IsometricItem : Sprite2D
{
    [Export] public string ItemName { get; set; } = "Furniture";

    // Base grid size for rotation 0 (NW). When rotated 90/270 degrees X and Y swap.
    [Export] public Vector2I BaseGridSize { get; set; } = new Vector2I(1, 1);

    // The isometric tile dimensions (must match IsometricRoom.TileSize)
    public Vector2 TileSize { get; set; } = new Vector2(128, 64);

    // Current effective grid footprint (accounts for rotation)
    public Vector2I GridSize => (_rotationIndex % 2 == 0)
        ? BaseGridSize
        : new Vector2I(BaseGridSize.Y, BaseGridSize.X);

    public bool IsPreview { get; private set; } = false;

    // ── Exported texture slots ────────────────────────────────────────────
    // Set these in the Godot Inspector on each item's .tscn (e.g. Desk.tscn).
    // IsometricRoom.CreateItem() also sets them from ItemRegistry paths.
    [Export] public Texture2D TexNW { get; set; }
    [Export] public Texture2D TexNE { get; set; }
    [Export] public Texture2D TexSE { get; set; }
    [Export] public Texture2D TexSW { get; set; }

    // Internal rotation array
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
        // If textures were assigned in the Inspector (via .tscn exports), apply them now
        if (TexNW != null || TexNE != null || TexSE != null || TexSW != null)
            SetRotationTextures(TexNW, TexNE, TexSE, TexSW);
        else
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

            // Calculate the pixel footprint this item should cover on the iso grid
            // Width  = sum of tile half-widths across both grid dimensions
            // Height = sum of tile half-heights + the visual height of the sprite
            float footprintWidth = (GridSize.X + GridSize.Y) * (TileSize.X / 2f);
            float footprintHeight = footprintWidth * 0.75f; // approx aspect for iso furniture

            Vector2 texSize = tex.GetSize();
            float scaleVal = footprintWidth / texSize.X;
            Scale = new Vector2(scaleVal, scaleVal);

            // Offset so the sprite's bottom-center aligns with the tile origin
            Offset = new Vector2(-texSize.X / 2f, -texSize.Y + (TileSize.Y / 2f / scaleVal));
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

        Vector2 baseScale = Scale;
        _bounceTween = CreateTween();
        _bounceTween.SetTrans(Tween.TransitionType.Back);
        _bounceTween.SetEase(Tween.EaseType.Out);
        _bounceTween.TweenProperty(this, "scale", baseScale * new Vector2(1.1f, 0.9f), 0.1f);
        _bounceTween.TweenProperty(this, "scale", baseScale, 0.2f);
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

