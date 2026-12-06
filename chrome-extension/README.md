# JobMise Chrome Extension (Manifest V3)

1-click job posting capture for **LinkedIn, Greenhouse, Lever, Ashby, Workday, and Workable** — strictly honoring JobMise's **never-submit** rule (zero form-filling, zero auto-apply, zero background tracking).

## Privacy & Permissions
- Uses only `"activeTab"` and `"scripting"` — runs **only** when you click the JobMise toolbar icon on the current tab.
- Zero remote code execution (100% Chrome Web Store Manifest V3 compliant).
- Privacy Policy: `https://jobmise.com/Home/Privacy`

## Try Locally Right Now (30 seconds)
1. Open Chrome and go to `chrome://extensions`.
2. Toggle **Developer mode** ON (top right).
3. Click **Load unpacked** and select this `chrome-extension/` folder.
4. Visit any job posting on LinkedIn, Greenhouse, Lever, Ashby, Workday, or Workable and click **JobMise Capture**.

## Packaging for Chrome Web Store ($5 one-time developer fee)
```bash
cd chrome-extension && zip -r ../jobmise-chrome-extension-v1.0.0.zip manifest.json popup.html popup.js extractors.js
```
Upload the `.zip` in the [Chrome Web Store Developer Dashboard](https://chrome.google.com/webstore/devconsole), link `https://jobmise.com/Home/Privacy`, and complete the Limited Use declaration.
