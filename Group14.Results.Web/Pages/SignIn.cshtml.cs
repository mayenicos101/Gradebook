using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Group14.Results.Web.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Group14.Results.Web.Pages;

// Use the sign-in rate limit for this page.
[EnableRateLimiting("sign-in")]
public sealed class SignInModel(ResultStore store, IPasswordHasher<string> passwordHasher) : PageModel
{
    [BindProperty]
    public Credentials Input { get; set; } = new();

    public IActionResult OnGet() => User.Identity?.IsAuthenticated == true ? RedirectToPage("/Index") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        // Compare the supplied password to the stored password hash.
        var account = await store.FindAccountAsync(Input.Username);
        if (account is null || passwordHasher.VerifyHashedPassword(
                account.Username, account.PasswordHash, Input.Password) == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(string.Empty, "The username or password is incorrect.");
            return Page();
        }

        // Record the user's identity and role in the sign-in cookie.
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new(ClaimTypes.Name, account.Username),
            new(ClaimTypes.Role, account.Role)
        };

        // Link a student session to that account's own academic record.
        if (account.StudentId is int studentId)
        {
            claims.Add(new Claim("student_id", studentId.ToString()));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        return RedirectToPage("/Index");
    }

    public async Task<IActionResult> OnPostSignOutAsync()
    {
        // Clear the sign-in cookie before returning to the login page.
        await HttpContext.SignOutAsync();
        return RedirectToPage("/SignIn");
    }

    public sealed class Credentials
    {
        [Required, StringLength(80)]
        public string Username { get; set; } = "";

        [Required, StringLength(128), DataType(DataType.Password)]
        public string Password { get; set; } = "";
    }
}
