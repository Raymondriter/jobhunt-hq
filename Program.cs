using Azure.Identity;
using Azure.Storage.Blobs;
using JobHuntHQ.Data;
using JobHuntHQ.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// Application Insights (M3). The connection string comes from the
// APPLICATIONINSIGHTS_CONNECTION_STRING app setting in Azure — nothing is
// hard-coded. Registration is conditional on a connection string being
// configured: the 3.x (OpenTelemetry-based) exporter throws at startup when
// none is set, unlike the classic 2.x SDK which quietly disabled itself.
// With this guard the app runs everywhere; in Azure, where the setting
// exists, telemetry flows.
var appInsightsConfigured =
    !string.IsNullOrWhiteSpace(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"])
    || !string.IsNullOrWhiteSpace(builder.Configuration["ApplicationInsights:ConnectionString"]);
if (appInsightsConfigured)
{
    builder.Services.AddApplicationInsightsTelemetry();
}
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
var useSqlite = builder.Environment.IsDevelopment()
    && connectionString.Contains(".db", StringComparison.OrdinalIgnoreCase);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    if (useSqlite)
    {
        options.UseSqlite(connectionString);
    }
    else
    {
        options.UseSqlServer(connectionString, sqlOptions =>
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 6,
                maxRetryDelay: TimeSpan.FromSeconds(15),
                errorNumbersToAdd: null));
    }
});

builder.Services.AddDefaultIdentity<IdentityUser>(options => options.SignIn.RequireConfirmedAccount = false)
    .AddEntityFrameworkStores<ApplicationDbContext>();

// Antiforgery + TempData cookies: SecurePolicy=Always outside Development.
var cookieSecurePolicy = CookieSecurePolicies.ForEnvironment(builder.Environment.IsDevelopment());
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.SecurePolicy = cookieSecurePolicy;
});
builder.Services.Configure<CookieTempDataProviderOptions>(options =>
{
    options.Cookie.SecurePolicy = cookieSecurePolicy;
});

// Blob Storage for resume PDFs (M3) and interview recordings (M6 Interview Vault).
// Authentication is DefaultAzureCredential: in Azure the AZURE_CLIENT_ID app
// setting points it at this app's user-assigned managed identity, so there are
// no storage account keys anywhere; locally it falls back to developer
// credentials (Azure CLI / Visual Studio sign-in) or optional Development-only
// LocalFolder / LocalRecordingsFolder paths.
builder.Services.Configure<BlobStorageOptions>(
    builder.Configuration.GetSection(BlobStorageOptions.SectionName));
var localBlobFolder = builder.Environment.IsDevelopment()
    ? builder.Configuration[$"{BlobStorageOptions.SectionName}:{nameof(BlobStorageOptions.LocalFolder)}"]
    : null;
var localRecordingsFolder = builder.Environment.IsDevelopment()
    ? builder.Configuration[$"{BlobStorageOptions.SectionName}:{nameof(BlobStorageOptions.LocalRecordingsFolder)}"]
    : null;
if (string.IsNullOrWhiteSpace(localRecordingsFolder) && !string.IsNullOrWhiteSpace(localBlobFolder))
{
    // Sibling of the resumes folder when only LocalFolder is configured (tests).
    var resumeRoot = Path.IsPathRooted(localBlobFolder)
        ? localBlobFolder
        : Path.Combine(builder.Environment.ContentRootPath, localBlobFolder);
    localRecordingsFolder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(resumeRoot)) ?? resumeRoot, "recordings");
}

var useLocalBlobs = !string.IsNullOrWhiteSpace(localBlobFolder) || !string.IsNullOrWhiteSpace(localRecordingsFolder);
if (useLocalBlobs)
{
    if (!string.IsNullOrWhiteSpace(localBlobFolder))
    {
        var resolvedFolder = Path.IsPathRooted(localBlobFolder)
            ? localBlobFolder
            : Path.Combine(builder.Environment.ContentRootPath, localBlobFolder);
        builder.Services.AddScoped<IResumeStorageService>(_ => new LocalResumeStorageService(resolvedFolder));
    }
    else
    {
        // Recordings-only local folder (unusual); still need a resume storage impl for DI.
        builder.Services.AddScoped<IResumeStorageService>(_ =>
            new LocalResumeStorageService(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "resumes")));
    }

    var resolvedRecordingsFolder = Path.IsPathRooted(localRecordingsFolder!)
        ? localRecordingsFolder!
        : Path.Combine(builder.Environment.ContentRootPath, localRecordingsFolder!);
    builder.Services.AddScoped<IRecordingStorageService>(_ => new LocalRecordingStorageService(resolvedRecordingsFolder));
}
else
{
    builder.Services.AddSingleton(sp =>
    {
        var options = sp.GetRequiredService<IOptions<BlobStorageOptions>>().Value;
        return new BlobServiceClient(new Uri(options.ServiceUri), new DefaultAzureCredential());
    });
    builder.Services.AddScoped<IResumeStorageService, ResumeStorageService>();
    builder.Services.AddScoped<IRecordingStorageService, RecordingStorageService>();
}

builder.Services.AddScoped<RecordingUploadValidator>();

// Allow interview recording uploads up to MaxRecordingBytes (+ multipart overhead).
// Action [RequestSizeLimit] uses MaxRecordingRequestBytes; keep FormOptions/Kestrel in sync.
var configuredMaxRecording = builder.Configuration.GetValue<long?>(
    $"{BlobStorageOptions.SectionName}:{nameof(BlobStorageOptions.MaxRecordingBytes)}")
    ?? BlobStorageOptions.DefaultMaxRecordingBytes;
var uploadCeiling = Math.Max(
    configuredMaxRecording + (5L * 1024 * 1024),
    BlobStorageOptions.MaxRecordingRequestBytes);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = uploadCeiling;
});
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = uploadCeiling;
});

// M4: deterministic fit check + bring-your-own-AI packet generation.
// Phase 2: resume PDF text extraction for the packet, and the SSRF-guarded
// posting-page fetcher. Auto-redirect is disabled on the fetcher's handler
// because PostingFetchService follows redirects manually, re-validating
// every hop against its SSRF guards.
builder.Services.AddScoped<UserDataPurgeService>();
builder.Services.AddHttpClient<ResendEmailSender>();
builder.Services.AddTransient<Microsoft.AspNetCore.Identity.UI.Services.IEmailSender>(sp => sp.GetRequiredService<ResendEmailSender>());
builder.Services.AddScoped<FitCheckService>();
builder.Services.AddScoped<AiPacketService>();
builder.Services.AddScoped<InterviewPacketService>();
builder.Services.AddScoped<ResumeTextService>();
builder.Services.AddHttpClient<PostingFetchService>()
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

builder.Services.AddControllersWithViews();

var app = builder.Build();

// Apply pending EF Core migrations at startup. Wrapped in try/catch: if the
// database is unreachable the app should still start (the landing page works;
// Identity and data pages will fail until the database is back), and the
// failure must be visible in the logs rather than a silent crash loop.
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (useSqlite)
        {
            Directory.CreateDirectory(Path.Combine(app.Environment.ContentRootPath, "App_Data"));
            db.Database.EnsureCreated();
        }
        else
        {
            db.Database.Migrate();
        }
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogWarning(ex, "Initial database migration attempt did not complete (Azure SQL AutoPause may still be waking up). Scheduling background retry.");
        if (!useSqlite)
        {
            _ = Task.Run(async () =>
            {
                foreach (var delaySeconds in new[] { 20, 30, 45 })
                {
                    await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
                    try
                    {
                        using var retryScope = app.Services.CreateScope();
                        var retryDb = retryScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                        await retryDb.Database.MigrateAsync();
                        logger.LogInformation("Background database migration succeeded after Azure SQL wake-up.");
                        return;
                    }
                    catch (Exception retryEx)
                    {
                        logger.LogWarning(retryEx, "Background database migration retry failed; will retry if attempts remain.");
                    }
                }
            });
        }
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Enterprise HTTP security headers & request correlation IDs ($0).
app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-Id"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > 64)
    {
        correlationId = Guid.NewGuid().ToString("N")[..16];
    }
    context.TraceIdentifier = correlationId;
    context.Response.OnStarting(() =>
    {
        var headers = context.Response.Headers;
        headers["X-Correlation-Id"] = correlationId;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        if (!headers.ContainsKey("Content-Security-Policy"))
        {
            headers["Content-Security-Policy"] =
                "default-src 'self'; " +
                "script-src 'self' 'unsafe-inline' https://static.cloudflareinsights.com; " +
                "style-src 'self' 'unsafe-inline'; " +
                "img-src 'self' data: https:; " +
                "media-src 'self'; " +
                "font-src 'self' data:; " +
                "connect-src 'self' https://cloudflareinsights.com; " +
                "frame-ancestors 'none'; " +
                "base-uri 'self'; " +
                "form-action 'self'";
        }
        return Task.CompletedTask;
    });
    await next();
});

app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");

app.UseHttpsRedirection();
// Long-lived cache for /media (demo video + poster): content is versioned by
// filename and changes rarely. Saves App Service F1 outbound on repeat visits.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        if (ctx.Context.Request.Path.StartsWithSegments("/media"))
        {
            ctx.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
        }
    }
});

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Serve /favicon.ico cleanly via /favicon.svg so browsers never log a 404.
app.MapGet("/favicon.ico", () => Results.Redirect("/favicon.svg", permanent: true));

// Instant liveness probe — zero DB touch so Azure never wakes SQL Serverless unnecessarily.
app.MapGet("/healthz", () => Results.Ok(new
{
    status = "ok",
    service = "jobhunt-hq",
    utc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
}));

// Readiness probe — verifies database connectivity cleanly.
app.MapGet("/readyz", async (ApplicationDbContext db) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync();
        return canConnect
            ? Results.Ok(new { status = "ready", database = "connected", utc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ") })
            : Results.Json(new { status = "warming_up", database = "unavailable" }, statusCode: 503);
    }
    catch
    {
        return Results.Json(new { status = "warming_up", database = "unavailable" }, statusCode: 503);
    }
});

// Public OpenAPI 3.0.3 schema for /api/v1 (read + prepare + idempotent sync; never-submit).
app.MapGet("/api/v1/openapi.json", (HttpContext ctx) =>
{
    var serverUrl = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
    return Results.Ok(new
    {
        openapi = "3.0.3",
        info = new
        {
            title = "JobMise API",
            version = "1.0.0",
            description = "Bring-your-own-AI job search API. Read, fit-check, prepare packets, and sync outcomes idempotently. Never auto-submits applications."
        },
        servers = new[] { new { url = serverUrl } },
        components = new
        {
            securitySchemes = new
            {
                bearerAuth = new { type = "http", scheme = "bearer", bearerFormat = "jhq_token" }
            }
        },
        security = new[] { new { bearerAuth = Array.Empty<string>() } },
        paths = new Dictionary<string, object>
        {
            ["/api/v1/profile"] = new { get = new { summary = "Get search profile (profile:read)" }, put = new { summary = "Upsert search profile (profile:write)" } },
            ["/api/v1/applications"] = new { get = new { summary = "List applications (applications:read)" }, post = new { summary = "Create application (applications:write)" } },
            ["/api/v1/applications/{id}"] = new { get = new { summary = "Get application" }, patch = new { summary = "Update application" }, delete = new { summary = "Delete application" } },
            ["/api/v1/applications/{id}/packet"] = new { get = new { summary = "Generate Application AI Packet (.md or .json)" } },
            ["/api/v1/applications/{id}/interview-packet"] = new { get = new { summary = "Generate Interview AI Packet (.md or .json)" } },
            ["/api/v1/postings"] = new { post = new { summary = "Capture posting with SSRF-guarded fetch & fit check" } },
            ["/api/v1/fit-check"] = new { post = new { summary = "Run ad-hoc deterministic fit check" } },
            ["/api/v1/resumes"] = new { get = new { summary = "List resume versions" }, post = new { summary = "Upload resume PDF (multipart/form-data)" } },
            ["/api/v1/stories"] = new { get = new { summary = "List STAR Story Bank" }, post = new { summary = "Upsert STAR Story Bank item" } },
            ["/api/v1/sync/outcome"] = new { post = new { summary = "Idempotent single application outcome sync" } },
            ["/api/v1/sync/batch"] = new { post = new { summary = "Idempotent batch outcome sync (up to 200 items)" } },
            ["/api/v1/sync/workspace"] = new { post = new { summary = "Idempotent full workspace sync (profile + applications + stories)" } },
            ["/api/v1/inbound/email"] = new { post = new { summary = "Signed inbound ATS email forwarding webhook (inbound:email)" } },
            ["/api/v1/analytics"] = new { get = new { summary = "Pipeline conversion funnel, 6-week velocity, and insights (applications:read)" } },
            ["/api/v1/export"] = new { get = new { summary = "Full JSON data portability export" } }
        }
    });
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapRazorPages();

app.Run();

public partial class Program { }
