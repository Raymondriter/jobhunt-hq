using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace JobHuntHQ.Tests.Integration;

/// <summary>
/// Identity UI overrides: JobMise branding, no email-reset links, Privacy route,
/// and antiforgery/TempData cookie SecurePolicy wiring.
/// </summary>
public class IdentityUiIntegrationTests : IClassFixture<JobHuntWebFactory>
{
    private readonly JobHuntWebFactory _factory;

    public IdentityUiIntegrationTests(JobHuntWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Login_IsBrandedJobMise_HidesEmailLinks_AndNotesOwnerReset()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/Identity/Account/Login");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("JobMise", html);
        Assert.DoesNotContain(">JobHuntHQ<", html);
        Assert.DoesNotContain(" - JobHuntHQ<", html);

        Assert.Contains("Forgot your password? Contact the site owner to reset it.", html);
        Assert.DoesNotContain("id=\"forgot-password\"", html);
        Assert.DoesNotContain("id=\"resend-confirmation\"", html);
        Assert.DoesNotContain("/Identity/Account/ForgotPassword\"", html);
        Assert.DoesNotContain("/Identity/Account/ResendEmailConfirmation\"", html);

        // Privacy must target the MVC action, not the broken Razor Page query.
        Assert.Contains("/Home/Privacy", html);
        Assert.DoesNotContain("page=%2FPrivacy", html);
        Assert.DoesNotContain("?page=/Privacy", html);
    }

    [Fact]
    public async Task Register_SurfacesJobMise_AndWorkingPrivacyLink()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var register = await client.GetAsync("/Identity/Account/Register");
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        var registerHtml = await register.Content.ReadAsStringAsync();
        Assert.Contains("JobMise", registerHtml);
        Assert.Contains("/Home/Privacy", registerHtml);
        Assert.DoesNotContain("page=%2FPrivacy", registerHtml);
        Assert.DoesNotContain(">JobHuntHQ<", registerHtml);
    }

    [Fact]
    public async Task Identity_Pages_Load_jQuery_Before_ValidationScripts()
    {
        // Playwright smoke fails with "jQuery is not defined" if Identity pages
        // nest into the main layout without Identity's jQuery (validation scripts
        // assume window.jQuery). Guard that in the PR quality gate.
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        foreach (var path in new[] { "/Identity/Account/Register", "/Identity/Account/Login" })
        {
            var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = await response.Content.ReadAsStringAsync();

            var jqueryIdx = html.IndexOf("/Identity/lib/jquery/dist/jquery", StringComparison.Ordinal);
            var validateIdx = html.IndexOf("/Identity/lib/jquery-validation/dist/jquery.validate", StringComparison.Ordinal);
            Assert.True(jqueryIdx >= 0, $"{path} missing Identity jQuery script");
            Assert.True(validateIdx >= 0, $"{path} missing jquery.validate script");
            Assert.True(jqueryIdx < validateIdx, $"{path} must load jQuery before jquery.validate");
        }

        // Keep jQuery Identity-scoped — landing page must not pull it in.
        var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        var homeHtml = await home.Content.ReadAsStringAsync();
        Assert.DoesNotContain("/Identity/lib/jquery/", homeHtml);
    }

    [Fact]
    public async Task ForgotPassword_And_ResendEmailConfirmation_AreDisabled()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var forgot = await client.GetAsync("/Identity/Account/ForgotPassword");
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);
        var forgotHtml = await forgot.Content.ReadAsStringAsync();
        Assert.Contains("Password reset unavailable", forgotHtml);
        Assert.Contains("Contact the site owner", forgotHtml);
        Assert.DoesNotContain("Reset Password", forgotHtml);
        Assert.Contains("JobMise", forgotHtml);

        var resend = await client.GetAsync("/Identity/Account/ResendEmailConfirmation");
        Assert.Equal(HttpStatusCode.OK, resend.StatusCode);
        var resendHtml = await resend.Content.ReadAsStringAsync();
        Assert.Contains("Email confirmation unavailable", resendHtml);
        Assert.DoesNotContain(">Resend</button>", resendHtml);
        Assert.Contains("JobMise", resendHtml);

        // Bare POSTs must not succeed as an email reset/resend flow (antiforgery
        // rejects them, or our handlers redirect to Login — either way, no mail).
        var forgotPost = await client.PostAsync("/Identity/Account/ForgotPassword", new StringContent(""));
        Assert.True(
            forgotPost.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Redirect,
            $"ForgotPassword POST should be blocked, got {forgotPost.StatusCode}");

        var resendPost = await client.PostAsync("/Identity/Account/ResendEmailConfirmation", new StringContent(""));
        Assert.True(
            resendPost.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Redirect,
            $"ResendEmailConfirmation POST should be blocked, got {resendPost.StatusCode}");
    }

    [Fact]
    public void Development_Antiforgery_And_TempData_Cookies_UseSameAsRequest()
    {
        // JobHuntWebFactory boots Development, where SecurePolicy stays SameAsRequest
        // so local http://localhost works. Non-Development uses Always (see Program.cs).
        using var scope = _factory.Services.CreateScope();

        var antiforgery = scope.ServiceProvider.GetRequiredService<IOptions<AntiforgeryOptions>>().Value;
        Assert.Equal(CookieSecurePolicy.SameAsRequest, antiforgery.Cookie.SecurePolicy);

        var tempData = scope.ServiceProvider.GetRequiredService<IOptions<CookieTempDataProviderOptions>>().Value;
        Assert.Equal(CookieSecurePolicy.SameAsRequest, tempData.Cookie.SecurePolicy);
    }
}
