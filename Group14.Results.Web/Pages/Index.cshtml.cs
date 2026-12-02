using Group14.Results.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Group14.Results.Web.Pages;

public sealed class IndexModel : PageModel
{
    // Send signed-in users to the home page for their role.
    public IActionResult OnGet() =>
        RedirectToPage(User.IsInRole(ResultStore.TeacherRole) ? "/Teacher/Marks" : "/Student/Results");
}
