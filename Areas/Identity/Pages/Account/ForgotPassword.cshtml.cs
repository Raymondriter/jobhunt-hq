using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using JobHuntHQ.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace JobHuntHQ.Areas.Identity.Pages.Account;

/// <summary>
/// Self-serve password reset backed by ResendEmailSender (noreply@jobmise.com) when
/// Resend:ApiKey is configured; falls back cleanly to an honest notice when unconfigured.
/// </summary>
[AllowAnonymous]
public class ForgotPasswordModel : PageModel
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly ResendEmailSender _emailSender;

    public ForgotPasswordModel(UserManager<IdentityUser> userManager, ResendEmailSender emailSender)
    {
        _userManager = userManager;
        _emailSender = emailSender;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool EmailEnabled => _emailSender.IsConfigured;

    public bool Submitted { get; set; }

    public class InputModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;
    }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!EmailEnabled)
        {
            return RedirectToPage("./Login");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await _userManager.FindByEmailAsync(Input.Email.Trim());
        if (user is not null)
        {
            var code = await _userManager.GeneratePasswordResetTokenAsync(user);
            var encodedCode = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
            var callbackUrl = Url.Page(
                "/Account/ResetPassword",
                pageHandler: null,
                values: new { area = "Identity", code = encodedCode },
                protocol: Request.Scheme);

            if (!string.IsNullOrWhiteSpace(callbackUrl))
            {
                var safeLink = HtmlEncoder.Default.Encode(callbackUrl);
                var html =
                    "<p>We received a request to reset your JobMise password.</p>" +
                    $"<p><a href=\"{safeLink}\">Reset your JobMise password</a></p>" +
                    "<p>If you didn't request this, you can safely ignore this email.</p>";
                await _emailSender.SendEmailAsync(Input.Email.Trim(), "Reset your JobMise password", html);
            }
        }

        // Anti-enumeration: always show the same confirmation message.
        Submitted = true;
        return Page();
    }
}
