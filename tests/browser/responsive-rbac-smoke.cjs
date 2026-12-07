const assert = require("node:assert/strict");
const { chromium } = require("playwright");

const baseUrl = (process.env.CED_WEB_BASE_URL || "http://127.0.0.1:5080").replace(/\/$/, "");
const password = process.env.CED_DEMO_PASSWORD || "Demo@2026";

const accounts = [
  { role: "Provider", email: "provider@ced.demo", route: "/submissions", heading: "My submissions" },
  { role: "Reviewer", email: "reviewer@ced.demo", route: "/reviews", heading: "Review queue" },
  { role: "Approver", email: "approver@ced.demo", route: "/approvals", heading: "Approval queue" },
  { role: "Administrator", email: "admin@ced.demo", route: "/admin", heading: "Administration" }
];

const forbiddenRoutes = {
  Provider: "/reviews",
  Reviewer: "/approvals",
  Approver: "/reviews",
  Administrator: "/submissions"
};

const viewports = [
  { name: "phone", width: 390, height: 844 },
  { name: "tablet", width: 768, height: 1024 },
  { name: "desktop", width: 1440, height: 900 }
];

async function assertNoHorizontalOverflow(page, label) {
  const dimensions = await page.evaluate(() => ({
    viewport: window.innerWidth,
    document: document.documentElement.scrollWidth
  }));
  assert.ok(dimensions.document <= dimensions.viewport + 1,
    label + " horizontal overflow: " + JSON.stringify(dimensions));
}

(async () => {
  const browser = await chromium.launch({ headless: true });
  let passed = 0;

  try {
    for (const viewport of viewports) {
      let completedSubmissionReference = null;

      for (const account of accounts) {
        const context = await browser.newContext({
          viewport: { width: viewport.width, height: viewport.height },
          isMobile: viewport.name !== "desktop",
          hasTouch: viewport.name !== "desktop"
        });
        const page = await context.newPage();
        const pageErrors = [];
        page.on("pageerror", error => pageErrors.push(error.message));

        await page.goto(baseUrl + "/", { waitUntil: "domcontentloaded" });
        await page.locator(".ced-landing-hero h1").waitFor({ timeout: 10000 });
        assert.match(await page.locator(".ced-landing-hero h1").innerText(), /energy data/i,
          "Public CED landing page did not render");
        assert.equal(await page.locator(".landing-actions a[href='/login']").count(), 1,
          "Public landing page sign-in action is missing");
        await assertNoHorizontalOverflow(page, viewport.name + " public landing page");

        await page.goto(baseUrl + "/login", { waitUntil: "domcontentloaded" });
        await assertNoHorizontalOverflow(page, viewport.name + " login");
        await page.locator("#email").fill(account.email);
        await page.locator("#password").fill(password);
        await page.locator("button.login-button").click();
        await page.locator(".page-heading h1").waitFor({ timeout: 15000 });

        assert.match(await page.locator(".page-heading h1").innerText(), /Welcome back/i,
          account.email + " did not reach its dashboard");
        assert.equal((await page.locator(".role-pill").innerText()).trim(), account.role);

        // A full browser refresh must restore the protected session and the same role dashboard.
        await page.reload({ waitUntil: "domcontentloaded" });
        await page.locator(".page-heading h1").waitFor({ timeout: 15000 });
        assert.match(await page.locator(".page-heading h1").innerText(), /Welcome back/i,
          account.email + " session was not restored after refresh");
        assert.equal((await page.locator(".role-pill").innerText()).trim(), account.role);

        assert.equal(await page.locator(".ced-nav a[href='" + account.route + "']").count(), 1,
          account.role + " navigation link is missing");

        await page.locator(".ced-nav a[href='" + account.route + "']").click();
        const roleHeading = page.locator(".page-heading h1").filter({ hasText: account.heading });
        await roleHeading.waitFor({ timeout: 10000 });
        assert.equal((await roleHeading.innerText()).trim(), account.heading);

        if (account.role === "Provider") {
          await page.locator("#period").waitFor();
          await page.getByRole("button", { name: /Save draft/ }).click();
          await page.getByText("Enter a quantity greater than zero.").waitFor({ timeout: 5000 });
          await page.locator(".record-row input[type='number']").first().fill("12.5");
          await page.getByRole("button", { name: /Save draft/ }).click();
          const row = page.locator(".data-table tbody tr").filter({ hasText: "Draft" }).first();
          await row.waitFor({ timeout: 15000 });
          assert.match(await row.innerText(), /Draft/);
          completedSubmissionReference = (await row.locator("td").first().innerText()).trim();
          const submittedRow = page.locator(".data-table tbody tr").filter({ hasText: completedSubmissionReference }).first();

          // At tablet widths the action column can be outside the horizontal table viewport.
          await submittedRow.evaluate(row => row.scrollIntoView({ block: "center", inline: "nearest" }));
          await submittedRow.locator("td").last().scrollIntoViewIfNeeded();
          page.once("dialog", dialog => dialog.accept());
          await submittedRow.getByRole("button", { name: /^Submit$/ }).click();
          await page.waitForFunction(reference =>
            [...document.querySelectorAll(".data-table tbody tr")].some(row =>
              row.innerText.includes(reference) && row.innerText.includes("Submitted")),
            completedSubmissionReference, { timeout: 15000 });
          assert.match(await submittedRow.innerText(), /Submitted/);
        }

        if (account.role === "Reviewer") {
          const card = page.locator(".workflow-card").first();
          await card.waitFor({ timeout: 15000 });
          await card.getByRole("button", { name: /View records/ }).click();
          await card.locator(".data-table tbody tr").first().waitFor();
          await card.getByRole("button", { name: /Start review/ }).click();
          await card.locator("textarea").waitFor();
          await card.locator("textarea").fill("Reviewed in the responsive POC browser acceptance test.");
          page.once("dialog", dialog => dialog.accept());
          await card.getByRole("button", { name: /Recommend approval/ }).click();
          await page.locator(".empty-state").waitFor({ timeout: 15000 });
        }

        if (account.role === "Approver") {
          const card = page.locator(".workflow-card").first();
          await card.waitFor({ timeout: 15000 });
          await card.getByRole("button", { name: /View records/ }).click();
          await card.locator(".data-table tbody tr").first().waitFor();
          page.once("dialog", dialog => dialog.accept());
          await card.getByRole("button", { name: /Approve/ }).click();
          await page.locator(".empty-state").waitFor({ timeout: 15000 });
        }

        if (account.role === "Administrator") {
          await page.locator("#new-name").waitFor();
          await page.locator("#new-email").waitFor();
          await page.locator("#new-role").waitFor();
          await page.locator("#new-password").waitFor();
          await page.getByRole("heading", { name: "Organisation users" }).waitFor();
          const approvedMetric = page.locator(".metric-card").filter({ hasText: "Approved" }).locator("strong");
          await approvedMetric.waitFor();
          assert.ok(Number(await approvedMetric.innerText()) >= 1,
            "Administrator dashboard did not reflect the completed approval");
        }

        await assertNoHorizontalOverflow(page, viewport.name + " " + account.role);
        assert.deepEqual(pageErrors, [], "Browser runtime errors for " + account.role + " at " + viewport.name);

        // Direct URL entry must not expose another role's workspace.
        await page.goto(baseUrl + forbiddenRoutes[account.role], { waitUntil: "domcontentloaded" });
        await page.waitForURL(baseUrl + "/", { timeout: 10000 });
        assert.equal((await page.locator(".role-pill").innerText()).trim(), account.role,
          account.role + " could enter a different role's workspace by URL");

        await page.locator("button.sidebar-logout").click();
        await page.waitForURL(baseUrl + "/login", { timeout: 10000 });
        await page.reload({ waitUntil: "domcontentloaded" });
        await page.goto(baseUrl + "/", { waitUntil: "domcontentloaded" });
        await page.locator(".ced-landing-hero h1").waitFor({ timeout: 10000 });
        assert.equal(await page.locator(".page-heading h1").count(), 0,
          account.role + " session remained active after sign-out and reload");
        passed++;
        console.log("PASS " + viewport.name + " / " + account.role + " dashboard, workflow, RBAC navigation, responsive layout and sign-out");
        await context.close();
      }

      assert.ok(completedSubmissionReference, viewport.name + " did not create a Provider submission");
      console.log("PASS " + viewport.name + " / Provider → Reviewer → Approver → Administrator workflow");
    }
  } finally {
    await browser.close();
  }

  console.log("Passed " + passed + " role/viewport browser scenarios and three complete browser workflow journeys.");
})().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
