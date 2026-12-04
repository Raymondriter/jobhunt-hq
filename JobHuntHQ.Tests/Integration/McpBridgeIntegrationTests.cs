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
        Assert.Equal(2, tools.Count);
        Assert.Contains(tools, t => t.GetProperty("name").GetString() == "list_applications");
        Assert.Contains(tools, t => t.GetProperty("name").GetString() == "get_application");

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
    }
}
