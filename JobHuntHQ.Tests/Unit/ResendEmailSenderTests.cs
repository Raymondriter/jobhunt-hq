using System.Net;
using System.Text.Json;
using JobHuntHQ.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class ResendEmailSenderTests
{
    private sealed class CapturingHandler : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastBody { get; private set; }
        public int CallCount { get; private set; }
        public HttpStatusCode ResponseStatus { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            LastRequest = request;
            LastBody = request.Content is not null
                ? await request.Content.ReadAsStringAsync(cancellationToken)
                : null;
            return new HttpResponseMessage(ResponseStatus)
            {
                Content = new StringContent(ResponseStatus == HttpStatusCode.OK
                    ? "{\"id\":\"re_test_123\"}"
                    : "{\"message\":\"rejected\"}")
            };
        }
    }

    [Fact]
    public async Task SendEmailAsync_WhenUnconfigured_SkipsNetworkCallSafely()
    {
        var handler = new CapturingHandler();
        var config = new ConfigurationBuilder().Build();
        var sender = new ResendEmailSender(new HttpClient(handler), config, NullLogger<ResendEmailSender>.Instance);

        Assert.False(sender.IsConfigured);
        await sender.SendEmailAsync("user@example.com", "Reset password", "<p>Hi</p>");
        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public async Task SendEmailAsync_WhenConfigured_PostsValidResendPayloadWithBearerAuth()
    {
        var handler = new CapturingHandler();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Resend:ApiKey"] = "re_test_secret_key_123"
            })
            .Build();
        var sender = new ResendEmailSender(new HttpClient(handler), config, NullLogger<ResendEmailSender>.Instance);

        Assert.True(sender.IsConfigured);
        await sender.SendEmailAsync("alex@example.com", "Reset your JobMise password", "<p>Link</p>");

        Assert.NotNull(handler.LastRequest);
        Assert.Equal("https://api.resend.com/emails", handler.LastRequest!.RequestUri!.ToString());
        Assert.Equal("Bearer", handler.LastRequest.Headers.Authorization?.Scheme);
        Assert.Equal("re_test_secret_key_123", handler.LastRequest.Headers.Authorization?.Parameter);

        var body = JsonSerializer.Deserialize<JsonElement>(handler.LastBody!);
        Assert.Equal(ResendEmailSender.DefaultFromAddress, body.GetProperty("from").GetString());
        Assert.Equal("alex@example.com", body.GetProperty("to")[0].GetString());
        Assert.Equal("Reset your JobMise password", body.GetProperty("subject").GetString());
        Assert.Equal("<p>Link</p>", body.GetProperty("html").GetString());
    }

    [Fact]
    public async Task SendEmailAsync_WhenApiKeyIsWhitespace_StaysUnconfiguredAndSkipsNetwork()
    {
        var handler = new CapturingHandler();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Resend:ApiKey"] = "   "
            })
            .Build();
        var sender = new ResendEmailSender(new HttpClient(handler), config, NullLogger<ResendEmailSender>.Instance);

        Assert.False(sender.IsConfigured);
        await sender.SendEmailAsync("user@example.com", "Reset password", "<p>Hi</p>");
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task SendEmailAsync_TrimsApiKey_AndUsesConfiguredFromAddress()
    {
        var handler = new CapturingHandler();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Resend:ApiKey"] = "  re_test_secret_key_123  ",
                ["Resend:FromAddress"] = "JobMise <reset@jobmise.com>"
            })
            .Build();
        var sender = new ResendEmailSender(new HttpClient(handler), config, NullLogger<ResendEmailSender>.Instance);

        await sender.SendEmailAsync("alex@example.com", "Reset your JobMise password", "<p>Link</p>");

        Assert.Equal("re_test_secret_key_123", handler.LastRequest!.Headers.Authorization?.Parameter);
        var body = JsonSerializer.Deserialize<JsonElement>(handler.LastBody!);
        Assert.Equal("JobMise <reset@jobmise.com>", body.GetProperty("from").GetString());
    }

    [Fact]
    public async Task SendEmailAsync_WhenResendRejects_DoesNotThrowOrRetry()
    {
        var handler = new CapturingHandler { ResponseStatus = HttpStatusCode.UnprocessableEntity };
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Resend:ApiKey"] = "re_test_secret_key_123"
            })
            .Build();
        var sender = new ResendEmailSender(new HttpClient(handler), config, NullLogger<ResendEmailSender>.Instance);

        await sender.SendEmailAsync("alex@example.com", "Reset your JobMise password", "<p>Link</p>");

        Assert.Equal(1, handler.CallCount);
    }
}
