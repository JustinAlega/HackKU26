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

		// Connect Shop items (New unified system)
		GetNode<Button>("ShopDrawer/Panel/VBox/ScrollContainer/ItemList/SampleItem").Pressed += () => 
		{
			_room.BeginPlacingItem("Desk");
			ToggleShop(); // Close shop to see the grid
		};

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
}
