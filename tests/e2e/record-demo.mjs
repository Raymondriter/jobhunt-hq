// Record a crisp, repeatable JobMise product walkthrough video + WebP poster.
//
// Usage (against a running local or staging JobMise instance):
//   BASE_URL=http://127.0.0.1:5099 NODE_PATH=tests/e2e/node_modules node tests/e2e/record-demo.mjs
//
// Outputs:
//   wwwroot/media/jobmise-demo.mp4
//   wwwroot/media/jobmise-demo-poster.webp

import { chromium } from 'playwright';
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';

const BASE_URL = (process.env.BASE_URL || 'http://127.0.0.1:5099').replace(/\/$/, '');
const REPO_ROOT = path.resolve(process.cwd());
const MEDIA_DIR = path.join(REPO_ROOT, 'wwwroot', 'media');
const OUT_MP4 = path.join(MEDIA_DIR, 'jobmise-demo.mp4');
const OUT_POSTER = path.join(MEDIA_DIR, 'jobmise-demo-poster.webp');

const WIDTH = 1280;
const HEIGHT = 720;

const STAMP = Date.now();
const EMAIL = `demo.walkthrough.${STAMP}@example.com`;
const PASSWORD = `DemoPass!${STAMP}Aa1`;

async function setCaption(page, step, text) {
  await page.evaluate(
    ({ s, t }) => {
      let bar = document.getElementById('jm-demo-caption');
      if (!bar) {
        bar = document.createElement('div');
        bar.id = 'jm-demo-caption';
        Object.assign(bar.style, {
          position: 'fixed',
          left: '50%',
          bottom: '22px',
          transform: 'translateX(-50%)',
          zIndex: '999999',
          display: 'flex',
          alignItems: 'center',
          gap: '10px',
          padding: '10px 18px',
          borderRadius: '999px',
          background: 'rgba(15, 23, 42, 0.92)',
          color: '#f8fafc',
          border: '1px solid rgba(56, 189, 248, 0.45)',
          boxShadow: '0 10px 28px rgba(2, 6, 23, 0.45)',
          fontFamily: '-apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif',
          fontSize: '14px',
          fontWeight: '500',
          letterSpacing: '0.01em',
          backdropFilter: 'blur(8px)',
          maxWidth: '90vw',
          whiteSpace: 'nowrap',
        });
        document.body.appendChild(bar);
      }
      bar.innerHTML = `<span style="background:#0284c7;color:#fff;font-size:11px;font-weight:700;padding:3px 8px;border-radius:999px;letter-spacing:0.04em;text-transform:uppercase;">${s}</span><span>${t}</span>`;
    },
    { s: step, t: text }
  );
}

async function smoothScroll(page, toY, steps = 18, stepDelay = 55) {
  const startY = await page.evaluate(() => window.scrollY);
  for (let i = 1; i <= steps; i++) {
    const t = i / steps;
    const eased = t < 0.5 ? 2 * t * t : 1 - Math.pow(-2 * t + 2, 2) / 2;
    const y = Math.round(startY + (toY - startY) * eased);
    await page.evaluate((pos) => window.scrollTo(0, pos), y);
    await page.waitForTimeout(stepDelay);
  }
}

async function seedDemoData(browser) {
  const ctx = await browser.newContext({ viewport: { width: WIDTH, height: HEIGHT } });
  const page = await ctx.newPage();

  // 1. Register fresh fictional demo account (exact proven pattern from smoke.mjs / ui-audit.mjs)
  console.log('  [seed] Registering fictional user...');
  await page.goto(`${BASE_URL}/Identity/Account/Register`, { waitUntil: 'networkidle' });
  await page.fill('input[name="Input.Email"]', EMAIL);
  await page.fill('input[name="Input.Password"]', PASSWORD);
  await page.fill('input[name="Input.ConfirmPassword"]', PASSWORD);
  await Promise.all([
    page.waitForNavigation({ waitUntil: 'networkidle' }),
    page.click('main button[type="submit"]'),
  ]);

  // 2. Upload a clean fictional resume PDF & auto-fill Search Profile
  console.log('  [seed] Uploading fictional resume PDF...');
  const tmpPdf = path.join(os.tmpdir(), `jobmise-demo-resume-${STAMP}.pdf`);
  const pdfPage = await browser.newPage();
  await pdfPage.setContent(
    '<html><body><h1>Alex Rivera</h1><p>Senior .NET & Cloud Engineer — 10+ years in C#, ASP.NET Core, Azure, SQL Server, PostgreSQL, Distributed Systems, React, TypeScript, OpenTelemetry, Remote (US).</p></body></html>'
  );
  await pdfPage.pdf({ path: tmpPdf, format: 'Letter' });
  await pdfPage.close();

  await page.goto(`${BASE_URL}/Resumes/Create`, { waitUntil: 'networkidle' });
  await page.fill('input[name="Name"]', 'Senior .NET Cloud 2026');
  await page.setInputFiles('input[type="file"]', tmpPdf);
  await Promise.all([
    page.waitForNavigation({ waitUntil: 'networkidle' }),
    page.click('main button[type="submit"]'),
  ]);
  fs.unlinkSync(tmpPdf);

  console.log('  [seed] Auto-filling Search Profile...');
  await page.goto(`${BASE_URL}/dashboard`, { waitUntil: 'networkidle' });
  await Promise.all([
    page.waitForNavigation({ waitUntil: 'networkidle' }),
    page.click('form[action*="AutoFillFromResume"] button[type="submit"]'),
  ]);

  // 3. Capture 4 realistic fictional postings via AddPosting (runs deterministic fit check!)
  let interviewAppId = null;
  const postings = [
    [
      'Redwood Analytics',
      'Lead .NET Engineer',
      'Own real-time query engines in C#, ASP.NET Core, PostgreSQL, Azure, and Distributed Systems. Pay: $170,000 - $195,000. Remote.',
    ],
    [
      'Cobalt Health',
      'Principal Solutions Architect',
      'Design HIPAA-compliant FHIR integrations with C#, ASP.NET Core, SQL Server, and Azure governance. Pay: $185,000 - $210,000. Remote.',
    ],
    [
      'Meridian Robotics',
      'Staff Platform Engineer',
      'Lead telemetry ingestion pipelines on Azure with C#, TypeScript, React, and OpenTelemetry. Pay: $190,000 - $220,000. Remote.',
    ],
    [
      'Northstar Cloud',
      'Senior Backend Engineer',
      'Build high-throughput distributed APIs in C#, ASP.NET Core, Azure, SQL Server, and Kubernetes. Pay: $175,000 - $205,000. Fully remote.',
    ],
  ];

  for (const [co, role, txt] of postings) {
    console.log(`  [seed] Adding ${co}...`);
    const bm = `${BASE_URL}/Applications/AddPosting?url=${encodeURIComponent(
      'https://careers.example.com/jobs/' + co.toLowerCase().replace(/\s+/g, '-')
    )}&company=${encodeURIComponent(co)}&title=${encodeURIComponent(role)}&text=${encodeURIComponent(txt)}`;
    await page.goto(bm, { waitUntil: 'networkidle' });
    await Promise.all([
      page.waitForNavigation({ waitUntil: 'networkidle' }),
      page.click('button:has-text("Save, check fit & prepare")'),
    ]);
    const m = page.url().match(/\/Prepare\/(\d+)/);
    if (m && co === 'Northstar Cloud') {
      interviewAppId = m[1];
    }
  }

  // 4. Add interview round, pitch & gap bridges on Northstar Cloud
  if (interviewAppId) {
    console.log(`  [seed] Populating Interview Prep for app #${interviewAppId}...`);
    await page.goto(`${BASE_URL}/Applications/Interview/${interviewAppId}`, { waitUntil: 'networkidle' });
    await page.fill('#round-type', 'Architecture & Panel Round');
    await page.fill('#round-when', '2026-12-10T11:00');
    await page.fill('#round-who', 'Jordan Taylor (Staff Eng) & Priya Nair (EM)');
    await Promise.all([
      page.waitForNavigation({ waitUntil: 'networkidle' }),
      page.click('button:has-text("Save interview round")'),
    ]);

    const gapBtn = page.locator('#load-gap-template');
    if ((await gapBtn.count()) > 0) {
      await gapBtn.click();
    }
    const policyChk = page.locator('input[name="noLiveAiPolicy"]');
    if ((await policyChk.count()) > 0) {
      await policyChk.check();
    }
    await Promise.all([
      page.waitForNavigation({ waitUntil: 'networkidle' }),
      page.click('button:has-text("Save pitch, gap bridges & policy")'),
    ]);
  }

  const storageState = await ctx.storageState();
  await ctx.close();
  return { storageState, interviewAppId };
}

async function main() {
  fs.mkdirSync(MEDIA_DIR, { recursive: true });
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'jobmise-demo-'));
  const posterPng = path.join(tmpDir, 'poster.png');

  const browser = await chromium.launch({ headless: true });
  try {
    console.log(`Seeding fictional demo data on ${BASE_URL}...`);
    const { storageState, interviewAppId } = await seedDemoData(browser);
    console.log(`Seeded demo account (interviewAppId=${interviewAppId}). Recording walkthrough...`);

    const ctx = await browser.newContext({
      viewport: { width: WIDTH, height: HEIGHT },
      storageState,
      recordVideo: { dir: tmpDir, size: { width: WIDTH, height: HEIGHT } },
    });
    const page = await ctx.newPage();

    // Scene 1: Dashboard (Light Mode) + Capture Poster
    await page.goto(`${BASE_URL}/dashboard`, { waitUntil: 'networkidle' });
    await page.waitForTimeout(700);
    await page.screenshot({ path: posterPng });
    await setCaption(page, '1 / 6 · Dashboard', 'JobMise — Calm command center for your entire job search');
    await page.waitForTimeout(2400);
    await smoothScroll(page, 420, 18, 50);
    await page.waitForTimeout(1600);
    await smoothScroll(page, 0, 12, 40);

    // Scene 2: Kanban Board + Dark Mode Toggle
    await page.goto(`${BASE_URL}/Applications/Board`, { waitUntil: 'networkidle' });
    await setCaption(page, '2 / 6 · Pipeline Board', 'Track every stage from Saved to Offer — Light & Dark mode');
    await page.waitForTimeout(2200);
    const themeBtn = page.locator('#theme-toggle');
    if ((await themeBtn.count()) > 0) {
      await themeBtn.click();
      await page.waitForTimeout(2000);
    }

    // Scene 3: Application Prepare — Deterministic Fit Check & Fact-Locked AI Packet
    if (interviewAppId) {
      await page.goto(`${BASE_URL}/Applications/Prepare/${interviewAppId}`, { waitUntil: 'networkidle' });
      await setCaption(page, '3 / 6 · Fit & AI Packet', 'Deterministic skill overlap + fact-locked AI prep packets');
      await page.waitForTimeout(2200);
      await smoothScroll(page, 560, 20, 50);
      await page.waitForTimeout(2200);

      // Scene 4: Guided Interview Prep
      await page.goto(`${BASE_URL}/Applications/Interview/${interviewAppId}`, { waitUntil: 'networkidle' });
      await setCaption(page, '4 / 6 · Interview Prep', 'Rounds, gap bridges, STAR stories & no-live-AI policy');
      await page.waitForTimeout(2200);
      await smoothScroll(page, 520, 20, 50);
      await page.waitForTimeout(2200);
    }

    // Scene 5: Search Profile & One-Link AI Connect (/llms.txt)
    await page.goto(`${BASE_URL}/Profile`, { waitUntil: 'networkidle' });
    await setCaption(page, '5 / 6 · One-Link AI Connect', 'Connect Claude, ChatGPT, Codex, or Antigravity via /llms.txt');
    await page.waitForTimeout(2000);
    await smoothScroll(page, 720, 22, 50);
    await page.waitForTimeout(2400);

    // Scene 6: Back to Landing (Dark Mode, crisp JobMise hero + never-submit rule)
    await page.goto(`${BASE_URL}/`, { waitUntil: 'networkidle' });
    await setCaption(page, '6 / 6 · JobMise', 'Prepare with your own AI. Apply as yourself. jobmise.com');
    await page.waitForTimeout(2800);

    const video = page.video();
    await ctx.close();
    const rawWebm = await video.path();

    console.log(`Transcoding ${rawWebm} -> ${OUT_MP4}...`);
    execFileSync(
      'ffmpeg',
      [
        '-y',
        '-i',
        rawWebm,
        '-c:v',
        'libx264',
        '-preset',
        'slow',
        '-crf',
        '24',
        '-pix_fmt',
        'yuv420p',
        '-movflags',
        '+faststart',
        '-an',
        OUT_MP4,
      ],
      { stdio: 'inherit' }
    );

    console.log(`Encoding poster ${posterPng} -> ${OUT_POSTER}...`);
    execFileSync('cwebp', ['-q', '85', posterPng, '-o', OUT_POSTER], { stdio: 'inherit' });

    const mp4Size = (fs.statSync(OUT_MP4).size / 1024).toFixed(1);
    const posterSize = (fs.statSync(OUT_POSTER).size / 1024).toFixed(1);
    console.log(`Done! Video: ${OUT_MP4} (${mp4Size} KB), Poster: ${OUT_POSTER} (${posterSize} KB)`);
  } finally {
    await browser.close();
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
