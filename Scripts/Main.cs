using Godot;
using System;

public partial class Main : Node2D
{
	private CanvasLayer _viewContainer;
	private WorkView _workView;
	private ShopDrawer _shopDrawer;
	private IsometricRoom _room;

	public override void _Ready()
	{
		GD.Print("Main Scene Ready");

		_room = GetNode<IsometricRoom>("IsometricRoom");

		// Running Main directly from the editor skips Intro — default to slot 1 for Save.
		if (GameState.Instance.ActiveSaveSlot is < 1 or > 3)
			GameState.Instance.ActiveSaveSlot = 1;

		if (GameState.Instance.PendingLoad != null)
		{
			var load = GameState.Instance.PendingLoad;
			GameState.Instance.PendingLoad = null;
			GameState.Instance.ApplySaveData(load);
			_room.LoadFurnitureFromSave(load.Furniture);
		}

		_shopDrawer    = GetNode<ShopDrawer>("ShopCanvas/ShopDrawer");
		_viewContainer = GetNode<CanvasLayer>("Views");
		_workView      = GetNode<WorkView>("Views/WorkView");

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

		GetNode<Button>("BottomMenu/Container/Panel/HBox/UpgradeBtn").Pressed += () =>
		{
			GD.Print("Upgrade Button Clicked");
			GameState.Instance.TryUpgradeHome();
		};

		GameState.Instance.HomeLevelChanged += OnHomeLevelChanged;
		UpdateUpgradeBtn();

		GetNode<Button>("BottomMenu/Container/Panel/HBox/RestBtn").Pressed += () =>
		{
			GD.Print("Rest Button Clicked - Ending Day");
			GameState.Instance.EndDay();
		};

		InitializeGame();

		GetNode<MainHUD>("HUD").RefreshAll();
	}

	private async void InitializeGame()
	{
		if (string.IsNullOrEmpty(GameState.Instance.WalletAddress))
		{
			string address = await XRPLManager.Instance.CreateWallet();
			if (!string.IsNullOrEmpty(address))
			{
				// HUD updates itself
			}
		}
	}

	private void ToggleView(string viewName)
	{
		_viewContainer.Visible = !_viewContainer.Visible;
		if (_viewContainer.Visible && viewName == "work")
			_workView.Open();
		else
			_workView.Close();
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

	private void OnHomeLevelChanged(int lvl)
	{
		UpdateUpgradeBtn();
	}

	public override void _ExitTree()
	{
		if (GameState.Instance != null)
		{
			GameState.Instance.HomeLevelChanged -= OnHomeLevelChanged;
		}
	}

	private void UpdateUpgradeBtn()
	{
		var btn = GetNode<Button>("BottomMenu/Container/Panel/HBox/UpgradeBtn");
		int level = GameState.Instance.HomeLevel;
		long cost = GameState.Instance.GetNextUpgradeCost();

		if (level >= 3)
		{
			btn.Visible = false;
		}
		else
		{
			btn.Visible = true;
			string tier = (level == 1) ? "Mid-Chad" : "Chad";
			btn.Text = $"🏠 Upgrade to {tier} (${cost})";
		}
	}
}
