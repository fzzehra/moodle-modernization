import test from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

// YZ destekli (Claude Code). ADV 1 ön koşul yönetimi arayüzü (ADV-FR-01, K9/K9b): adv-api.js taşımasının ön koşul yolları.
const source = await readFile(new URL("../../src/Moodle.Web/wwwroot/adv-api.js", import.meta.url), "utf8");
const { send } = await import("data:text/javascript;base64," + Buffer.from(source).toString("base64"));
globalThis.document = { baseURI: "http://localhost/app/" };
globalThis.location = { origin: "http://localhost" };

const base = "/app/api/v1/courses/7/prerequisites";

test("ADV-FR-01 prerequisite list is a same-origin GET without a CSRF fetch", async () => {
    const calls = [];
    globalThis.fetch = async (url, init) => {
        calls.push({ url: url.href, init });
        return { status: 200, text: async () => "[]" };
    };
    assert.deepEqual(await send(base, "GET", null), { status: 200, body: "[]" });
    assert.equal(calls.length, 1);
    assert.equal(calls[0].url, "http://localhost/app/api/v1/courses/7/prerequisites");
    assert.equal(calls[0].init.credentials, "same-origin");
    assert.equal(calls[0].init.redirect, "error");
    assert.deepEqual(calls[0].init.headers, { Accept: "application/json" });
});

test("ADV-FR-01 prerequisite writes send the antiforgery token; DELETE carries only the version and keeps 204", async () => {
    const writes = [];
    globalThis.fetch = async (url, init) => {
        if (url.pathname.endsWith("/antiforgery")) return { status: 200, text: async () => '{"token":"prereq"}' };
        writes.push({ url, init });
        return { status: init.method === "DELETE" ? 204 : init.method === "POST" ? 201 : 200, text: async () => "" };
    };
    const create = '{"requiredCourseId":3,"kind":1,"note":null}';
    const update = '{"requiredCourseId":3,"kind":2,"note":"x","version":1}';
    assert.equal((await send(base, "POST", create)).status, 201);
    assert.equal((await send(base + "/11", "PUT", update)).status, 200);
    assert.deepEqual(await send(base + "/11?version=2", "DELETE", null), { status: 204, body: "" });
    assert.deepEqual(writes.map(call => call.init.method), ["POST", "PUT", "DELETE"]);
    assert.ok(writes.every(call => call.init.headers["X-CSRF-TOKEN"] === "prereq"));
    assert.deepEqual(writes.map(call => call.init.body), [create, update, undefined]);
    assert.equal(writes[2].url.search, "?version=2");
});

test("ADV-FR-01 prerequisite write is not sent without an antiforgery token", async () => {
    let writes = 0;
    globalThis.fetch = async (url) => {
        if (url.pathname.endsWith("/antiforgery")) return { status: 401, text: async () => "{}" };
        writes++;
        return { status: 200, text: async () => "{}" };
    };
    await assert.rejects(send(base, "POST", "{}"), /Antiforgery/);
    assert.equal(writes, 0);
});

test("ADV-FR-01 transport refuses other prerequisite routes, methods and queries", async () => {
    globalThis.fetch = async () => { throw new Error("fetch must not be called"); };
    for (const [path, method] of [
        [base + "/11", "DELETE"],                    // sürüm zorunlu
        [base + "/11?version=abc", "DELETE"],
        [base + "/11?version=2&courseId=9", "DELETE"],
        [base + "?studentId=5", "GET"],
        [base + "/11", "GET"],
        [base, "PUT"],
        [base, "DELETE"],
        [base + "/11", "POST"],
        [base + "/11", "PATCH"],
        ["/app/api/v1/courses/x/prerequisites", "GET"],
        ["http://evil.example/app/api/v1/courses/7/prerequisites", "GET"]
    ]) {
        await assert.rejects(send(path, method, null), /Unsupported ADV request/, `${method} ${path}`);
    }
});

// Sayfa ve bağlantı adv.prerequisite.manage yetkisini mevcut AUTH permissions ucuyla sorgular (auth-api.js taşıması).
const authSource = await readFile(new URL("../../src/Moodle.Web/wwwroot/auth-api.js", import.meta.url), "utf8");
const { send: authSend } = await import("data:text/javascript;base64," + Buffer.from(authSource).toString("base64"));
const permissions = "/app/api/v1/auth/permissions?courseId=7&capabilities=adv.prerequisite.manage";

test("ADV-FR-01 prerequisite permission check is a same-origin GET to the existing AUTH permissions endpoint", async () => {
    const calls = [];
    globalThis.fetch = async (url, init) => {
        calls.push({ url: url.href, init });
        return { status: 200, text: async () => '{"courseId":7,"permissions":["adv.prerequisite.manage"]}' };
    };
    const response = await authSend(permissions, "GET", null);
    assert.equal(response.status, 200);
    assert.equal(calls.length, 1);
    assert.equal(calls[0].url, "http://localhost/app/api/v1/auth/permissions?courseId=7&capabilities=adv.prerequisite.manage");
    assert.equal(calls[0].init.method, "GET");
    assert.equal(calls[0].init.credentials, "same-origin");
    assert.equal(calls[0].init.redirect, "error");
    assert.equal(calls[0].init.body, undefined);
});

test("ADV-FR-01 permission check refuses foreign origins, non-AUTH paths and write methods", async () => {
    let fetched = false;
    globalThis.fetch = async () => { fetched = true; return { status: 200, text: async () => "{}" }; };
    for (const [path, method] of [
        ["http://evil.example/app/api/v1/auth/permissions?courseId=7", "GET"],
        ["/app/api/v1/courses/7/advising-settings", "GET"],
        [permissions, "PUT"],
        [permissions, "DELETE"],
    ]) {
        await assert.rejects(authSend(path, method, null), /Unsupported AUTH request/);
    }
    assert.equal(fetched, false);
});
