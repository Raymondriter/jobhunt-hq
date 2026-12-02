using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace JobHuntHQ.Areas.Identity.Pages.Account;

/// <summary>
/// Resend-confirmation is unavailable (no IEmailSender / ACS).
/// GET shows a short note; POST is rejected so the default email flow cannot run.
/// </summary>
[AllowAnonymous]
public class ResendEmailConfirmationModel : PageModel
{
    public void OnGet()
    {
    }

    public IActionResult OnPost() => RedirectToPage("./Login");
}
