using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StackExchange.Redis;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Demo_Login_App.Services;

namespace Demo_Login_App.Pages.Account
{
    public class LoginModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IConnectionMultiplexer _redis;
        private readonly ILogger<LoginModel> _logger;
        private readonly ISessionTracker _sessionTracker;

        public LoginModel(
            SignInManager<IdentityUser> signInManager,
            UserManager<IdentityUser> userManager,
            IConnectionMultiplexer redis,
            ILogger<LoginModel> logger,
            ISessionTracker sessionTracker)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _redis = redis;
            _logger = logger;
            _sessionTracker = sessionTracker;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public string? ReturnUrl { get; set; }

        public class InputModel
        {
            [Required]
            public string UserName { get; set; } = string.Empty;

            [Required]
            [DataType(DataType.Password)]
            public string Password { get; set; } = string.Empty;

            public bool RememberMe { get; set; }
        }

        public void OnGet(string? returnUrl = null)
        {
            Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
            Response.Headers["Pragma"] = "no-cache";
            Response.Headers["Expires"] = "0";
            ReturnUrl = returnUrl ?? Url.Content("~/");
        }

        public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
        {
            ReturnUrl = returnUrl ?? Url.Content("~/");

            if (!ModelState.IsValid)
                return Page();

            var result = await _signInManager.PasswordSignInAsync(
                Input.UserName,
                Input.Password,
                Input.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                var user = await _userManager.FindByNameAsync(Input.UserName);

                if (user != null)
                {
                    var db = _redis.GetDatabase();

                    var sessionId = Guid.NewGuid().ToString();

                    // Store session in Redis
                    await db.StringSetAsync(
                        $"session:{user.Id}",
                        sessionId,
                        TimeSpan.FromMinutes(15));

                    // Add session to tracker for monitoring
                    var expiry = DateTimeOffset.UtcNow.AddMinutes(15);
                    _sessionTracker.AddOrUpdateSession(user.Id, expiry);

                    // Remove default cookie
                    await _signInManager.SignOutAsync();

                    // Add SessionId claim
                    var claims = new List<Claim>
                    {
                        new Claim("SessionId", sessionId)
                    };

                    await _signInManager.SignInWithClaimsAsync(
                        user,
                        Input.RememberMe,
                        claims);
                }

                HttpContext.Items["UserName"] = Input.UserName;
                HttpContext.Items["AuthEvent"] = "LoginSuccess";

                _logger.LogInformation("User {User} logged in.", Input.UserName);

                return LocalRedirect(ReturnUrl);
            }

            if (result.IsLockedOut)
            {
                ModelState.AddModelError(string.Empty, "Account locked out.");
                return Page();
            }

            ModelState.AddModelError(string.Empty, "Invalid login attempt.");
            return Page();
        }
    }
}