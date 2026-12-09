using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using JobHuntHQ.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace JobHuntHQ.Tests.Integration;

/// <summary>
/// Self-serve password reset (PR #37): unconfigured instances stay honest,
/// configured ones email a reset link without revealing whether the account exists.
/// </summary>
public class ForgotPasswordIntegrationTests
{
    private const string Confirmation =
        "If an account exists for that email address, we sent a password reset link";

    [Fact]
    public async Task Unconfigured_GetShowsNotice_AndValidPostRedirectsWithoutEmail()
    {
        using var factory = new ForgotPasswordWebFactory(emailEnabled: false);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        var get = await client.GetAsync("/Identity/Account/ForgotPassword");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var getHtml = await get.Content.ReadAsStringAsync();
        Assert.Contains("Password reset unavailable", getHtml);
        Assert.DoesNotContain("Send reset link", getHtml);
        Assert.DoesNotContain(Confirmation, getHtml);

        var token = await ReadAntiforgeryTokenAsync(client, "/Identity/Account/Login");
        var post = await PostForgotPasswordAsync(client, token, "someone@example.com");

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal("/Identity/Account/Login", post.Headers.Location?.ToString());
        Assert.Empty(factory.Capture.Calls);
    }

    [Fact]
    public async Task Configured_GetShowsForm_InvalidEmailDoesNotSend_UnknownEmailConfirmsWithoutSending()
    {
        using var factory = new ForgotPasswordWebFactory(emailEnabled: true);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        var get = await client.GetAsync("/Identity/Account/ForgotPassword");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var getHtml = await get.Content.ReadAsStringAsync();
        Assert.Contains("Forgot your password?", getHtml);
        Assert.Contains("Send reset link", getHtml);
        Assert.DoesNotContain("Password reset unavailable", getHtml);

        var token = ReadAntiforgeryToken(getHtml);
        var invalid = await PostForgotPasswordAsync(client, token, "not-an-email");
        Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
        var invalidHtml = await invalid.Content.ReadAsStringAsync();
        Assert.DoesNotContain(Confirmation, invalidHtml);
        Assert.Contains("Send reset link", invalidHtml);
        Assert.Empty(factory.Capture.Calls);

        var unknown = await PostForgotPasswordAsync(client, token, "missing-person@example.com");
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        var unknownHtml = await unknown.Content.ReadAsStringAsync();
        Assert.Contains(Confirmation, unknownHtml);
        Assert.DoesNotContain("missing-person@example.com", unknownHtml);
        Assert.DoesNotContain("Send reset link", unknownHtml);
        Assert.Empty(factory.Capture.Calls);
    }

    [Fact]
    public async Task Configured_KnownUser_EmailsTrimmedAddressWithResetCode_AndPageDoesNotEchoTheCode()
    {
        using var factory = new ForgotPasswordWebFactory(emailEnabled: true);
        await factory.SeedUserAsync("reset.user@example.com");
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        var token = await ReadAntiforgeryTokenAsync(client, "/Identity/Account/ForgotPassword");
        var post = await PostForgotPasswordAsync(client, token, "  Reset.User@example.com  ");

        Assert.Equal(HttpStatusCode.OK, post.StatusCode);
        var html = await post.Content.ReadAsStringAsync();
        Assert.Contains(Confirmation, html);
        Assert.DoesNotContain("reset.user@example.com", html, StringComparison.OrdinalIgnoreCase);

        var call = Assert.Single(factory.Capture.Calls);
        Assert.Equal("https://api.resend.com/emails", call.Url);
        Assert.Equal("re_test_secret_key_123", call.AuthorizationParameter);

        var body = JsonSerializer.Deserialize<JsonElement>(call.Body);
        // Lookup is case-insensitive; the mailed address is the trimmed input, not a rewritten canonical form.
        Assert.Equal("Reset.User@example.com", body.GetProperty("to")[0].GetString());
        Assert.Equal("Reset your JobMise password", body.GetProperty("subject").GetString());
        Assert.Equal(ResendEmailSender.DefaultFromAddress, body.GetProperty("from").GetString());

        var emailHtml = body.GetProperty("html").GetString() ?? "";
        Assert.Contains("If you didn't request this, you can safely ignore this email.", emailHtml);
        var code = ExtractResetCode(emailHtml);
        Assert.True(code.Length >= 16, "Reset code was missing or too short to be a real token.");
        Assert.DoesNotContain(code, html);
        Assert.DoesNotContain("TestPass2026", emailHtml);
    }

    [Fact]
    public async Task Configured_KnownUser_StillConfirmsWhenResendRejects()
    {
        using var factory = new ForgotPasswordWebFactory(emailEnabled: true)
        {
            ResendStatus = HttpStatusCode.UnprocessableEntity
        };
        await factory.SeedUserAsync("rejected@example.com");
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        var token = await ReadAntiforgeryTokenAsync(client, "/Identity/Account/ForgotPassword");
        var post = await PostForgotPasswordAsync(client, token, "rejected@example.com");

        Assert.Equal(HttpStatusCode.OK, post.StatusCode);
        var html = await post.Content.ReadAsStringAsync();
        Assert.Contains(Confirmation, html);
        Assert.DoesNotContain("rejected@example.com", html);
        var call = Assert.Single(factory.Capture.Calls);
        Assert.Contains("rejected@example.com", call.Body);
    }

    private static async Task<string> ReadAntiforgeryTokenAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ReadAntiforgeryToken(await response.Content.ReadAsStringAsync());
    }

    private static string ReadAntiforgeryToken(string html)
    {
        var match = Regex.Match(
            html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
            RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            match = Regex.Match(
                html,
                "value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"",
                RegexOptions.IgnoreCase);
        }

        Assert.True(match.Success, "Antiforgery token was not rendered.");
        return System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static Task<HttpResponseMessage> PostForgotPasswordAsync(HttpClient client, string token, string email)
    {
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["__RequestVerificationToken"] = token
        });
        return client.PostAsync("/Identity/Account/ForgotPassword", form);
    }

    private static string ExtractResetCode(string emailHtml)
    {
        var match = Regex.Match(emailHtml, @"/Identity/Account/ResetPassword\?code=([A-Za-z0-9_\-]+)");
        Assert.True(match.Success, $"Reset link was missing from the email body: {emailHtml}");
        return match.Groups[1].Value;
    }
}

internal sealed class CapturedResendCall
{
    public required string Url { get; init; }
    public required string? AuthorizationParameter { get; init; }
    public required string Body { get; init; }
}

internal sealed class ResendCapture
{
    public List<CapturedResendCall> Calls { get; } = new();
}

internal sealed class RecordingResendHandler : HttpMessageHandler
{
    private readonly ResendCapture _capture;
    private readonly Func<HttpStatusCode> _status;

    public RecordingResendHandler(ResendCapture capture, Func<HttpStatusCode> status)
    {
        _capture = capture;
        _status = status;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null
            ? ""
            : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (_capture.Calls)
        {
            _capture.Calls.Add(new CapturedResendCall
            {
                Url = request.RequestUri?.ToString() ?? "",
                AuthorizationParameter = request.Headers.Authorization?.Parameter,
                Body = body
            });
        }

        return new HttpResponseMessage(_status())
        {
            Content = new StringContent("{\"message\":\"stub\"}")
        };
    }
}

internal sealed class ForgotPasswordWebFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"jhq-forgot-{Guid.NewGuid():N}");
    private readonly bool _emailEnabled;

    public ForgotPasswordWebFactory(bool emailEnabled)
    {
        _emailEnabled = emailEnabled;
        Directory.CreateDirectory(_tempDir);
    }

    public ResendCapture Capture { get; } = new();

    public HttpStatusCode ResendStatus { get; set; } = HttpStatusCode.OK;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={Path.Combine(_tempDir, "test.db")}");
        builder.UseSetting("BlobStorage:LocalFolder", Path.Combine(_tempDir, "resumes"));
        builder.UseSetting("BlobStorage:LocalRecordingsFolder", Path.Combine(_tempDir, "recordings"));
        builder.UseSetting("APPLICATIONINSIGHTS_CONNECTION_STRING", "");
        if (_emailEnabled)
        {
            builder.UseSetting("Resend:ApiKey", "re_test_secret_key_123");
        }

        builder.ConfigureServices(services =>
        {
            services.AddHttpClient<ResendEmailSender>()
                .ConfigurePrimaryHttpMessageHandler(() => new RecordingResendHandler(Capture, () => ResendStatus));
        });
    }

    public async Task SeedUserAsync(string email)
    {
        using var scope = Services.CreateScope();
        var userMgr = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        var created = await userMgr.CreateAsync(user, "TestPass2026!#");
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(error => error.Description)));
    }

    public new void Dispose()
    {
        base.Dispose();
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch (IOException)
        {
            // Another handle can briefly keep the sqlite file; the next run uses a new directory.
        }
    }
}
