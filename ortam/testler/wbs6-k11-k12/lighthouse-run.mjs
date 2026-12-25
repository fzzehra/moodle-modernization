// K12 erişilebilirlik ölçümüne ek: Lighthouse erişilebilirlik kategorisi.
// axe-core statik DOM taraması yapar; Lighthouse ek olarak kendi erişilebilirlik
// denetçisini ve performans/best-practices ölçütlerini kullanır. Aynı 5 eşleştirilmiş
// sayfa, aynı ogretmen1 oturumuyla taranır (çerez, Playwright ile girişten sonra alınır).
import { chromium } from "playwright";
import { writeFileSync, mkdirSync, readFileSync } from "node:fs";
import { execFileSync } from "node:child_process";

const ESKI_BASE = "http://localhost:8000";
const YENI_BASE = "http://localhost:8080";
const CHROME_PATH = process.env.LH_CHROME_PATH;
if (!CHROME_PATH) throw new Error("LH_CHROME_PATH not set");

async function loginAndGetCookie(browser, cfg) {
  const context = await browser.newContext();
  const page = await context.newPage();
  await page.goto(cfg.baseUrl + cfg.loginUrl, { waitUntil: "networkidle" });
  await page.fill(cfg.usernameSel, cfg.username);
  await page.fill(cfg.passwordSel, cfg.password);
  await page.click(cfg.submitSel);
  await page.waitForLoadState("networkidle");
  const cookies = await context.cookies();
  await context.close();
  return cookies.map((c) => `${c.name}=${c.value}`).join("; ");
}

function runLighthouse(url, cookieHeader, outFile) {
  const args = [
    url,
    "--only-categories=accessibility,best-practices",
    "--output=json",
    `--output-path=${outFile}`,
    "--chrome-flags=--headless=new --no-sandbox --disable-gpu",
    `--extra-headers=${JSON.stringify({ Cookie: cookieHeader })}`,
    "--quiet",
  ];
  execFileSync("npx", ["lighthouse", ...args], {
    cwd: process.cwd(),
    env: { ...process.env, CHROME_PATH },
    stdio: ["ignore", "ignore", "inherit"],
  });
}

async function scanSystem(browser, label, base, loginCfg, pages, outDir) {
  mkdirSync(outDir, { recursive: true });
  const loginOut = `${outDir}/login.json`;
  console.log(`  ${label}: login (${base + loginCfg.loginUrl})`);
  runLighthouse(base + loginCfg.loginUrl, "", loginOut);
  const loginReport = JSON.parse(readFileSync(loginOut, "utf8"));
  const summary = [
    {
      name: "login",
      url: base + loginCfg.loginUrl,
      accessibility: Math.round((loginReport.categories.accessibility?.score ?? 0) * 100),
      bestPractices: Math.round((loginReport.categories["best-practices"]?.score ?? 0) * 100),
    },
  ];
  const cookie = await loginAndGetCookie(browser, { baseUrl: base, ...loginCfg });
  for (const [name, path] of Object.entries(pages)) {
    const outFile = `${outDir}/${name}.json`;
    console.log(`  ${label}: ${name} (${base + path})`);
    runLighthouse(base + path, cookie, outFile);
    const report = JSON.parse(readFileSync(outFile, "utf8"));
    summary.push({
      name,
      url: base + path,
      accessibility: Math.round((report.categories.accessibility?.score ?? 0) * 100),
      bestPractices: Math.round((report.categories["best-practices"]?.score ?? 0) * 100),
    });
  }
  writeFileSync(`${outDir}/_summary.json`, JSON.stringify(summary, null, 2));
  return summary;
}

async function main() {
  const browser = await chromium.launch();

  console.log("Eski Moodle (Lighthouse)...");
  const eski = await scanSystem(
    browser,
    "eski",
    ESKI_BASE,
    { loginUrl: "/login/index.php", usernameSel: "#username", passwordSel: "#password", submitSel: "#loginbtn", username: "ogretmen1", password: "ogretmen1" },
    {
      dashboard: "/my/",
      "course-view": "/course/view.php?id=2",
      "assignment-view": "/mod/assign/view.php?id=1",
      gradebook: "/grade/report/grader/index.php?id=2",
    },
    "evidence-lighthouse/eski"
  );

  console.log("Yeni sistem (Lighthouse)...");
  const yeni = await scanSystem(
    browser,
    "yeni",
    YENI_BASE,
    { loginUrl: "/login", usernameSel: "#username", passwordSel: "#password", submitSel: "button[type='submit']", username: "ogretmen1", password: "ogretmen1" },
    {
      dashboard: "/courses",
      "course-view": "/courses/1",
      "assignment-view": "/assignments/1",
      gradebook: "/courses/1/gradebook",
    },
    "evidence-lighthouse/yeni"
  );

  await browser.close();
  console.log("\n=== Özet (accessibility / best-practices, 0-100) ===");
  console.log("Eski:", eski.map((r) => `${r.name}=${r.accessibility}/${r.bestPractices}`).join(", "));
  console.log("Yeni:", yeni.map((r) => `${r.name}=${r.accessibility}/${r.bestPractices}`).join(", "));
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
