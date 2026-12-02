using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace JobHuntHQ.Areas.Identity.Pages.Account;

/// <summary>
/// Password reset via email is unavailable (no IEmailSender / ACS).
/// GET shows a short note; POST is rejected so the default reset flow cannot run.
/// </summary>
[AllowAnonymous]
public class ForgotPasswordModel : PageModel
{
    public void OnGet()
    {
    }

    public IActionResult OnPost() => RedirectToPage("./Login");
}
