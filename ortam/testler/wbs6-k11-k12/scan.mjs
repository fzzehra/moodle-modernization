// K12 (erişilebilirlik) otomatik denetimi: axe-core + Playwright, WCAG 2.1 AA.
// Eski Moodle (localhost:8000) ve yeni sistem (localhost:8080) üzerinde eşleştirilmiş
// sayfa kümesi taranır; sonuçlar evidence/eski ve evidence/yeni altına JSON olarak yazılır.

import { chromium } from "playwright";
import AxeBuilder from "@axe-core/playwright";
import { writeFileSync, mkdirSync } from "node:fs";

const WCAG_TAGS = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"];

const ESKI_BASE = "http://localhost:8000";
const YENI_BASE = "http://localhost:8080";

async function login(page, { baseUrl, loginUrl, usernameSel, passwordSel, submitSel, username, password }) {
  await page.goto(baseUrl + loginUrl, { waitUntil: "networkidle" });
  await page.fill(usernameSel, username);
  await page.fill(passwordSel, password);
  await page.click(submitSel);
  await page.waitForLoadState("networkidle");
}

async function scanPage(page, name) {
  const results = await new AxeBuilder({ page }).withTags(WCAG_TAGS).analyze();
  const byImpact = { critical: 0, serious: 0, moderate: 0, minor: 0 };
  for (const v of results.violations) {
    byImpact[v.impact ?? "minor"] = (byImpact[v.impact ?? "minor"] ?? 0) + 1;
  }
  return {
    name,
    url: page.url(),
    totalViolations: results.violations.length,
    byImpact,
    violations: results.violations.map((v) => ({
      id: v.id,
      impact: v.impact,
      description: v.description,
      help: v.help,
      helpUrl: v.helpUrl,
      nodeCount: v.nodes.length,
      sampleTargets: v.nodes.slice(0, 3).map((n) => n.target),
    })),
  };
}

async function scanEski(browser) {
  const context = await browser.newContext();
  const page = await context.newPage();
  const out = [];

  await scanAnon(page, out, "login", ESKI_BASE + "/login/index.php");

  await login(page, {
    baseUrl: ESKI_BASE,
    loginUrl: "/login/index.php",
    usernameSel: "#username",
    passwordSel: "#password",
    submitSel: "#loginbtn",
    username: "ogretmen1",
    password: "ogretmen1",
  });

  out.push(await scanNav(page, "dashboard", ESKI_BASE + "/my/"));
  out.push(await scanNav(page, "course-view", ESKI_BASE + "/course/view.php?id=2"));
  out.push(await scanNav(page, "assignment-view", ESKI_BASE + "/mod/assign/view.php?id=1"));
  out.push(await scanNav(page, "gradebook", ESKI_BASE + "/grade/report/grader/index.php?id=2"));

  await context.close();
  return out;
}

async function scanYeni(browser) {
  const context = await browser.newContext();
  const page = await context.newPage();
  const out = [];

  await scanAnon(page, out, "login", YENI_BASE + "/login");

  await login(page, {
    baseUrl: YENI_BASE,
    loginUrl: "/login",
    usernameSel: "#username",
    passwordSel: "#password",
    submitSel: "button[type='submit']",
    username: "ogretmen1",
    password: "ogretmen1",
  });

  out.push(await scanNav(page, "dashboard", YENI_BASE + "/courses"));
  out.push(await scanNav(page, "course-view", YENI_BASE + "/courses/1"));
  out.push(await scanNav(page, "assignment-view", YENI_BASE + "/assignments/1"));
  out.push(await scanNav(page, "gradebook", YENI_BASE + "/courses/1/gradebook"));

  await context.close();
  return out;
}

async function scanAnon(page, out, name, url) {
  await page.goto(url, { waitUntil: "networkidle" });
  out.push(await scanPage(page, name));
}

async function scanNav(page, name, url) {
  await page.goto(url, { waitUntil: "networkidle" });
  return scanPage(page, name);
}

function writeEvidence(dir, results) {
  mkdirSync(dir, { recursive: true });
  for (const r of results) {
    writeFileSync(`${dir}/${r.name}.json`, JSON.stringify(r, null, 2));
  }
  const summary = results.map((r) => ({
    name: r.name,
    url: r.url,
    totalViolations: r.totalViolations,
    byImpact: r.byImpact,
  }));
  writeFileSync(`${dir}/_summary.json`, JSON.stringify(summary, null, 2));
}

async function main() {
  const browser = await chromium.launch();

  console.log("Eski Moodle taranıyor...");
  const eski = await scanEski(browser);
  writeEvidence("evidence/eski", eski);

  console.log("Yeni sistem taranıyor...");
  const yeni = await scanYeni(browser);
  writeEvidence("evidence/yeni", yeni);

  await browser.close();

  console.log("\n=== Özet ===");
  console.log("Eski:", eski.map((r) => `${r.name}=${r.totalViolations}`).join(", "));
  console.log("Yeni:", yeni.map((r) => `${r.name}=${r.totalViolations}`).join(", "));
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
