using Godot;
using System;

public partial class Main : Node2D
{
	private Label _cashLabel;
	private Label _chdLabel;
	private Label _levelLabel;
	private CanvasLayer _viewContainer;
	private Control _workView;
	private ShopDrawer _shopDrawer;
	private IsometricRoom _room;

	public override void _Ready()
	{
		GD.Print("Main Scene Ready");

		// UI elements
		_cashLabel  = GetNode<Label>("HUD/Header/PillContainer/CashPill/HBox/Amount");
		_chdLabel   = GetNode<Label>("HUD/Header/PillContainer/CHDPill/HBox/Amount");
		_levelLabel = GetNode<Label>("HUD/Header/PillContainer/LevelPill/HBox/Label");

		_shopDrawer    = GetNode<ShopDrawer>("ShopDrawer");
		_viewContainer = GetNode<CanvasLayer>("Views");
		_workView      = GetNode<Control>("Views/WorkView");
		_room          = GetNode<IsometricRoom>("IsometricRoom");

		// Wire the shop drawer so Place buttons can talk to the room
		_shopDrawer.Initialize(_room);

		// Bottom menu buttons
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

		// Listen for game state changes
		GameState.Instance.CashChanged += (amount) => UpdateUI();

		UpdateUI();
		InitializeGame();
	}

	private void UpdateUI()
	{
		_cashLabel.Text  = $"${GameState.Instance.Cash:N0}";
		_chdLabel.Text   = $"{GameState.Instance.MockXRP:N2} CHD";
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

	/// <summary>
	/// Opens the shop drawer when edit mode is ON, closes it when OFF.
	/// Animation is handled by ShopDrawer itself.
	/// </summary>
	private void ToggleShop()
	{
		if (_room.IsEditMode)
			_shopDrawer.Open();
		else
			_shopDrawer.Close();
	}

	private void ToggleEditMode()
	{
		_room.ToggleEditMode();
	}
}
