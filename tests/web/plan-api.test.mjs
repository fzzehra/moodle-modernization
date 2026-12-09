import test from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const source = await readFile(new URL("../../src/Moodle.Web/wwwroot/plan-api.js", import.meta.url), "utf8");
const { send } = await import("data:text/javascript;base64," + Buffer.from(source).toString("base64"));
globalThis.document = { baseURI: "http://localhost/app/" };
globalThis.location = { origin: "http://localhost" };

const route = "/app/api/v1/students/me/plan/alternatives/7";

test("ADV-FR-07 uses a same-origin GET with the current session", async () => {
    const calls = [];
    globalThis.fetch = async (url, init) => {
        calls.push({ url: url.href, init });
        return { status: 200, text: async () => "[]" };
    };
    assert.deepEqual(await send(route, "GET"), { status: 200, body: "[]" });
    assert.equal(calls.length, 1);
    assert.equal(calls[0].url, "http://localhost" + route);
    assert.equal(calls[0].init.method, "GET");
    assert.equal(calls[0].init.credentials, "same-origin");
    assert.equal(calls[0].init.redirect, "error");
    assert.equal(calls[0].init.body, undefined);
});

test("ADV-FR-07 rejects alternative requests outside the PLAN allowlist", async () => {
    globalThis.fetch = async () => { throw new Error("fetch must not be called"); };
    for (const [path, method] of [
        [route, "POST"],
        [route.replace("/me/", "/42/"), "GET"],
        [route.replace(/7$/, "other"), "GET"],
        ["/other" + route, "GET"],
        ["http://example.test" + route, "GET"]
    ]) {
        await assert.rejects(send(path, method), /Unsupported PLAN request/);
    }
});
