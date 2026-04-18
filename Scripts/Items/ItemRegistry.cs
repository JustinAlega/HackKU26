using Godot;
using System.Collections.Generic;

/// <summary>
/// Autoload singleton — single source of truth for every purchasable item.
///
/// To add a new item from open-source assets:
///   1. Drop PNGs into res://Sprites/Items/YourItem/ (nw/ne/se/sw + a thumb)
///   2. Duplicate Scenes/Items/Desk.tscn → YourItem.tscn
///   3. Add one entry below — zero other code changes needed.
/// </summary>
public partial class ItemRegistry : Node
{
    public static ItemRegistry Instance { get; private set; }

    public Dictionary<string, ItemDefinition> Items { get; } = new()
    {
        ["desk"] = new ItemDefinition
        {
            Id            = "desk",
            DisplayName   = "Developer Desk",
            Description   = "Where the grind begins.",
            Price         = 250,
            GridSize      = new Vector2I(1, 2),
            ScenePath     = "res://Scenes/Items/Desk.tscn",
            ThumbnailPath = "res://Sprites/pixel_desk_nw.png",
            TexNWPath     = "res://Sprites/pixel_desk_nw.png",
            TexNEPath     = "res://Sprites/pixel_desk_ne.png",
            TexSEPath     = "res://Sprites/pixel_desk_se.png",
            TexSWPath     = "res://Sprites/pixel_desk_sw.png",
        },

        // ── Add future items below ─────────────────────────────────────────
        // ["chair"] = new ItemDefinition {
        //     Id          = "chair",
        //     DisplayName = "Gaming Chair",
        //     Price       = 500,
        //     GridSize    = new Vector2I(1, 1),
        //     ScenePath   = "res://Scenes/Items/Chair.tscn",
        //     ...
        // },
    };

    public override void _Ready()
    {
        Instance = this;
        GD.Print($"ItemRegistry loaded with {Items.Count} item(s).");
    }
}
