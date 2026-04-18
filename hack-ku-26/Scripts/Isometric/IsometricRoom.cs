using Godot;
using System;
using System.Collections.Generic;

public partial class IsometricRoom : Node2D
{
    [Export] public Vector2I GridSize { get; set; } = new Vector2I(10, 10);
    [Export] public Vector2 TileSize { get; set; } = new Vector2(128, 64);

    private Dictionary<Vector2I, Node2D> _placedItems = new Dictionary<Vector2I, Node2D>();

    public override void _Ready()
    {
        GD.Print("Isometric Room Initialized.");
        GenerateFloor();
        
        // Auto-spawn a starter desk so the room isn't empty
        GetTree().CreateTimer(0.1f).Timeout += () => SpawnItem("Desk", new Vector2I(4, 4));
    }

    private void GenerateFloor()
    {
        // Procedurally generate floor tiles since we are out of image quota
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
                tile.Color = new Color(0.15f, 0.15f, 0.2f); // Dark blue-gray
                
                // Add a border to see the grid
                var border = new Line2D();
                border.Points = new Vector2[] { points[0], points[1], points[2], points[3], points[0] };
                border.Width = 1.0f;
                border.DefaultColor = new Color(0.3f, 0.3f, 0.4f);
                
                AddChild(tile);
                tile.AddChild(border);
                tile.ZIndex = -1; // Floor is always behind items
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

    public bool PlaceItem(Node2D item, Vector2I gridPos)
    {
        if (gridPos.X < 0 || gridPos.X >= GridSize.X || gridPos.Y < 0 || gridPos.Y >= GridSize.Y)
            return false;

        if (_placedItems.ContainsKey(gridPos))
            return false;

        AddChild(item);
        item.Position = GridToScreen(gridPos);
        item.ZIndex = gridPos.X + gridPos.Y; // Basic isometric depth sorting
        _placedItems[gridPos] = item;
        
        return true;
    }

    public void SpawnItem(string itemName, Vector2I gridPos)
    {
        var item = new IsometricItem();
        item.ItemName = itemName;
        
        // Load the texture (Example: using our generated desk)
        if (itemName == "Desk")
        {
            item.Texture = GD.Load<Texture2D>("res://Assets/Isometric/isometric_pixel_desk.png");
        }
        
        PlaceItem(item, gridPos);
    }
}
