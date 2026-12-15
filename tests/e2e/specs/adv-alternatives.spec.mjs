import { expect, test } from "@playwright/test";

const {
    E2E_BASE_URL,
    ADV_ALTERNATIVES_STUDENT,
    ADV_ALTERNATIVES_PASSWORD,
    ADV_ALTERNATIVES_REQUEST_ID,
    ADV_ALTERNATIVES_REJECTED_COURSE_ID,
    ADV_ALTERNATIVES_VISIBLE_SHORT_NAME,
    ADV_ALTERNATIVES_HIDDEN_SHORT_NAME
} = process.env;

test("T-ADV-07 shows a visible alternative below the rejection reason", async ({ page }) => {
    test.skip(!E2E_BASE_URL || !ADV_ALTERNATIVES_STUDENT || !ADV_ALTERNATIVES_PASSWORD
        || !ADV_ALTERNATIVES_REQUEST_ID || !ADV_ALTERNATIVES_REJECTED_COURSE_ID
        || !ADV_ALTERNATIVES_VISIBLE_SHORT_NAME || !ADV_ALTERNATIVES_HIDDEN_SHORT_NAME,
    "T-ADV-07 requires an explicit isolated environment and a prepared rejected request");

    const ready = page.waitForEvent("websocket", { predicate: ws => ws.url().includes("/_blazor") })
        .then(ws => ws.waitForEvent("framesent", {
            predicate: event => Buffer.from(event.payload).includes(Buffer.from("OnRenderCompleted"))
        }));
    await page.goto("login");
    await ready;
    await page.getByLabel("Username", { exact: true }).fill(ADV_ALTERNATIVES_STUDENT);
    await page.getByLabel("Password", { exact: true }).fill(ADV_ALTERNATIVES_PASSWORD);
    await page.getByRole("button", { name: "Log in", exact: true }).click();
    // Çıkış bağlantısı artık sağdaki hesap menüsünde; giriş, kullanıcı adının göründüğüyle doğrulanır.
    await expect(page.locator("details.app-account summary")).toContainText(ADV_ALTERNATIVES_STUDENT);
    await page.getByRole("link", { name: "My enrolment requests", exact: true }).first().click();

    const response = page.waitForResponse(r => r.request().method() === "GET"
        && new URL(r.url()).pathname.endsWith("/api/v1/students/me/plan/alternatives/" + ADV_ALTERNATIVES_REJECTED_COURSE_ID));
    await page.getByRole("link", { name: "Details of request #" + ADV_ALTERNATIVES_REQUEST_ID, exact: true }).click();
    expect((await response).status()).toBe(200);
    await expect(page.getByTestId("status")).toHaveText("Rejected");
    const reason = page.getByTestId("reason");
    await expect(reason).toBeVisible();
    await expect(reason).not.toHaveText("Not set");
    const panel = page.getByRole("region", { name: "Alternative course suggestions" });
    await expect(panel.getByText(ADV_ALTERNATIVES_VISIBLE_SHORT_NAME, { exact: true })).toBeVisible();
    await expect(panel.getByText(ADV_ALTERNATIVES_HIDDEN_SHORT_NAME, { exact: true })).toHaveCount(0);
    expect(await reason.evaluate(element =>
        Boolean(element.compareDocumentPosition(document.querySelector('section[aria-label="Alternative course suggestions"]'))
            & Node.DOCUMENT_POSITION_FOLLOWING))).toBe(true);
});
