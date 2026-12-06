using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity.UI.Services;

namespace JobHuntHQ.Services;

/// <summary>
/// Free-tier transactional email sender backed by Resend (3,000 emails/month, 100/day,
/// clean custom-domain branding from noreply@jobmise.com). Safe no-op when Resend:ApiKey
/// is not configured so local development and tests never fail or spend money.
/// </summary>
public sealed class ResendEmailSender : IEmailSender
{
    public const string DefaultFromAddress = "JobMise <noreply@jobmise.com>";
    private const string ResendEndpoint = "https://api.resend.com/emails";

    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<ResendEmailSender> _logger;

    public ResendEmailSender(
        HttpClient http,
        IConfiguration config,
        ILogger<ResendEmailSender> logger)
    {
        _http = http;
        _config = config;
        _logger = logger;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_config["Resend:ApiKey"]);

    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        var apiKey = _config["Resend:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogInformation("Resend:ApiKey not configured; skipping email to {Recipient} ({Subject}).", email, subject);
            return;
        }

        var from = _config["Resend:FromAddress"];
        if (string.IsNullOrWhiteSpace(from))
        {
            from = DefaultFromAddress;
        }

        var payload = JsonSerializer.Serialize(new
        {
            from,
            to = new[] { email },
            subject,
            html = htmlMessage
        });

        using var req = new HttpRequestMessage(HttpMethod.Post, ResendEndpoint)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());

        using var resp = await _http.SendAsync(req);
        if (!resp.IsSuccessStatusCode)
        {
            var errBody = await resp.Content.ReadAsStringAsync();
            _logger.LogWarning("Resend email failed ({StatusCode}) for subject '{Subject}': {Body}", (int)resp.StatusCode, subject, errBody);
        }
    }
}
