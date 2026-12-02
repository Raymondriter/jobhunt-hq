using System.Net;
using Azure;
using Azure.Communication.Email;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace JobHuntHQ.Functions;

public sealed record DigestItem(string Company, string RoleTitle, string? NextAction, DateOnly Due);

public sealed record DigestInterview(
    string Company,
    string RoleTitle,
    int RoundNumber,
    string RoundType,
    DateTime ScheduledLocal,
    string? TimeZoneLabel);

public sealed record RenderedDigest(string Subject, string PlainText, string Html);

/// <summary>
/// Pure, unit-testable email formatting helper for the M3 daily digest.
/// </summary>
public static class DailyDigestFormatter
{
    public static RenderedDigest Format(
        IReadOnlyList<DigestItem> items,
        IReadOnlyList<DigestInterview> interviews,
        DateOnly todayUtc)
    {
        string subject;
        if (interviews.Count > 0 && items.Count > 0)
        {
            subject = $"JobHunt HQ — {interviews.Count} upcoming interview{(interviews.Count == 1 ? "" : "s")} & {items.Count} follow-up{(items.Count == 1 ? "" : "s")}";
        }
        else if (interviews.Count > 0)
        {
            subject = $"JobHunt HQ — {interviews.Count} upcoming interview{(interviews.Count == 1 ? "" : "s")} in the next 48 hours";
        }
        else
        {
            subject = $"JobHunt HQ — {items.Count} follow-up{(items.Count == 1 ? "" : "s")} due in the next 48 hours";
        }

        var plainLines = new List<string>();
        var htmlBody = "";

        if (interviews.Count > 0)
        {
            plainLines.Add($"Upcoming interviews ({interviews.Count}):");
            plainLines.Add("");
            var interviewHtmlItems = new List<string>();
            foreach (var r in interviews)
            {
                var tz = string.IsNullOrWhiteSpace(r.TimeZoneLabel) ? "" : $" {r.TimeZoneLabel}";
                plainLines.Add($"* {r.Company} — {r.RoleTitle}");
                plainLines.Add($"  Round {r.RoundNumber}: {r.RoundType} at {r.ScheduledLocal:yyyy-MM-dd HH:mm}{tz}");
                plainLines.Add("");

                interviewHtmlItems.Add(
                    $"<li><strong>{WebUtility.HtmlEncode(r.Company)}</strong> — {WebUtility.HtmlEncode(r.RoleTitle)}<br/>" +
                    $"Round {r.RoundNumber} ({WebUtility.HtmlEncode(r.RoundType)}): <strong>{r.ScheduledLocal:yyyy-MM-dd HH:mm}{WebUtility.HtmlEncode(tz)}</strong></li>");
            }
            htmlBody += $"<p><strong>Upcoming interviews ({interviews.Count}):</strong></p><ul>{string.Join("", interviewHtmlItems)}</ul>";
        }

        if (items.Count > 0)
        {
            plainLines.Add($"You have {items.Count} follow-up{(items.Count == 1 ? "" : "s")} overdue or due in the next 48 hours:");
            plainLines.Add("");
            var htmlItems = new List<string>();

            foreach (var item in items)
            {
                var overdue = item.Due < todayUtc;
                var dueText = item.Due.ToString("yyyy-MM-dd") + (overdue ? " (OVERDUE)" : "");
                var actionText = string.IsNullOrWhiteSpace(item.NextAction) ? "—" : item.NextAction;

                plainLines.Add($"- {item.Company} — {item.RoleTitle}");
                plainLines.Add($"  Next action: {actionText}");
                plainLines.Add($"  Due: {dueText}");
                plainLines.Add("");

                htmlItems.Add(
                    $"<li><strong>{WebUtility.HtmlEncode(item.Company)}</strong> — {WebUtility.HtmlEncode(item.RoleTitle)}<br/>" +
                    $"Next action: {WebUtility.HtmlEncode(actionText)}<br/>" +
                    $"Due: {item.Due:yyyy-MM-dd}{(overdue ? " <strong>(OVERDUE)</strong>" : "")}</li>");
            }

            htmlBody += $"<p>You have <strong>{items.Count}</strong> follow-up{(items.Count == 1 ? "" : "s")} overdue or due in the next 48 hours:</p><ul>{string.Join("", htmlItems)}</ul>";
        }

        plainLines.Add("— JobHunt HQ");

        var html = "<html><body>"
            + htmlBody
            + "<p>— JobHunt HQ</p>"
            + "</body></html>";

        return new RenderedDigest(subject, string.Join(Environment.NewLine, plainLines), html);
    }
}

/// <summary>
/// Daily digest (M3). Primary free-tier delivery is the in-app dashboard
/// (<c>DigestReminderService</c>), computed on page load. This Function is the
/// optional ACS email path: off by default via <c>DigestEmailEnabled</c>, and
/// safe to run with no ACS connection string configured.
///
/// Schedule: fires at 12:00 and 13:00 UTC; only continues at 8:00 AM
/// America/New_York (DST-correct without WEBSITE_TIME_ZONE on Linux Consumption).
/// Window: overdue follow-ups plus items due within 48 hours; interviews in the
/// same 48-hour look-ahead (JOBHUNT-4 / PRODUCT.md).
///
/// Deliberately built on raw Microsoft.Data.SqlClient rather than EF Core:
/// this is a small read-only leaf service, and the query is a single fixed
/// statement with no user input. The connection string carries
/// "Active Directory Managed Identity" authentication, so SqlClient acquires
/// the token itself — there is no credential code here and no password.
/// </summary>
public class DailyDigestFunction
{
    // Transient Azure SQL / Serverless AutoPause error numbers (40613 = database unavailable while resuming).
    private static readonly HashSet<int> TransientSqlErrors =
    [
        -2, 64, 233, 10053, 10054, 10060, 10928, 10929, 40143, 40197, 40501, 40540, 40613, 49918, 49919, 49920
    ];

    // Status values 5, 6, 7 are the closed states (Rejected, Ghosted,
    // Withdrawn) in the web app's ApplicationStatus enum.
    // Look-ahead is DigestWindow.LookAheadDays (48 hours).
    private static readonly string DueFollowUpsSql = $"""
        SELECT u.Email AS UserEmail, a.Company, a.RoleTitle, a.NextAction, a.NextActionDue
        FROM dbo.JobApplications a
        INNER JOIN dbo.AspNetUsers u ON u.Id = a.UserId
        WHERE a.NextActionDue IS NOT NULL
          AND a.NextActionDue <= DATEADD(day, {DigestWindow.LookAheadDays}, CAST(GETUTCDATE() AS date))
          AND a.Status NOT IN (5, 6, 7)
        ORDER BY u.Email, a.NextActionDue, a.Company;
        """;

    private static readonly string UpcomingInterviewsSql = $"""
        IF OBJECT_ID(N'dbo.InterviewRounds', N'U') IS NOT NULL
        BEGIN
            SELECT u.Email AS UserEmail, a.Company, a.RoleTitle, r.RoundNumber, r.RoundType, r.ScheduledLocal, r.TimeZoneLabel
            FROM dbo.InterviewRounds r
            INNER JOIN dbo.JobApplications a ON a.Id = r.JobApplicationId
            INNER JOIN dbo.AspNetUsers u ON u.Id = r.UserId
            WHERE r.Completed = 0
              AND r.ScheduledLocal IS NOT NULL
              AND CAST(r.ScheduledLocal AS date) >= CAST(GETUTCDATE() AS date)
              AND CAST(r.ScheduledLocal AS date) <= DATEADD(day, {DigestWindow.LookAheadDays}, CAST(GETUTCDATE() AS date))
              AND a.Status NOT IN (5, 6, 7)
            ORDER BY u.Email, r.ScheduledLocal, r.RoundNumber;
        END
        """;

    private readonly ILogger _logger;

    public DailyDigestFunction(ILoggerFactory loggerFactory)
    {
        _logger = loggerFactory.CreateLogger<DailyDigestFunction>();
    }

    // Linux Consumption: 12:00 + 13:00 UTC; DigestWindow.IsEasternEightAm picks the 8 AM ET slot.
    [Function("DailyDigest")]
    public async Task Run([TimerTrigger(DigestWindow.TimerCron)] TimerInfo timerInfo)
    {
        var utcNow = DateTime.UtcNow;
        _logger.LogInformation("DailyDigest timer fired at {TimeUtc} (next: {NextUtc}).",
            utcNow, timerInfo.ScheduleStatus?.Next);

        if (!DigestWindow.IsEasternEightAm(utcNow))
        {
            _logger.LogInformation(
                "Skipping digest email attempt — current America/New_York hour is not 8:00 AM (timer fires at both 12:00 and 13:00 UTC for DST).");
            return;
        }

        var emailEnabledRaw = Environment.GetEnvironmentVariable("DigestEmailEnabled");
        if (!DigestWindow.IsEmailEnabled(emailEnabledRaw))
        {
            // Free path: in-app dashboard reminders. Do not touch ACS; succeed cleanly.
            _logger.LogInformation(
                "DigestEmailEnabled is off (default). Skipping ACS email. Reminders are shown on the signed-in dashboard.");
            return;
        }

        var connectionString = Environment.GetEnvironmentVariable("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            _logger.LogError("DefaultConnection app setting is not configured; cannot build the digest.");
            return;
        }

        Dictionary<string, List<DigestItem>> byUser;
        Dictionary<string, List<DigestInterview>> interviewsByUser;
        await using (var connection = await OpenWithAutoPauseRetryAsync(connectionString))
        {
            byUser = await LoadDueFollowUpsAsync(connection);
            interviewsByUser = await LoadUpcomingInterviewsAsync(connection);
        }

        var allEmails = byUser.Keys.Union(interviewsByUser.Keys, StringComparer.OrdinalIgnoreCase).ToList();
        if (allEmails.Count == 0)
        {
            _logger.LogInformation("No upcoming interviews or follow-ups due — no digest emails to send.");
            return;
        }

        var acsConnectionString = Environment.GetEnvironmentVariable("AcsEmailConnectionString");
        var fromAddress = Environment.GetEnvironmentVariable("DigestFromAddress");
        if (!DigestWindow.CanSendEmail(emailEnabledRaw, acsConnectionString, fromAddress))
        {
            // Email was opted in but ACS is not provisioned — log and succeed (no failed run).
            _logger.LogWarning(
                "DigestEmailEnabled is on but AcsEmailConnectionString and/or DigestFromAddress are missing; {UserCount} digest(s) not sent. Configure ACS or turn DigestEmailEnabled off.",
                allEmails.Count);
            return;
        }

        var emailClient = new EmailClient(acsConnectionString);
        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);

        foreach (var userEmail in allEmails)
        {
            var items = byUser.TryGetValue(userEmail, out var followUps) ? followUps : new List<DigestItem>();
            var interviews = interviewsByUser.TryGetValue(userEmail, out var rounds) ? rounds : new List<DigestInterview>();

            // One user's failure must not stop the remaining digests.
            try
            {
                await SendDigestAsync(emailClient, fromAddress!, userEmail, items, interviews, todayUtc);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send the digest to {Email} ({Count} item(s) skipped).", userEmail, items.Count + interviews.Count);
            }
        }
    }

    /// <summary>
    /// Opens a single SqlConnection with exponential backoff so Azure SQL
    /// Serverless AutoPause (error 40613) can finish waking up cleanly.
    /// </summary>
    private async Task<SqlConnection> OpenWithAutoPauseRetryAsync(string connectionString, int maxAttempts = 5)
    {
        for (int attempt = 1; ; attempt++)
        {
            var connection = new SqlConnection(connectionString);
            try
            {
                await connection.OpenAsync();
                return connection;
            }
            catch (SqlException ex) when (attempt < maxAttempts && IsTransientSqlException(ex))
            {
                await connection.DisposeAsync();
                var delaySeconds = Math.Min(30, attempt * 5);
                _logger.LogWarning(ex,
                    "Transient SQL error {ErrorNumber} opening digest connection (attempt {Attempt}/{Max}); retrying in {DelaySeconds}s.",
                    ex.Number, attempt, maxAttempts, delaySeconds);
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
            }
            catch
            {
                await connection.DisposeAsync();
                throw;
            }
        }
    }

    internal static bool IsTransientSqlException(SqlException ex)
    {
        if (TransientSqlErrors.Contains(ex.Number))
        {
            return true;
        }
        foreach (SqlError err in ex.Errors)
        {
            if (TransientSqlErrors.Contains(err.Number))
            {
                return true;
            }
        }
        return false;
    }

    private async Task<Dictionary<string, List<DigestItem>>> LoadDueFollowUpsAsync(SqlConnection connection)
    {
        var byUser = new Dictionary<string, List<DigestItem>>(StringComparer.OrdinalIgnoreCase);

        await using var command = new SqlCommand(DueFollowUpsSql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var userEmail = reader.GetString(0);
            if (string.IsNullOrWhiteSpace(userEmail))
            {
                _logger.LogWarning("Skipping a due follow-up with no user email (company: {Company}).",
                    reader.IsDBNull(1) ? "?" : reader.GetString(1));
                continue;
            }

            var item = new DigestItem(
                Company: reader.GetString(1),
                RoleTitle: reader.GetString(2),
                NextAction: reader.IsDBNull(3) ? null : reader.GetString(3),
                Due: DateOnly.FromDateTime(reader.GetDateTime(4)));

            if (!byUser.TryGetValue(userEmail, out var list))
            {
                list = new List<DigestItem>();
                byUser[userEmail] = list;
            }
            list.Add(item);
        }

        return byUser;
    }

    private async Task<Dictionary<string, List<DigestInterview>>> LoadUpcomingInterviewsAsync(SqlConnection connection)
    {
        var byUser = new Dictionary<string, List<DigestInterview>>(StringComparer.OrdinalIgnoreCase);

        await using var command = new SqlCommand(UpcomingInterviewsSql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        if (!reader.HasRows)
        {
            return byUser;
        }

        while (await reader.ReadAsync())
        {
            var userEmail = reader.GetString(0);
            if (string.IsNullOrWhiteSpace(userEmail))
            {
                continue;
            }

            var round = new DigestInterview(
                Company: reader.GetString(1),
                RoleTitle: reader.GetString(2),
                RoundNumber: reader.GetInt32(3),
                RoundType: reader.GetString(4),
                ScheduledLocal: reader.GetDateTime(5),
                TimeZoneLabel: reader.IsDBNull(6) ? null : reader.GetString(6));

            if (!byUser.TryGetValue(userEmail, out var list))
            {
                list = new List<DigestInterview>();
                byUser[userEmail] = list;
            }
            list.Add(round);
        }

        return byUser;
    }

    private async Task SendDigestAsync(EmailClient emailClient, string fromAddress, string userEmail,
        List<DigestItem> items, List<DigestInterview> interviews, DateOnly todayUtc)
    {
        var rendered = DailyDigestFormatter.Format(items, interviews, todayUtc);

        var content = new EmailContent(rendered.Subject)
        {
            PlainText = rendered.PlainText,
            Html = rendered.Html
        };
        var message = new EmailMessage(fromAddress, userEmail, content);

        EmailSendOperation operation = await emailClient.SendAsync(WaitUntil.Completed, message);
        _logger.LogInformation("Digest sent to {Email} ({Count} item(s)): message id {MessageId}, status {Status}.",
            userEmail, items.Count + interviews.Count, operation.Id, operation.Value.Status);
    }
}
