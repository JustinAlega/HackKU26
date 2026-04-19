/**
 * Webhook-gated XRPL MPT signing (Cloudflare Worker).
 *
 * Secrets (set in Cloudflare or .dev.vars — never commit real values):
 *   XRPL_SEED       — family seed (s...) of the signing account
 *   WEBHOOK_SECRET  — shared secret; caller must send Authorization: Bearer <WEBHOOK_SECRET>
 *
 * Public var (wrangler.jsonc): XRPL_WS — rippled WebSocket URL (Testnet, same family as backend XRPL_WSS).
 *
 * MPT tx shapes match XRPL docs:
 * https://xrpl.org/docs/tutorials/tokens/mpts/sending-mpts-in-javascript
 */

import { Client, Wallet } from "xrpl";

/** @param {unknown} body @param {number} status */
function json(body, status = 200) {
	return new Response(JSON.stringify(body), {
		status,
		headers: { "content-type": "application/json; charset=utf-8" },
	});
}

/** @param {string} a @param {string} b */
function timingSafeEqual(a, b) {
	if (a.length !== b.length) return false;
	let out = 0;
	for (let i = 0; i < a.length; i++) out |= a.charCodeAt(i) ^ b.charCodeAt(i);
	return out === 0;
}

/** @param {string | undefined} r */
function looksLikeClassicAddress(r) {
	return typeof r === "string" && r.startsWith("r") && r.length >= 25 && r.length <= 35;
}

/** @param {string} s */
function escapeHtml(s) {
	return s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
}

export default {
	/**
	 * @param {Request} request
	 * @param {{ XRPL_SEED?: string; WEBHOOK_SECRET?: string; XRPL_WS?: string }} env
	 * @param {ExecutionContext} _ctx
	 */
	async fetch(request, env, _ctx) {
		const url = new URL(request.url);

		if (request.method === "GET" && (url.pathname === "/" || url.pathname === "")) {
			const accept = request.headers.get("Accept") ?? "";
			if (accept.includes("text/html")) {
				const payload = {
					ok: true,
					hint: "POST /webhook with Authorization: Bearer <WEBHOOK_SECRET> and JSON body.",
					actions: ["send_mpt", "authorize_mpt"],
				};
				const jsonBlock = escapeHtml(JSON.stringify(payload, null, 2));
				const html = `<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>hackkupgp Worker</title>
  <style>
    body { font-family: system-ui, sans-serif; max-width: 40rem; margin: 2rem auto; padding: 0 1rem; line-height: 1.5; }
    code { background: #eee; padding: 0.1em 0.35em; border-radius: 4px; }
    pre { background: #111; color: #eee; padding: 1rem; overflow: auto; border-radius: 8px; font-size: 0.85rem; }
  </style>
</head>
<body>
  <h1>hackkupgp is running</h1>
  <p>This is a <strong>Cloudflare Worker</strong> (API), not a full app UI. Browsers get this page; scripts and <code>curl</code> still get JSON from <code>GET /</code> when they do not ask for HTML.</p>
  <p>Signing happens on <code>POST /webhook</code> with <code>Authorization: Bearer &lt;WEBHOOK_SECRET&gt;</code> and JSON (<code>send_mpt</code> / <code>authorize_mpt</code>).</p>
  <p><a href="https://xrpl.org/docs/tutorials/tokens/mpts/sending-mpts-in-javascript">XRPL MPT docs</a></p>
  <pre>${jsonBlock}</pre>
</body>
</html>`;
				return new Response(html, {
					headers: { "content-type": "text/html; charset=utf-8" },
				});
			}
			return json({
				ok: true,
				hint: "POST /webhook with Authorization: Bearer <WEBHOOK_SECRET> and JSON body.",
				actions: ["send_mpt", "authorize_mpt"],
				docs: "https://xrpl.org/docs/tutorials/tokens/mpts/sending-mpts-in-javascript",
			});
		}

		if (url.pathname !== "/webhook" || request.method !== "POST") {
			return json({ error: "not_found" }, 404);
		}

		const expectedSecret = env.WEBHOOK_SECRET;
		const xrplSeed = env.XRPL_SEED;
		if (!expectedSecret || !xrplSeed) {
			return json(
				{
					error: "missing_secrets",
					detail: "Configure XRPL_SEED and WEBHOOK_SECRET (wrangler secret put, or .dev.vars for local).",
				},
				500,
			);
		}

		const auth = request.headers.get("Authorization") ?? "";
		const prefix = "Bearer ";
		if (!auth.startsWith(prefix)) {
			return json({ error: "unauthorized" }, 401);
		}
		const token = auth.slice(prefix.length);
		if (!timingSafeEqual(token, expectedSecret)) {
			return json({ error: "unauthorized" }, 401);
		}

		let body;
		try {
			body = await request.json();
		} catch {
			return json({ error: "invalid_json" }, 400);
		}

		const action = body?.action;
		const mptId = body?.mpt_issuance_id ?? body?.mptIssuanceID;
		if (typeof action !== "string" || typeof mptId !== "string" || !mptId) {
			return json(
				{ error: "invalid_body", need: ["action", "mpt_issuance_id (or mptIssuanceID)"] },
				400,
			);
		}

		if (action === "send_mpt") {
			const destination = body.destination;
			const value =
				body.value != null
					? String(body.value)
					: body.amount != null
						? String(body.amount)
						: null;
			if (!looksLikeClassicAddress(destination) || !value) {
				return json(
					{
						error: "send_mpt_requires_destination_and_value",
						hint: "destination must be a classic r-address; value is MPT quantity string.",
					},
					400,
				);
			}

			const wss = env.XRPL_WS || "wss://s.altnet.rippletest.net:51233";
			const wallet = Wallet.fromSeed(xrplSeed);
			const client = new Client(wss);
			await client.connect();
			try {
				const send_mpt_tx = {
					TransactionType: "Payment",
					Account: wallet.address,
					Amount: {
						mpt_issuance_id: mptId,
						value,
					},
					Destination: destination,
				};
				const prepared = await client.autofill(send_mpt_tx);
				const signed = wallet.sign(prepared);
				const pay_result = await client.submitAndWait(signed.tx_blob);
				return json({ ok: true, action, result: pay_result.result });
			} catch (e) {
				return json({ ok: false, error: String(e?.message ?? e) }, 500);
			} finally {
				await client.disconnect();
			}
		}

		if (action === "authorize_mpt") {
			const wss = env.XRPL_WS || "wss://s.altnet.rippletest.net:51233";
			const wallet = Wallet.fromSeed(xrplSeed);
			const client = new Client(wss);
			await client.connect();
			try {
				const auth_mpt_tx = {
					TransactionType: "MPTokenAuthorize",
					Account: wallet.address,
					MPTokenIssuanceID: mptId,
				};
				const prepared = await client.autofill(auth_mpt_tx);
				const signed = wallet.sign(prepared);
				const auth_result = await client.submitAndWait(signed.tx_blob);
				return json({ ok: true, action, result: auth_result.result });
			} catch (e) {
				return json({ ok: false, error: String(e?.message ?? e) }, 500);
			} finally {
				await client.disconnect();
			}
		}

		return json({ error: "unknown_action", allowed: ["send_mpt", "authorize_mpt"] }, 400);
	},
};
