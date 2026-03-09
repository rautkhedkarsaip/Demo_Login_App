using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Demo_Login_App.Pages.Account
{
    public class LogoutModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ILogger<LogoutModel> _logger;

        public LogoutModel(SignInManager<IdentityUser> signInManager, ILogger<LogoutModel> logger)
        {
            _signInManager = signInManager;
            _logger = logger;
        }

        public async Task<IActionResult> OnGetAsync(string? auto = null, string? returnUrl = null)
        {
            // If called with ?auto=true, perform sign-out immediately (used for client-side redirect on session cancel).
            if (!string.IsNullOrWhiteSpace(auto))
            {
                var userName = User?.Identity?.IsAuthenticated == true ? User.Identity?.Name : null;
                if (!string.IsNullOrWhiteSpace(userName))
                    HttpContext.Items["UserName"] = userName;

                await _signInManager.SignOutAsync();
                _logger.LogInformation("User logged out via auto GET.");
                return LocalRedirect(returnUrl ?? Url.Content("~/"));
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
        {
            var userName = User?.Identity?.IsAuthenticated == true ? User.Identity?.Name : null;
            // Make the username available to middleware so it can log the logout event to DB
            if (!string.IsNullOrWhiteSpace(userName))
                HttpContext.Items["UserName"] = userName;

            await _signInManager.SignOutAsync();
            _logger.LogInformation("User logged out.");
            return LocalRedirect(returnUrl ?? Url.Content("~/"));
        }
    }
}
