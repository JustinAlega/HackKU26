using Godot;
using System;
using System.Threading.Tasks;

public partial class Main : Node2D
{
	private CanvasLayer _viewContainer;
	private WorkView _workView;
	private MarketView _marketView;
	private ShopDrawer _shopDrawer;
	private IsometricRoom _room;
	private NightCardOverlay _nightCard;
	private Button _repayLoanBtn;
	private Button _loanSharkBtn;

	public override void _Ready()
	{
		GD.Print("Main Scene Ready");

		_room = GetNode<IsometricRoom>("IsometricRoom");

		// Running Main directly from the editor skips Intro — default to slot 1 for Save.
		if (GameState.Instance.ActiveSaveSlot is < 1 or > 3)
			GameState.Instance.ActiveSaveSlot = 1;

		_nightCard = GetNode<NightCardOverlay>("NightCardOverlay");
		GameState.Instance.NightCardShown += OnNightCardShown;
		GameState.Instance.LoanSharkShown += OnLoanSharkShown;
		GameState.Instance.LoanDefaulted += OnLoanDefaulted;
		GameState.Instance.CashChanged += OnCashChangedForLoanUi;

		if (GameState.Instance.PendingLoad != null)
		{
			var load = GameState.Instance.PendingLoad;
			GameState.Instance.PendingLoad = null;
			GameState.Instance.ApplySaveData(load);
			_room.LoadFurnitureFromSave(load.Furniture);
			
			// Sync CHD balance from the ledger so it's always accurate on startup
			_ = XRPLManager.Instance.FetchOnChainChdBalance();
		}
		
		GameState.Instance.ChdBalanceChanged += OnChdBalanceChangedForAutoSave;

		_shopDrawer    = GetNode<ShopDrawer>("ShopCanvas/ShopDrawer");
		_viewContainer = GetNode<CanvasLayer>("Views");
		_workView      = GetNode<WorkView>("Views/WorkView");
		_marketView    = GetNode<MarketView>("Views/MarketView");

		// Wire the shop drawer so Place buttons can talk to the room
		_shopDrawer.Initialize(_room);

		_repayLoanBtn = GetNode<Button>("BottomMenu/Container/Panel/HBox/RepayLoanBtn");
		_repayLoanBtn.Pressed += OnRepayLoanPressed;
		_loanSharkBtn = GetNode<Button>("BottomMenu/Container/Panel/HBox/LoanSharkBtn");
		_loanSharkBtn.Pressed += OnLoanSharkPressed;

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
		UpdateLoanBarButtons();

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
				GD.Print("Waiting 5 seconds for faucet funding to settle on ledger...");
				await Task.Delay(5000); // Wait for ledger to close
				GD.Print("Setting up CHD trustline...");
				var trustReceipt = await XRPLManager.Instance.SetupTrustline();
				if (trustReceipt.Status == TxStatus.Validated || trustReceipt.Status == TxStatus.Submitted)
				{
					GD.Print("Trustline established.");
				}
				else
				{
					GD.PrintErr("Failed to setup trustline: " + trustReceipt.FailureReason);
				}

				AutoSave();
			}
		}
	}

	private async void AutoSave()
	{
		int slot = GameState.Instance.ActiveSaveSlot;
		if (slot is >= 1 and <= 3)
		{
			GD.Print("Auto-saving game state to persist wallet and balance...");
			var data = GameState.Instance.BuildSaveData(_room);
			bool ok = await SaveApi.SaveSlotAsync(slot, data);
			if (ok) GD.Print("Auto-save complete.");
			else GD.PrintErr("Auto-save failed.");
		}
	}

	private void OnChdBalanceChangedForAutoSave(float newBalance)
	{
		AutoSave();
	}

	private string _currentView = "";

	private void ToggleView(string viewName)
	{
		if (_viewContainer.Visible && _currentView == viewName)
		{
			// Close if clicking the same tab
			_viewContainer.Visible = false;
			_currentView = "";
			_workView.Close();
			_marketView.Visible = false;
		}
		else
		{
			// Open or switch tab
			_viewContainer.Visible = true;
			_currentView = viewName;
			
			if (viewName == "work")
			{
				_marketView.Visible = false;
				_workView.Open();
			}
			else if (viewName == "market")
			{
				_workView.Close();
				_marketView.Visible = true;
			}
		}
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

	private void OnNightCardShown(string title, string body, bool isGood)
	{
		GetNode<MainHUD>("HUD").RefreshAll();
		// Next frame so the overlay paints above other UI updated this frame.
		GetTree().CreateTimer(0.05f).Timeout += () => _nightCard.Present(title, body, isGood);
	}

	private void OnLoanSharkShown(string title, string body)
	{
		GetNode<MainHUD>("HUD").RefreshAll();
		GetTree().CreateTimer(0.05f).Timeout += () =>
		{
			_nightCard.Present(title, body, false);
			UpdateLoanBarButtons();
		};
	}

	private async void OnLoanDefaulted()
	{
		int slot = GameState.Instance.ActiveSaveSlot;
		GameState.Instance.ResetToDefaults();
		if (slot is >= 1 and <= 3)
			await SaveApi.DeleteSlotAsync(slot);
		GetTree().ChangeSceneToFile("res://Scenes/Intro.tscn");
	}

	private void OnCashChangedForLoanUi(long _)
	{
		UpdateLoanBarButtons();
	}

	private void OnLoanSharkPressed()
	{
		if (!GameState.Instance.TryAcceptLoanSharkOffer()) return;
		GetNode<MainHUD>("HUD").RefreshAll();
		UpdateLoanBarButtons();
	}

	private void OnRepayLoanPressed()
	{
		if (!GameState.Instance.TryRepayLoan()) return;
		GetNode<MainHUD>("HUD").RefreshAll();
		UpdateLoanBarButtons();
	}

	private void UpdateLoanBarButtons()
	{
		var g = GameState.Instance;
		bool debt = g.LoanActive && g.LoanAmount > 0;
		_repayLoanBtn.Visible = debt;
		if (debt)
		{
			_repayLoanBtn.Text = $"Repay ${g.LoanAmount:N0}";
			_repayLoanBtn.Disabled = g.Cash < g.LoanAmount;
		}

		_loanSharkBtn.Visible = g.IsLoanSharkOfferAvailable;
		if (g.IsLoanSharkOfferAvailable)
		{
			long adv = g.LoanSharkOfferAdvance;
			_loanSharkBtn.Text = adv > 0 ? $"Loan shark (+${adv})" : "Loan shark";
		}
	}

	public override void _ExitTree()
	{
		if (GameState.Instance != null)
		{
			GameState.Instance.HomeLevelChanged -= OnHomeLevelChanged;
			GameState.Instance.NightCardShown -= OnNightCardShown;
			GameState.Instance.LoanSharkShown -= OnLoanSharkShown;
			GameState.Instance.LoanDefaulted -= OnLoanDefaulted;
			GameState.Instance.CashChanged -= OnCashChangedForLoanUi;
			GameState.Instance.ChdBalanceChanged -= OnChdBalanceChangedForAutoSave;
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
