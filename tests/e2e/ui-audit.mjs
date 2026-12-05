/**
 * JobMise — Permanent Playwright UI, Dark-Mode, Contrast & Responsive Regression Suite
 *
 * Verifies every major public & authenticated route in Light Mode, Dark Mode, and Mobile (390x844):
 *  - Zero horizontal overflow (scrollWidth <= innerWidth)
 *  - Single-row desktop header (height <= 88px — catches narrow-container nav wrapping)
 *  - WCAG 2.1 AA text contrast (>= 4.5:1) on headings, buttons, banners, pills, labels, and nav links
 *  - No unstyled tiny form inputs (< 30px tall) or transparent non-link submit buttons
 *  - Zero console.error, pageerror, or HTTP >= 400 runtime failures
 *
 * Run locally:
 *   E2E_BASE_URL=http://127.0.0.1:5229 node tests/e2e/ui-audit.mjs
 * Optional screenshot output:
 *   UI_AUDIT_SCREENSHOTS=/tmp/jobmise-ui-shots E2E_BASE_URL=http://127.0.0.1:5229 node tests/e2e/ui-audit.mjs
 */
import { chromium } from 'playwright';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const BASE = process.env.E2E_BASE_URL || 'http://127.0.0.1:5229';
const SHOT_DIR = process.env.UI_AUDIT_SCREENSHOTS || '';
const CHROME_MAC = '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome';
const launchOpts = { headless: true, args: ['--no-sandbox', '--disable-gpu'] };
if (!process.env.CI && fs.existsSync(CHROME_MAC)) {
  launchOpts.executablePath = CHROME_MAC;
}
if (SHOT_DIR) fs.mkdirSync(SHOT_DIR, { recursive: true });

function parseRgb(str) {
  const m = str && str.match(/rgba?\((\d+),\s*(\d+),\s*(\d+)(?:,\s*([\d.]+))?/);
  if (!m) return null;
  return [+m[1], +m[2], +m[3], m[4] !== undefined ? +m[4] : 1];
}
function luminance([r, g, b]) {
  const a = [r, g, b].map((v) => {
    v /= 255;
    return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4);
  });
  return 0.2126 * a[0] + 0.7152 * a[1] + 0.0722 * a[2];
}
function contrastRatio(fg, bg) {
  const l1 = luminance(fg), l2 = luminance(bg);
  return (Math.max(l1, l2) + 0.05) / (Math.min(l1, l2) + 0.05);
}

async function auditView(page, slug, url, { dark = false, mobile = false } = {}) {
  await page.setViewportSize(mobile ? { width: 390, height: 844 } : { width: 1366, height: 860 });
  await page.goto(url, { waitUntil: 'networkidle' });
  await page.evaluate((isDark) => {
    if (isDark) document.documentElement.setAttribute('data-theme', 'dark');
    else document.documentElement.removeAttribute('data-theme');
  }, dark);
  await page.waitForTimeout(260);

  const data = await page.evaluate(() => {
    const vw = window.innerWidth;
    const sw = document.documentElement.scrollWidth;
    const overflow = sw > vw + 2;
    const nav = document.querySelector('header, .site-header');
    const navHeight = nav ? Math.round(nav.getBoundingClientRect().height) : 0;

    const rawControls = [];
    for (const el of document.querySelectorAll('main input[type="text"], main input[type="email"], main input[type="password"], main button[type="submit"]')) {
      const r = el.getBoundingClientRect();
      if (r.width === 0 || r.height === 0) continue;
      const cs = getComputedStyle(el);
      if (el.tagName === 'BUTTON' && cs.backgroundColor === 'rgba(0, 0, 0, 0)' && !el.classList.contains('link-button')) {
        rawControls.push(`unstyled button "${el.textContent.trim().slice(0, 24)}"`);
      }
      if (el.tagName === 'INPUT' && r.height < 30) {
        rawControls.push(`tiny input#${el.id || el.name} (${Math.round(r.height)}px)`);
      }
    }

    const getEffectiveBg = (el) => {
      let cur = el;
      while (cur) {
        const bg = getComputedStyle(cur).backgroundColor;
        const m = bg.match(/rgba?\((\d+),\s*(\d+),\s*(\d+)(?:,\s*([\d.]+))?/);
        if (m && (m[4] === undefined || parseFloat(m[4]) > 0.1)) return bg;
        cur = cur.parentElement;
      }
      return 'rgb(255, 255, 255)';
    };

    const samples = [];
    for (const el of document.querySelectorAll('h1, h2, .flash-banner, .policy-banner, button.button, a.button, .nav-links a, .status-pill, .keyword-chip, main label')) {
      const r = el.getBoundingClientRect();
      if (r.width < 5 || r.height < 5) continue;
      const cs = getComputedStyle(el);
      if (cs.visibility === 'hidden' || cs.display === 'none' || parseFloat(cs.opacity) < 0.2) continue;
      samples.push({
        sel: el.tagName.toLowerCase() + (typeof el.className === 'string' && el.className.trim() ? '.' + el.className.trim().split(/\s+/)[0] : ''),
        text: (el.textContent || '').trim().slice(0, 28),
        fg: cs.color,
        bg: getEffectiveBg(el),
      });
    }
    return { vw, sw, overflow, navHeight, rawControls, samples };
  });

  const lowContrast = [];
  const seen = new Set();
  for (const s of data.samples) {
    const fg = parseRgb(s.fg), bg = parseRgb(s.bg);
    if (!fg || !bg) continue;
    const r = contrastRatio(fg, bg);
    if (r < 4.5) {
      const key = `${s.sel}|${s.fg}|${s.bg}`;
      if (!seen.has(key)) {
        seen.add(key);
        lowContrast.push(`${s.sel}("${s.text}")=${r.toFixed(2)}:1 [${s.fg} on ${s.bg}]`);
      }
    }
  }

  const tag = `${slug}${dark ? '-dark' : '-light'}${mobile ? '-mobile' : ''}`;
  if (SHOT_DIR) {
    await page.screenshot({ path: path.join(SHOT_DIR, `${tag}.png`), fullPage: false });
  }

  const failures = [];
  if (data.overflow) failures.push(`horizontal overflow (${data.sw}px > ${data.vw}px)`);
  if (!mobile && data.navHeight > 88) failures.push(`wrapping desktop navbar (${data.navHeight}px > 88px)`);
  if (data.rawControls.length > 0) failures.push(`unstyled controls: ${data.rawControls.join(', ')}`);
  if (lowContrast.length > 0) failures.push(`low contrast (<4.5:1): ${lowContrast.join('; ')}`);

  console.log(`${failures.length === 0 ? 'PASS' : 'FAIL'} | ${tag.padEnd(28)} | nav=${data.navHeight}px${failures.length ? ' | ' + failures.join(' ; ') : ''}`);
  return { tag, failures };
}

async function main() {
  const browser = await chromium.launch(launchOpts);
  const allFailures = [];
  const runtimeErrors = [];

  try {
    const ctx = await browser.newContext({ viewport: { width: 1366, height: 860 } });
    const page = await ctx.newPage();
    page.setDefaultTimeout(25000);

    page.on('console', (m) => { if (m.type() === 'error') runtimeErrors.push(`console.error: ${m.text()}`); });
    page.on('pageerror', (e) => runtimeErrors.push(`pageerror: ${e.message}`));
    page.on('response', (r) => { if (r.status() >= 400 && !r.url().includes('favicon')) runtimeErrors.push(`HTTP ${r.status()} ${r.url()}`); });

    const check = async (slug, url, opts) => {
      const res = await auditView(page, slug, url, opts);
      if (res.failures.length > 0) allFailures.push(`${res.tag}: ${res.failures.join(' ; ')}`);
    };

    // Public views
    await check('landing', `${BASE}/`, { dark: false });
    await check('landing', `${BASE}/`, { dark: true });
    await check('landing', `${BASE}/`, { mobile: true });
    await check('login', `${BASE}/Identity/Account/Login`, { dark: false });
    await check('login', `${BASE}/Identity/Account/Login`, { dark: true });
    await check('register', `${BASE}/Identity/Account/Register`, { dark: false });

    // Register & seed realistic user
    const stamp = Date.now().toString(36);
    await page.goto(`${BASE}/Identity/Account/Register`, { waitUntil: 'networkidle' });
    await page.fill('input[name="Input.Email"]', `uiaudit.${stamp}@example.com`);
    await page.fill('input[name="Input.Password"]', 'UiAudit2026!#');
    await page.fill('input[name="Input.ConfirmPassword"]', 'UiAudit2026!#');
    await Promise.all([page.waitForNavigation({ waitUntil: 'networkidle' }), page.click('main button[type="submit"]')]);

    let appId = '1';
    for (const [co, role, txt] of [
      ['IRIS Software Group', 'Senior Software Engineer - US', 'C#, ASP.NET Core, Azure, SQL Server, React, Kubernetes. Pay: $135,000 - $160,000. Remote.'],
      ['Northstar Cloud', 'Staff .NET Engineer', 'C#, .NET 10, Azure Functions, SQL Server, Vue 3, TypeScript. Pay: $150,000 - $175,000.'],
    ]) {
      const bm = `${BASE}/Applications/AddPosting?url=${encodeURIComponent('https://example.com/jobs/' + co.toLowerCase().replace(/\s+/g, '-'))}&company=${encodeURIComponent(co)}&title=${encodeURIComponent(role)}&text=${encodeURIComponent(txt)}`;
      await page.goto(bm, { waitUntil: 'networkidle' });
      await Promise.all([page.waitForNavigation({ waitUntil: 'networkidle' }), page.click('button:has-text("Save, check fit & prepare")')]);
      const m = page.url().match(/\/Prepare\/(\d+)/);
      if (m) appId = m[1];
    }

    const tmpPdf = path.join(os.tmpdir(), `ui-audit-${stamp}.pdf`);
    const pdfPage = await browser.newPage();
    await pdfPage.setContent('<html><body><h1>Alex Rivera</h1><p>Senior .NET Engineer: C#, ASP.NET Core, Azure, SQL Server, Vue 3, React, TypeScript.</p></body></html>');
    await pdfPage.pdf({ path: tmpPdf, format: 'Letter' });
    await pdfPage.close();
    await page.goto(`${BASE}/Resumes/Create`, { waitUntil: 'networkidle' });
    await page.fill('input[name="Name"]', 'Senior .NET 2026');
    await page.setInputFiles('input[type="file"]', tmpPdf);
    await Promise.all([page.waitForNavigation({ waitUntil: 'networkidle' }), page.click('main button[type="submit"]')]);
    fs.unlinkSync(tmpPdf);

    await page.goto(`${BASE}/Applications/Interview/${appId}`, { waitUntil: 'networkidle' });
    await page.fill('#round-type', 'Recruiter Screen');
    await page.fill('#round-when', '2026-12-08T10:00');
    await page.fill('#round-who', 'Jordan Taylor (TA Associate)');
    await Promise.all([page.waitForNavigation({ waitUntil: 'networkidle' }), page.click('button:has-text("Save interview round")')]);
    await page.click('#load-gap-template');
    await page.check('input[name="noLiveAiPolicy"]');
    await Promise.all([page.waitForNavigation({ waitUntil: 'networkidle' }), page.click('button:has-text("Save pitch, gap bridges & policy")')]);

    // Authenticated views
    await check('dashboard', `${BASE}/dashboard`, { dark: false });
    await check('dashboard', `${BASE}/dashboard`, { dark: true });
    await check('dashboard', `${BASE}/dashboard`, { mobile: true });
    await check('applications', `${BASE}/Applications`, { dark: false });
    await check('applications', `${BASE}/Applications`, { mobile: true });
    await check('board', `${BASE}/Board`, { dark: false });
    await check('board', `${BASE}/Board`, { dark: true });
    await check('interviews', `${BASE}/Interviews`, { dark: false });
    await check('interview-prep', `${BASE}/Applications/Interview/${appId}`, { dark: false });
    await check('interview-prep', `${BASE}/Applications/Interview/${appId}`, { dark: true });
    await check('interview-prep', `${BASE}/Applications/Interview/${appId}`, { mobile: true });
    await check('live-cheatsheet', `${BASE}/Applications/Interview/${appId}?live=true`, { dark: true });
    await check('profile', `${BASE}/Profile`, { dark: false });
    await check('profile', `${BASE}/Profile`, { dark: true });
    await check('profile', `${BASE}/Profile`, { mobile: true });
    await check('import', `${BASE}/Import`, { dark: false });

    if (runtimeErrors.length > 0) allFailures.push(`runtime errors: ${runtimeErrors.join('; ')}`);
  } finally {
    await browser.close();
  }

  if (allFailures.length > 0) {
    console.error(`\nUI AUDIT FAILED (${allFailures.length} issue(s)):\n - ` + allFailures.join('\n - '));
    process.exit(1);
  }
  console.log('\nPLAYWRIGHT UI & ACCESSIBILITY AUDIT PASSED (22/22 views, 0 contrast/overflow/nav/runtime issues)!');
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
