using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JobHuntHQ.Data;
using JobHuntHQ.Models;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace JobHuntHQ.Tests.Integration;

public class McpBridgeIntegrationTests : IClassFixture<JobHuntWebFactory>
{
    private readonly JobHuntWebFactory _factory;

    public McpBridgeIntegrationTests(JobHuntWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task McpEndpoint_IsFeatureFlaggedOffByDefault_Returns404()
    {
        var (_, token) = await _factory.SeedUserWithTokenAsync("mcp.off@example.com", "applications:read");
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var resp = await client.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "initialize" });
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task McpEndpoint_EnforcesBearerAuth_Scope_AndTenantIsolation_WhenEnabled()
    {
        using var enabledFactory = _factory.WithWebHostBuilder(b =>
            b.UseSetting("FeatureFlags:McpBridgeEnabled", "true"));

        var (aliceId, aliceReadToken) = await _factory.SeedUserWithTokenAsync("mcp.alice@example.com", "applications:read");
        var (_, aliceWrongScopeToken) = await _factory.SeedUserWithTokenAsync("mcp.alice.scope@example.com", "profile:read");
        var (bobId, bobReadToken) = await _factory.SeedUserWithTokenAsync("mcp.bob@example.com", "applications:read");

        int aliceAppId;
        int bobAppId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var a1 = new JobApplication
            {
                UserId = aliceId,
                Company = "Northstar Cloud",
                RoleTitle = "Senior .NET Engineer",
                Status = ApplicationStatus.Interview,
                ElevatorPitch = "60s pitch for Northstar",
                NoLiveAiPolicy = true,
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow
            };
            var b1 = new JobApplication
            {
                UserId = bobId,
                Company = "Secret Bob Corp",
                RoleTitle = "Principal Engineer",
                Status = ApplicationStatus.Offer,
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow
            };
            db.JobApplications.AddRange(a1, b1);
            await db.SaveChangesAsync();
            aliceAppId = a1.Id;
            bobAppId = b1.Id;
        }

        // 1. Missing token -> 401
        var anon = enabledFactory.CreateClient();
        var unauth = await anon.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "tools/list" });
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        // 2. Wrong scope -> 403
        var wrongScope = enabledFactory.CreateClient();
        wrongScope.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", aliceWrongScopeToken);
        var forbidden = await wrongScope.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 2, method = "tools/list" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // 3. Valid token: initialize + tools/list (strictly read-only)
        var alice = enabledFactory.CreateClient();
        alice.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", aliceReadToken);

        var initResp = await alice.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 3, method = "initialize" });
        Assert.Equal(HttpStatusCode.OK, initResp.StatusCode);
        var initJson = await initResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("jobmise-mcp", initJson.GetProperty("result").GetProperty("serverInfo").GetProperty("name").GetString());

        var listToolsResp = await alice.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 4, method = "tools/list" });
        Assert.Equal(HttpStatusCode.OK, listToolsResp.StatusCode);
        var tools = (await listToolsResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("result").GetProperty("tools").EnumerateArray().ToList();
        Assert.Equal(6, tools.Count);
        Assert.Contains(tools, t => t.GetProperty("name").GetString() == "list_applications");
        Assert.Contains(tools, t => t.GetProperty("name").GetString() == "get_application");
        Assert.Contains(tools, t => t.GetProperty("name").GetString() == "get_profile");
        Assert.Contains(tools, t => t.GetProperty("name").GetString() == "get_interview_packet");
        Assert.Contains(tools, t => t.GetProperty("name").GetString() == "list_stories");
        Assert.Contains(tools, t => t.GetProperty("name").GetString() == "get_analytics");

        // 4. list_applications returns ONLY Alice's application (not Bob's)
        var listAppsResp = await alice.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 5,
            method = "tools/call",
            @params = new { name = "list_applications", arguments = new { status = "Interview", search = "Northstar" } }
        });
        Assert.Equal(HttpStatusCode.OK, listAppsResp.StatusCode);
        var listAppsRpc = await listAppsResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(listAppsRpc.GetProperty("result").GetProperty("isError").GetBoolean());
        var listText = listAppsRpc.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        var listData = JsonSerializer.Deserialize<JsonElement>(listText);
        Assert.Equal(1, listData.GetProperty("count").GetInt32());
        Assert.Equal("Northstar Cloud", listData.GetProperty("items")[0].GetProperty("company").GetString());
        Assert.DoesNotContain("Secret Bob Corp", listText);

        // 5. get_application returns Alice's app details
        var getOwnResp = await alice.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 6,
            method = "tools/call",
            @params = new { name = "get_application", arguments = new { id = aliceAppId } }
        });
        var getOwnRpc = await getOwnResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(getOwnRpc.GetProperty("result").GetProperty("isError").GetBoolean());
        var ownText = getOwnRpc.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        Assert.Contains("60s pitch for Northstar", ownText);

        // 6. Cross-tenant isolation: Alice requesting Bob's app ID -> isError: true
        var getBobResp = await alice.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 7,
            method = "tools/call",
            @params = new { name = "get_application", arguments = new { id = bobAppId } }
        });
        var getBobRpc = await getBobResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(getBobRpc.GetProperty("result").GetProperty("isError").GetBoolean());
        Assert.DoesNotContain("Secret Bob Corp", getBobRpc.ToString());

        // Sanity check Bob can read his own app
        var bob = enabledFactory.CreateClient();
        bob.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bobReadToken);
        var bobOwnResp = await bob.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 8,
            method = "tools/call",
            @params = new { name = "get_application", arguments = new { id = bobAppId } }
        });
        var bobOwnRpc = await bobOwnResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(bobOwnRpc.GetProperty("result").GetProperty("isError").GetBoolean());

        // 7. get_profile enforces profile:read scope
        var profileDeniedResp = await alice.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 9,
            method = "tools/call",
            @params = new { name = "get_profile", arguments = new { } }
        });
        var profileDeniedRpc = await profileDeniedResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(profileDeniedRpc.GetProperty("result").GetProperty("isError").GetBoolean());
        Assert.Contains("profile:read", profileDeniedRpc.ToString());

        // With profile:read + applications:read, get_profile succeeds and get_interview_packet returns fact-locked Markdown
        var (carolId, carolToken) = await _factory.SeedUserWithTokenAsync("mcp-carol@example.com", "applications:read,profile:read");
        int carolAppId;
        using (var scope = enabledFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.SearchProfiles.Add(new SearchProfile
            {
                UserId = carolId,
                TargetRoles = "Staff Backend Engineer",
                PayFloor = 180000,
                RemotePreference = "Fully remote",
                MustHaves = "C#, Azure"
            });
            var carolApp = new JobApplication
            {
                UserId = carolId,
                Company = "Meridian Cloud",
                RoleTitle = "Staff Backend Engineer",
                Status = ApplicationStatus.Interview,
                ElevatorPitch = "Carol's 60s pitch"
            };
            db.JobApplications.Add(carolApp);
            await db.SaveChangesAsync();
            carolAppId = carolApp.Id;
        }

        var carol = enabledFactory.CreateClient();
        carol.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", carolToken);

        var carolProfileResp = await carol.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 10,
            method = "tools/call",
            @params = new { name = "get_profile", arguments = new { } }
        });
        var carolProfileRpc = await carolProfileResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(carolProfileRpc.GetProperty("result").GetProperty("isError").GetBoolean());
        var carolProfileText = carolProfileRpc.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        Assert.Contains("Staff Backend Engineer", carolProfileText);
        Assert.Contains("180000", carolProfileText);

        var carolPacketResp = await carol.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 11,
            method = "tools/call",
            @params = new { name = "get_interview_packet", arguments = new { id = carolAppId } }
        });
        var carolPacketRpc = await carolPacketResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(carolPacketRpc.GetProperty("result").GetProperty("isError").GetBoolean());
        var carolPacketMd = carolPacketRpc.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        Assert.Contains("packetType: interview-prep", carolPacketMd);
        Assert.Contains("Meridian Cloud", carolPacketMd);

        // Cross-tenant isolation on get_interview_packet: Carol cannot fetch Bob's packet
        var carolBobPacketResp = await carol.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 12,
            method = "tools/call",
            @params = new { name = "get_interview_packet", arguments = new { id = bobAppId } }
        });
        var carolBobPacketRpc = await carolBobPacketResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(carolBobPacketRpc.GetProperty("result").GetProperty("isError").GetBoolean());
        Assert.DoesNotContain("Secret Bob Corp", carolBobPacketRpc.ToString());

        // 8. list_stories & get_analytics enforce tenant isolation
        using (var scope = enabledFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StoryBankItems.Add(new StoryBankItem
            {
                UserId = carolId,
                Title = "Carol Azure Migration",
                Tags = "Azure, SQL",
                Action = "Built zero-downtime pipeline",
                Result = "Cut deploy downtime to 0"
            });
            db.StoryBankItems.Add(new StoryBankItem
            {
                UserId = bobId,
                Title = "Bob Secret Story",
                Tags = "Secret"
            });
            await db.SaveChangesAsync();
        }

        var carolStoriesResp = await carol.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 13,
            method = "tools/call",
            @params = new { name = "list_stories", arguments = new { search = "Azure" } }
        });
        var carolStoriesRpc = await carolStoriesResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(carolStoriesRpc.GetProperty("result").GetProperty("isError").GetBoolean());
        var storiesText = carolStoriesRpc.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        Assert.Contains("Carol Azure Migration", storiesText);
        Assert.DoesNotContain("Bob Secret Story", storiesText);

        var carolAnalyticsResp = await carol.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 14,
            method = "tools/call",
            @params = new { name = "get_analytics", arguments = new { } }
        });
        var carolAnalyticsRpc = await carolAnalyticsResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(carolAnalyticsRpc.GetProperty("result").GetProperty("isError").GetBoolean());
        var analyticsText = carolAnalyticsRpc.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        Assert.Contains("\"totalTracked\":1", analyticsText);
    }
}
