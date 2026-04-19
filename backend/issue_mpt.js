const xrpl = require('xrpl');
require('dotenv').config();

async function createIssuance() {
    const client = new xrpl.Client("wss://s.altnet.rippletest.net:51233");
    await client.connect();

    const wallet = xrpl.Wallet.fromSeed(process.env.ISSUER_SEED);
    console.log(`Issuing from: ${wallet.classicAddress}`);

    const metadata = {
        n: "Chad Body Shirt",
        t: "CHAD",
        d: "A rare exclusive body shirt for the HackKU26 Dev Simulator.",
        i: "ipfs://bafybeid...", // Placeholder icon URI
        ac: "gaming",
        in: "HackKU26 Treasury"
    };

    const tx = {
        TransactionType: "MPTokenIssuanceCreate",
        Account: wallet.classicAddress,
        AssetScale: 0,
        MPTokenMetadata: xrpl.encodeMPTokenMetadata(metadata),
        Flags: 0
    };

    console.log("Submitting MPTokenIssuanceCreate transaction...");
    try {
        const response = await client.submitAndWait(tx, { wallet });
        
        if (response.result.meta.TransactionResult !== "tesSUCCESS") {
            console.error("Transaction failed:", response.result.meta.TransactionResult);
            return;
        }

        // Find the MPTokenIssuanceID in metadata
        const affectedNodes = response.result.meta.AffectedNodes;
        let mptId = null;
        for (const node of affectedNodes) {
            if (node.CreatedNode && node.CreatedNode.LedgerEntryType === "MPTokenIssuance") {
                mptId = node.CreatedNode.NewFields.MPTokenIssuanceID;
            } else if (node.ModifiedNode && node.ModifiedNode.LedgerEntryType === "MPTokenIssuance") {
                // Should be CreatedNode for first issuance
            }
        }

        if (mptId) {
            console.log("\n==================================================");
            console.log("SUCCESS! MPT Issuance ID Created:");
            console.log(mptId);
            console.log("==================================================");
            console.log("\nPaste this ID into XRPLManager.cs in the BuyMptItem method.");
        } else {
            console.log("Transaction succeeded but could not find MPTokenIssuanceID in metadata.");
            console.log("Full Meta:", JSON.stringify(response.result.meta, null, 2));
        }
    } catch (err) {
        console.error("Error creating issuance:", err);
    } finally {
        await client.disconnect();
    }
}

createIssuance();
