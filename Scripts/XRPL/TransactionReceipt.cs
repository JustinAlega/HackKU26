// ═══════════════════════════════════════════════════════════════════════════════
// TransactionReceipt — Structured record of every CHD-related on-chain action.
//
// IMPORTANT DISTINCTION:
//   Submission success (tesSUCCESS from submit) ≠ Validated settlement.
//   A submitted transaction is only "accepted into the candidate set."
//   It is NOT confirmed until it appears in a validated ledger.
//   This receipt tracks the full lifecycle from Created → Validated/Failed.
//
// WHY CHD IS ON-CHAIN:
//   CHD is a real XRPL IOU token issued via TrustSet + Payment.
//   It represents premium value that players can independently verify
//   on the public ledger. Cash is off-chain for speed; MPTs are non-liquid
//   entitlements for badges/passes — neither touches this receipt model.
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using Newtonsoft.Json;

/// <summary>
/// Transaction lifecycle status.
/// Tracks the full journey from creation to validated settlement or failure.
/// </summary>
public enum TxStatus
{
    /// <summary>Receipt created, transaction not yet built.</summary>
    Created,
    /// <summary>Transaction built, about to submit.</summary>
    PendingSubmission,
    /// <summary>Submitted to XRPL node. NOT yet validated on ledger.</summary>
    Submitted,
    /// <summary>Submitted, waiting for validated ledger confirmation.</summary>
    PendingValidation,
    /// <summary>Confirmed in a validated ledger with tesSUCCESS.</summary>
    Validated,
    /// <summary>Transaction failed on-chain or was rejected by the node.</summary>
    Failed,
    /// <summary>Verification timed out — tx may or may not have succeeded.</summary>
    Expired,
    /// <summary>Tx was validated but verification checks failed (wrong destination, amount, etc.).</summary>
    RejectedVerification
}

/// <summary>
/// Type of XRPL transaction this receipt represents.
/// </summary>
public enum TxType
{
    TrustSet,
    ChdPayment,
    ChdReward,
    ChdConversion
}

/// <summary>
/// Structured receipt for any CHD-related on-chain transaction.
/// Captures everything needed for independent verification.
/// </summary>
public class TransactionReceipt
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [JsonProperty("txHash")]
    public string TxHash { get; set; }

    [JsonProperty("txType")]
    public TxType Type { get; set; }

    [JsonProperty("sender")]
    public string SenderAddress { get; set; }

    [JsonProperty("destination")]
    public string DestinationAddress { get; set; }

    [JsonProperty("expectedCurrency")]
    public string ExpectedCurrency { get; set; }

    [JsonProperty("expectedIssuer")]
    public string ExpectedIssuer { get; set; }

    /// <summary>String to preserve XRPL decimal precision.</summary>
    [JsonProperty("expectedAmount")]
    public string ExpectedAmount { get; set; }

    /// <summary>Used for transaction correlation in multi-tx scenarios.</summary>
    [JsonProperty("destinationTag")]
    public uint? DestinationTag { get; set; }

    [JsonProperty("status")]
    public TxStatus Status { get; set; } = TxStatus.Created;

    [JsonProperty("engineResult")]
    public string EngineResult { get; set; }

    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [JsonProperty("submittedAt")]
    public DateTime? SubmittedAt { get; set; }

    [JsonProperty("validatedAt")]
    public DateTime? ValidatedAt { get; set; }

    [JsonProperty("failureReason")]
    public string FailureReason { get; set; }

    // ─── Computed Properties ─────────────────────────────────────────────────

    /// <summary>Direct link to view this transaction on the XRPL explorer.</summary>
    [JsonIgnore]
    public string ExplorerUrl => XrplNetworkConfig.GetExplorerTxUrl(TxHash);

    /// <summary>True only when the tx is confirmed in a validated ledger.</summary>
    [JsonIgnore]
    public bool IsConfirmed => Status == TxStatus.Validated;

    /// <summary>True when the tx has reached a terminal state (no further changes).</summary>
    [JsonIgnore]
    public bool IsTerminal => Status is TxStatus.Validated
                                     or TxStatus.Failed
                                     or TxStatus.Expired
                                     or TxStatus.RejectedVerification;

    // ─── Display Helpers ─────────────────────────────────────────────────────

    public string ToDisplayString()
    {
        string hashShort = string.IsNullOrEmpty(TxHash) ? "pending" : TxHash[..Math.Min(12, TxHash.Length)] + "...";
        return $"[{Type}] {Status} | {ExpectedAmount} {ExpectedCurrency} | tx: {hashShort}";
    }

    public override string ToString() => ToDisplayString();
}
