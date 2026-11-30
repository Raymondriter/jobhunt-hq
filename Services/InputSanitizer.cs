using System.Text.RegularExpressions;

namespace JobHuntHQ.Services;

/// <summary>
/// Shared, surrogate-safe text truncation and cross-platform export filename
/// sanitization helpers used across MVC and API controllers.
/// </summary>
public static partial class InputSanitizer
{
    [GeneratedRegex(@"[^A-Za-z0-9._-]+", RegexOptions.Compiled)]
    private static partial Regex UnsafeFileCharsRegex();

    [GeneratedRegex(@"-{2,}", RegexOptions.Compiled)]
    private static partial Regex MultiDashRegex();

    /// <summary>
    /// Trims whitespace and caps <paramref name="value"/> to <paramref name="maxLength"/>
    /// UTF-16 code units without ever splitting a UTF-16 surrogate pair (e.g., emoji).
    /// Returns null for blank input.
    /// </summary>
    public static string? TruncateSafe(string? value, int maxLength, out bool wasTruncated)
    {
        wasTruncated = false;
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length <= maxLength)
        {
            return trimmed;
        }

        wasTruncated = true;
        var cut = maxLength;
        if (cut > 0 && char.IsHighSurrogate(trimmed[cut - 1]))
        {
            cut--;
        }
        return trimmed[..cut];
    }

    public static string? TruncateSafe(string? value, int maxLength) =>
        TruncateSafe(value, maxLength, out _);

    /// <summary>
    /// Produces a cross-platform safe filename segment (safe on Windows, macOS,
    /// and Linux) capped to <paramref name="maxLength"/> characters so combined
    /// download filenames stay well below the 255-byte OS limit.
    /// </summary>
    public static string SanitizeFileName(string? value, int maxLength = 60, string fallback = "application")
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var cleaned = UnsafeFileCharsRegex().Replace(value.Trim(), "-");
        cleaned = MultiDashRegex().Replace(cleaned, "-").Trim('-', '.');
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return fallback;
        }

        if (cleaned.Length > maxLength)
        {
            cleaned = cleaned[..maxLength].TrimEnd('-', '.');
        }

        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }
}
