// Injected into the active tab ONLY when the user clicks the JobMise toolbar icon.
// Pure DOM extraction (no network calls, no form filling, never submits).
(() => {
  function clean(s) {
    return (s || "").replace(/\s+/g, " ").trim();
  }

  function pickText(selectors) {
    for (const sel of selectors) {
      const el = document.querySelector(sel);
      if (el && clean(el.innerText)) return clean(el.innerText);
    }
    return "";
  }

  function parseJsonLdJob() {
    for (const s of document.querySelectorAll('script[type="application/ld+json"]')) {
      try {
        const raw = JSON.parse(s.textContent || "");
        const list = Array.isArray(raw) ? raw : (raw["@graph"] || [raw]);
        for (const item of list) {
          if (item && (item["@type"] === "JobPosting" || (Array.isArray(item["@type"]) && item["@type"].includes("JobPosting")))) {
            const company = typeof item.hiringOrganization === "string"
              ? item.hiringOrganization
              : (item.hiringOrganization && item.hiringOrganization.name) || "";
            const title = item.title || "";
            const desc = (item.description || "").replace(/<[^>]+>/g, " ");
            return { company: clean(company), title: clean(title), text: clean(desc) };
          }
        }
      } catch {
        // Ignore malformed JSON-LD blocks
      }
    }
    return null;
  }

  const host = (location.hostname || "").toLowerCase();
  let ats = "Generic";
  let company = "";
  let title = "";
  let text = "";

  const ld = parseJsonLdJob();
  if (ld) {
    company = ld.company;
    title = ld.title;
    text = ld.text;
  }

  if (host.includes("linkedin.com")) {
    ats = "LinkedIn";
    title = title || pickText([".job-details-jobs-unified-top-card__job-title h1", "h1.t-24", "h1"]);
    company = company || pickText([".job-details-jobs-unified-top-card__company-name a", ".job-details-jobs-unified-top-card__company-name", ".topcard__org-name-link"]);
    text = text || pickText(["#job-details", ".jobs-description__content", ".description__text"]);
  } else if (host.includes("greenhouse.io")) {
    ats = "Greenhouse";
    title = title || pickText(["h1.app-title", "h1"]);
    company = company || pickText([".company-name"]) || (location.pathname.split("/").filter(Boolean)[0] || "");
    text = text || pickText(["#content", ".job-post-content", "main"]);
  } else if (host.includes("lever.co")) {
    ats = "Lever";
    title = title || pickText([".posting-headline h2", "h1", "h2"]);
    company = company || (location.pathname.split("/").filter(Boolean)[0] || "");
    text = text || pickText([".section-wrapper.page-full-width", ".content", "main"]);
  } else if (host.includes("ashbyhq.com")) {
    ats = "Ashby";
    title = title || pickText(["h1"]);
    company = company || (location.pathname.split("/").filter(Boolean)[0] || "");
    text = text || pickText(["main", "article"]);
  } else if (host.includes("myworkdayjobs.com") || host.includes("workday.com")) {
    ats = "Workday";
    title = title || pickText(['[data-automation-id="jobPostingHeader"]', "h2", "h1"]);
    company = company || host.split(".")[0];
    text = text || pickText(['[data-automation-id="jobPostingDescription"]', "main"]);
  } else if (host.includes("workable.com")) {
    ats = "Workable";
    title = title || pickText(['[data-ui="job-title"]', "h1"]);
    company = company || pickText(['[data-ui="company-name"]']) || (location.pathname.split("/").filter(Boolean)[0] || "");
    text = text || pickText(['[data-ui="job-description"]', "main"]);
  } else {
    title = title || pickText(["h1"]) || clean(document.title);
    text = text || pickText(["main", "article", "body"]);
  }

  // Strip leading "at " from company strings if present
  company = clean(company).replace(/^at\s+/i, "");

  return {
    ats,
    url: location.href,
    company: company.slice(0, 140),
    title: title.slice(0, 180),
    text: text.slice(0, 4500)
  };
})();
