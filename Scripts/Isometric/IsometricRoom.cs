using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Isometric room — 9×9 grid centered at origin.
/// Cell coordinates run from (-4,-4) to (4,4).
/// The TileMapLayer floor is painted in the editor; this script manages
/// item placement, edit-mode highlights, camera drag, and grid math.
/// </summary>
public partial class IsometricRoom : Node2D
{
    // 9×9 grid, centered at origin → cells go from -GridHalf to +GridHalf
    [Export] public int GridHalf { get; set; } = 4;  // 4 gives a 9×9 grid

    // ── Child nodes ───────────────────────────────────────────────────────────
    private TileMapLayer _floorLayer;
    private Node2D       _itemContainer;
    private Camera2D     _camera;

    // ── Grid state ────────────────────────────────────────────────────────────
    // Offset occupancy array by GridHalf so index 0 = cell -GridHalf
    private bool[,] _occupiedCells;  // [2*GridHalf+1, 2*GridHalf+1]
    private int _gridDim => GridHalf * 2 + 1;  // 9

    private Dictionary<Vector2I, IsometricItem> _placedItems = new();

    // ── Edit mode ─────────────────────────────────────────────────────────────
    public bool IsEditMode { get; private set; } = false;
    private List<Polygon2D> _highlights = new();

    // ── Camera drag ───────────────────────────────────────────────────────────
    private bool _isDragging = false;

    // ── Placement preview ─────────────────────────────────────────────────────
    private IsometricItem _previewItem   = null;
    private bool          _isPlacingItem = false;
    private string        _pendingItemId = "";

    // ─────────────────────────────────────────────────────────────────────────

    public override void _Ready()
    {
        GD.Print("IsometricRoom._Ready()");

        // The user's TileMapLayer lives under Camera2D2 in the scene
        // Try that path first; fall back to a top-level FloorLayer
        if (HasNode("Camera2D2/TileMapLayer"))
        {
            _camera    = GetNode<Camera2D>("Camera2D2");
            _floorLayer = GetNode<TileMapLayer>("Camera2D2/TileMapLayer");
        }
        else
        {
            _camera    = GetNode<Camera2D>("Camera2D");
            _floorLayer = GetNode<TileMapLayer>("FloorLayer");
        }

        // ItemContainer may not exist yet if using the editor-built scene
        if (HasNode("ItemContainer"))
            _itemContainer = GetNode<Node2D>("ItemContainer");
        else
        {
            _itemContainer = new Node2D { Name = "ItemContainer" };
            AddChild(_itemContainer);
        }

        _itemContainer.YSortEnabled = true;
        _floorLayer.ZIndex = -1;

        _occupiedCells = new bool[_gridDim, _gridDim];

        // Floor tiles are painted in the editor — just spawn the starter desk.
        GetTree().CreateTimer(0.1f).Timeout += () => SpawnItem("desk", Vector2I.Zero);
    }

    // ─── Grid math (delegated to TileMapLayer built-ins) ─────────────────────

    /// <summary>Returns local-space center position of a grid cell.</summary>
    public Vector2 GridToScreen(Vector2I cell) => _floorLayer.MapToLocal(cell);

    /// <summary>Converts local-space position (relative to this node) to nearest grid cell.</summary>
    public Vector2I ScreenToGrid(Vector2 localPos) =>
        _floorLayer.LocalToMap(_floorLayer.ToLocal(ToGlobal(localPos)));

    // ─── Bounds check (centered grid) ────────────────────────────────────────

    public bool InBounds(Vector2I cell) =>
        cell.X >= -GridHalf && cell.X <= GridHalf &&
        cell.Y >= -GridHalf && cell.Y <= GridHalf;

    // Convert centered cell to occupancy array index
    private int ToIdx(int v) => v + GridHalf;

    // ─── Input ────────────────────────────────────────────────────────────────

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
                        Vector2I gridPos = ScreenToGrid(ToLocal(GetGlobalMousePosition()));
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
                _previewItem?.Rotate90CW();
                if (_previewItem != null)
                    UpdatePreviewPosition(ToLocal(GetGlobalMousePosition()));
            }
        }
        else if (@event is InputEventMouseMotion mouseMotion)
        {
            if (_isPlacingItem && _previewItem != null)
            {
                UpdatePreviewPosition(ToLocal(GetGlobalMousePosition()));
            }
            else if (_isDragging)
            {
                _camera.Position -= mouseMotion.Relative * (1.0f / _camera.Zoom.X);
            }
        }
    }

    // ─── Placement preview ────────────────────────────────────────────────────

    public void BeginPlacingItem(string itemId)
    {
        _previewItem?.QueueFree();
        _previewItem = null;

        _pendingItemId = itemId;
        _isPlacingItem = true;

        _previewItem = CreateItem(itemId);
        _previewItem.SetPreview(true, true);
        _itemContainer.AddChild(_previewItem);

        UpdatePreviewPosition(ToLocal(GetGlobalMousePosition()));
    }

    public void CancelPlacing()
    {
        _previewItem?.QueueFree();
        _previewItem   = null;
        _isPlacingItem = false;
        _pendingItemId = "";
    }

    private void UpdatePreviewPosition(Vector2 localMousePos)
    {
        if (_previewItem == null) return;
        Vector2I gridPos = ScreenToGrid(localMousePos);
        bool valid = CanPlaceItem(gridPos, _previewItem.GridSize);
        _previewItem.Position = GridToScreen(gridPos);
        _previewItem.ZIndex   = (gridPos.X + gridPos.Y) * 10 + 1;
        _previewItem.SetPreview(true, valid);
    }

    private void TryPlacePreview(Vector2I gridPos)
    {
        if (_previewItem == null) return;
        if (!CanPlaceItem(gridPos, _previewItem.GridSize)) return;

        _previewItem.SetPreview(false);
        _itemContainer.RemoveChild(_previewItem);

        var placed     = _previewItem;
        _previewItem   = null;
        _isPlacingItem = false;
        _pendingItemId = "";

        PlaceItem(placed, gridPos);
    }

    // ─── Item creation ────────────────────────────────────────────────────────

    private IsometricItem CreateItem(string itemId)
    {
        if (!ItemRegistry.Instance.Items.TryGetValue(itemId, out var def))
        {
            GD.PrintErr($"ItemRegistry: unknown item id '{itemId}'");
            return new IsometricItem();
        }

        var scene = GD.Load<PackedScene>(def.ScenePath);
        if (scene == null)
        {
            GD.PrintErr($"Could not load scene: {def.ScenePath}");
            return new IsometricItem();
        }

        var item = scene.Instantiate<IsometricItem>();
        item.BaseGridSize = def.GridSize;

        var ts = _floorLayer.TileSet?.TileSize ?? new Vector2I(128, 64);
        item.TileSize = new Vector2(ts.X, ts.Y);

        item.SetRotationTextures(
            GD.Load<Texture2D>(def.TexNWPath),
            GD.Load<Texture2D>(def.TexNEPath),
            GD.Load<Texture2D>(def.TexSEPath),
            GD.Load<Texture2D>(def.TexSWPath)
        );

        return item;
    }

    // ─── Item placement ───────────────────────────────────────────────────────

    public bool PlaceItem(IsometricItem item, Vector2I gridPos)
    {
        if (!CanPlaceItem(gridPos, item.GridSize)) return false;

        for (int x = 0; x < item.GridSize.X; x++)
            for (int y = 0; y < item.GridSize.Y; y++)
                _occupiedCells[ToIdx(gridPos.X + x), ToIdx(gridPos.Y + y)] = true;

        _itemContainer.AddChild(item);
        item.Position = GridToScreen(gridPos);
        item.ZIndex   = (gridPos.X + gridPos.Y) * 10;
        _placedItems[gridPos] = item;

        UpdateHighlights();
        item.PlayBounce();
        return true;
    }

    public bool CanPlaceItem(Vector2I pos, Vector2I size)
    {
        // Check all cells the item would occupy
        for (int x = 0; x < size.X; x++)
        for (int y = 0; y < size.Y; y++)
        {
            var cell = new Vector2I(pos.X + x, pos.Y + y);
            if (!InBounds(cell)) return false;
            if (_occupiedCells[ToIdx(cell.X), ToIdx(cell.Y)]) return false;
        }
        return true;
    }

    public void SpawnItem(string itemId, Vector2I gridPos)
    {
        var item = CreateItem(itemId);
        if (!PlaceItem(item, gridPos))
            item.QueueFree();
    }

    // ─── Edit mode ────────────────────────────────────────────────────────────

    public void ToggleEditMode()
    {
        IsEditMode = !IsEditMode;
        GD.Print($"Edit Mode: {IsEditMode}");
        if (!IsEditMode) CancelPlacing();
        UpdateHighlights();
    }

    private void UpdateHighlights()
    {
        foreach (var h in _highlights) h.QueueFree();
        _highlights.Clear();
        if (!IsEditMode) return;

        var ts = _floorLayer.TileSet?.TileSize ?? new Vector2I(128, 64);
        float hw = ts.X / 2f;
        float hh = ts.Y / 2f;

        for (int cx = -GridHalf; cx <= GridHalf; cx++)
        for (int cy = -GridHalf; cy <= GridHalf; cy++)
        {
            var cell    = new Vector2I(cx, cy);
            var center  = GridToScreen(cell);
            bool occupied = _occupiedCells[ToIdx(cx), ToIdx(cy)];

            var poly = new Polygon2D
            {
                Polygon = new[]
                {
                    center + new Vector2(0,   -hh),
                    center + new Vector2(hw,    0),
                    center + new Vector2(0,    hh),
                    center + new Vector2(-hw,   0),
                },
                Color  = occupied
                    ? new Color(1f, 0.2f, 0.2f, 0.4f)
                    : new Color(0.2f, 0.6f, 1f,  0.3f),
                ZIndex = 1,
            };
            AddChild(poly);
            _highlights.Add(poly);
        }
    }
}
