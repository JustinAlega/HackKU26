// ═══════════════════════════════════════════════════════════════════════════════
// XrplNetworkConfig — Centralized XRPL network configuration.
//
// All network-specific values (endpoints, explorer URLs, issuer address) live
// here. No other file should hardcode these values.
//
// The IssuerAddress is fetched from the backend on startup via GET /api/issuer.
// Until then, a fallback address is used (from the last known good value).
// ═══════════════════════════════════════════════════════════════════════════════

using System;

public static class XrplNetworkConfig
{
    public enum NetworkType { Testnet, Mainnet, MockLocal }

    // ─── Active Network ──────────────────────────────────────────────────────
    public static NetworkType ActiveNetwork { get; set; } = NetworkType.Testnet;

    /// <summary>
    /// When true, all on-chain calls return fake success and skip XRPL entirely.
    /// Useful for offline demos or when the testnet is down.
    /// </summary>
    public static bool IsMockMode { get; set; } = false;

    // ─── Endpoints ───────────────────────────────────────────────────────────

    public static string WssEndpoint => ActiveNetwork switch
    {
        NetworkType.Testnet => "wss://s.altnet.rippletest.net:51233",
        NetworkType.Mainnet => "wss://xrplcluster.com",
        _ => ""
    };

    public static string FaucetUrl => ActiveNetwork switch
    {
        NetworkType.Testnet => "https://faucet.altnet.rippletest.net/accounts",
        _ => ""
    };

    // ─── Explorer URLs ───────────────────────────────────────────────────────
    // Centralized so explorer links are never hardcoded in multiple places.

    private static string ExplorerBase => ActiveNetwork switch
    {
        NetworkType.Testnet => "https://testnet.xrpl.org",
        NetworkType.Mainnet => "https://livenet.xrpl.org",
        _ => ""
    };

    public static string GetExplorerTxUrl(string txHash)
        => string.IsNullOrEmpty(txHash) ? "" : $"{ExplorerBase}/transactions/{txHash}";

    public static string GetExplorerAccountUrl(string address)
        => string.IsNullOrEmpty(address) ? "" : $"{ExplorerBase}/accounts/{address}";

    // ─── Token Configuration ─────────────────────────────────────────────────
    // These are updated from the backend's GET /api/issuer response.

    public static string TokenCode { get; set; } = "CHD";

    /// <summary>
    /// The on-chain issuer address for CHD. Updated from backend on startup.
    /// Fallback value is the last known testnet issuer.
    /// </summary>
    public static string IssuerAddress { get; set; } = "rPYStZ2X8kixHAXeCoaf9QkS5xXT8ExfV1";

    /// <summary>
    /// The treasury address that receives CHD during conversion.
    /// For this game, treasury == issuer. In production these could differ.
    /// </summary>
    public static string TreasuryAddress => IssuerAddress;

    // ─── Backend ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Base URL for the XRPL Node.js backend API. Read from HACKKU_XRPL_API env var.
    /// Falls back to localhost:3000 for local dev.
    /// </summary>
    public static string BackendBaseUrl
    {
        get
        {
            string env = Godot.OS.GetEnvironment("HACKKU_XRPL_API")?.Trim().TrimEnd('/');
            return string.IsNullOrEmpty(env) ? "http://127.0.0.1:3000" : env;
        }
    }
}
