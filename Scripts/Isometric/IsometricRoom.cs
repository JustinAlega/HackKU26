using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Isometric room controller.
///
/// Preview and placement are handled in _Process / Input.IsMouseButtonPressed so
/// they can never be blocked by UI elements absorbing input events.
///
/// Mouse→tile conversion uses _floorLayer.GetLocalMousePosition() which is
/// camera-agnostic and always correct regardless of zoom settings.
/// </summary>
public partial class IsometricRoom : Node2D
{
    // ── Child nodes ───────────────────────────────────────────────────────────
    private TileMapLayer _floorLayer;
    private Node2D       _itemContainer;
    private Camera2D     _camera;

    // ── Grid state ────────────────────────────────────────────────────────────
    private HashSet<Vector2I> _validCells    = new();
    private HashSet<Vector2I> _occupiedCells = new();
    private Dictionary<Vector2I, IsometricItem> _placedItems = new();

    // ── Edit mode ─────────────────────────────────────────────────────────────
    public bool IsEditMode { get; private set; } = false;
    private List<Polygon2D> _highlights = new();

    // ── Camera drag ───────────────────────────────────────────────────────────
    private bool _isDraggingCamera = false;
    private Vector2 _dragStart;

    // ── Placement preview ─────────────────────────────────────────────────────
    private IsometricItem _previewItem   = null;
    private bool          _isPlacingItem = false;
    private bool          _wasMouseDown  = false;
    private Vector2I      _lastPreviewCell;

    // ─────────────────────────────────────────────────────────────────────────

    public override void _Ready()
    {
        GD.Print("IsometricRoom._Ready()");

        // Disable the zoom=0.8 camera baked into IsometricRoom.tscn
        if (HasNode("Camera2D"))
            GetNode<Camera2D>("Camera2D").Enabled = false;

        // Enable Camera2D2 added in Main.tscn
        if (HasNode("Camera2D2"))
        {
            _camera = GetNode<Camera2D>("Camera2D2");
            _camera.Enabled = true;
            _camera.MakeCurrent();
        }

        // Find the real painted floor — search ALL children of Camera2D2
        // (it may be named "Flooring Layer", "TileMapLayer", etc.)
        _floorLayer = FindFloorLayer();

        if (_floorLayer == null)
        {
            GD.PrintErr("IsometricRoom: no TileMapLayer with a TileSet found! " +
                        "Make sure your floor scene is under Camera2D2.");
            return;
        }

        GD.Print($"IsometricRoom: floor = '{_floorLayer.Name}' " +
                 $"tile_size={_floorLayer.TileSet.TileSize}");

        // ItemContainer — create if missing
        if (HasNode("ItemContainer"))
            _itemContainer = GetNode<Node2D>("ItemContainer");
        else
        {
            _itemContainer = new Node2D { Name = "ItemContainer", ZIndex = 2 };
            AddChild(_itemContainer);
        }

        _itemContainer.YSortEnabled = true;
        _itemContainer.ZIndex = 2;           // above floor and furniture TileMapLayer
        _itemContainer.ZAsRelative = false;

        // ── KEY FIX: reparent floor out of Camera2D2 ─────────────────────────
        // "Flooring Layer" is a child of Camera2D2 in Main.tscn, which means
        // moving the camera also moves the floor → panning never works.
        // Reparenting it to IsometricRoom (keepGlobalTransform=true) keeps the
        // same world-space position but breaks the camera→floor dependency.
        if (_floorLayer.GetParent() != this)
        {
            _floorLayer.Reparent(this, keepGlobalTransform: true);
            GD.Print($"Reparented '{_floorLayer.Name}' to IsometricRoom.");
        }

        LoadValidCells();
        GD.Print($"IsometricRoom ready — {_validCells.Count} valid floor cells.");

        // ── Auto-zoom and center camera to fit the floor on screen ────────────
        FitCameraToFloor();

        if (GameState.Instance != null)
        {
            GameState.Instance.HomeLevelChanged += OnHomeLevelChanged;
            UpdateWallLayers();
        }
    }

    private void OnHomeLevelChanged(int level)
    {
        UpdateWallLayers();
    }

    public override void _ExitTree()
    {
        if (GameState.Instance != null)
        {
            GameState.Instance.HomeLevelChanged -= OnHomeLevelChanged;
        }
    }

    private void UpdateWallLayers()
    {
        if (_floorLayer == null || GameState.Instance == null) return;

        var chudWall = _floorLayer.GetNodeOrNull<TileMapLayer>("Chud Wall Layer");
        var midChadWall = _floorLayer.GetNodeOrNull<TileMapLayer>("Mid-Chad Wall Layer");
        var chadWall = _floorLayer.GetNodeOrNull<TileMapLayer>("Chad Wall Layer");

        int level = GameState.Instance.HomeLevel;
        if (chudWall != null) chudWall.Visible = (level == 1);
        if (midChadWall != null) midChadWall.Visible = (level == 2);
        if (chadWall != null) chadWall.Visible = (level == 3);
    }

    // ─── Node discovery ────────────────────────────────────────────────────────

    /// <summary>
    /// Searches for the first TileMapLayer with a valid TileSet in this order:
    /// 1. Direct children of Camera2D2
    /// 2. Any deeper descendant of Camera2D2
    /// 3. Direct children of this node (legacy fallback)
    /// </summary>
    private TileMapLayer FindFloorLayer()
    {
        // Search Camera2D2 children first
        if (HasNode("Camera2D2"))
        {
            var cam = GetNode<Node>("Camera2D2");
            foreach (Node child in cam.GetChildren())
            {
                if (child is TileMapLayer tl && tl.TileSet != null)
                    return tl;
            }
        }

        // Legacy: direct children of IsometricRoom
        foreach (Node child in GetChildren())
        {
            if (child is TileMapLayer tl && tl.TileSet != null)
                return tl;
        }

        return null;
    }

    /// <summary>
    /// Zooms Camera2D2 so the entire painted floor fits on screen with margin,
    /// and centers the camera on the floor's mid-point.
    /// </summary>
    private void FitCameraToFloor()
    {
        if (_camera == null || _validCells.Count == 0) return;

        // Build screen-space bounding box of all floor cells
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (var cell in _validCells)
        {
            Vector2 p = GridToScreen(cell);
            if (p.X < minX) minX = p.X;
            if (p.X > maxX) maxX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.Y > maxY) maxY = p.Y;
        }

        // Add one half-tile border around the extremes
        var ts = _floorLayer.TileSet.TileSize;
        float hw = ts.X / 2f;
        float hh = ts.Y / 2f;
        minX -= hw;  maxX += hw;
        minY -= hh;  maxY += hh;

        float floorW = maxX - minX;
        float floorH = maxY - minY;

        Vector2 vpSize = GetViewportRect().Size;

        // Zoom = how many world-units fit in one screen pixel (>1 = zoomed out)
        // We want the floor to fill ~80% of the viewport to zoom in further
        float margin = 0.8f;
        float zoomX  = (vpSize.X * margin) / floorW;
        float zoomY  = (vpSize.Y * margin) / floorH;
        float zoom   = Mathf.Min(zoomX, zoomY);   // fit both dimensions

        _camera.Zoom     = new Vector2(zoom, zoom);
        _camera.Position = new Vector2((minX + maxX) / 2f, (minY + maxY) / 2f);

        GD.Print($"Camera zoom={zoom:F3}  centre={_camera.Position}");
    }


    public override void _Process(double delta)
    {
        if (!_isPlacingItem || _previewItem == null) return;
        if (_floorLayer == null || _floorLayer.TileSet == null) return; // safety guard

        // GetLocalMousePosition() on the TileMapLayer is camera-agnostic —
        // it returns the mouse in FLOOR LOCAL space, which LocalToMap expects.
        Vector2 floorMouse = _floorLayer.GetLocalMousePosition();
        Vector2I gridPos   = _floorLayer.LocalToMap(floorMouse);
        _lastPreviewCell   = gridPos;

        bool valid = CanPlaceItem(gridPos, _previewItem.GridSize);

        // Snap preview sprite to tile center
        _previewItem.Position = GridToScreen(gridPos);
        _previewItem.ZIndex   = 500;   // always on top while dragging
        _previewItem.SetPreview(true, valid);

        // ── Click detection via hardware poll, not input events ───────────────
        // Input.IsMouseButtonPressed bypasses the event system — no UI can block it.
        bool mouseDown = Input.IsMouseButtonPressed(MouseButton.Left);
        if (mouseDown && !_wasMouseDown)
        {
            if (valid)
            {
                TryPlacePreview(gridPos);   // places the item
            }
            // If invalid, do nothing (red highlight is already shown)
        }
        _wasMouseDown = mouseDown;
    }

    // ─── Grid math ────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns position in THIS node's local space for the centre of a grid cell.
    /// Routes through world space so it's correct at any hierarchy depth.
    /// </summary>
    public Vector2 GridToScreen(Vector2I cell)
    {
        if (_floorLayer == null || _floorLayer.TileSet == null) return Vector2.Zero;
        Vector2 floorLocal = _floorLayer.MapToLocal(cell);
        Vector2 world      = _floorLayer.ToGlobal(floorLocal);
        return ToLocal(world);
    }

    /// <summary>Read the actual painted cells from the TileMapLayer.</summary>
    private void LoadValidCells()
    {
        _validCells.Clear();
        if (_floorLayer == null || _floorLayer.TileSet == null) return;
        foreach (var cell in _floorLayer.GetUsedCells())
            _validCells.Add(cell);
    }

    public bool InBounds(Vector2I cell) => _validCells.Contains(cell);

    // ─── Keyboard / right-click input (these are fine via _UnhandledInput) ────

    public override void _UnhandledInput(InputEvent @event)
    {
        // Pick up item (Left click = Reposition, Right click = Return)
        if (IsEditMode && !_isPlacingItem && @event is InputEventMouseButton mbPick && mbPick.Pressed)
        {
            if (mbPick.ButtonIndex == MouseButton.Left || mbPick.ButtonIndex == MouseButton.Right)
            {
                Vector2 floorMouse = _floorLayer.GetLocalMousePosition();
                Vector2I gridPos   = _floorLayer.LocalToMap(floorMouse);

                IsometricItem clickedItem = GetItemAtCell(gridPos);
                if (clickedItem != null)
                {
                    string itemId = clickedItem.ItemId;
                    int rot = clickedItem.RotationIndex;
                    
                    RemoveItem(clickedItem);
                    clickedItem.QueueFree();

                    if (mbPick.ButtonIndex == MouseButton.Left)
                    {
                        // Reposition
                        BeginPlacingItem(itemId, rot);
                    }
                    else
                    {
                        // Return to inventory
                        GD.Print($"Returned {itemId} to inventory.");
                    }
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }
        }

        // Camera drag — only when NOT placing
        if (!_isPlacingItem && @event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                _isDraggingCamera = mb.Pressed;
                if (mb.Pressed) _dragStart = mb.Position;
            }
        }
        else if (!_isPlacingItem && @event is InputEventMouseMotion mm && _isDraggingCamera)
        {
            if (_camera != null)
                _camera.Position -= mm.Relative / _camera.Zoom.X;
        }

        // Keyboard shortcuts during placement
        if (_isPlacingItem && @event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.R && _previewItem != null)
            {
                _previewItem.Rotate90CW();
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Escape)
            {
                CancelPlacing();
                GetViewport().SetInputAsHandled();
            }
        }

        // Right-click rotates during placement
        if (_isPlacingItem && @event is InputEventMouseButton rmb &&
            rmb.ButtonIndex == MouseButton.Right && rmb.Pressed && _previewItem != null)
        {
            _previewItem.Rotate90CW();
        }
    }

    // ─── Placement API ────────────────────────────────────────────────────────

    public void BeginPlacingItem(string itemId, int initialRot = 0)
    {
        CancelPlacing();   // clean up any previous preview

        _isPlacingItem = true;
        _wasMouseDown  = true;  // prevent immediate place on the same click that opened placement

        _previewItem = CreateItem(itemId);
        if (_previewItem == null) { _isPlacingItem = false; return; }

        while (_previewItem.RotationIndex != initialRot)
        {
            _previewItem.Rotate90CW();
        }

        _previewItem.SetPreview(true, true);
        _itemContainer.AddChild(_previewItem);
        GD.Print($"BeginPlacingItem: {itemId}");
    }

    public void CancelPlacing()
    {
        if (_previewItem != null)
        {
            _previewItem.QueueFree();
            _previewItem = null;
        }
        _isPlacingItem = false;
        _wasMouseDown  = false;
    }

    private void TryPlacePreview(Vector2I gridPos)
    {
        if (_previewItem == null) return;
        if (!CanPlaceItem(gridPos, _previewItem.GridSize)) return;

        // Detach from _itemContainer, place properly
        _previewItem.SetPreview(false);
        _itemContainer.RemoveChild(_previewItem);

        var placed   = _previewItem;
        _previewItem = null;
        _isPlacingItem = false;
        _wasMouseDown  = false;

        PlaceItem(placed, gridPos);
    }

    // ─── Item creation ────────────────────────────────────────────────────────

    private IsometricItem CreateItem(string itemId)
    {
        if (!ItemRegistry.Instance.Items.TryGetValue(itemId, out var def))
        {
            GD.PrintErr($"ItemRegistry: unknown id '{itemId}'");
            return null;
        }

        IsometricItem item;

        var scene = GD.Load<PackedScene>(def.ScenePath);
        if (scene != null)
        {
            item = scene.Instantiate<IsometricItem>();
        }
        else
        {
            // Desk.tscn missing — create directly
            item = new IsometricItem();
        }

        item.BaseGridSize = def.GridSize;

        var tileSize = _floorLayer.TileSet?.TileSize ?? new Vector2I(128, 64);
        item.TileSize = new Vector2(tileSize.X, tileSize.Y);

        var nw = GD.Load<Texture2D>(def.TexNWPath);
        var ne = GD.Load<Texture2D>(def.TexNEPath);
        var se = GD.Load<Texture2D>(def.TexSEPath);
        var sw = GD.Load<Texture2D>(def.TexSWPath);

        if (nw == null && ne == null && se == null && sw == null)
            GD.PrintErr($"No textures loaded for '{itemId}' — paths: NE={def.TexNEPath}");

        item.SetRotationTextures(nw, ne, se, sw);
        item.ItemId = itemId;
        item.ItemName = def.DisplayName;
        return item;
    }

    // ─── Item placement ───────────────────────────────────────────────────────

    private IsometricItem GetItemAtCell(Vector2I cell)
    {
        foreach (var kvp in _placedItems)
        {
            var rootPos = kvp.Key;
            var item = kvp.Value;
            for (int x = 0; x < item.GridSize.X; x++)
            for (int y = 0; y < item.GridSize.Y; y++)
            {
                if (rootPos.X + x == cell.X && rootPos.Y + y == cell.Y)
                    return item;
            }
        }
        return null;
    }

    public void RemoveItem(IsometricItem item)
    {
        Vector2I rootPos = default;
        bool found = false;
        foreach (var kvp in _placedItems)
        {
            if (kvp.Value == item)
            {
                rootPos = kvp.Key;
                found = true;
                break;
            }
        }
        if (!found) return;

        for (int x = 0; x < item.GridSize.X; x++)
        for (int y = 0; y < item.GridSize.Y; y++)
            _occupiedCells.Remove(new Vector2I(rootPos.X + x, rootPos.Y + y));

        _placedItems.Remove(rootPos);
        item.GetParent()?.RemoveChild(item);
        UpdateHighlights();
    }

    public bool PlaceItem(IsometricItem item, Vector2I gridPos)
    {
        if (!CanPlaceItem(gridPos, item.GridSize)) return false;

        for (int x = 0; x < item.GridSize.X; x++)
        for (int y = 0; y < item.GridSize.Y; y++)
            _occupiedCells.Add(new Vector2I(gridPos.X + x, gridPos.Y + y));

        _itemContainer.AddChild(item);
        item.Position = GridToScreen(gridPos);

        // Z-Index is handled automatically by _itemContainer.YSortEnabled = true
        // and _itemContainer.ZIndex = 2. We don't need manual ZAsRelative hacks.

        _placedItems[gridPos] = item;

        GD.Print($"Placed '{item.ItemName}' at cell {gridPos}");
        UpdateHighlights();
        item.PlayBounce();
        return true;
    }

    public bool CanPlaceItem(Vector2I pos, Vector2I size)
    {
        for (int x = 0; x < size.X; x++)
        for (int y = 0; y < size.Y; y++)
        {
            var cell = new Vector2I(pos.X + x, pos.Y + y);
            if (!InBounds(cell)) return false;
            if (_occupiedCells.Contains(cell)) return false;
        }
        return true;
    }

    public void SpawnItem(string itemId, Vector2I gridPos)
    {
        var item = CreateItem(itemId);
        if (item == null || !PlaceItem(item, gridPos))
            item?.QueueFree();
    }

    // ─── Edit mode ────────────────────────────────────────────────────────────

    public void ToggleEditMode()
    {
        IsEditMode = !IsEditMode;
        GD.Print($"Edit Mode: {IsEditMode}");
        if (!IsEditMode) CancelPlacing();
        UpdateHighlights();
    }

    // ─── Save / load ───────────────────────────────────────────────────────────

    public System.Collections.Generic.List<FurnitureSaveEntry> GetFurnitureForSave()
    {
        var list = new System.Collections.Generic.List<FurnitureSaveEntry>();
        var seen = new System.Collections.Generic.HashSet<IsometricItem>();
        foreach (var kv in _placedItems)
        {
            var item = kv.Value;
            if (!seen.Add(item)) continue;
            list.Add(new FurnitureSaveEntry
            {
                Id = item.ItemId,
                X = kv.Key.X,
                Y = kv.Key.Y,
                Rot = item.RotationIndex,
            });
        }
        return list;
    }

    public void ClearAllPlacedFurniture()
    {
        CancelPlacing();
        foreach (Node c in _itemContainer.GetChildren())
            c.QueueFree();
        _occupiedCells.Clear();
        _placedItems.Clear();
        UpdateHighlights();
    }

    public void LoadFurnitureFromSave(System.Collections.Generic.IReadOnlyList<FurnitureSaveEntry> entries)
    {
        if (_floorLayer == null) return;
        ClearAllPlacedFurniture();
        if (entries == null) return;
        foreach (var e in entries)
        {
            if (string.IsNullOrEmpty(e.Id)) continue;
            var item = CreateItem(e.Id);
            if (item == null) continue;
            item.RotationIndex = e.Rot;
            var cell = new Vector2I(e.X, e.Y);
            if (!PlaceItem(item, cell))
            {
                item.QueueFree();
                GD.PrintErr($"LoadFurniture: could not place '{e.Id}' at {cell}");
            }
        }
    }

    private void UpdateHighlights()
    {
        foreach (var h in _highlights) h.QueueFree();
        _highlights.Clear();
        if (!IsEditMode) return;

        var ts = _floorLayer.TileSet?.TileSize ?? new Vector2I(128, 64);
        float hw = ts.X / 2f;
        float hh = ts.Y / 2f;

        foreach (var cell in _validCells)
        {
            var center   = GridToScreen(cell);
            bool occupied = _occupiedCells.Contains(cell);

            var poly = new Polygon2D
            {
                Polygon = new[]
                {
                    center + new Vector2(   0, -hh),
                    center + new Vector2(  hw,   0),
                    center + new Vector2(   0,  hh),
                    center + new Vector2( -hw,   0),
                },
                Color  = occupied
                    ? new Color(1f, 0.2f, 0.2f, 0.5f)
                    : new Color(0.2f, 0.7f, 1f, 0.3f),
                ZIndex = 2,
            };
            AddChild(poly);
            _highlights.Add(poly);
        }
    }
}
