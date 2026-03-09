using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Demo_Login_App.Services;

namespace Demo_Login_App.Controllers
{
    [Authorize]
    public class AccountController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ISessionTracker _sessionTracker;
        public AccountController(
            UserManager<IdentityUser> userManager,
            SignInManager<IdentityUser> signInManager,
            ISessionTracker sessionTracker)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _sessionTracker = sessionTracker;
        }

        [HttpPost]
        [Route("Account/ExtendSession")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> ExtendSession()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Unauthorized();

            await _signInManager.RefreshSignInAsync(user);

            var expiry = DateTimeOffset.UtcNow.AddMinutes(15);

            Response.Cookies.Append("AuthExpiry", expiry.ToString("o"), new Microsoft.AspNetCore.Http.CookieOptions
            {
                HttpOnly = false,
                Expires = expiry,
                Secure = Request.IsHttps,
                Path = "/"
            });

            _sessionTracker.AddOrUpdateSession(user.Id, expiry);

            return Json(new { expiry = expiry.ToString("o") });
        }

        [HttpPost]
        [Route("Account/ValidateSession")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> ValidateSession()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Json(new { isValid = false });

            var expiry = DateTimeOffset.UtcNow.AddMinutes(15);

            Response.Cookies.Append("AuthExpiry", expiry.ToString("o"), new Microsoft.AspNetCore.Http.CookieOptions
            {
                HttpOnly = false,
                Expires = expiry,
                Secure = Request.IsHttps,
                Path = "/"
            });

            return Json(new { isValid = true, expiry = expiry.ToString("o") });
        }

        [HttpPost]
        public async Task<IActionResult> AutoLogout()
        {
            await _signInManager.SignOutAsync();
            return Ok();
        }

        [HttpPost]
        public async Task<IActionResult> Logout(bool auto = false)
        {
            await _signInManager.SignOutAsync();
            return RedirectToPage("/Identity/Account/Login");
        }
    }
}
