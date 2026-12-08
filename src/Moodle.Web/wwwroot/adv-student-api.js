// ADV 1 öğrenci tarayıcı taşıması (adv-api.js deseni, ayrı izin listesi). Yalnızca aynı kaynaktaki dört öğrenci ucuna
// istek atar; kullanıcının gerçek oturumu (same-origin çerez) kullanılır. Hiçbir istek gövde ya da sorgu taşımaz: öğrenci
// kimliği her zaman oturumdan gelir. Talep oluşturma (POST) antiforgery belirteci ister.
const routes = [
    { method: "GET", pattern: /^courses\/\d+\/enrollment-eligibility$/ },
    { method: "POST", pattern: /^courses\/\d+\/enrollment-requests$/ },
    { method: "GET", pattern: /^enrollment-requests\/mine$/ },
    { method: "GET", pattern: /^enrollment-requests\/\d+$/ }
];

export async function send(path, method, body = null) {
    if (body !== null) throw new Error("Unsupported ADV student request");
    const url = new URL(path, document.baseURI);
    const api = new URL("api/v1/", document.baseURI);
    const relative = url.pathname.startsWith(api.pathname) ? url.pathname.slice(api.pathname.length) : null;
    if (url.origin !== location.origin || relative === null || url.search !== "" || url.hash !== ""
        || !routes.some(route => route.method === method && route.pattern.test(relative))) {
        throw new Error("Unsupported ADV student request");
    }
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 30000);
    try {
        let headers = { Accept: "application/json" };
        if (method !== "GET") {
            const csrf = await fetch(new URL("api/v1/antiforgery", document.baseURI), {
                credentials: "same-origin", redirect: "error", cache: "no-store", signal: controller.signal
            });
            if (csrf.status !== 200) throw new Error("Antiforgery token unavailable");
            const { token } = JSON.parse(await csrf.text());
            if (typeof token !== "string" || !token) throw new Error("Antiforgery token unavailable");
            headers = { ...headers, "X-CSRF-TOKEN": token };
        }
        const response = await fetch(url, {
            method,
            credentials: "same-origin",
            redirect: "error",
            cache: "no-store",
            headers,
            signal: controller.signal
        });
        return { status: response.status, body: await response.text() };
    } finally {
        clearTimeout(timeout);
    }
}
