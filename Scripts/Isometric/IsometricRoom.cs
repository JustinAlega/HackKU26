using Godot;
using System;
using System.Collections.Generic;

public partial class IsometricRoom : Node2D
{
    [Export] public Vector2I GridSize { get; set; } = new Vector2I(10, 10);
    [Export] public Vector2 TileSize { get; set; } = new Vector2(128, 64);

    private Dictionary<Vector2I, Node2D> _placedItems = new Dictionary<Vector2I, Node2D>();
    private List<Polygon2D> _floorTiles = new List<Polygon2D>();
    public bool IsEditMode { get; private set; } = false;

    private bool[,] _occupiedCells;
    private Camera2D _camera;
    private bool _isDragging = false;

    // --- Desk textures (all 4 rotations) ---
    private Texture2D _deskTexNW;
    private Texture2D _deskTexNE;
    private Texture2D _deskTexSE;
    private Texture2D _deskTexSW;

    // --- Drag / placement preview ---
    private IsometricItem _previewItem = null;
    private string _pendingItemName = "";
    private bool _isPlacingItem = false;

    public override void _Ready()
    {
        GD.Print("Isometric Room Initialized.");
        _camera = GetNode<Camera2D>("Camera2D");
        _occupiedCells = new bool[GridSize.X, GridSize.Y];

        // Load oriented textures provided by remote
        _deskTexNW = GD.Load<Texture2D>("res://Sprites/pixel_desk_nw.png");
        _deskTexNE = GD.Load<Texture2D>("res://Sprites/pixel_desk_ne.png");
        _deskTexSE = GD.Load<Texture2D>("res://Sprites/pixel_desk_se.png");
        _deskTexSW = GD.Load<Texture2D>("res://Sprites/pixel_desk_sw.png");

        GenerateFloor();

        // Auto-spawn a starter desk
        GetTree().CreateTimer(0.1f).Timeout += () => SpawnItem("Desk", new Vector2I(4, 4));
    }

    // ─── Input ───────────────────────────────────────────────────────────────

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseBtn)
        {
            if (mouseBtn.ButtonIndex == MouseButton.Left)
            {
                if (mouseBtn.Pressed)
                {
                    if (_isPlacingItem && _previewItem != null)
                    {
                        // Try to place the item at the hovered grid cell
                        Vector2 localPos = ToLocal(GetGlobalMousePosition());
                        Vector2I gridPos = ScreenToGrid(localPos);
                        TryPlacePreview(gridPos);
                    }
                    else
                    {
                        _isDragging = true;
                    }
                }
                else
                {
                    _isDragging = false;
                }
            }
            else if (mouseBtn.ButtonIndex == MouseButton.Right && mouseBtn.Pressed)
            {
                // Right-click: rotate the preview item 90° CW
                if (_previewItem != null)
                {
                    _previewItem.Rotate90CW();
                    UpdatePreviewPosition(ToLocal(GetGlobalMousePosition()));
                }
            }
        }
        else if (@event is InputEventMouseMotion mouseMotion)
        {
            if (_isPlacingItem && _previewItem != null)
            {
                // Move the ghost preview with the mouse
                Vector2 localPos = ToLocal(GetGlobalMousePosition());
                UpdatePreviewPosition(localPos);
            }
            else if (_isDragging)
            {
                _camera.Position -= mouseMotion.Relative * (1.0f / _camera.Zoom.X);
            }
        }
    }

    // ─── Preview helpers ─────────────────────────────────────────────────────

    /// <summary>
    /// Begin showing a placement ghost for the named item type.
    /// Call this when the player picks up an item from the shop/UI.
    /// </summary>
    public void BeginPlacingItem(string itemName)
    {
        // Clean up any existing preview
        _previewItem?.QueueFree();
        _previewItem = null;

        _pendingItemName = itemName;
        _isPlacingItem = true;

        _previewItem = CreateItem(itemName);
        _previewItem.SetPreview(true, true);
        AddChild(_previewItem);

        UpdatePreviewPosition(ToLocal(GetGlobalMousePosition()));
    }

    /// <summary>
    /// Cancel placement without placing.
    /// </summary>
    public void CancelPlacing()
    {
        _previewItem?.QueueFree();
        _previewItem = null;
        _isPlacingItem = false;
        _pendingItemName = "";
    }

    private void UpdatePreviewPosition(Vector2 localMousePos)
    {
        if (_previewItem == null) return;

        Vector2I gridPos = ScreenToGrid(localMousePos);
        bool valid = CanPlaceItem(gridPos, _previewItem.GridSize);

        _previewItem.Position = GridToScreen(gridPos);
        _previewItem.ZIndex = (gridPos.X + gridPos.Y) * 10 + 1;
        _previewItem.SetPreview(true, valid);
    }

    private void TryPlacePreview(Vector2I gridPos)
    {
        if (_previewItem == null) return;

        if (!CanPlaceItem(gridPos, _previewItem.GridSize))
            return;

        // Detach preview and convert to a real placed item
        _previewItem.SetPreview(false);
        RemoveChild(_previewItem);

        var placed = _previewItem;
        _previewItem = null;
        _isPlacingItem = false;
        _pendingItemName = "";

        PlaceItem(placed, gridPos);
    }

    // ─── Floor ────────────────────────────────────────────────────────────────

    private void GenerateFloor()
    {
        // Procedurally generate "Wood" floor tiles
        for (int x = 0; x < GridSize.X; x++)
        {
            for (int y = 0; y < GridSize.Y; y++)
            {
                var tile = new Polygon2D();
                Vector2 center = GridToScreen(new Vector2I(x, y));
                
                // Create a diamond shape for the isometric tile
                Vector2[] points = new Vector2[4];
                points[0] = center + new Vector2(0, -TileSize.Y / 2);
                points[1] = center + new Vector2(TileSize.X / 2, 0);
                points[2] = center + new Vector2(0, TileSize.Y / 2);
                points[3] = center + new Vector2(-TileSize.X / 2, 0);
                
                tile.Polygon = points;
                
                // Wooden color variation (slightly random shades of brown)
                float brightness = 0.8f + (float)(new Random().NextDouble() * 0.2);
                tile.Color = new Color(0.45f * brightness, 0.32f * brightness, 0.22f * brightness); 
                
                // Wood Plank Lines
                var plankLines = new Line2D();
                plankLines.Width = 1.0f;
                plankLines.DefaultColor = new Color(0.35f, 0.25f, 0.15f, 0.5f);
                
                // Add 2-3 vertical-ish lines to simulate planks
                plankLines.AddPoint(points[0] + new Vector2(TileSize.X * -0.1f, TileSize.Y * 0.2f));
                plankLines.AddPoint(points[2] + new Vector2(TileSize.X * -0.1f, TileSize.Y * -0.2f));
                
                // Border/Grid Line
                var border = new Line2D();
                border.Points = new Vector2[] { points[0], points[1], points[2], points[3], points[0] };
                border.Width = 1.0f;
                border.DefaultColor = new Color(0.25f, 0.15f, 0.1f, 0.3f);
                
                AddChild(tile);
                tile.AddChild(plankLines);
                tile.AddChild(border);
                tile.ZIndex = -1;
                _floorTiles.Add(tile);
            }
        }
    }

    // ─── Edit mode ───────────────────────────────────────────────────────────

    public void ToggleEditMode()
    {
        IsEditMode = !IsEditMode;
        GD.Print($"Edit Mode: {IsEditMode}");

        if (!IsEditMode)
            CancelPlacing();

        UpdateFloorColors();
    }

    public void UpdateFloorColors()
    {
        for (int x = 0; x < GridSize.X; x++)
        {
            for (int y = 0; y < GridSize.Y; y++)
            {
                int index = x * GridSize.Y + y;
                var tile = _floorTiles[index];

                if (IsEditMode)
                {
                    tile.Color = _occupiedCells[x, y]
                        ? new Color(0.4f, 0.15f, 0.15f)   // red = occupied
                        : new Color(0.25f, 0.25f, 0.4f);  // blue = free
                }
                else
                {
                    tile.Color = new Color(0.15f, 0.15f, 0.2f);
                }
            }
        }
    }

    // ─── Grid math ───────────────────────────────────────────────────────────

    public Vector2 GridToScreen(Vector2I gridPos)
    {
        float x = (gridPos.X - gridPos.Y) * (TileSize.X / 2);
        float y = (gridPos.X + gridPos.Y) * (TileSize.Y / 2);
        return new Vector2(x, y);
    }

    public Vector2I ScreenToGrid(Vector2 screenPos)
    {
        float x = (screenPos.X / (TileSize.X / 2) + screenPos.Y / (TileSize.Y / 2)) / 2;
        float y = (screenPos.Y / (TileSize.Y / 2) - screenPos.X / (TileSize.X / 2)) / 2;
        return new Vector2I(Mathf.RoundToInt(x), Mathf.RoundToInt(y));
    }

    // ─── Item creation & placement ───────────────────────────────────────────

    /// <summary>
    /// Build an IsometricItem for the given type with all textures loaded.
    /// </summary>
    private IsometricItem CreateItem(string itemName)
    {
        var item = new IsometricItem();
        item.ItemName = itemName;

        if (itemName == "Desk")
        {
            item.BaseGridSize = new Vector2I(1, 2); // long side along Y axis in NW orientation
            item.SetRotationTextures(_deskTexNW, _deskTexNE, _deskTexSE, _deskTexSW);
        }

        return item;
    }

    public bool PlaceItem(IsometricItem item, Vector2I gridPos)
    {
        if (!CanPlaceItem(gridPos, item.GridSize))
            return false;

        for (int x = 0; x < item.GridSize.X; x++)
            for (int y = 0; y < item.GridSize.Y; y++)
                _occupiedCells[gridPos.X + x, gridPos.Y + y] = true;

        AddChild(item);
        item.Position = GridToScreen(gridPos);
        item.ZIndex = (gridPos.X + gridPos.Y) * 10;
        _placedItems[gridPos] = item;

        UpdateFloorColors();
        item.PlayBounce();
        return true;
    }

    public bool CanPlaceItem(Vector2I pos, Vector2I size)
    {
        if (pos.X < 0 || pos.Y < 0 || pos.X + size.X > GridSize.X || pos.Y + size.Y > GridSize.Y)
            return false;

        for (int x = 0; x < size.X; x++)
            for (int y = 0; y < size.Y; y++)
                if (_occupiedCells[pos.X + x, pos.Y + y])
                    return false;

        return true;
    }

    public void SpawnItem(string itemName, Vector2I gridPos)
    {
        var item = CreateItem(itemName);

        if (!PlaceItem(item, gridPos))
            item.QueueFree();
    }
}

