using Godot;
using System;

public partial class BurnoutFaceController : Sprite2D
{
    private Texture2D _texLvl4;
    private Texture2D _texLvl3;
    private Texture2D _texLvl2;
    private Texture2D _texLvl1;

    public override void _Ready()
    {
        _texLvl4 = GD.Load<Texture2D>("res://Sprites/level4chad.png");
        _texLvl3 = GD.Load<Texture2D>("res://Sprites/level3chadlite.png");
        _texLvl2 = GD.Load<Texture2D>("res://Sprites/level2sub3.png");
        _texLvl1 = GD.Load<Texture2D>("res://Sprites/level1chud.png");

        if (GameState.Instance != null)
        {
            GameState.Instance.BurnoutChanged += UpdateFace;
            UpdateFace(GameState.Instance.Burnout);
        }
        else
        {
            CallDeferred(nameof(DeferredInit));
        }
    }

    private void DeferredInit()
    {
        if (GameState.Instance != null)
        {
            GameState.Instance.BurnoutChanged += UpdateFace;
            UpdateFace(GameState.Instance.Burnout);
        }
    }

    public override void _ExitTree()
    {
        if (GameState.Instance != null)
        {
            GameState.Instance.BurnoutChanged -= UpdateFace;
        }
    }

    private void UpdateFace(float burnout)
    {
        Texture2D targetTex = _texLvl4;
        
        if (burnout >= 75f) targetTex = _texLvl1;
        else if (burnout >= 50f) targetTex = _texLvl2;
        else if (burnout >= 25f) targetTex = _texLvl3;

        this.Texture = targetTex;
    }
}
