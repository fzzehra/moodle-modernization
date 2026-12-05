// PLAN tarayıcı taşıması (grd-api.js deseni). Yalnızca aynı kaynaktaki PLAN uçlarına, yalnızca GET ile
// istek atar; kullanıcının gerçek oturumu (same-origin çerez) kullanılır.
const routes = [
    { method: "GET", pattern: /^students\/me\/plan$/ },
    { method: "GET", pattern: /^students\/me\/plan\/alternatives\/\d+$/ },
    { method: "GET", pattern: /^students\/\d+\/plan$/ }
];

export async function send(path, method) {
    const url = new URL(path, document.baseURI);
    const api = new URL("api/v1/", document.baseURI);
    const relative = url.pathname.startsWith(api.pathname) ? url.pathname.slice(api.pathname.length) : null;
    if (url.origin !== location.origin || relative === null
        || !routes.some(route => route.method === method && route.pattern.test(relative))) {
        throw new Error("Unsupported PLAN request");
    }
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 30000);
    try {
        const response = await fetch(url, {
            method,
            credentials: "same-origin",
            redirect: "error",
            cache: "no-store",
            headers: { Accept: "application/json" },
            signal: controller.signal
        });
        return { status: response.status, body: await response.text() };
    } finally {
        clearTimeout(timeout);
    }
}
