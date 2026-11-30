/**
 * JobHunt HQ — Cloudflare Email Routing Worker ($0/month)
 *
 * Forwards incoming ATS confirmation, rejection, and interview invite emails
 * (Workday, Lever, Ashby, Workable, Greenhouse, NEOGOV, Microsoft Teams) to
 * JobHunt HQ's POST /api/v1/inbound/email endpoint without Gmail OAuth.
 *
 * Environment variables / secrets to configure in Cloudflare Workers:
 *   - JHQ_BASE_URL       e.g. https://app-jobtracker-riter-h9gph8h2bgd4ddbm.westus2-01.azurewebsites.net
 *   - JHQ_WEBHOOK_SECRET (optional) shared secret matching InboundEmail:WebhookSecret in Azure App Settings
 *   - JHQ_DEFAULT_TOKEN  (optional) fallback jhq_... inbound:email token if not encoded in plus-addressing
 *
 * Addressing pattern: track+<jhq_token>@yourdomain.com
 */
export default {
  async email(message, env, ctx) {
    const to = message.to || "";
    const plusMatch = to.match(/\+(jhq_[A-Za-z0-9_-]{20,})@/i);
    const token = plusMatch ? plusMatch[1] : env.JHQ_DEFAULT_TOKEN;
    if (!token) {
      message.setReject("Missing JobHunt HQ inbound token.");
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

    const res = await fetch(`${env.JHQ_BASE_URL}/api/v1/inbound/email`, {
      method: "POST",
      headers,
      body: JSON.stringify(payload)
    });

    if (!res.ok) {
      console.error("JobHunt HQ inbound webhook failed:", res.status, await res.text());
    }
  }
};
