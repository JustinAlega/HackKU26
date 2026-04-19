import {
	env,
	createExecutionContext,
	waitOnExecutionContext,
	SELF,
} from "cloudflare:test";
import { describe, it, expect } from "vitest";
import { Wallet } from "xrpl";
import worker from "../src/index.js";

function testEnv(overrides = {}) {
	const w = Wallet.generate();
	return {
		WEBHOOK_SECRET: "test-webhook-secret",
		XRPL_SEED: /** @type {string} */ (w.seed),
		XRPL_WS: "wss://s.devnet.rippletest.net:51233",
		...overrides,
	};
}

describe("MPT webhook worker", () => {
	it("GET / returns JSON hint", async () => {
		const request = new Request("http://example.com/");
		const ctx = createExecutionContext();
		const response = await worker.fetch(request, env, ctx);
		await waitOnExecutionContext(ctx);
		expect(response.status).toBe(200);
		const data = await response.json();
		expect(data.ok).toBe(true);
		expect(data.actions).toContain("send_mpt");
	});

	it("POST /webhook without Bearer returns 401", async () => {
		const request = new Request("http://example.com/webhook", {
			method: "POST",
			headers: { "content-type": "application/json" },
			body: JSON.stringify({ action: "send_mpt", mpt_issuance_id: "00000000" }),
		});
		const ctx = createExecutionContext();
		const response = await worker.fetch(request, testEnv(), ctx);
		await waitOnExecutionContext(ctx);
		expect(response.status).toBe(401);
	});

	it("POST /webhook with wrong Bearer returns 401", async () => {
		const request = new Request("http://example.com/webhook", {
			method: "POST",
			headers: {
				"content-type": "application/json",
				Authorization: "Bearer wrong",
			},
			body: JSON.stringify({ action: "send_mpt", mpt_issuance_id: "00000000" }),
		});
		const ctx = createExecutionContext();
		const response = await worker.fetch(request, testEnv(), ctx);
		await waitOnExecutionContext(ctx);
		expect(response.status).toBe(401);
	});

	it("POST /webhook with valid auth but bad send_mpt body returns 400", async () => {
		const e = testEnv();
		const request = new Request("http://example.com/webhook", {
			method: "POST",
			headers: {
				"content-type": "application/json",
				Authorization: `Bearer ${e.WEBHOOK_SECRET}`,
			},
			body: JSON.stringify({
				action: "send_mpt",
				mpt_issuance_id: "000001C1799859C6630000000000000000000000",
			}),
		});
		const ctx = createExecutionContext();
		const response = await worker.fetch(request, e, ctx);
		await waitOnExecutionContext(ctx);
		expect(response.status).toBe(400);
	});

	it("integration: GET / via SELF", async () => {
		const response = await SELF.fetch("http://example.com/");
		expect(response.status).toBe(200);
		const data = await response.json();
		expect(data.ok).toBe(true);
	});
});
