const JOBMISE_BASE = "https://jobmise.com";

document.addEventListener("DOMContentLoaded", async () => {
  const badge = document.getElementById("ats-badge");
  const companyEl = document.getElementById("f-company");
  const titleEl = document.getElementById("f-title");
  const textEl = document.getElementById("f-text");
  const sendBtn = document.getElementById("send-btn");
  const statusEl = document.getElementById("status-msg");

  let tabUrl = "";

  try {
    const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
    if (!tab || !tab.id || !tab.url || !/^https?:/i.test(tab.url)) {
      badge.textContent = "Unsupported tab";
      statusEl.textContent = "Open a job posting (http/https) to capture it.";
      statusEl.hidden = false;
      sendBtn.disabled = true;
      return;
    }

    tabUrl = tab.url;
    const results = await chrome.scripting.executeScript({
      target: { tabId: tab.id },
      files: ["extractors.js"]
    });

    const data = results && results[0] && results[0].result;
    if (data) {
      badge.textContent = data.ats || "Detected";
      companyEl.value = data.company || "";
      titleEl.value = data.title || "";
      textEl.value = data.text || "";
    }
  } catch (err) {
    badge.textContent = "Manual mode";
    statusEl.textContent = "Could not read this page automatically — you can still paste details above.";
    statusEl.hidden = false;
  }

  sendBtn.addEventListener("click", () => {
    const params = new URLSearchParams();
    if (tabUrl) params.set("url", tabUrl);
    if (companyEl.value.trim()) params.set("company", companyEl.value.trim());
    if (titleEl.value.trim()) params.set("title", titleEl.value.trim());
    if (textEl.value.trim()) params.set("text", textEl.value.trim().slice(0, 3500));

    const target = `${JOBMISE_BASE}/Applications/AddPosting?${params.toString()}`;
    chrome.tabs.create({ url: target });
    window.close();
  });
});
