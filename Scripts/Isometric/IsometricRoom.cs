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

    public override void _Ready()
    {
        GD.Print("Isometric Room Initialized.");
        _camera = GetNode<Camera2D>("Camera2D");
        _occupiedCells = new bool[GridSize.X, GridSize.Y];
        GenerateFloor();
        
        // Auto-spawn a starter desk
        GetTree().CreateTimer(0.1f).Timeout += () => SpawnItem("Desk", new Vector2I(4, 4));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseBtn)
        {
            if (mouseBtn.ButtonIndex == MouseButton.Left)
            {
                _isDragging = mouseBtn.Pressed;
            }
        }
        else if (@event is InputEventMouseMotion mouseMotion && _isDragging)
        {
            // Move the camera in the opposite direction of the drag
            // Adjust for zoom level
            _camera.Position -= mouseMotion.Relative * (1.0f / _camera.Zoom.X);
        }
    }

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

    public void ToggleEditMode()
    {
        IsEditMode = !IsEditMode;
        GD.Print($"Edit Mode: {IsEditMode}");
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
                    if (_occupiedCells[x, y])
                        tile.Color = new Color(0.4f, 0.15f, 0.15f); // Reddish for occupied
                    else
                        tile.Color = new Color(0.25f, 0.25f, 0.4f); // Highlight for free
                }
                else
                {
                    tile.Color = new Color(0.15f, 0.15f, 0.2f); // Normal
                }
            }
        }
    }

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

    public bool PlaceItem(IsometricItem item, Vector2I gridPos)
    {
        if (!CanPlaceItem(gridPos, item.GridSize))
            return false;

        // Mark cells as occupied
        for (int x = 0; x < item.GridSize.X; x++)
        {
            for (int y = 0; y < item.GridSize.Y; y++)
            {
                _occupiedCells[gridPos.X + x, gridPos.Y + y] = true;
            }
        }

        AddChild(item);
        item.Position = GridToScreen(gridPos);
        item.ZIndex = (gridPos.X + gridPos.Y) * 10; // Better depth spacing
        _placedItems[gridPos] = item;
        
        UpdateFloorColors(); // Update the visual grid
        item.PlayBounce();
        return true;
    }

    public bool CanPlaceItem(Vector2I pos, Vector2I size)
    {
        // Check bounds
        if (pos.X < 0 || pos.Y < 0 || pos.X + size.X > GridSize.X || pos.Y + size.Y > GridSize.Y)
            return false;

        // Check if all required cells are free
        for (int x = 0; x < size.X; x++)
        {
            for (int y = 0; y < size.Y; y++)
            {
                if (_occupiedCells[pos.X + x, pos.Y + y])
                    return false;
            }
        }

        return true;
    }

    public void SpawnItem(string itemName, Vector2I gridPos)
    {
        var item = new IsometricItem();
        item.ItemName = itemName;
        
        if (itemName == "Desk")
        {
            item.SetTexture(GD.Load<Texture2D>("res://Sprites/pixel_desk.png"));
            item.GridSize = new Vector2I(1, 2); // Desks are wide
        }
        
        if (!PlaceItem(item, gridPos))
        {
            item.QueueFree();
        }
    }
}
