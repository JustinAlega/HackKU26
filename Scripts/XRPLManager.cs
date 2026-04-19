using Godot;
using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xrpl.Client;
using Xrpl.Wallet;
using Xrpl.Models.Common;
using Xrpl.Models.Methods;
using Xrpl.Models.Transactions;

// -----------------------------------------------------------------------------------------
// XRPL Economy Architecture (aligned with XRPL Mainnet Amendments):
//
// 1. CHD (On-Chain): Fungible token issued via TrustSet + Payment (standard IOU).
//    Used for salary rewards, premium unlocks, and one-way off-ramp to Cash.
//    Amendment basis: core Payment/TrustSet (enabled since genesis), plus Flow,
//    FlowV2, fix1373, fix1368 for correct pathfinding and precision.
//
// 2. Cash (Off-Chain): Standard gameplay currency for furniture, upgrades, etc.
//    Never touches XRPL. Managed entirely in GameState.
//
// 3. MPTs (On-Chain): Non-liquid entitlements for badges, access passes, milestones.
//    Amendment basis: MPTokensV1 (enabled on Mainnet).
//    NOT part of the CHD <-> Cash conversion path.
//    MPTokensV2 / DynamicMPT are in-development amendments — we use V1 only.
//
// Economy Rule: ONE-WAY only. CHD -> Cash. Players cannot buy CHD with Cash.
// Security Rule: NEVER store Issuer/Treasury secrets in this client.
// -----------------------------------------------------------------------------------------

public partial class XRPLManager : Node
{
	public static XRPLManager Instance { get; private set; }

	// WebSocket URL required by XrplClient (NOT https)
	private const string TestnetWss = "wss://s.altnet.rippletest.net:51233";
	private const string FaucetUrl = "https://faucet.altnet.rippletest.net/accounts";

	private XrplClient _client;
	private static readonly System.Net.Http.HttpClient _http = new System.Net.Http.HttpClient();

	// Cached player wallet — reconstructed from seed as needed
	private XrplWallet _playerWallet;

	public override void _Ready()
	{
		Instance = this;
		_client = new XrplClient(TestnetWss);
		GD.Print("XRPL Manager initialized. Issuer: " + GameState.Instance.IssuerAddress);
	}

	// ─── Helpers ──────────────────────────────────────────────────────────────

	/// <summary>
	/// Reconstruct wallet object from the locally stored seed.
	/// Returns null if no seed is available.
	/// </summary>
	private XrplWallet GetPlayerWallet()
	{
		if (_playerWallet != null) return _playerWallet;
		if (string.IsNullOrEmpty(GameState.Instance.WalletSeed)) return null;
		_playerWallet = XrplWallet.FromSeed(GameState.Instance.WalletSeed);
		return _playerWallet;
	}

	/// <summary>
	/// Ensure the WebSocket connection is open before making any request.
	/// </summary>
	private async Task EnsureConnected()
	{
		if (!_client.IsConnected())
		{
			await _client.Connect();
		}
	}

	// ─── Local Wallet Management ──────────────────────────────────────────────

	/// <summary>
	/// Generate a real XRPL wallet locally (self-custodial).
	/// The seed NEVER leaves the device.
	/// </summary>
	public async Task<string> CreateWallet()
	{
		try
		{
			XrplWallet wallet = XrplWallet.Generate();

			// Store locally — DO NOT transmit seed to any backend.
			GameState.Instance.WalletAddress = wallet.ClassicAddress;
			GameState.Instance.WalletSeed = wallet.Seed;
			_playerWallet = wallet;

			GD.Print($"Wallet generated: {wallet.ClassicAddress}");

			await FundAccount(wallet.ClassicAddress);
			return wallet.ClassicAddress;
		}
		catch (Exception e)
		{
			GD.PrintErr($"Failed to create wallet: {e.Message}");
			return null;
		}
	}

	/// <summary>
	/// Fund a Testnet account via the official XRPL faucet HTTP API.
	/// POST https://faucet.altnet.rippletest.net/accounts
	/// Body: { "destination": "rAddress..." }
	/// </summary>
	private async Task FundAccount(string address)
	{
		GD.Print($"Requesting Testnet XRP for {address}...");

		try
		{
			var body = new StringContent(
				JsonConvert.SerializeObject(new { destination = address }),
				Encoding.UTF8,
                "application/json"
			);

			var response = await _http.PostAsync(FaucetUrl, body);
			string result = await response.Content.ReadAsStringAsync();

			if (response.IsSuccessStatusCode)
			{
				GD.Print($"Faucet funded account. Response: {result.Substring(0, Math.Min(200, result.Length))}");
			}
			else
			{
				GD.PrintErr($"Faucet returned {response.StatusCode}: {result}");
			}
		}
		catch (Exception e)
		{
			GD.PrintErr($"Faucet funding failed: {e.Message}");
		}
	}

	// ─── On-Chain Actions (Signed by Player Wallet) ───────────────────────────

	/// <summary>
	/// TrustSet: Player trusts the Issuer for the CHD token.
	/// This is a standard XRPL TrustSet transaction — no special amendments needed.
	/// The player signs locally with their seed.
	/// </summary>
	public async Task<bool> SetupTrustline()
	{
		var wallet = GetPlayerWallet();
		if (wallet == null) return false;

		GD.Print($"Setting up TrustSet for {GameState.Instance.TokenCode}...");

		try
		{
			await EnsureConnected();

			var trustSetTx = new TrustSet
			{
				Account = wallet.ClassicAddress,
				LimitAmount = new Currency
				{
					CurrencyCode = GameState.Instance.TokenCode,
					Issuer = GameState.Instance.IssuerAddress,
					Value = "1000000000"
				}
			};

			var result = await _client.Submit(trustSetTx, wallet);

			string hash = result?.EngineResult ?? "unknown";
			GD.Print($"TrustSet submitted. Engine result: {hash}");
			return hash == "tesSUCCESS" || hash == "terQUEUED";
		}
		catch (Exception e)
		{
			GD.PrintErr($"TrustSet failed: {e.Message}");
			return false;
		}
	}

	/// <summary>
	/// Payment: Player sends CHD to the Treasury/Issuer address.
	/// Used during CHD -> Cash conversion (player sends CHD on-chain,
	/// backend verifies and credits off-chain Cash).
	/// </summary>
	private async Task<string> TransferChdToTreasury(float amount)
	{
		var wallet = GetPlayerWallet();
		if (wallet == null) return null;

		GD.Print($"Player sending {amount} CHD to Treasury...");

		try
		{
			await EnsureConnected();

			var paymentTx = new Payment
			{
				Account = wallet.ClassicAddress,
				Destination = GameState.Instance.IssuerAddress,
				Amount = new Currency
				{
					CurrencyCode = GameState.Instance.TokenCode,
					Issuer = GameState.Instance.IssuerAddress,
					Value = amount.ToString("G")
				}
			};

			var result = await _client.Submit(paymentTx, wallet);

			string engineResult = result?.EngineResult ?? "unknown";
			string txHash = result?.TxJson?.Hash ?? Guid.NewGuid().ToString("N");

			GD.Print($"Payment submitted. Engine: {engineResult}, Hash: {txHash}");

			if (engineResult == "tesSUCCESS" || engineResult == "terQUEUED")
				return txHash;

			GD.PrintErr($"Payment rejected: {engineResult}");
			return null;
		}
		catch (Exception e)
		{
			GD.PrintErr($"CHD Payment failed: {e.Message}");
			return null;
		}
	}

	/// <summary>
	/// Query the player's CHD balance from the ledger via account_lines.
	/// This reads the trustline balance for the CHD token.
	/// </summary>
	public async Task<float> FetchOnChainChdBalance()
	{
		if (string.IsNullOrEmpty(GameState.Instance.WalletAddress)) return 0f;

		try
		{
			await EnsureConnected();

			var request = new AccountLinesRequest(GameState.Instance.WalletAddress)
			{
				Peer = GameState.Instance.IssuerAddress
			};

			var response = await _client.AccountLines(request);

			foreach (var line in response.TrustLines)
			{
				if (line.Currency == GameState.Instance.TokenCode)
				{
					float balance = float.Parse(line.Balance);
					GD.Print($"On-chain CHD balance: {balance}");
					GameState.Instance.ChdBalance = balance;
					return balance;
				}
			}

			GD.Print("No CHD trustline found on-chain.");
			return 0f;
		}
		catch (Exception e)
		{
			GD.PrintErr($"Failed to fetch CHD balance: {e.Message}");
			return 0f;
		}
	}

	// ─── MPTs (Multi-Purpose Tokens) — Amendment: MPTokensV1 ─────────────────
	//
	// MPTokensV1 is enabled on Mainnet. It adds:
	//   - MPTokenIssuanceCreate, MPTokenIssuanceDestroy
	//   - MPTokenAuthorize, MPTokenIssuanceSet
	//   - MPToken and MPTokenIssuance ledger objects
	//
	// MPTs in our game are NON-LIQUID entitlements (badges, passes).
	// They are NOT convertible to Cash or CHD.
	// Issuance happens server-side; the client only reads them.
	//
	// Note: MPTokensV2 (DEX integration) and DynamicMPT are still in-development
	// amendments and are NOT used here.

	/// <summary>
	/// Fetch MPT entitlements (badges/passes) owned by the player.
	/// Uses account_objects filtered to mptoken type.
	/// </summary>
	public async Task<List<string>> FetchPlayerMPTs()
	{
		var badges = new List<string>();
		if (string.IsNullOrEmpty(GameState.Instance.WalletAddress)) return badges;

		try
		{
			await EnsureConnected();

			// Use a raw request since the C# SDK may not have typed MPT support yet
			var rawRequest = new Dictionary<string, dynamic>
			{
				{ "command", "account_objects" },
				{ "account", GameState.Instance.WalletAddress },
				{ "type", "mptoken" }
			};

			var response = await _client.Request(rawRequest);

			if (response.ContainsKey("account_objects"))
			{
				var objects = response["account_objects"] as JArray;
				if (objects != null)
				{
					foreach (var obj in objects)
					{
						string mptIssuanceId = obj["MPTokenIssuanceID"]?.ToString() ?? "unknown";
						string mptBalance = obj["MPTAmount"]?.ToString() ?? "0";
						badges.Add($"MPT:{mptIssuanceId}:bal={mptBalance}");
					}
				}
			}

			GD.Print($"Fetched {badges.Count} MPTs for player.");
		}
		catch (Exception e)
		{
			// MPTokensV1 may not be enabled on all testnets — graceful fallback
			GD.PrintErr($"MPT fetch failed (expected if testnet lacks MPTokensV1): {e.Message}");
		}

		return badges;
	}

	// ─── Backend API Stubs ────────────────────────────────────────────────────
	//
	// These methods represent the interface between client and backend.
	// The backend holds the Issuer secret and performs privileged operations.
	// In production, these would be HTTP calls to your game server.

	/// <summary>
	/// Request the backend to issue CHD rewards to the player.
	/// Backend validates the game event, then submits a Payment from Issuer -> Player.
	/// </summary>
	public async Task<bool> Backend_RequestChdReward(float amount, string reason)
	{
		GD.Print($"[Backend Stub] Requesting {amount} CHD reward for: {reason}");

		// TODO: Replace with real HTTP POST:
		// POST /api/rewards/chd
		// Body: { "walletAddress": "rXXX...", "amount": 10.0, "reason": "shift_complete" }
		// Response: { "success": true, "txHash": "ABCD..." }
		//
		// Backend flow:
		//   1. Validate the game event (anti-cheat)
		//   2. Sign a Payment tx from Issuer -> Player using Issuer secret
		//   3. Submit to XRPL
		//   4. Return txHash on success

		await Task.Delay(1000); // Simulated network round-trip

		// Optimistic local update — in production, refresh from ledger after
		GameState.Instance.ChdBalance += amount;
		GD.Print($"[Backend Stub] CHD reward credited. New balance: {GameState.Instance.ChdBalance}");
		return true;
	}

	/// <summary>
	/// Get the current CHD -> Cash conversion rate from the backend.
	/// The backend controls the rate to avoid volatile on-chain pricing.
	/// </summary>
	public async Task<float> Backend_GetConversionRate()
	{
		// TODO: Replace with real HTTP GET:
		// GET /api/economy/chd-rate
		// Response: { "chdToCashRate": 100.0 }  (1 CHD = $100 Cash)

		await Task.CompletedTask; // No actual network call in stub
		return 100.0f; // Fixed rate: 1 CHD = 100 Cash for demo clarity
	}

	/// <summary>
	/// Full CHD -> Cash conversion flow:
	///   1. Client fetches rate from backend
	///   2. Player sends CHD on-chain to Treasury via TransferChdToTreasury
	///   3. Client sends txHash to backend for verification
	///   4. Backend verifies tx on ledger, credits off-chain Cash
	///   5. Client updates local state
	/// </summary>
	public async Task<bool> ExecuteChdToCashConversion(float amountChd)
	{
		// Step 1: Get rate
		float rate = await Backend_GetConversionRate();
		long expectedCash = (long)(amountChd * rate);

		GD.Print($"Converting {amountChd} CHD at rate {rate} = ${expectedCash} Cash");

		// Step 2: On-chain transfer (player signs locally)
		string txHash = await TransferChdToTreasury(amountChd);
		if (txHash == null)
		{
			GD.PrintErr("Conversion aborted: on-chain transfer failed.");
			return false;
		}

		// Step 3: Backend confirmation
		GD.Print($"[Backend Stub] Confirming tx {txHash}...");

		// TODO: Replace with real HTTP POST:
		// POST /api/economy/confirm-conversion
		// Body: { "walletAddress": "rXXX...", "txHash": "ABCD...", "amountChd": 1.0 }
		// Response: { "success": true, "cashCredited": 100 }
		//
		// Backend flow:
		//   1. Look up tx on XRPL via `tx` method
		//   2. Verify destination = treasury, amount = expected CHD
		//   3. Credit Cash to player's DB profile
		//   4. Return confirmation

		await Task.Delay(500); // Simulated backend validation

		// Step 4: Update local state
		GameState.Instance.ChdBalance -= amountChd;
		GameState.Instance.AddCash(expectedCash);

		GD.Print($"Conversion complete! -{amountChd} CHD, +${expectedCash} Cash");
		return true;
	}
}
