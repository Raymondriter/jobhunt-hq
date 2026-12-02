namespace JobHuntHQ.Services;

/// <summary>
/// Shared SecurePolicy for antiforgery and TempData cookies: Always outside
/// Development so production never emits them over plain HTTP; SameAsRequest
/// in Development so local http://localhost still works.
/// </summary>
public static class CookieSecurePolicies
{
    public static CookieSecurePolicy ForEnvironment(bool isDevelopment) =>
        isDevelopment ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
}
