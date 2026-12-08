import test from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

// ADV 2 (ADV-FR-04, 05): danışman onay sayfasının tarayıcı taşıması.
const source = await readFile(new URL("../../src/Moodle.Web/wwwroot/adv-api.js", import.meta.url), "utf8");
const { send } = await import("data:text/javascript;base64," + Buffer.from(source).toString("base64"));
globalThis.document = { baseURI: "http://localhost/app/" };
globalThis.location = { origin: "http://localhost" };

test("ADV-FR-04 pending list uses the same-origin session without a CSRF fetch", async () => {
    const calls = [];
    globalThis.fetch = async (url, init) => {
        calls.push({ url: url.href, init });
        return { status: 503, text: async () => '{"error":{"code":"auth_not_ready"}}' };
    };
    const response = await send("/app/api/v1/enrollment-requests?status=pending", "GET", null);
    assert.equal(response.status, 503);
    assert.equal(calls.length, 1);
    assert.equal(calls[0].url, "http://localhost/app/api/v1/enrollment-requests?status=pending");
    assert.equal(calls[0].init.credentials, "same-origin");
    assert.equal(calls[0].init.redirect, "error");
    assert.equal(calls[0].init.cache, "no-store");
    assert.deepEqual(calls[0].init.headers, { Accept: "application/json" });
});

test("ADV-FR-05 decision POST sends the antiforgery token and the JSON body", async () => {
    const calls = [];
    globalThis.fetch = async (url, init) => {
        calls.push({ url: url.href, init });
        if (url.pathname === "/app/api/v1/antiforgery") return { status: 200, text: async () => '{"token":"t-1"}' };
        return { status: 200, text: async () => "{}" };
    };
    const body = '{"decision":"reject","reason":"x","version":1}';
    await send("/app/api/v1/enrollment-requests/11/decision", "POST", body);
    assert.equal(calls.length, 2);
    assert.equal(calls[0].url, "http://localhost/app/api/v1/antiforgery");
    assert.equal(calls[0].init.credentials, "same-origin");
    assert.equal(calls[1].init.method, "POST");
    assert.equal(calls[1].init.headers["X-CSRF-TOKEN"], "t-1");
    assert.equal(calls[1].init.headers["Content-Type"], "application/json");
    assert.equal(calls[1].init.headers.Authorization, undefined);
    assert.equal(calls[1].init.body, body);
});

test("ADV-FR-05 decision is not sent when the antiforgery token is unavailable", async () => {
    let decisions = 0;
    globalThis.fetch = async (url) => {
        if (url.pathname.endsWith("/antiforgery")) return { status: 401, text: async () => "{}" };
        decisions++;
        return { status: 200, text: async () => "{}" };
    };
    await assert.rejects(send("/app/api/v1/enrollment-requests/11/decision", "POST", "{}"), /Antiforgery/);
    assert.equal(decisions, 0);
});

test("ADV-NFR-01 transport refuses other routes, methods, queries and origins", async () => {
    globalThis.fetch = async () => { throw new Error("fetch must not be called"); };
    for (const [path, method] of [
        ["/app/api/v1/enrollment-requests?status=pending&advisorId=9", "GET"],
        ["/app/api/v1/enrollment-requests", "GET"],
        ["/app/api/v1/enrollment-requests/11/decision", "GET"],
        ["/app/api/v1/enrollment-requests/11/decision", "DELETE"],
        ["/app/api/v1/courses/7/advising-settings", "DELETE"],
        ["http://evil.example/app/api/v1/enrollment-requests?status=pending", "GET"],
        ["/other/api/v1/enrollment-requests?status=pending", "GET"]
    ]) {
        await assert.rejects(send(path, method, null), /Unsupported ADV request/, `${method} ${path}`);
    }
});

test("ADV management allows only the approved course writes with CSRF and preserves 204", async () => {
    const writes = [];
    globalThis.fetch = async (url, init) => {
        if (url.pathname.endsWith("/antiforgery")) return { status: 200, text: async () => '{"token":"management"}' };
        writes.push({ url, init });
        return { status: init.method === "DELETE" ? 204 : 200, text: async () => "" };
    };
    const base = "/app/api/v1/courses/7";
    await send(base + "/advising-settings", "PUT", '{"maxActiveStudents":null,"requiresAdvisorApproval":true,"version":2}');
    await send(base + "/completions/42", "PUT", '{"completedAt":"2026-12-08T00:05:10Z"}');
    assert.deepEqual(await send(base + "/completions/42", "DELETE", null), { status: 204, body: "" });
    assert.deepEqual(writes.map(call => call.init.method), ["PUT", "PUT", "DELETE"]);
    assert.ok(writes.every(call => call.init.headers["X-CSRF-TOKEN"] === "management"));
    await assert.rejects(send(base + "/completions/42?source=Manual", "DELETE", null), /Unsupported ADV request/);
    await assert.rejects(send(base + "/completions", "PUT", "{}"), /Unsupported ADV request/);
});
