/**
 * JobMise — Cloudflare Email Routing Worker ($0/month)
 *
 * Forwards incoming ATS confirmation, rejection, and interview invite emails
 * (Workday, Lever, Ashby, Workable, Greenhouse, NEOGOV, Microsoft Teams) to
 * JobMise's POST /api/v1/inbound/email endpoint without Gmail OAuth.
 *
 * Environment variables / secrets to configure in Cloudflare Workers:
 *   - JHQ_BASE_URL       e.g. https://jobmise.com
 *   - JHQ_WEBHOOK_SECRET (optional) shared secret matching InboundEmail:WebhookSecret in Azure App Settings
 *   - JHQ_DEFAULT_TOKEN  (optional) fallback jhq_... inbound:email token if not encoded in plus-addressing
 *
 * Addressing pattern: track+<jhq_token>@jobmise.com
 */
export default {
  async email(message, env, ctx) {
    const to = (message.to || "").trim();
    const plusMatch = to.match(/^track\+(jhq_[A-Za-z0-9_-]{20,})@jobmise\.com$/i);
    const token = plusMatch ? plusMatch[1] : env.JHQ_DEFAULT_TOKEN;
    if (!token) {
      message.setReject("Unknown address. Forward to track+<your_inbound_token>@jobmise.com.");
      return;
    }

    const rawText = await new Response(message.raw).text();
    const payload = {
      from: message.from || "",
      subject: message.headers.get("subject") || "",
      body: rawText.slice(0, 40000)
    };

    const headers = {
      "Authorization": `Bearer ${token}`,
      "Content-Type": "application/json"
    };
    if (env.JHQ_WEBHOOK_SECRET) {
      headers["X-JobHunt-Webhook-Secret"] = env.JHQ_WEBHOOK_SECRET;
    }

    const baseUrl = (env.JHQ_BASE_URL || "https://jobmise.com").replace(/\/$/, "");
    const res = await fetch(`${baseUrl}/api/v1/inbound/email`, {
      method: "POST",
      headers,
      body: JSON.stringify(payload)
    });

    if (!res.ok) {
      console.error("JobMise inbound webhook failed:", res.status, await res.text());
    }
  }
};
