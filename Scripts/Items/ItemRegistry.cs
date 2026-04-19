using Godot;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Autoload — auto-discovers every item in res://Sprites/Isometric/ at startup.
/// Any PNG set following the {itemName}_NE/NW/SE/SW.png convention is
/// automatically available in the shop with no code changes.
///
/// To add a new item:  drop 4 PNGs into Sprites/Isometric/ and done.
/// </summary>
public partial class ItemRegistry : Node
{
    public static ItemRegistry Instance { get; private set; }

    public Dictionary<string, ItemDefinition> Items { get; } = new();

    public override void _Ready()
    {
        Instance = this;
        ScanIsometricFolder();
        GD.Print($"ItemRegistry: loaded {Items.Count} items from Sprites/Isometric/");
    }

    // ─── Folder scan ──────────────────────────────────────────────────────────

    private void ScanIsometricFolder()
    {
        const string folder = "res://Sprites/Isometric";
        var dir = DirAccess.Open(folder);
        if (dir == null)
        {
            GD.PrintErr($"ItemRegistry: could not open '{folder}'");
            return;
        }

        dir.ListDirBegin();
        string file = dir.GetNext();

        while (file != "")
        {
            // Pick up only the NE variant so we register each item once
            if (!dir.CurrentIsDir() && file.EndsWith("_NE.png"))
            {
                // baseName  = "desk", "loungeChair", "bedDouble", etc.
                string baseName = file[..^"_NE.png".Length];
                string id       = baseName.ToLower();

                Items[id] = new ItemDefinition
                {
                    Id            = id,
                    DisplayName   = FormatCamelCase(baseName),
                    Description   = $"A {FormatCamelCase(baseName).ToLower()} for your room.",
                    Price         = EstimatePrice(baseName),
                    GridSize      = new Vector2I(1, 1),  // all items start as 1×1; adjust per item in editor if needed
                    ScenePath     = "res://Scenes/Items/Desk.tscn", // generic scene — textures loaded from registry
                    ThumbnailPath = $"{folder}/{baseName}_NE.png",
                    TexNWPath     = $"{folder}/{baseName}_NW.png",
                    TexNEPath     = $"{folder}/{baseName}_NE.png",
                    TexSEPath     = $"{folder}/{baseName}_SE.png",
                    TexSWPath     = $"{folder}/{baseName}_SW.png",
                };
            }

            file = dir.GetNext();
        }

        dir.ListDirEnd();
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>Converts camelCase → "Camel Case" for display.</summary>
    private static string FormatCamelCase(string camel)
    {
        var sb = new StringBuilder();
        sb.Append(char.ToUpper(camel[0]));
        for (int i = 1; i < camel.Length; i++)
        {
            if (char.IsUpper(camel[i])) sb.Append(' ');
            sb.Append(camel[i]);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Rough price tiers based on item category.
    /// All prices are intentionally low for a hackathon demo.
    /// </summary>
    private static int EstimatePrice(string name)
    {
        var n = name.ToLower();

        // Structural (floor/wall) — cheapest
        if (n.StartsWith("floor") || n.StartsWith("wall") ||
            n.StartsWith("stair") || n.StartsWith("doorway") ||
            n.StartsWith("paneling"))
            return 50;

        // Small accessories
        if (n.Contains("pillow") || n.Contains("book") ||
            n.Contains("mouse") || n.Contains("keyboard") ||
            n.Contains("toaster") || n.Contains("radio") ||
            n.Contains("trashcan"))
            return 40;

        // Plants, rugs, lamps
        if (n.Contains("plant") || n.Contains("rug") || n.Contains("lamp"))
            return 80;

        // Chairs
        if (n.Contains("chair") || n.Contains("stool") || n.Contains("bench"))
            return 200;

        // Desks, tables, side tables
        if (n.Contains("desk") || n.Contains("table"))
            return 250;

        // Beds
        if (n.Contains("bunk"))
            return 900;
        if (n.Contains("bed"))
            return 550;

        // Sofas / lounge
        if (n.Contains("sofacorner") || n.Contains("sofa corner"))
            return 900;
        if (n.Contains("sofa") || n.Contains("lounge"))
            return 500;

        // Kitchen appliances
        if (n.Contains("fridge") || n.Contains("stove") || n.Contains("washer") || n.Contains("dryer"))
            return 450;

        // Bathroom
        if (n.Contains("bathtub") || n.Contains("shower"))
            return 400;

        // Electronics
        if (n.Contains("television") || n.Contains("computer") || n.Contains("laptop") || n.Contains("speaker"))
            return 350;

        // Shelving / cabinets / bookcases
        if (n.Contains("bookcase") || n.Contains("cabinet"))
            return 280;

        // Kitchen accessories
        if (n.Contains("kitchen"))
            return 200;

        return 150; // fallback
    }
}
