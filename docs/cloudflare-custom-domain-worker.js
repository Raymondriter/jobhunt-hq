/**
 * JobMise — $0/month Cloudflare Worker Custom-Domain Reverse Proxy
 *
 * Keeps https://jobmise.com (and https://www.jobmise.com) in the browser
 * address bar while hosting JobMise on Azure App Service F1 Free tier
 * (which does not support native custom-domain bindings).
 *
 * Free tier budget: Cloudflare Workers Free includes 100,000 requests/day ($0/mo).
 *
 * === Quick Setup (after registering jobmise.com on Cloudflare Registrar) ===
 *
 * Option A — Simplest 60-second Redirect (no Worker needed):
 *   1. DNS: Add proxied A records for `@` and `www` pointing to `192.0.2.1`.
 *   2. Rules -> Redirect Rules -> Create Rule:
 *      - Match: Hostname equals `jobmise.com` OR `www.jobmise.com`
 *      - Dynamic redirect: concat("https://app-jobtracker-riter-h9gph8h2bgd4ddbm.westus2-01.azurewebsites.net", http.request.uri.path)
 *      - Preserve query string: ON, Status: 302 (or 301).
 *
 * Option B — Keep `https://jobmise.com` in the address bar ($0/mo Worker):
 *   1. DNS: Add proxied A records for `@` and `www` pointing to `192.0.2.1`.
 *   2. Workers & Pages -> Create Worker -> paste this file -> Deploy.
 *   3. Worker Settings -> Triggers -> Routes -> Add:
 *        - `jobmise.com/*`
 *        - `www.jobmise.com/*`
 */

const ORIGIN_HOST = "app-jobtracker-riter-h9gph8h2bgd4ddbm.westus2-01.azurewebsites.net";
const PUBLIC_HOST = "jobmise.com";

export default {
  async fetch(request) {
    const incomingUrl = new URL(request.url);

    // Canonicalize www.jobmise.com -> jobmise.com
    if (incomingUrl.hostname.toLowerCase() === `www.${PUBLIC_HOST}`) {
      incomingUrl.hostname = PUBLIC_HOST;
      return Response.redirect(incomingUrl.toString(), 301);
    }

    const upstreamUrl = new URL(request.url);
    upstreamUrl.hostname = ORIGIN_HOST;
    upstreamUrl.protocol = "https:";

    const headers = new Headers(request.headers);
    headers.set("Host", ORIGIN_HOST);
    headers.set("X-Forwarded-Host", PUBLIC_HOST);
    headers.set("X-Forwarded-Proto", "https");

    // Rewrite Origin/Referer so ASP.NET Core anti-forgery & SameSite checks match cleanly.
    for (const h of ["Origin", "Referer"]) {
      const val = headers.get(h);
      if (val && val.includes(PUBLIC_HOST)) {
        headers.set(h, val.replaceAll(PUBLIC_HOST, ORIGIN_HOST));
      }
    }

    const upstreamRequest = new Request(upstreamUrl.toString(), {
      method: request.method,
      headers,
      body: request.method === "GET" || request.method === "HEAD" ? undefined : request.body,
      redirect: "manual",
    });

    const upstreamResponse = await fetch(upstreamRequest);
    const respHeaders = new Headers(upstreamResponse.headers);

    // Keep browser redirects on https://jobmise.com instead of leaking the azurewebsites.net host.
    const loc = respHeaders.get("Location");
    if (loc && loc.includes(ORIGIN_HOST)) {
      respHeaders.set("Location", loc.replaceAll(ORIGIN_HOST, PUBLIC_HOST));
    }

    // Rewrite any explicit Domain= attributes in Set-Cookie headers.
    const setCookies = typeof upstreamResponse.headers.getSetCookie === "function"
      ? upstreamResponse.headers.getSetCookie()
      : [];
    if (setCookies.length > 0) {
      respHeaders.delete("Set-Cookie");
      for (const cookie of setCookies) {
        respHeaders.append("Set-Cookie", cookie.replaceAll(ORIGIN_HOST, PUBLIC_HOST));
      }
    }

    return new Response(upstreamResponse.body, {
      status: upstreamResponse.status,
      statusText: upstreamResponse.statusText,
      headers: respHeaders,
    });
  },
};
