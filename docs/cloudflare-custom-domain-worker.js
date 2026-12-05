/**
 * JobMise — $0/month Cloudflare Worker Custom-Domain Reverse Proxy + Static Edge Cache
 *
 * Keeps https://jobmise.com (and https://www.jobmise.com) in the browser
 * address bar while hosting JobMise on Azure App Service F1 Free tier
 * (which does not support native custom-domain bindings), and offloads static
 * assets (/media/*, /css/*, /js/*, /lib/*, /favicon*, /llms.txt, /robots.txt,
 * /sitemap.xml) to Cloudflare's global edge cache to preserve F1 CPU minutes.
 */

const ORIGIN_HOST = "app-jobtracker-riter-h9gph8h2bgd4ddbm.westus2-01.azurewebsites.net";
const PUBLIC_HOST = "jobmise.com";

function getStaticCacheTtl(pathname) {
  if (
    pathname.startsWith("/media/") ||
    pathname.startsWith("/css/") ||
    pathname.startsWith("/js/") ||
    pathname.startsWith("/lib/") ||
    pathname.startsWith("/favicon")
  ) {
    return 86400; // 24 hours at Cloudflare edge (saves Azure F1 Free CPU)
  }
  if (pathname === "/llms.txt" || pathname === "/robots.txt" || pathname === "/sitemap.xml") {
    return 300; // 5 minutes
  }
  return 0;
}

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

    const isReadMethod = request.method === "GET" || request.method === "HEAD";
    const staticTtl = isReadMethod ? getStaticCacheTtl(incomingUrl.pathname) : 0;

    const headers = new Headers(request.headers);
    headers.set("Host", ORIGIN_HOST);
    headers.set("X-Forwarded-Host", PUBLIC_HOST);
    headers.set("X-Forwarded-Proto", "https");

    if (staticTtl > 0) {
      // Never forward session cookies/auth tokens on public static assets so Cloudflare edge cache hits cleanly.
      headers.delete("Cookie");
      headers.delete("Authorization");
    } else {
      // Rewrite Origin/Referer so ASP.NET Core anti-forgery & SameSite checks match cleanly.
      for (const h of ["Origin", "Referer"]) {
        const val = headers.get(h);
        if (val && val.includes(PUBLIC_HOST)) {
          headers.set(h, val.replaceAll(PUBLIC_HOST, ORIGIN_HOST));
        }
      }
    }

    const upstreamRequest = new Request(upstreamUrl.toString(), {
      method: request.method,
      headers,
      body: isReadMethod ? undefined : request.body,
      redirect: "manual",
    });

    const fetchInit = staticTtl > 0
      ? {
          cf: {
            cacheEverything: true,
            cacheTtlByStatus: { "200-299": staticTtl, "404": 60, "500-599": 0 },
          },
        }
      : undefined;

    const upstreamResponse = await fetch(upstreamRequest, fetchInit);
    const respHeaders = new Headers(upstreamResponse.headers);

    if (staticTtl > 0) {
      respHeaders.set("X-JobMise-Edge-Cache", "eligible");
    }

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
