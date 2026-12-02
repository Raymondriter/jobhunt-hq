import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const BASE = process.env.E2E_BASE_URL || 'http://127.0.0.1:5229';
// Azure App Service F1 cold starts can take ~1–2 minutes on the first hit.
const _coldStartRaw = Number(process.env.E2E_HEALTHZ_COLD_START_MS || 120_000);
const _warmTimeoutRaw = Number(process.env.E2E_HEALTHZ_TIMEOUT_MS || 10_000);
const HEALTHZ_COLD_START_MS = Number.isFinite(_coldStartRaw) && _coldStartRaw > 0 ? _coldStartRaw : 120_000;
const HEALTHZ_TIMEOUT_MS = Number.isFinite(_warmTimeoutRaw) && _warmTimeoutRaw > 0 ? _warmTimeoutRaw : 10_000;
const CHROME_MAC = '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome';
const launchOpts = { headless: true, args: ['--no-sandbox', '--disable-gpu'] };
if (!process.env.CI && fs.existsSync(CHROME_MAC)) {
  launchOpts.executablePath = CHROME_MAC;
}

const STAMP = Date.now().toString(36);
const EMAIL = `e2e.${STAMP}@example.com`;
const PASS = 'SmokeTest2026!#';

function assert(cond, msg) {
  if (!cond) throw new Error(`E2E ASSERTION FAILED: ${msg}`);
}

function sleep(ms) {
  return new Promise(resolve => setTimeout(resolve, ms));
}

async function fetchHealthz(timeoutMs) {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), timeoutMs);
  try {
    const res = await fetch(`${BASE}/healthz`, {
      signal: controller.signal,
      headers: { Accept: 'application/json' },
    });
    const body = await res.text();
    return { ok: res.ok, status: res.status, body };
  } finally {
    clearTimeout(timer);
  }
}

/**
 * First /healthz probe: tolerate Azure F1 cold starts up to HEALTHZ_COLD_START_MS
 * (default 120s) via a long first-attempt timeout plus retries with backoff.
 * Subsequent /healthz checks use HEALTHZ_TIMEOUT_MS (default 10s).
 */
async function waitForHealthzColdStart() {
  const budgetMs = HEALTHZ_COLD_START_MS;
  const warmTimeoutMs = HEALTHZ_TIMEOUT_MS;
  const deadline = Date.now() + budgetMs;
  let attempt = 0;
  let lastError = 'no attempts made';

  console.log(
    `Waiting for ${BASE}/healthz (cold-start budget ${budgetMs}ms; later checks ${warmTimeoutMs}ms)…`
  );

  while (Date.now() < deadline) {
    attempt += 1;
    const remaining = deadline - Date.now();
    if (remaining <= 0) break;

    // First hit may hang for the whole cold-start window on Azure F1.
    // Later attempts use the normal warm timeout, capped by remaining budget.
    const timeoutMs = attempt === 1
      ? Math.min(budgetMs, remaining)
      : Math.min(warmTimeoutMs, remaining);

    try {
      const result = await fetchHealthz(timeoutMs);
      if (result.ok) {
        console.log(`/healthz ready after ${attempt} attempt(s) (${Date.now() - (deadline - budgetMs)}ms).`);
        return;
      }
      lastError = `HTTP ${result.status}: ${result.body.slice(0, 200)}`;
    } catch (err) {
      const reason = err?.name === 'AbortError'
        ? `timed out after ${timeoutMs}ms`
        : (err?.message || String(err));
      lastError = reason;
    }

    const backoff = Math.min(1000 * 2 ** Math.min(attempt - 1, 3), 5000);
    const delay = Math.min(backoff, deadline - Date.now());
    if (delay > 0) await sleep(delay);
  }

  throw new Error(
    `E2E ASSERTION FAILED: /healthz did not become ready within ${budgetMs}ms ` +
    `(Azure F1 cold-start budget; override with E2E_HEALTHZ_COLD_START_MS). ` +
    `Last error after ${attempt} attempt(s): ${lastError}`
  );
}

async function assertHealthzWarm() {
  try {
    const result = await fetchHealthz(HEALTHZ_TIMEOUT_MS);
    assert(result.ok, `/healthz returned HTTP ${result.status} (expected 2xx): ${result.body.slice(0, 200)}`);
  } catch (err) {
    if (String(err.message || err).startsWith('E2E ASSERTION FAILED:')) throw err;
    const reason = err?.name === 'AbortError'
      ? `timed out after ${HEALTHZ_TIMEOUT_MS}ms`
      : (err?.message || String(err));
    throw new Error(`E2E ASSERTION FAILED: /healthz warm check failed: ${reason}`);
  }
}

async function main() {
  // Probe liveness before importing/launching Chromium so Azure F1 cold starts
  // (and dead targets) fail with a clear /healthz message, not a Playwright timeout.
  await waitForHealthzColdStart();

  const { chromium } = await import('playwright');
  const browser = await chromium.launch(launchOpts);
  const ctx = await browser.newContext({ viewport: { width: 1280, height: 800 } });
  const page = await ctx.newPage();
  page.setDefaultTimeout(25000);

  const errors = [];
  page.on('pageerror', err => errors.push(`pageerror: ${err.message}`));
  page.on('console', msg => {
    if (msg.type() === 'error') errors.push(`console.error: ${msg.text()}`);
  });

  // 1. /healthz (warm, normal timeout), public landing, demo video, dark mode toggle
  await assertHealthzWarm();
  await page.goto(`${BASE}/`, { waitUntil: 'networkidle' });
  assert((await page.locator('video source[src*="jobhunt-hq-demo.mp4"]').count()) === 1, 'Landing page missing demo video');
  await page.click('#theme-toggle');
  const theme = await page.evaluate(() => document.documentElement.getAttribute('data-theme'));
  assert(theme === 'dark' || theme === 'light', `Theme toggle failed: ${theme}`);

  // 2. Register new account
  await page.goto(`${BASE}/Identity/Account/Register`, { waitUntil: 'networkidle' });
  await page.fill('input[name="Input.Email"]', EMAIL);
  await page.fill('input[name="Input.Password"]', PASS);
  await page.fill('input[name="Input.ConfirmPassword"]', PASS);
  await Promise.all([page.waitForNavigation({ waitUntil: 'networkidle' }), page.click('main button[type="submit"]')]);
  assert(page.url().includes('/dashboard'), `Expected /dashboard after register, got ${page.url()}`);

  // 3. Generate tiny valid PDF and upload -> Auto-Fill Profile from Resume
  const tmpPdf = path.join(os.tmpdir(), `e2e-resume-${STAMP}.pdf`);
  const pdfPage = await browser.newPage();
  await pdfPage.setContent('<html><body><h1>Alex E2E</h1><p>Senior .NET Engineer skilled in C#, ASP.NET Core, SQL Server, Azure, React, TypeScript, Remote.</p></body></html>');
  await pdfPage.pdf({ path: tmpPdf, format: 'Letter' });
  await pdfPage.close();

  await page.goto(`${BASE}/Resumes/Create`, { waitUntil: 'networkidle' });
  await page.fill('input[name="Name"]', 'E2E Resume');
  await page.setInputFiles('input[type="file"]', tmpPdf);
  await Promise.all([page.waitForNavigation({ waitUntil: 'networkidle' }), page.click('main button[type="submit"]')]);
  fs.unlinkSync(tmpPdf);

  await page.goto(`${BASE}/dashboard`, { waitUntil: 'networkidle' });
  await Promise.all([
    page.waitForNavigation({ waitUntil: 'networkidle' }),
    page.click('form[action*="AutoFillFromResume"] button[type="submit"]')
  ]);
  const profText = await page.locator('main').innerText();
  assert(profText.includes('C#') && profText.includes('Azure'), 'Auto-fill from resume did not populate C# and Azure');

  // 4. Bookmarklet pre-filled AddPosting -> Save -> Prepare instant skill match
  const bmUrl = `${BASE}/Applications/AddPosting?url=${encodeURIComponent('https://example.com/jobs/1')}&company=${encodeURIComponent('Northstar E2E')}&title=${encodeURIComponent('Senior .NET Engineer')}&text=${encodeURIComponent('Build C#, ASP.NET Core, SQL Server, Azure, Docker systems.')}`;
  await page.goto(bmUrl, { waitUntil: 'networkidle' });
  await Promise.all([
    page.waitForNavigation({ waitUntil: 'networkidle' }),
    page.click('button:has-text("Save, check fit & prepare")')
  ]);
  const prepText = await page.locator('main').innerText();
  assert(prepText.includes('keyword overlap'), 'Prepare page missing instant keyword overlap');

  // 5. Board move Saved -> Applied
  await page.goto(`${BASE}/Board`, { waitUntil: 'networkidle' });
  const sel = page.locator('.board-card:has-text("Northstar E2E") select').first();
  await sel.selectOption('Applied');
  await page.waitForTimeout(400);

  // 6. Paste Teams interview email -> auto-promotes to Interview + Live Cheat Sheet
  await page.goto(`${BASE}/Import`, { waitUntil: 'networkidle' });
  await page.fill('#rawEmailText',
    'From: Jordan <jordan@northstar.example>\n' +
    'Subject: Your interview with Northstar E2E – Senior .NET Engineer\n\n' +
    'We confirm your interview for the Senior .NET Engineer role at Northstar E2E.\n' +
    'Date & time: Tue, Dec 1, 2026 at 10:00 AM EST\nDuration: 30m\nhttps://teams.microsoft.com/l/meetup-join/e2e-demo');
  await Promise.all([
    page.waitForNavigation({ waitUntil: 'networkidle' }),
    page.click('button:has-text("Detect & save to tracker")')
  ]);
  assert(page.url().includes('/Applications/Interview/'), `Expected /Applications/Interview/, got ${page.url()}`);

  // Exercise new guided pitch timer, starter gap-bridge template, no-live-AI toggle, and flashcard drill
  await page.click('#load-gap-template');
  await page.check('input[name="noLiveAiPolicy"]');
  await page.click('#drill-next');
  await Promise.all([
    page.waitForNavigation({ waitUntil: 'networkidle' }),
    page.click('button:has-text("Save pitch, gap bridges & policy")')
  ]);

  const sep = page.url().includes('?') ? '&' : '?';
  await page.goto(`${page.url()}${sep}live=true`, { waitUntil: 'networkidle' });
  const liveText = await page.locator('main').innerText();
  assert(liveText.includes('Northstar E2E'), 'Live cheat sheet missing company');
  assert(liveText.includes('No-Live-AI Policy Reminder'), 'Live cheat sheet missing no-live-AI policy banner');

  // 7. Purge account data cleanly via Profile self-serve DeleteAllMyData
  await page.goto(`${BASE}/Profile`, { waitUntil: 'networkidle' });
  const wipeSummary = page.locator('details:has(#confirm-wipe) > summary');
  if (await wipeSummary.count() > 0) await wipeSummary.click();
  await page.fill('#confirm-wipe', 'DELETE');
  await Promise.all([
    page.waitForNavigation({ waitUntil: 'networkidle' }),
    page.click('form[action*="DeleteAllMyData"] button[type="submit"]')
  ]);

  await browser.close();
  assert(errors.length === 0, `Browser errors detected:\n${errors.join('\n')}`);
  console.log('PLAYWRIGHT E2E SMOKE SUITE PASSED (0 console/page errors)!');
}

main().catch(err => {
  console.error(err);
  process.exit(1);
});
