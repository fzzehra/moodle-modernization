import test from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

// ADV 1 (ADV-FR-02, 03, 05, 06): öğrenci kayıt sayfalarının tarayıcı taşıması.
const source = await readFile(new URL("../../src/Moodle.Web/wwwroot/adv-student-api.js", import.meta.url), "utf8");
const { send } = await import("data:text/javascript;base64," + Buffer.from(source).toString("base64"));
globalThis.document = { baseURI: "http://localhost/app/" };
globalThis.location = { origin: "http://localhost" };

test("ADV-FR-05 reads use the same-origin session without a CSRF fetch", async () => {
    for (const path of ["courses/7/enrollment-eligibility", "enrollment-requests/mine", "enrollment-requests/11"]) {
        const calls = [];
        globalThis.fetch = async (url, init) => {
            calls.push({ url: url.href, init });
            return { status: 401, text: async () => '{"error":{"code":"not_authenticated"}}' };
        };
        const response = await send(`/app/api/v1/${path}`, "GET", null);
        assert.equal(response.status, 401);
        assert.equal(calls.length, 1, path);
        assert.equal(calls[0].url, `http://localhost/app/api/v1/${path}`);
        assert.equal(calls[0].init.method, "GET");
        assert.equal(calls[0].init.credentials, "same-origin");
        assert.equal(calls[0].init.redirect, "error");
        assert.equal(calls[0].init.cache, "no-store");
        assert.deepEqual(calls[0].init.headers, { Accept: "application/json" });
        assert.equal(calls[0].init.body, undefined);
    }
});

test("ADV-FR-02 submit POST sends the antiforgery token and no body or student", async () => {
    const calls = [];
    globalThis.fetch = async (url, init) => {
        calls.push({ url: url.href, init });
        if (url.pathname === "/app/api/v1/antiforgery") return { status: 200, text: async () => '{"token":"t-1"}' };
        return { status: 201, text: async () => "{}" };
    };
    const response = await send("/app/api/v1/courses/7/enrollment-requests", "POST");
    assert.equal(response.status, 201);
    assert.equal(calls.length, 2);
    assert.equal(calls[0].url, "http://localhost/app/api/v1/antiforgery");
    assert.equal(calls[0].init.credentials, "same-origin");
    assert.equal(calls[1].url, "http://localhost/app/api/v1/courses/7/enrollment-requests");
    assert.equal(calls[1].init.method, "POST");
    assert.equal(calls[1].init.headers["X-CSRF-TOKEN"], "t-1");
    assert.equal(calls[1].init.headers["Content-Type"], undefined);
    assert.equal(calls[1].init.headers.Authorization, undefined);
    assert.equal(calls[1].init.body, undefined);
});

test("ADV-FR-02 submit is not sent when the antiforgery token is unavailable", async () => {
    for (const csrf of [{ status: 401, text: async () => "{}" }, { status: 200, text: async () => '{"token":""}' }]) {
        let submits = 0;
        globalThis.fetch = async (url) => {
            if (url.pathname.endsWith("/antiforgery")) return csrf;
            submits++;
            return { status: 201, text: async () => "{}" };
        };
        await assert.rejects(send("/app/api/v1/courses/7/enrollment-requests", "POST", null), /Antiforgery/);
        assert.equal(submits, 0);
    }
});

test("ADV-NFR-01 transport refuses bodies, queries, other routes, methods and origins", async () => {
    globalThis.fetch = async () => { throw new Error("fetch must not be called"); };
    await assert.rejects(send("/app/api/v1/courses/7/enrollment-requests", "POST", '{"studentUserId":9}'),
        /Unsupported ADV student request/);
    for (const [path, method] of [
        ["/app/api/v1/courses/7/enrollment-requests?studentUserId=9", "POST"],
        ["/app/api/v1/courses/7/enrollment-eligibility?studentUserId=9", "GET"],
        ["/app/api/v1/enrollment-requests/mine?status=pending", "GET"],
        ["/app/api/v1/enrollment-requests/11#x", "GET"],
        ["/app/api/v1/courses/7/enrollment-requests", "GET"],
        ["/app/api/v1/courses/7/enrollment-eligibility", "POST"],
        ["/app/api/v1/enrollment-requests/mine", "POST"],
        ["/app/api/v1/enrollment-requests/11", "DELETE"],
        ["/app/api/v1/enrollment-requests/11/decision", "POST"],
        ["/app/api/v1/enrollment-requests?status=pending", "GET"],
        ["/app/api/v1/courses/x/enrollment-eligibility", "GET"],
        ["/app/api/v1/courses/7/advising-settings", "GET"],
        ["http://evil.example/app/api/v1/enrollment-requests/mine", "GET"],
        ["/other/api/v1/enrollment-requests/mine", "GET"]
    ]) {
        await assert.rejects(send(path, method, null), /Unsupported ADV student request/, `${method} ${path}`);
    }
});
