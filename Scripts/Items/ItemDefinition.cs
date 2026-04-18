using Godot;

/// <summary>
/// Plain data class describing a purchasable furniture item.
/// Add new items to ItemRegistry — no other code changes needed.
/// </summary>
public class ItemDefinition
{
    /// <summary>Unique key used in inventory and registry lookups (e.g. "desk").</summary>
    public string Id { get; set; } = "";

    public string DisplayName { get; set; } = "";
    public string Description { get; set; } = "";

    /// <summary>Purchase price in cash.</summary>
    public int Price { get; set; } = 100;

    /// <summary>Tile footprint in NW rotation (X = columns, Y = rows).</summary>
    public Vector2I GridSize { get; set; } = new Vector2I(1, 1);

    /// <summary>Path to the PackedScene (.tscn) for this item.</summary>
    public string ScenePath { get; set; } = "";

    /// <summary>Texture shown in the shop / inventory card.</summary>
    public string ThumbnailPath { get; set; } = "";

    // Four directional sprites (NW = default / camera-facing)
    public string TexNWPath { get; set; } = "";
    public string TexNEPath { get; set; } = "";
    public string TexSEPath { get; set; } = "";
    public string TexSWPath { get; set; } = "";
}
