namespace JobHuntHQ.Functions;

/// <summary>
/// Pure helpers for the M3 daily digest window and optional email gate.
/// Spec (JOBHUNT-4 / PRODUCT.md): 8:00 AM America/New_York, 48-hour look-ahead,
/// plus overdue follow-ups. Email is optional and off by default on the free path.
/// </summary>
public static class DigestWindow
{
    /// <summary>Look-ahead for follow-ups and interviews (JOBHUNT-4: next 48 hours).</summary>
    public const int LookAheadDays = 2;

    /// <summary>
    /// NCRONTAB for Linux Consumption: fire at 12:00 and 13:00 UTC daily.
    /// 8:00 AM Eastern is 12:00 UTC during EDT and 13:00 UTC during EST.
    /// <see cref="IsEasternEightAm"/> decides which firing is the real run.
    /// WEBSITE_TIME_ZONE is Windows-only, so this is the DST-safe Linux approach.
    /// </summary>
    public const string TimerCron = "0 0 12,13 * * *";

    public static DateOnly FollowUpHorizon(DateOnly today) => today.AddDays(LookAheadDays);

    /// <summary>
    /// Open follow-up belongs in the digest when it is overdue or due on/before the 48h horizon.
    /// </summary>
    public static bool IsFollowUpInWindow(DateOnly? due, DateOnly today)
    {
        if (due is null)
        {
            return false;
        }

        return due.Value <= FollowUpHorizon(today);
    }

    /// <summary>
    /// Interview round belongs in the digest when scheduled from the start of "today"
    /// through the end of the 48-hour look-ahead (local scheduled time compared as date).
    /// </summary>
    public static bool IsInterviewInWindow(DateTime? scheduledLocal, DateOnly today)
    {
        if (scheduledLocal is null)
        {
            return false;
        }

        var scheduledDate = DateOnly.FromDateTime(scheduledLocal.Value);
        return scheduledDate >= today && scheduledDate <= FollowUpHorizon(today);
    }

    /// <summary>
    /// True when <paramref name="utcNow"/> falls in the 8:00–8:59 America/New_York hour.
    /// </summary>
    public static bool IsEasternEightAm(DateTime utcNow)
    {
        var eastern = ResolveEasternTimeZone();
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), eastern);
        return local.Hour == 8;
    }

    /// <summary>
    /// Email send path is off unless DigestEmailEnabled is explicitly true/1.
    /// Missing or empty ACS settings must not fail the Function when email is off.
    /// </summary>
    public static bool IsEmailEnabled(string? digestEmailEnabled) =>
        string.Equals(digestEmailEnabled, "true", StringComparison.OrdinalIgnoreCase)
        || digestEmailEnabled == "1";

    public static bool CanSendEmail(string? digestEmailEnabled, string? acsConnectionString, string? fromAddress) =>
        IsEmailEnabled(digestEmailEnabled)
        && !string.IsNullOrWhiteSpace(acsConnectionString)
        && !string.IsNullOrWhiteSpace(fromAddress);

    public static TimeZoneInfo ResolveEasternTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        }
    }
}
