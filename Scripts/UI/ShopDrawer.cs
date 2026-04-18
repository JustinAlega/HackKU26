using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Shop drawer UI — slides up from the bottom like Tuber Simulator.
/// Has two tabs: BUY (catalog) and INVENTORY (owned items ready to place).
/// Item cards are generated dynamically — adding an item to ItemRegistry
/// automatically shows it here with no UI editing required.
/// </summary>
public partial class ShopDrawer : Control
{
    private IsometricRoom _room;
    private HBoxContainer _itemList;
    private Button _buyTabBtn;
    private Button _inventoryTabBtn;
    private bool _showInventory = false;

    public override void _Ready()
    {
        _itemList       = GetNode<HBoxContainer>("Panel/VBox/ScrollContainer/ItemList");
        _buyTabBtn      = GetNode<Button>("Panel/VBox/TabBar/BuyBtn");
        _inventoryTabBtn = GetNode<Button>("Panel/VBox/TabBar/InventoryBtn");

        _buyTabBtn.Pressed      += () => { _showInventory = false; RefreshItems(); };
        _inventoryTabBtn.Pressed += () => { _showInventory = true;  RefreshItems(); };
    }

    /// <summary>Call from Main._Ready() to wire the room reference.</summary>
    public void Initialize(IsometricRoom room)
    {
        _room = room;
        GameState.Instance.InventoryChanged += RefreshItems;
        RefreshItems();
    }

    // ─── Open / Close ─────────────────────────────────────────────────────────

    public void Open()
    {
        RefreshItems();
        // Slide up so the drawer sits above the 58px bottom nav bar
        float targetY = GetViewportRect().Size.Y - Size.Y - 58f;
        var tween = CreateTween();
        tween.TweenProperty(this, "position:y", targetY, 0.3f)
             .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    public void Close()
    {
        var tween = CreateTween();
        tween.TweenProperty(this, "position:y", GetViewportRect().Size.Y, 0.3f)
             .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
    }

    // ─── Item cards ───────────────────────────────────────────────────────────

    public void RefreshItems()
    {
        // Clear existing cards
        foreach (Node child in _itemList.GetChildren())
            child.QueueFree();

        if (_showInventory)
            BuildInventoryTab();
        else
            BuildBuyTab();
    }

    private void BuildBuyTab()
    {
        foreach (var (id, def) in ItemRegistry.Instance.Items)
        {
            var capturedId  = id;
            var capturedDef = def;

            bool alreadyOwned = GameState.Instance.Inventory.Contains(capturedId);

            var card = CreateCard(capturedDef, isOwned: alreadyOwned, () =>
            {
                if (!alreadyOwned && GameState.Instance.TryBuyItem(capturedId))
                    GD.Print($"Bought: {capturedDef.DisplayName}");
                // InventoryChanged signal refreshes the UI automatically
            });

            _itemList.AddChild(card);
        }
    }

    private void BuildInventoryTab()
    {
        if (GameState.Instance.Inventory.Count == 0)
        {
            var lbl = new Label();
            lbl.Text = "No items yet.\nBuy something first!";
            lbl.HorizontalAlignment = HorizontalAlignment.Center;
            _itemList.AddChild(lbl);
            return;
        }

        foreach (var itemId in GameState.Instance.Inventory)
        {
            var capturedId = itemId;
            if (!ItemRegistry.Instance.Items.TryGetValue(capturedId, out var def)) continue;
            var capturedDef = def;

            var card = CreateCard(capturedDef, isOwned: true, () =>
            {
                _room?.BeginPlacingItem(capturedId);
                Close();
            });

            _itemList.AddChild(card);
        }
    }

    private Control CreateCard(ItemDefinition def, bool isOwned, Action onPress)
    {
        var card = new VBoxContainer();
        card.CustomMinimumSize = new Vector2(120, 155);

        // Thumbnail
        var thumb = new TextureRect();
        thumb.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        thumb.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        thumb.CustomMinimumSize = new Vector2(110, 80);
        thumb.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (!string.IsNullOrEmpty(def.ThumbnailPath))
        {
            var tex = GD.Load<Texture2D>(def.ThumbnailPath);
            if (tex != null) thumb.Texture = tex;
        }
        card.AddChild(thumb);

        // Item name
        var nameLabel = new Label();
        nameLabel.Text = def.DisplayName;
        nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
        nameLabel.AutowrapMode = TextServer.AutowrapMode.Word;
        card.AddChild(nameLabel);

        // Price / owned badge
        var priceLabel = new Label();
        priceLabel.Text = isOwned ? "✓ OWNED" : $"${def.Price:N0}";
        priceLabel.HorizontalAlignment = HorizontalAlignment.Center;
        card.AddChild(priceLabel);

        // Action button
        var btn = new Button();
        btn.Text = isOwned ? "PLACE" : "BUY";
        btn.Pressed += () => onPress?.Invoke();
        card.AddChild(btn);

        return card;
    }
}
