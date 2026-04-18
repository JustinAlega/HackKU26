using Godot;
using System;

public partial class Main : Control
{
	private Label _cashLabel;
	private Label _chdLabel;
	private Label _levelLabel;
	private Control _viewContainer;
	private Control _workView;
	private Control _shopDrawer;

	public override void _Ready()
	{
		// Find UI elements in the new HUD structure
		_cashLabel = GetNode<Label>("HUD/Header/PillContainer/CashPill/HBox/Amount");
		_chdLabel = GetNode<Label>("HUD/Header/PillContainer/CHDPill/HBox/Amount");
		_levelLabel = GetNode<Label>("HUD/Header/PillContainer/LevelPill/HBox/Label");
		
		_shopDrawer = GetNode<Control>("ShopDrawer");
		_viewContainer = GetNode<Control>("Views");
		_workView = GetNode<Control>("Views/WorkView");

		// Connect buttons
		GetNode<Button>("Navigation/HBox/WorkBtn").Pressed += () => ToggleView("work");
		GetNode<Button>("Navigation/HBox/ShopBtn").Pressed += ToggleShop;
		
		// Connect Shop items to spawning
		GetNode<Button>("ShopDrawer/Panel/VBox/ScrollContainer/ItemList/SampleItem").Pressed += () => SpawnInRoom("Desk");

		// Listen for game state changes
		GameState.Instance.CashChanged += OnCashChanged;
		
		UpdateUI();
		InitializeGame();
	}

	private void OnCashChanged(long newAmount)
	{
		UpdateUI();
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
		var targetY = _shopDrawer.Position.Y > (GetViewportRect().Size.Y - 100) ? 
						GetViewportRect().Size.Y - 200 : GetViewportRect().Size.Y;
		
		var tween = CreateTween();
		tween.TweenProperty(_shopDrawer, "position:y", targetY, 0.3f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
	}

	private void SpawnInRoom(string itemName)
	{
		GD.Print($"Buying {itemName}...");
		GetNode<IsometricRoom>("IsometricRoom").SpawnItem(itemName, new Vector2I(4, 4));
		ToggleShop(); // Close drawer after purchase
	}
}
