using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JobHuntHQ.Data;
using JobHuntHQ.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace JobHuntHQ.Tests.Integration;

public sealed class JobHuntWebFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"jhq-int-test-{Guid.NewGuid():N}");

    public JobHuntWebFactory()
    {
        Directory.CreateDirectory(_tempDir);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={Path.Combine(_tempDir, "test.db")}");
        builder.UseSetting("BlobStorage:LocalFolder", Path.Combine(_tempDir, "resumes"));
        builder.UseSetting("BlobStorage:LocalRecordingsFolder", Path.Combine(_tempDir, "recordings"));
        builder.UseSetting("BlobStorage:MaxRecordingBytes", (125L * 1024 * 1024).ToString());
        builder.UseSetting("BlobStorage:MaxRecordingBytesPerUser", (250L * 1024 * 1024).ToString());
        builder.UseSetting("APPLICATIONINSIGHTS_CONNECTION_STRING", "");
    }

    public async Task<(string UserId, string RawToken)> SeedUserWithTokenAsync(string email, string scopes)
    {
        using var scope = Services.CreateScope();
        var userMgr = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var user = await userMgr.FindByEmailAsync(email);
        if (user is null)
        {
            user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            var createRes = await userMgr.CreateAsync(user, "TestPass2026!#");
            Assert.True(createRes.Succeeded);
        }

        var (raw, prefix, hash) = ApiToken.Generate();
        db.ApiTokens.Add(new ApiToken
        {
            UserId = user.Id,
            Name = $"Test-{scopes}",
            TokenPrefix = prefix,
            TokenHash = hash,
            Scopes = scopes,
            CreatedUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return (user.Id, raw);
    }

    public new void Dispose()
    {
        base.Dispose();
        try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}

public class ApiAndSecurityIntegrationTests : IClassFixture<JobHuntWebFactory>
{
    private readonly JobHuntWebFactory _factory;

    public ApiAndSecurityIntegrationTests(JobHuntWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SecurityHeaders_Health_OpenApi_AndBranded404_WorkEndToEnd()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var health = await client.GetAsync("/healthz");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("nosniff", health.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", health.Headers.GetValues("X-Frame-Options").Single());
        Assert.True(health.Headers.Contains("Content-Security-Policy"));
        Assert.True(health.Headers.Contains("X-Correlation-Id"));

        var ready = await client.GetAsync("/readyz");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);

        var openapi = await client.GetAsync("/api/v1/openapi.json");
        Assert.Equal(HttpStatusCode.OK, openapi.StatusCode);
        var spec = await openapi.Content.ReadAsStringAsync();
        Assert.Contains("Never auto-submits", spec);

        var apiDocs = await client.GetAsync("/api/docs");
        Assert.Equal(HttpStatusCode.OK, apiDocs.StatusCode);
        var docsHtml = await apiDocs.Content.ReadAsStringAsync();
        Assert.Contains("Never-submit invariant", docsHtml);
        Assert.Contains("/api/v1/sync/outcome", docsHtml);

        var notFound = await client.GetAsync("/nonexistent-route-xyz-404");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        var html404 = await notFound.Content.ReadAsStringAsync();
        Assert.Contains("We couldn't find that page", html404);

        // Never-submit invariant: no submit endpoint exists.
        var submitAttempt = await client.PostAsync("/api/v1/submit", null);
        Assert.Equal(HttpStatusCode.NotFound, submitAttempt.StatusCode);

        // Home demo video stays off the wire until play: poster + preload=none.
        var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        var homeHtml = await home.Content.ReadAsStringAsync();
        Assert.Contains("preload=\"none\"", homeHtml);
        Assert.Contains("jobmise-demo-poster.webp", homeHtml);
        Assert.DoesNotContain("autoplay", homeHtml, StringComparison.OrdinalIgnoreCase);

        var poster = await client.GetAsync("/media/jobmise-demo-poster.webp");
        Assert.Equal(HttpStatusCode.OK, poster.StatusCode);
        Assert.Contains("max-age=31536000", poster.Headers.CacheControl?.ToString() ?? "");

        // Public interactive guest demo sandbox loads anonymously without DB writes.
        var demo = await client.GetAsync("/demo");
        Assert.Equal(HttpStatusCode.OK, demo.StatusCode);
        var demoHtml = await demo.Content.ReadAsStringAsync();
        Assert.Contains("JobMise Interactive Sandbox", demoHtml);
        Assert.Contains("Northstar Cloud", demoHtml);
        Assert.Contains("Study Studio", demoHtml);

        // Public SEO guides & Terms of Service render anonymously.
        var guidesIndex = await client.GetAsync("/guides");
        Assert.Equal(HttpStatusCode.OK, guidesIndex.StatusCode);
        var mcpGuide = await client.GetAsync("/guides/connect-claude-cursor-mcp");
        Assert.Equal(HttpStatusCode.OK, mcpGuide.StatusCode);
        Assert.Contains("com.jobmise/jobmise-mcp", await mcpGuide.Content.ReadAsStringAsync());

        var terms = await client.GetAsync("/Home/Terms");
        Assert.Equal(HttpStatusCode.OK, terms.StatusCode);
        Assert.Contains("Terms of Service", await terms.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ApiV1_IdempotentSync_NeverDowngradesInterview_AndEnforcesTenantIsolation()
    {
        var (_, tokenA) = await _factory.SeedUserWithTokenAsync(
            "alice@example.com",
            "profile:read,profile:write,applications:read,applications:write,packets:generate");
        var (_, tokenB) = await _factory.SeedUserWithTokenAsync(
            "bob@example.com",
            "profile:read,profile:write,applications:read,applications:write,packets:generate");
        var (_, calTokenA) = await _factory.SeedUserWithTokenAsync("alice@example.com", ApiToken.CalendarScope);

        var clientA = _factory.CreateClient();
        clientA.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);

        var clientB = _factory.CreateClient();
        clientB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenB);

        // 1. Sync batch with 1 Interview + 1 Interrupted (must stay Saved, never inflate Applied)
        var batchPayload = new
        {
            items = new object[]
            {
                new
                {
                    attemptId = "att-interview-1",
                    outcome = "interview",
                    company = "Northstar Cloud",
                    roleTitle = "Senior .NET Engineer",
                    interviewRounds = new[]
                    {
                        new { roundNumber = 1, roundType = "Recruiter Screen", scheduledLocal = "2026-12-01T09:00:00", timeZoneLabel = "EST", durationMinutes = 30 }
                    }
                },
                new
                {
                    attemptId = "att-blocked-1",
                    outcome = "interrupted",
                    company = "PauseCorp",
                    roleTitle = "Backend Engineer",
                    blockingQuestion = "Confirm on-call rotation expectations"
                }
            }
        };

        var r1 = await clientA.PostAsJsonAsync("/api/v1/sync/batch", batchPayload);
        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        var j1 = await r1.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, j1.GetProperty("createdCount").GetInt32());

        // 2. Replay same batch -> 0 duplicates!
        var r2 = await clientA.PostAsJsonAsync("/api/v1/sync/batch", batchPayload);
        var j2 = await r2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, j2.GetProperty("createdCount").GetInt32());
        Assert.Equal(2, j2.GetProperty("totalTracked").GetInt32());

        // 3. Replaying outcome="confirmed" on Northstar Cloud MUST NOT downgrade Interview -> Applied!
        var downgradeAttempt = await clientA.PostAsJsonAsync("/api/v1/sync/outcome", new
        {
            attemptId = "att-interview-1",
            outcome = "confirmed",
            company = "Northstar Cloud",
            roleTitle = "Senior .NET Engineer"
        });
        Assert.Equal(HttpStatusCode.OK, downgradeAttempt.StatusCode);
        var dgJson = await downgradeAttempt.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Interview", dgJson.GetProperty("application").GetProperty("status").GetString());
        var aliceAppId = dgJson.GetProperty("application").GetProperty("id").GetInt32();

        // 4. Verify interrupted item stayed Saved with blockingQuestion
        var savedList = await clientA.GetFromJsonAsync<JsonElement>("/api/v1/applications?status=Saved");
        Assert.Equal(1, savedList.GetProperty("count").GetInt32());
        Assert.Equal("Confirm on-call rotation expectations", savedList.GetProperty("items")[0].GetProperty("blockingQuestion").GetString());

        // 5. Cross-tenant IDOR check: Bob MUST get 404 on Alice's application & 0 rows in Bob's export!
        var bobSteal = await clientB.GetAsync($"/api/v1/applications/{aliceAppId}");
        Assert.Equal(HttpStatusCode.NotFound, bobSteal.StatusCode);
        var bobExport = await clientB.GetFromJsonAsync<JsonElement>("/api/v1/export");
        Assert.Equal(0, bobExport.GetProperty("applications").GetArrayLength());

        // 6. Calendar feed scope isolation: general token -> 404; calendar:read token -> 200 text/calendar!
        var anonClient = _factory.CreateClient();
        var wrongScopeFeed = await anonClient.GetAsync($"/calendar/feed/{tokenA}.ics");
        Assert.Equal(HttpStatusCode.NotFound, wrongScopeFeed.StatusCode);

        var validFeed = await anonClient.GetAsync($"/calendar/feed/{calTokenA}.ics");
        Assert.Equal(HttpStatusCode.OK, validFeed.StatusCode);
        var icsBody = await validFeed.Content.ReadAsStringAsync();
        Assert.Contains("Northstar Cloud", icsBody);

        // 7. Analytics endpoint reflects Alice's isolated funnel (1 submitted Interview, 1 Saved)
        var analyticsA = await clientA.GetFromJsonAsync<JsonElement>("/api/v1/analytics");
        Assert.Equal(2, analyticsA.GetProperty("totalTracked").GetInt32());
        Assert.Equal(1, analyticsA.GetProperty("submittedCount").GetInt32());
        Assert.Equal(1, analyticsA.GetProperty("interviewOrOfferCount").GetInt32());
    }

    [Fact]
    public async Task ApiV1_ResumeUpload_RejectsNonPdf_AndIsIdempotentForPdf()
    {
        var (_, token) = await _factory.SeedUserWithTokenAsync("resume.tester@example.com", "applications:read,applications:write");
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Non-PDF rejected
        using (var badForm = new MultipartFormDataContent())
        {
            badForm.Add(new StringContent("Bad Resume"), "name");
            var txtContent = new ByteArrayContent("not a pdf"u8.ToArray());
            txtContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
            badForm.Add(txtContent, "file", "notes.txt");
            var badResp = await client.PostAsync("/api/v1/resumes", badForm);
            Assert.Equal(HttpStatusCode.BadRequest, badResp.StatusCode);
        }

        // Valid PDF uploaded -> 201 created=true; re-upload -> 200 created=false (idempotent)
        MultipartFormDataContent MakePdfForm()
        {
            var f = new MultipartFormDataContent();
            f.Add(new StringContent("Primary 2026"), "name");
            var pdf = new ByteArrayContent("%PDF-1.4\n%%EOF\n"u8.ToArray());
            pdf.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            f.Add(pdf, "file", "resume.pdf");
            return f;
        }

        using var f1 = MakePdfForm();
        var r1 = await client.PostAsync("/api/v1/resumes", f1);
        Assert.Equal(HttpStatusCode.Created, r1.StatusCode);

        using var f2 = MakePdfForm();
        var r2 = await client.PostAsync("/api/v1/resumes", f2);
        Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        var j2 = await r2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(j2.GetProperty("created").GetBoolean());
    }

    [Fact]
    public async Task ApiV1_InboundEmailWebhook_EnforcesScope_PromotesInterview_AndHarvestsAnswers()
    {
        var (_, generalToken) = await _factory.SeedUserWithTokenAsync("inbound.tester@example.com", "applications:write");
        var (_, inboundToken) = await _factory.SeedUserWithTokenAsync("inbound.tester@example.com", ApiToken.InboundEmailScope);

        var wrongClient = _factory.CreateClient();
        wrongClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", generalToken);
        var denied = await wrongClient.PostAsJsonAsync("/api/v1/inbound/email", new { subject = "Thanks for applying to Acme", body = "Received." });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", inboundToken);

        var workablePayload = new
        {
            from = "Workable <noreply@candidates.workablemail.com>",
            subject = "Thanks for applying to Cobalt Systems",
            body = "Your application for the Senior .NET Developer job was submitted successfully.\nSalary expectations: 140000\n[\"Yes\"] Are you legally authorized to work in the US?"
        };
        var r1 = await client.PostAsJsonAsync("/api/v1/inbound/email", workablePayload);
        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        var j1 = await r1.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(j1.GetProperty("created").GetBoolean());
        Assert.True(j1.GetProperty("harvestedStandingAnswers").GetInt32() >= 2);
        Assert.Equal("Applied", j1.GetProperty("application").GetProperty("status").GetString());

        // Now forward a Teams interview invite for the same role -> promotes to Interview + schedules Round 1!
        var interviewPayload = new
        {
            from = "Jordan Lee <jordan@cobalt.example>",
            subject = "Your interview with Cobalt Systems – Senior .NET Developer",
            body = "We confirm your interview for the Senior .NET Developer role at Cobalt Systems.\nDate & time: Tue, Dec 1, 2026 at 10:00 AM EST\nDuration: 30m\nhttps://teams.microsoft.com/l/meetup-join/cobalt-demo"
        };
        var r2 = await client.PostAsJsonAsync("/api/v1/inbound/email", interviewPayload);
        Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        var j2 = await r2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(j2.GetProperty("created").GetBoolean());
        Assert.Equal("Interview", j2.GetProperty("application").GetProperty("status").GetString());
        Assert.Equal(1, j2.GetProperty("application").GetProperty("interviewRoundsCount").GetInt32());
    }

    [Fact]
    public async Task LlmsTxt_ExposesOneLinkAiQuickstartContract()
    {
        var client = _factory.CreateClient();
        var resp = await client.GetAsync("/llms.txt");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadAsStringAsync();
        Assert.Contains("JobMise", body);
        Assert.Contains("/api/v1/openapi.json", body);
        Assert.Contains("GET /api/v1/profile", body);
        Assert.Contains("POST /api/v1/fit-check", body);
        Assert.Contains("POST /api/v1/sync/outcome", body);
        Assert.Contains("no submit endpoint", body, StringComparison.OrdinalIgnoreCase);
    }
}
