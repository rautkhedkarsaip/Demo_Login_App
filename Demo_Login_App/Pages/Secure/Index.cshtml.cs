using Demo_Login_App.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Demo_Login_App.Pages.Secure
{
    [Authorize]
    [TypeFilter(typeof(SessionValidationFilter))]
    public class IndexModel : PageModel
    {
        public IActionResult OnGet()
        {
            Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
            Response.Headers["Pragma"] = "no-cache";
            Response.Headers["Expires"] = "0";
            return Page();
        }
    }
}
