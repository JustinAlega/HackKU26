using Godot;

/// <summary>Modal shown when a weekly Night Card resolves (Rest on day 7, 14, …).</summary>
public partial class NightCardOverlay : CanvasLayer
{
	private Label _titleLabel;
	private Label _bodyLabel;
	private Button _okButton;
	private PanelContainer _panel;

	public override void _Ready()
	{
		_panel = GetNode<PanelContainer>("Center/Panel");
		_titleLabel = GetNode<Label>("Center/Panel/Margin/VBox/TitleLabel");
		_bodyLabel = GetNode<Label>("Center/Panel/Margin/VBox/BodyLabel");
		_okButton = GetNode<Button>("Center/Panel/Margin/VBox/OkButton");
		_okButton.Pressed += OnOkPressed;
		Visible = false;
	}

	public void Present(string title, string body, bool isGood)
	{
		_titleLabel.Text = title;
		_bodyLabel.Text = body;
		_titleLabel.Modulate = isGood ? new Color(0.55f, 0.95f, 0.65f) : new Color(1f, 0.55f, 0.5f);
		Visible = true;
		_okButton.GrabFocus();
	}

	private void OnOkPressed()
	{
		Visible = false;
	}
}
