using Godot;
using System;

public partial class Main : Node2D
{
	private Label _cashLabel;
	private Label _chdLabel;
	private Label _levelLabel;
	private CanvasLayer _viewContainer;
	private Control _workView;
	private Control _shopDrawer;
	private IsometricRoom _room;
	
	private IsometricItem _placementPreview = null;
    private bool _isPlacing = false;
    private double _placementTime = 0;

	public override void _Ready()
	{
		GD.Print("Main Scene Ready");
		// Find UI elements
		_cashLabel = GetNode<Label>("HUD/Header/PillContainer/CashPill/HBox/Amount");
		_chdLabel = GetNode<Label>("HUD/Header/PillContainer/CHDPill/HBox/Amount");
		_levelLabel = GetNode<Label>("HUD/Header/PillContainer/LevelPill/HBox/Label");
		
		_shopDrawer = GetNode<Control>("ShopDrawer");
		_viewContainer = GetNode<CanvasLayer>("Views");
		_workView = GetNode<Control>("Views/WorkView");
		_room = GetNode<IsometricRoom>("IsometricRoom");

		// Connect Bottom Menu buttons
		GetNode<Button>("BottomMenu/Container/Panel/HBox/WorkBtn").Pressed += () => 
		{
			GD.Print("Career Button Clicked");
			ToggleView("work");
		};
		GetNode<Button>("BottomMenu/Container/Panel/HBox/EditBtn").Pressed += () => 
		{
			GD.Print("Edit Button Clicked");
			ToggleEditMode();
			ToggleShop(); 
		};
		GetNode<Button>("BottomMenu/Container/Panel/HBox/MarketBtn").Pressed += () => 
		{
			GD.Print("Market Button Clicked");
			ToggleView("market");
		};

		// Connect Shop items (Passing dimensions: Desk is 2x1)
		GetNode<Button>("ShopDrawer/Panel/VBox/ScrollContainer/ItemList/SampleItem").Pressed += () => StartPlacement("Desk", new Vector2I(2, 1));

		// Listen for game state changes
		GameState.Instance.CashChanged += (amount) => UpdateUI();
		
		UpdateUI();
		InitializeGame();
	}

	private void UpdateUI()
	{
		_cashLabel.Text = $"${GameState.Instance.Cash:N0}";
		_chdLabel.Text = $"{GameState.Instance.MockXRP:N2} CHD";
		_levelLabel.Text = $"LVL {GameState.Instance.Level}";
	}

	private async void InitializeGame()
	{
		if (string.IsNullOrEmpty(GameState.Instance.WalletAddress))
		{
			string address = await XRPLManager.Instance.CreateWallet();
			if (!string.IsNullOrEmpty(address))
			{
				await XRPLManager.Instance.SetupTrustline();
				UpdateUI();
			}
		}
	}

	private void ToggleView(string viewName)
	{
		_viewContainer.Visible = !_viewContainer.Visible;
		_workView.Visible = (_viewContainer.Visible && viewName == "work");
	}

	private void ToggleShop()
	{
		// Use a simple tween for the Tuber Simulator sliding effect
		// If edit mode is ON, slide up. If OFF, slide down.
		var targetY = _room.IsEditMode ? 
						GetViewportRect().Size.Y - 200 : GetViewportRect().Size.Y;
		
		var tween = CreateTween();
		tween.TweenProperty(_shopDrawer, "position:y", targetY, 0.3f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
	}

	private void ToggleEditMode()
	{
		_room.ToggleEditMode();
	}

	private void SpawnInRoom(string itemName)
	{
		_room.SpawnItem(itemName, new Vector2I(4, 4));
	}

    private void StartPlacement(string itemName, Vector2I size)
    {
        if (_isPlacing) return;

        GD.Print($"Starting placement for {itemName}");
        _placementPreview = new IsometricItem();
        _placementPreview.ItemName = itemName;
        _placementPreview.GridSize = size;
        
        // Load correct texture
        if (itemName == "Desk")
            _placementPreview.Texture = GD.Load<Texture2D>("res://Assets/Isometric/isometric_pixel_desk.png");

        _room.AddChild(_placementPreview);
        _placementPreview.SetPreview(true);
        _isPlacing = true;
        _placementTime = 0; // Reset timer
        ToggleShop(); // Close shop to see the grid
    }

    public override void _Process(double delta)
    {
        if (_isPlacing && _placementPreview != null)
        {
            Vector2 mousePos = _room.ToLocal(GetGlobalMousePosition());
            Vector2I gridPos = _room.ScreenToGrid(mousePos);
            
            _placementPreview.Position = _room.GridToScreen(gridPos);
            
            bool canPlace = _room.CanPlaceItem(gridPos, _placementPreview.GridSize);
            _placementPreview.SetPreview(true, canPlace);

            _placementTime += delta;

            // Only allow dropping after a small delay (0.2s) to prevent the shop-click from counting
            if (_placementTime > 0.2 && Input.IsMouseButtonPressed(MouseButton.Left))
            {
                if (canPlace)
                {
                    _room.RemoveChild(_placementPreview);
                    _room.PlaceItem(_placementPreview, gridPos);
                    _placementPreview.SetPreview(false);
                    _placementPreview = null;
                    _isPlacing = false;
                }
            }
        }
    }
}
