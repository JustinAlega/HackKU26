// ═══════════════════════════════════════════════════════════════════════════════
// ConversionReceipt — Tracks a CHD → Cash conversion from intent to completion.
//
// Economy Rule: ONE-WAY only. CHD → Cash. Players cannot buy CHD with Cash.
//
// Flow:
//   1. Player requests conversion (Requested)
//   2. Client submits Payment: Player → Treasury on-chain (TxSubmitted)
//   3. Backend verifies the tx was validated on the ledger (TxValidated)
//   4. Backend credits off-chain Cash to the player's profile (CashCredited)
//
// Cash is NEVER credited until the on-chain tx is verified in a validated
// ledger. This prevents crediting for failed, replayed, or spoofed transactions.
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using Newtonsoft.Json;

public enum ConversionStatus
{
    Requested,
    TxSubmitted,
    TxValidated,
    CashCredited,
    Failed
}

public class ConversionReceipt
{
    [JsonProperty("conversionId")]
    public string ConversionId { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Reference to the on-chain transaction receipt.</summary>
    [JsonProperty("transactionReceiptId")]
    public string TransactionReceiptId { get; set; }

    [JsonProperty("amountChd")]
    public float AmountChd { get; set; }

    [JsonProperty("conversionRate")]
    public float ConversionRate { get; set; }

    [JsonProperty("expectedCash")]
    public long ExpectedCash { get; set; }

    [JsonProperty("status")]
    public ConversionStatus Status { get; set; } = ConversionStatus.Requested;

    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [JsonProperty("completedAt")]
    public DateTime? CompletedAt { get; set; }

    [JsonProperty("failureReason")]
    public string FailureReason { get; set; }

    public string ToDisplayString()
    {
        return $"[Conversion] {AmountChd} CHD → ${ExpectedCash} Cash | {Status}";
    }
}
