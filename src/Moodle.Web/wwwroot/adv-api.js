// ADV browser transport. Uses the same-origin session and an antiforgery token for writes.
const routes = [
    { method: "GET", pattern: /^courses\/\d+\/(?:completions|advising-settings)$/, query: /^$/ },
    { method: "PUT", pattern: /^courses\/\d+\/(?:completions\/\d+|advising-settings)$/, query: /^$/ },
    { method: "DELETE", pattern: /^courses\/\d+\/completions\/\d+$/, query: /^$/ },
    { method: "GET", pattern: /^courses\/\d+\/prerequisites$/, query: /^$/ },
    { method: "POST", pattern: /^courses\/\d+\/prerequisites$/, query: /^$/ },
    { method: "PUT", pattern: /^courses\/\d+\/prerequisites\/\d+$/, query: /^$/ },
    { method: "DELETE", pattern: /^courses\/\d+\/prerequisites\/\d+$/, query: /^\?version=\d+$/ },
    { method: "GET", pattern: /^enrollment-requests$/, query: /^\?status=pending$/ },
    { method: "POST", pattern: /^enrollment-requests\/\d+\/decision$/, query: /^$/ }
];

export async function send(path, method, body) {
    const url = new URL(path, document.baseURI);
    const api = new URL("api/v1/", document.baseURI);
    const relative = url.pathname.startsWith(api.pathname) ? url.pathname.slice(api.pathname.length) : null;
    if (url.origin !== location.origin || relative === null
        || !routes.some(route => route.method === method && route.pattern.test(relative) && route.query.test(url.search))) {
        throw new Error("Unsupported ADV request");
    }
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 30000);
    try {
        let headers = body === null ? { Accept: "application/json" }
            : { Accept: "application/json", "Content-Type": "application/json" };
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
            body: body === null ? undefined : body,
            signal: controller.signal
        });
        return { status: response.status, body: await response.text() };
    } finally {
        clearTimeout(timeout);
    }
}
