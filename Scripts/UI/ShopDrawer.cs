using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Shop Menu UI — full-screen overlay catalog.
/// Has two tabs: BUY (catalog) and INVENTORY (owned items ready to place).
/// </summary>
public partial class ShopDrawer : Control
{
    private IsometricRoom _room;
    private GridContainer _itemList;
    private Button _buyTabBtn;
    private Button _inventoryTabBtn;
    private Button _closeBtn;
    private bool _showInventory = false;

    public override void _Ready()
    {
        // Hide by default
        Visible = false;

        _itemList       = GetNode<GridContainer>("Panel/Margin/VBox/ScrollContainer/ItemList");
        _buyTabBtn      = GetNode<Button>("Panel/Margin/VBox/TabBar/BuyBtn");
        _inventoryTabBtn = GetNode<Button>("Panel/Margin/VBox/TabBar/InventoryBtn");
        _closeBtn       = GetNode<Button>("Panel/Margin/VBox/Header/CloseBtn");

        _buyTabBtn.Pressed      += () => { _showInventory = false; RefreshItems(); };
        _inventoryTabBtn.Pressed += () => { _showInventory = true;  RefreshItems(); };
        _closeBtn.Pressed       += Close;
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
        Visible = true;
    }

    public void Close()
    {
        Visible = false;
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

            var card = CreateCard(capturedDef, isOwned: alreadyOwned, isBuyTab: true, onPress: () =>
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

            var card = CreateCard(capturedDef, isOwned: true, isBuyTab: false, onPress: () =>
            {
                _room?.BeginPlacingItem(capturedId);
                Close();
            });

            _itemList.AddChild(card);
        }
    }

    private Control CreateCard(ItemDefinition def, bool isOwned, bool isBuyTab, Action onPress)
    {
        var card = new VBoxContainer();
        card.CustomMinimumSize = new Vector2(140, 180);
        card.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        // Background panel for the card
        var cardBg = new PanelContainer();
        cardBg.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        cardBg.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        
        var cardMargin = new MarginContainer();
        cardMargin.AddThemeConstantOverride("margin_left", 8);
        cardMargin.AddThemeConstantOverride("margin_top", 8);
        cardMargin.AddThemeConstantOverride("margin_right", 8);
        cardMargin.AddThemeConstantOverride("margin_bottom", 8);
        
        var innerVBox = new VBoxContainer();
        innerVBox.Alignment = BoxContainer.AlignmentMode.Center;
        cardMargin.AddChild(innerVBox);
        cardBg.AddChild(cardMargin);
        card.AddChild(cardBg);

        // Thumbnail
        var thumb = new TextureRect();
        thumb.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        thumb.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        thumb.CustomMinimumSize = new Vector2(100, 80);
        thumb.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (!string.IsNullOrEmpty(def.ThumbnailPath))
        {
            var tex = GD.Load<Texture2D>(def.ThumbnailPath);
            if (tex != null) thumb.Texture = tex;
        }
        innerVBox.AddChild(thumb);

        // Item name
        var nameLabel = new Label();
        nameLabel.Text = def.DisplayName;
        nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
        nameLabel.AutowrapMode = TextServer.AutowrapMode.Word;
        innerVBox.AddChild(nameLabel);

        // Price / owned badge
        var priceLabel = new Label();
        priceLabel.Text = isOwned ? "✓ OWNED" : $"${def.Price:N0}";
        priceLabel.HorizontalAlignment = HorizontalAlignment.Center;
        if (!isOwned) priceLabel.AddThemeColorOverride("font_color", new Color(0.2f, 0.8f, 0.2f));
        innerVBox.AddChild(priceLabel);

        // Action button
        var btn = new Button();
        if (isBuyTab && isOwned)
        {
            btn.Text = "PURCHASED";
            btn.Disabled = true;
            btn.AddThemeColorOverride("font_disabled_color", new Color(0.2f, 0.8f, 0.2f)); // Green text
        }
        else
        {
            btn.Text = isOwned ? "PLACE" : "BUY";
        }
        btn.Pressed += () => onPress?.Invoke();
        card.AddChild(btn);

        return card;
    }
}
