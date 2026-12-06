import { chromium } from 'playwright';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const BASE = (process.env.E2E_BASE_URL || 'http://127.0.0.1:5229').replace(/\/$/, '');

function envMs(name, fallback) {
  const raw = process.env[name];
  if (raw == null || raw === '') return fallback;
  const n = Number(raw);
  return Number.isFinite(n) && n > 0 ? n : fallback;
}

// Azure App Service F1 cold starts (and SQL Serverless auto-resume) can exceed Playwright's
// normal page timeout. Only the first readiness gate uses this long budget.
const COLD_START_TIMEOUT_MS = envMs('E2E_COLD_START_TIMEOUT_MS', 120_000);
const HEALTH_ATTEMPT_TIMEOUT_MS = envMs('E2E_HEALTH_ATTEMPT_TIMEOUT_MS', 10_000);
const PAGE_TIMEOUT_MS = envMs('E2E_PAGE_TIMEOUT_MS', 25_000);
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

async function fetchWithTimeout(url, timeoutMs) {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), timeoutMs);
  try {
    return await fetch(url, { signal: controller.signal, redirect: 'manual' });
  } finally {
    clearTimeout(timer);
  }
}

/**
 * Poll a probe until it returns HTTP 200, or the shared cold-start budget is exhausted.
 * Uses exponential backoff between attempts and a short per-attempt timeout so a hung
 * cold-start TCP connection cannot burn the whole budget in one request.
 */
async function waitForProbe(path, label, startedAt, deadlineMs) {
  let attempt = 0;
  let delayMs = 1_000;

  while (true) {
    attempt += 1;
    const now = Date.now();
    const remainingMs = deadlineMs - now;
    if (remainingMs <= 0) {
      throw new Error(
        `E2E cold-start gate timed out waiting for ${label} (${path}) after ${COLD_START_TIMEOUT_MS}ms. ` +
        `On Azure F1 this usually means the app or SQL Serverless is still waking; retry or raise E2E_COLD_START_TIMEOUT_MS.`
      );
    }

    const attemptTimeoutMs = Math.min(HEALTH_ATTEMPT_TIMEOUT_MS, remainingMs);
    const elapsedMs = now - startedAt;
    console.log(
      `[smoke] ${label}: attempt ${attempt}, ${elapsedMs}ms elapsed, ` +
      `${remainingMs}ms budget left (attempt timeout ${attemptTimeoutMs}ms)...`
    );

    try {
      const res = await fetchWithTimeout(`${BASE}${path}`, attemptTimeoutMs);
      if (res.ok) {
        console.log(`[smoke] ${label}: OK (${res.status}) after ${attempt} attempt(s), ${Date.now() - startedAt}ms`);
        return;
      }
      console.log(`[smoke] ${label}: got HTTP ${res.status}, will retry...`);
    } catch (err) {
      const reason = err?.name === 'AbortError' ? `timed out after ${attemptTimeoutMs}ms` : (err?.message || String(err));
      console.log(`[smoke] ${label}: not ready (${reason}), will retry...`);
    }

    const sleepFor = Math.min(delayMs, Math.max(0, deadlineMs - Date.now()));
    if (sleepFor <= 0) continue;
    await sleep(sleepFor);
    delayMs = Math.min(delayMs * 2, 8_000);
  }
}

async function waitForColdStart() {
  const startedAt = Date.now();
  const deadlineMs = startedAt + COLD_START_TIMEOUT_MS;
  console.log(
    `[smoke] Cold-start gate: polling ${BASE}/healthz for up to ${COLD_START_TIMEOUT_MS}ms ` +
    `(E2E_COLD_START_TIMEOUT_MS). Later Playwright steps keep the short ${PAGE_TIMEOUT_MS}ms timeout.`
  );
  // /healthz is liveness-only (no DB) — wakes the F1 App Service process.
  await waitForProbe('/healthz', '/healthz (liveness)', startedAt, deadlineMs);
  // /readyz confirms DB connectivity — covers Azure SQL Serverless auto-resume after idle.
  await waitForProbe('/readyz', '/readyz (DB readiness)', startedAt, deadlineMs);
  console.log('[smoke] Cold-start gate passed; continuing with normal short timeouts.');
}

async function main() {
  await waitForColdStart();

  const browser = await chromium.launch(launchOpts);
  const ctx = await browser.newContext({ viewport: { width: 1280, height: 800 } });
  const page = await ctx.newPage();
  page.setDefaultTimeout(PAGE_TIMEOUT_MS);

  const errors = [];
  page.on('pageerror', err => errors.push(`pageerror: ${err.message}`));
  page.on('console', msg => {
    if (msg.type() === 'error') errors.push(`console.error: ${msg.text()}`);
  });

  // 1. Public landing page, demo video, dark mode toggle
  await page.goto(`${BASE}/`, { waitUntil: 'networkidle' });
  assert((await page.locator('video source[src*="jobmise-demo.mp4"]').count()) === 1, 'Landing page missing demo video');
  assert((await page.locator('video[preload="none"]').count()) === 1, 'Demo video should use preload=none');
  assert((await page.locator('video[poster*="jobmise-demo-poster"]').count()) === 1, 'Demo video missing poster');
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

  // Exercise Study Studio flashcards + Rapid-Fire Quiz + BYO Transcript Self-Review + no-live-AI toggle
  await page.click('#load-gap-template');
  await page.check('input[name="noLiveAiPolicy"]');
  await page.click('#drill-next');
  await page.click('#study-tab-quiz');
  const quizOpt = page.locator('#quiz-options .study-quiz-option').first();
  if (await quizOpt.count() > 0) {
    await quizOpt.click();
    assert((await page.locator('#quiz-feedback:not([hidden])').count()) === 1, 'Study Studio quiz feedback did not appear');
  }
  await page.fill('#byo-transcript-text', 'Interviewer: Tell me about a migration.\nMe: When I joined our legacy service had outages. My goal was zero downtime. I built a pipeline that reduced latency by 40%.');
  await page.fill('#byo-transcript-mins', '2');
  await page.click('#byo-transcript-submit');
  await page.waitForSelector('#transcript-review-output:not([hidden])', { timeout: 10000 });
  const trOutText = await page.locator('#transcript-review-output').innerText();
  assert(trOutText.includes('STAR signals:'), 'BYO Transcript self-review output missing STAR signals');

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
