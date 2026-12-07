const assert = require("node:assert/strict");
const { chromium } = require("playwright");

const baseUrl = (process.env.CED_WEB_BASE_URL || "http://127.0.0.1:5080").replace(/\/$/, "");
const password = process.env.CED_DEMO_PASSWORD || "Demo@2026";

const accounts = [
  { role: "Provider", email: "provider@ced.demo", route: "/submissions", forbidden: ["/reviews", "/approvals", "/admin"] },
  { role: "Reviewer", email: "reviewer@ced.demo", route: "/reviews", forbidden: ["/submissions", "/approvals", "/admin"] },
  { role: "Approver", email: "approver@ced.demo", route: "/approvals", forbidden: ["/submissions", "/reviews", "/admin"] },
  { role: "Administrator", email: "admin@ced.demo", route: "/admin", forbidden: ["/submissions", "/approvals"] }
];

const viewports = [
  { name: "phone", width: 390, height: 844 },
  { name: "tablet", width: 768, height: 1024 },
  { name: "desktop", width: 1440, height: 900 }
];

(async () => {
  const browser = await chromium.launch({ headless: true });
  let passed = 0;

  try {
    for (const viewport of viewports) {
      for (const account of accounts) {
        const context = await browser.newContext({ viewport: { width: viewport.width, height: viewport.height }, isMobile: viewport.name !== "desktop", hasTouch: viewport.name !== "desktop" });
        const page = await context.newPage();
        const pageErrors = [];
        page.on("pageerror", error => pageErrors.push(error.message));

        await page.goto(baseUrl + "/login", { waitUntil: "domcontentloaded" });
        const loginDimensions = await page.evaluate(() => ({ viewport: window.innerWidth, document: document.documentElement.scrollWidth }));
        assert.ok(loginDimensions.document <= loginDimensions.viewport + 1,
          viewport.name + " login horizontal overflow: " + JSON.stringify(loginDimensions));
        await page.locator("#email").fill(account.email);
        await page.locator("#password").fill(password);
        await page.locator("button.login-button").click();
        await page.locator(".page-heading h1").waitFor({ timeout: 15000 });

        const heading = await page.locator(".page-heading h1").innerText();
        assert.match(heading, /Welcome back/i, account.email + " did not reach its dashboard");
        assert.equal((await page.locator(".role-pill").innerText()).trim(), account.role);

        const expectedLink = page.locator(".ced-nav a[href='" + account.route + "']");
        assert.equal(await expectedLink.count(), 1, account.role + " navigation link is missing");

        for (const route of account.forbidden) {
          assert.equal(await page.locator(".ced-nav a[href='" + route + "']").count(), 0,
            account.role + " can see forbidden navigation " + route);
          await page.evaluate(route => {
            window.history.pushState({}, "", route);
            window.dispatchEvent(new PopStateEvent("popstate"));
          }, route);
          await page.waitForURL(baseUrl + "/", { timeout: 10000 });
          await page.locator(".page-heading h1").waitFor({ timeout: 10000 });
          assert.match(await page.locator(".page-heading h1").innerText(), /Welcome back/i,
            account.role + " was not redirected away from " + route);
        }

        const dimensions = await page.evaluate(() => ({
          viewport: window.innerWidth,
          document: document.documentElement.scrollWidth
        }));
        assert.ok(dimensions.document <= dimensions.viewport + 1,
          viewport.name + " horizontal overflow for " + account.role + ": " + JSON.stringify(dimensions));
        assert.deepEqual(pageErrors, [], "Browser runtime errors for " + account.role + " at " + viewport.name);

        await page.locator("button.sidebar-logout").click();
        await page.waitForURL(baseUrl + "/login", { timeout: 10000 });
        passed++;
        console.log("PASS " + viewport.name + " / " + account.role + " dashboard, navigation, access guard and sign-out");
        await context.close();
      }
    }
  } finally {
    await browser.close();
  }

  console.log("Passed " + passed + " role/viewport browser scenarios.");
})().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
