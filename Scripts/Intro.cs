using Godot;
using System.Threading.Tasks;

public partial class Intro : Control
{
	private Label _status;
	private Button _slot1;
	private Button _slot2;
	private Button _slot3;
	private Button _del1;
	private Button _del2;
	private Button _del3;
	private ConfirmationDialog _confirmDelete;
	private int _pendingDeleteSlot;

	public override void _Ready()
	{
		_status = GetNode<Label>("Center/VBox/StatusLabel");
		_slot1 = GetNode<Button>("Center/VBox/SlotRow/Slot1");
		_slot2 = GetNode<Button>("Center/VBox/SlotRow/Slot2");
		_slot3 = GetNode<Button>("Center/VBox/SlotRow/Slot3");
		_del1 = GetNode<Button>("Center/VBox/DeleteRow/Del1");
		_del2 = GetNode<Button>("Center/VBox/DeleteRow/Del2");
		_del3 = GetNode<Button>("Center/VBox/DeleteRow/Del3");
		_confirmDelete = GetNode<ConfirmationDialog>("ConfirmDelete");

		_slot1.Pressed += () => _ = StartSlotAsync(1);
		_slot2.Pressed += () => _ = StartSlotAsync(2);
		_slot3.Pressed += () => _ = StartSlotAsync(3);

		_del1.Pressed += () => PromptDelete(1);
		_del2.Pressed += () => PromptDelete(2);
		_del3.Pressed += () => PromptDelete(3);

		_confirmDelete.Confirmed += OnDeleteConfirmed;
	}

	private void PromptDelete(int slot)
	{
		_pendingDeleteSlot = slot;
		_confirmDelete.DialogText = $"Delete save in slot {slot}? This cannot be undone.";
		_confirmDelete.PopupCentered();
	}

	private async void OnDeleteConfirmed()
	{
		SetBusy(true, "Deleting...");
		bool ok = await SaveApi.DeleteSlotAsync(_pendingDeleteSlot);
		SetBusy(false, ok ? "Save removed." : "Delete failed — see Output log.");
	}

	private void SetBusy(bool busy, string message = "")
	{
		_slot1.Disabled = busy;
		_slot2.Disabled = busy;
		_slot3.Disabled = busy;
		_del1.Disabled = busy;
		_del2.Disabled = busy;
		_del3.Disabled = busy;
		_status.Text = message;
	}

	private async Task StartSlotAsync(int slot)
	{
		SetBusy(true, "Loading...");
		GameState.Instance.ActiveSaveSlot = slot;

		GameSaveData data = await SaveApi.LoadSlotAsync(slot);
		if (data != null)
			GameState.Instance.PendingLoad = data;
		else
		{
			GameState.Instance.PendingLoad = null;
			GameState.Instance.ResetToDefaults();
		}

		SetBusy(false, "");
		GetTree().ChangeSceneToFile("res://Scenes/Main.tscn");
	}
}
