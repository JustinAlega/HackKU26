using System.Collections.Generic;
using Newtonsoft.Json;

/// <summary>JSON DTO for cloud save slots (backend + client).</summary>
public class GameSaveData
{
	[JsonProperty("format")] public int Format { get; set; } = 1;

	[JsonProperty("cash")] public long Cash { get; set; }
	[JsonProperty("chdBalance")] public float ChdBalance { get; set; }
	[JsonProperty("playerName")] public string PlayerName { get; set; } = "Junior Dev";
	[JsonProperty("level")] public int Level { get; set; } = 1;
	[JsonProperty("homeLevel")] public int HomeLevel { get; set; } = 1;
	[JsonProperty("rewardMultiplier")] public float RewardMultiplier { get; set; } = 1f;

	[JsonProperty("currentDay")] public int CurrentDay { get; set; } = 1;
	[JsonProperty("clockTimeInHours")] public float ClockTimeInHours { get; set; } = 8f;
	[JsonProperty("burnout")] public float Burnout { get; set; }

	[JsonProperty("hasWorkedToday")] public bool HasWorkedToday { get; set; }

	[JsonProperty("certifications")] public List<string> Certifications { get; set; } = new();
	[JsonProperty("inventory")] public List<string> Inventory { get; set; } = new();

	[JsonProperty("walletAddress")] public string WalletAddress { get; set; } = "";
	[JsonProperty("walletSeed")] public string WalletSeed { get; set; } = "";

	/// <summary>Shift target hour (GameState internal). -1 = no active shift.</summary>
	[JsonProperty("shiftEndHour")] public float ShiftEndHour { get; set; } = -1f;
	[JsonProperty("pendingShiftReward")] public long PendingShiftReward { get; set; }

	[JsonProperty("furniture")] public List<FurnitureSaveEntry> Furniture { get; set; } = new();

	[JsonProperty("loanActive")] public bool LoanActive { get; set; }
	[JsonProperty("loanAmount")] public long LoanAmount { get; set; }
	/// <summary>First morning (inclusive) where sleeping past it without repaying triggers default.</summary>
	[JsonProperty("loanDueDay")] public int LoanDueDay { get; set; }
}

public class FurnitureSaveEntry
{
	[JsonProperty("id")] public string Id { get; set; } = "";
	[JsonProperty("x")] public int X { get; set; }
	[JsonProperty("y")] public int Y { get; set; }
	[JsonProperty("rot")] public int Rot { get; set; }
}
