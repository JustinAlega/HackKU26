// ═══════════════════════════════════════════════════════════════════════════════
// HackKU26 Backend — Express + MongoDB + XRPL
//
// This server is the ONLY place that holds the Issuer secret.
// The Godot client NEVER sees private keys for Issuer or Treasury.
//
// Collections:
//   players      — save slots (3 per player)
//   transactions — every CHD-related on-chain action
//   conversions  — CHD → Cash conversion audit trail
// ═══════════════════════════════════════════════════════════════════════════════

require("dotenv").config();
const express = require("express");
const { MongoClient, ServerApiVersion } = require("mongodb");
const xrpl = require("xrpl");
const crypto = require("crypto");

const app = express();
app.use(express.json());

// ─── Config ──────────────────────────────────────────────────────────────────

const PORT = process.env.PORT || 3000;
const MONGO_URI = process.env.MONGO_URI;
const ISSUER_SEED = process.env.ISSUER_SEED || ""; // auto-generate if empty
const API_KEY = process.env.API_KEY || "";

const XRPL_WSS = "wss://s.altnet.rippletest.net:51233";
const FAUCET_URL = "https://faucet.altnet.rippletest.net/accounts";
const TOKEN_CODE = "CHD";
const CHD_TO_CASH_RATE = 3.0; // 1 CHD = $3 Cash

// ─── Global State ────────────────────────────────────────────────────────────

let db; // MongoDB database handle
let xrplClient; // XRPL WebSocket client
let issuerWallet; // xrpl.Wallet — holds the issuer secret server-side

// ─── MongoDB Setup ───────────────────────────────────────────────────────────

async function connectMongo() {
  console.log("Connecting to MongoDB...");
  const client = new MongoClient(MONGO_URI);
  await client.connect();
  await client.db("admin").command({ ping: 1 });
  db = client.db("hackku26");

  // Ensure indexes
  await db.collection("players").createIndex({ playerId: 1 }, { unique: true });
  await db
    .collection("transactions")
    .createIndex({ playerId: 1, createdAt: -1 });
  await db
    .collection("transactions")
    .createIndex({ txHash: 1 }, { sparse: true });
  await db
    .collection("conversions")
    .createIndex({ playerId: 1, createdAt: -1 });

  console.log("MongoDB connected. Database: hackku26");
}

// ─── XRPL Setup ──────────────────────────────────────────────────────────────

async function connectXrpl() {
  console.log("Connecting to XRPL Testnet...");
  xrplClient = new xrpl.Client(XRPL_WSS);
  await xrplClient.connect();
  console.log("XRPL Testnet connected.");

  // Load or generate issuer wallet
  if (ISSUER_SEED) {
    issuerWallet = xrpl.Wallet.fromSeed(ISSUER_SEED);
    console.log(`Issuer loaded from seed: ${issuerWallet.classicAddress}`);
  } else {
    // Auto-generate for hackathon demo — fund via faucet
    issuerWallet = xrpl.Wallet.generate();
    console.log(
      `Issuer generated: ${issuerWallet.classicAddress} (seed: ${issuerWallet.seed})`
    );
    console.log(
      "⚠  Save this seed to ISSUER_SEED in .env to reuse across restarts!"
    );

    // Fund via faucet
    try {
      const resp = await fetch(FAUCET_URL, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ destination: issuerWallet.classicAddress }),
      });
      const data = await resp.json();
      console.log(
        `Faucet funded issuer. Balance: ${data.amount || "check explorer"}`
      );
    } catch (e) {
      console.error("Faucet funding failed:", e.message);
    }
  }
}

// ─── Optional API Key Middleware ──────────────────────────────────────────────

function checkApiKey(req, res, next) {
  if (!API_KEY) return next(); // No key configured = open access
  const provided = req.headers["x-api-key"];
  if (provided === API_KEY) return next();
  return res.status(401).json({ error: "Invalid API key" });
}

// ═══════════════════════════════════════════════════════════════════════════════
// SAVE SLOT ENDPOINTS
// These replace the Python/SQLite backend that SaveApi.cs talks to.
// ═══════════════════════════════════════════════════════════════════════════════

// GET /api/players/:pid/slots/:n — Load a save slot
app.get("/api/players/:pid/slots/:n", checkApiKey, async (req, res) => {
  try {
    const { pid, n } = req.params;
    const slot = parseInt(n);
    if (slot < 1 || slot > 3)
      return res.status(400).json({ error: "Invalid slot" });

    const player = await db
      .collection("players")
      .findOne({ playerId: pid });
    if (!player || !player.slots || !player.slots[`${slot}`]) {
      return res.status(404).json({ error: "No save in slot" });
    }

    res.json(player.slots[`${slot}`]);
  } catch (e) {
    console.error("Load slot error:", e.message);
    res.status(500).json({ error: e.message });
  }
});

// POST /api/players/:pid/slots/:n — Save game data
app.post("/api/players/:pid/slots/:n", checkApiKey, async (req, res) => {
  try {
    const { pid, n } = req.params;
    const slot = parseInt(n);
    if (slot < 1 || slot > 3)
      return res.status(400).json({ error: "Invalid slot" });

    const saveData = req.body;
    saveData._savedAt = new Date().toISOString();

    await db.collection("players").updateOne(
      { playerId: pid },
      {
        $set: {
          [`slots.${slot}`]: saveData,
          updatedAt: new Date(),
        },
        $setOnInsert: {
          playerId: pid,
          createdAt: new Date(),
        },
      },
      { upsert: true }
    );

    res.json({ success: true, slot });
  } catch (e) {
    console.error("Save slot error:", e.message);
    res.status(500).json({ error: e.message });
  }
});

// DELETE /api/players/:pid/slots/:n — Delete a save slot
app.delete("/api/players/:pid/slots/:n", checkApiKey, async (req, res) => {
  try {
    const { pid, n } = req.params;
    const slot = parseInt(n);
    if (slot < 1 || slot > 3)
      return res.status(400).json({ error: "Invalid slot" });

    await db.collection("players").updateOne(
      { playerId: pid },
      { $unset: { [`slots.${slot}`]: "" } }
    );

    res.json({ success: true });
  } catch (e) {
    console.error("Delete slot error:", e.message);
    res.status(500).json({ error: e.message });
  }
});

// ═══════════════════════════════════════════════════════════════════════════════
// XRPL ECONOMY ENDPOINTS
// ═══════════════════════════════════════════════════════════════════════════════

// GET /api/issuer — Returns the issuer address (so client can configure)
app.get("/api/issuer", (req, res) => {
  res.json({
    issuerAddress: issuerWallet.classicAddress,
    tokenCode: TOKEN_CODE,
    network: "testnet",
  });
});

// ─── CHD Reward Issuance ─────────────────────────────────────────────────────
//
// POST /api/rewards/chd
// Body: { "walletAddress": "rXXX...", "amount": 500.0, "reason": "shift_complete", "playerId": "guid" }
// Response: { "success": true, "txHash": "ABCD...", "receiptId": "..." }
//
// This is the ONLY way CHD enters the economy.
// The issuer signs a Payment: Issuer → Player for the requested CHD amount.
// The player must have a TrustSet for CHD/Issuer already in place.
//
// IMPORTANT: submission success (tesSUCCESS from submit) is NOT the same as
// validated settlement. submitAndWait waits for the tx to be included in a
// validated ledger, which is the real confirmation.
// ─────────────────────────────────────────────────────────────────────────────

app.post("/api/rewards/chd", checkApiKey, async (req, res) => {
  const { walletAddress, amount, reason, playerId } = req.body;

  if (!walletAddress || !amount || amount <= 0) {
    return res.status(400).json({ error: "Missing walletAddress or amount" });
  }

  // Create transaction receipt in DB first (status: Created)
  const receiptId = crypto.randomUUID();
  const receipt = {
    receiptId,
    playerId: playerId || "unknown",
    txHash: null,
    txType: "ChdReward",
    sender: issuerWallet.classicAddress,
    destination: walletAddress,
    currency: TOKEN_CODE,
    issuer: issuerWallet.classicAddress,
    amount: amount.toString(),
    reason: reason || "unknown",
    status: "Created",
    engineResult: null,
    createdAt: new Date(),
    submittedAt: null,
    validatedAt: null,
    failureReason: null,
  };

  await db.collection("transactions").insertOne(receipt);

  try {
    // Build Payment: Issuer → Player
    const payment = {
      TransactionType: "Payment",
      Account: issuerWallet.classicAddress,
      Destination: walletAddress,
      Amount: {
        currency: TOKEN_CODE,
        issuer: issuerWallet.classicAddress,
        value: amount.toString(),
      },
    };

    // Update status to PendingSubmission
    await db
      .collection("transactions")
      .updateOne(
        { receiptId },
        { $set: { status: "PendingSubmission", submittedAt: new Date() } }
      );

    // submitAndWait: autofills sequence/fee, signs, submits, and waits for
    // the transaction to appear in a VALIDATED ledger. This is critical —
    // a mere submit() only confirms acceptance into the candidate set,
    // not inclusion in the validated ledger.
    const result = await xrplClient.submitAndWait(payment, {
      wallet: issuerWallet,
    });

    const txHash = result.result.hash;
    const engineResult =
      result.result.meta?.TransactionResult || "unknown";
    const validated = result.result.validated === true;

    if (validated && engineResult === "tesSUCCESS") {
      await db.collection("transactions").updateOne(
        { receiptId },
        {
          $set: {
            txHash,
            engineResult,
            status: "Validated",
            validatedAt: new Date(),
          },
        }
      );

      console.log(
        `CHD reward: ${amount} CHD → ${walletAddress} | tx: ${txHash}`
      );
      return res.json({ success: true, txHash, receiptId, validated: true });
    } else {
      await db.collection("transactions").updateOne(
        { receiptId },
        {
          $set: {
            txHash,
            engineResult,
            status: "Failed",
            failureReason: `Engine: ${engineResult}, validated: ${validated}`,
          },
        }
      );

      return res.status(500).json({
        success: false,
        txHash,
        engineResult,
        receiptId,
        error: "Transaction not validated",
      });
    }
  } catch (e) {
    console.error("CHD reward failed:", e.message);
    await db.collection("transactions").updateOne(
      { receiptId },
      {
        $set: {
          status: "Failed",
          failureReason: e.message,
        },
      }
    );

    return res.status(500).json({ success: false, error: e.message, receiptId });
  }
});

// ─── Conversion Rate ─────────────────────────────────────────────────────────

// GET /api/economy/chd-rate
app.get("/api/economy/chd-rate", (req, res) => {
  res.json({ chdToCashRate: CHD_TO_CASH_RATE });
});

// ─── CHD → Cash Conversion Confirmation ──────────────────────────────────────
//
// POST /api/economy/confirm-conversion
// Body: { "walletAddress": "rXXX...", "txHash": "ABCD...", "amountChd": 5.0,
//         "playerId": "guid", "destinationTag": 12345 }
//
// Verification checks (ALL must pass before crediting cash):
//   1. Transaction exists on ledger
//   2. validated == true (included in a validated ledger)
//   3. TransactionResult == "tesSUCCESS"
//   4. Destination matches treasury/issuer address
//   5. Amount.currency == CHD
//   6. Amount.issuer == our issuer address
//   7. Amount.value matches expected amount
//   8. DestinationTag matches if provided
//
// Only after ALL checks pass does the backend credit off-chain Cash.
// ─────────────────────────────────────────────────────────────────────────────

app.post("/api/economy/confirm-conversion", checkApiKey, async (req, res) => {
  const { walletAddress, txHash, amountChd, playerId, destinationTag } =
    req.body;

  if (!txHash || !amountChd || amountChd <= 0) {
    return res.status(400).json({ error: "Missing txHash or amountChd" });
  }

  const conversionId = crypto.randomUUID();
  const expectedCash = Math.floor(amountChd * CHD_TO_CASH_RATE);

  // Create conversion record
  const conversion = {
    conversionId,
    playerId: playerId || "unknown",
    txHash,
    amountChd,
    rate: CHD_TO_CASH_RATE,
    expectedCash,
    status: "TxSubmitted",
    createdAt: new Date(),
    completedAt: null,
    failureReason: null,
  };

  await db.collection("conversions").insertOne(conversion);

  try {
    // Look up the transaction on the XRPL ledger via account_tx
    const txResponse = await xrplClient.request({
      command: "account_tx",
      account: issuerWallet.classicAddress,
      limit: 20,
    });

    const upperHash = txHash ? txHash.toUpperCase() : "";
    const found = txResponse.result.transactions.find((t) => {
      const txData = t.tx || t.tx_json || Object.assign({}, t);
      const h = txData.hash;
      
      const matchHash = h && upperHash && h.toUpperCase() === upperHash;
      const matchTag = destinationTag && 
                       txData.DestinationTag === destinationTag && 
                       txData.Account === walletAddress;

      return matchHash || matchTag;
    });

    if (!found) {
      await failConversion(conversionId, "Transaction not found on ledger (might be too old or invalid)");
      return res.status(400).json({
        success: false,
        error: "Transaction not found on ledger",
        conversionId,
      });
    }

    const tx = found.tx || found.tx_json || Object.assign({}, found);
    tx.meta = found.meta;
    tx.validated = found.validated;

    // ── Verification Step 1: Is the tx validated? ──
    if (!tx.validated) {
      await failConversion(conversionId, "Transaction not yet validated");
      return res.status(400).json({
        success: false,
        error: "Transaction not validated on ledger",
        conversionId,
      });
    }

    // ── Verification Step 2: Did it succeed? ──
    const txResult =
      tx.meta?.TransactionResult || tx.meta?.transactionResult;
    if (txResult !== "tesSUCCESS") {
      await failConversion(conversionId, `TransactionResult: ${txResult}`);
      return res.status(400).json({
        success: false,
        error: `Transaction failed: ${txResult}`,
        conversionId,
      });
    }

    // ── Verification Step 3: Destination matches treasury ──
    if (tx.Destination !== issuerWallet.classicAddress) {
      await failConversion(
        conversionId,
        `Destination mismatch: expected ${issuerWallet.classicAddress}, got ${tx.Destination}`
      );
      return res.status(400).json({
        success: false,
        error: "Destination does not match treasury",
        conversionId,
      });
    }

    // ── Verification Step 4: Currency and issuer match ──
    const amt = tx.Amount || tx.DeliverMax;
    if (!amt) {
      await failConversion(conversionId, "Missing Amount or DeliverMax in transaction");
      return res.status(400).json({
        success: false,
        error: "Invalid transaction format",
        conversionId,
      });
    }

    if (typeof amt === "string") {
      // XRP drops — not a CHD payment
      await failConversion(conversionId, "Payment is XRP, not CHD");
      return res.status(400).json({
        success: false,
        error: "Expected CHD payment, got XRP",
        conversionId,
      });
    }

    if (amt.currency !== TOKEN_CODE) {
      await failConversion(
        conversionId,
        `Currency mismatch: expected ${TOKEN_CODE}, got ${amt.currency}`
      );
      return res.status(400).json({
        success: false,
        error: "Currency mismatch",
        conversionId,
      });
    }

    if (amt.issuer !== issuerWallet.classicAddress) {
      await failConversion(
        conversionId,
        `Issuer mismatch: expected ${issuerWallet.classicAddress}, got ${amt.issuer}`
      );
      return res.status(400).json({
        success: false,
        error: "Issuer mismatch",
        conversionId,
      });
    }

    // ── Verification Step 5: Amount matches ──
    const onChainAmount = parseFloat(amt.value);
    if (Math.abs(onChainAmount - amountChd) > 0.000001) {
      await failConversion(
        conversionId,
        `Amount mismatch: expected ${amountChd}, got ${onChainAmount}`
      );
      return res.status(400).json({
        success: false,
        error: "Amount mismatch",
        conversionId,
      });
    }

    // ── Verification Step 6: DestinationTag matches (if used) ──
    if (
      destinationTag !== undefined &&
      destinationTag !== null &&
      tx.DestinationTag !== destinationTag
    ) {
      await failConversion(
        conversionId,
        `DestinationTag mismatch: expected ${destinationTag}, got ${tx.DestinationTag}`
      );
      return res.status(400).json({
        success: false,
        error: "DestinationTag mismatch",
        conversionId,
      });
    }

    // ── All checks passed — credit cash ──
    await db.collection("conversions").updateOne(
      { conversionId },
      {
        $set: {
          status: "CashCredited",
          completedAt: new Date(),
        },
      }
    );

    // Also create a transaction receipt for audit
    await db.collection("transactions").insertOne({
      receiptId: crypto.randomUUID(),
      playerId: playerId || "unknown",
      txHash,
      txType: "ChdConversion",
      sender: walletAddress || tx.Account,
      destination: issuerWallet.classicAddress,
      currency: TOKEN_CODE,
      issuer: issuerWallet.classicAddress,
      amount: amountChd.toString(),
      destinationTag: tx.DestinationTag || null,
      status: "Validated",
      engineResult: txResult,
      createdAt: new Date(),
      validatedAt: new Date(),
      failureReason: null,
    });

    console.log(
      `Conversion confirmed: ${amountChd} CHD → $${expectedCash} Cash | tx: ${txHash}`
    );
    return res.json({
      success: true,
      cashCredited: expectedCash,
      conversionId,
      validated: true,
    });
  } catch (e) {
    console.error("Conversion verification failed:", e.message);
    await failConversion(conversionId, e.message);
    return res.status(500).json({
      success: false,
      error: e.message,
      conversionId,
    });
  }
});

async function failConversion(conversionId, reason) {
  await db.collection("conversions").updateOne(
    { conversionId },
    { $set: { status: "Failed", failureReason: reason } }
  );
}

// ─── Transaction History ─────────────────────────────────────────────────────

// GET /api/transactions/:pid — Get recent transactions for a player
app.get("/api/transactions/:pid", checkApiKey, async (req, res) => {
  try {
    const { pid } = req.params;
    const limit = Math.min(parseInt(req.query.limit) || 50, 100);

    const txns = await db
      .collection("transactions")
      .find({ playerId: pid })
      .sort({ createdAt: -1 })
      .limit(limit)
      .toArray();

    res.json({ transactions: txns });
  } catch (e) {
    console.error("Fetch tx history error:", e.message);
    res.status(500).json({ error: e.message });
  }
});

// GET /api/conversions/:pid — Get conversion history for a player
app.get("/api/conversions/:pid", checkApiKey, async (req, res) => {
  try {
    const { pid } = req.params;
    const convs = await db
      .collection("conversions")
      .find({ playerId: pid })
      .sort({ createdAt: -1 })
      .limit(50)
      .toArray();

    res.json({ conversions: convs });
  } catch (e) {
    console.error("Fetch conversions error:", e.message);
    res.status(500).json({ error: e.message });
  }
});

// ─── MPT Authorize Endpoint (Hackathon workaround) ─────────
// The Godot C# XRPL SDK is slightly outdated and cannot sign MPTokenAuthorize.
// For the hackathon, we pass the local seed here so the backend xrpl.js can do it.
app.post("/api/mpt/authorize", async (req, res) => {
  const { walletSeed, mptIssuanceId } = req.body;
  
  if (!walletSeed || !mptIssuanceId) {
    return res.status(400).json({ success: false, error: "Missing seed or mptIssuanceId" });
  }

  try {
    const playerWallet = xrpl.Wallet.fromSeed(walletSeed);
    
    const tx = {
      TransactionType: "MPTokenAuthorize",
      Account: playerWallet.classicAddress,
      MPTokenIssuanceID: mptIssuanceId
    };

    const response = await xrplClient.submitAndWait(tx, { wallet: playerWallet });

    if (response.result.meta.TransactionResult === "tesSUCCESS" || 
        response.result.meta.TransactionResult === "tecMPTokenExists") {
      return res.json({ success: true });
    } else {
      return res.status(400).json({ success: false, error: response.result.meta.TransactionResult });
    }
  } catch (err) {
    console.error("MPTokenAuthorize error:", err);
    return res.status(500).json({ success: false, error: err.message });
  }
});

// ─── Health Check ────────────────────────────────────────────────────────────

app.get("/api/health", (req, res) => {
  res.json({
    status: "ok",
    mongo: !!db,
    xrpl: xrplClient?.isConnected() || false,
    issuer: issuerWallet?.classicAddress || null,
  });
});

// ═══════════════════════════════════════════════════════════════════════════════
// STARTUP
// ═══════════════════════════════════════════════════════════════════════════════

async function start() {
  try {
    await connectMongo();
    await connectXrpl();

    app.listen(PORT, () => {
      console.log(`\n🚀 HackKU26 Backend running on http://localhost:${PORT}`);
      console.log(`   Issuer: ${issuerWallet.classicAddress}`);
      console.log(`   Token:  ${TOKEN_CODE}`);
      console.log(`   Rate:   1 CHD = $${CHD_TO_CASH_RATE} Cash`);
      console.log(`   Explorer: https://testnet.xrpl.org/accounts/${issuerWallet.classicAddress}\n`);
    });
  } catch (e) {
    console.error("Startup failed:", e);
    process.exit(1);
  }
}

start();
