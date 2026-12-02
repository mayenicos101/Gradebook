using Group14.Results.Core;
using Group14.Results.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Group14.Results.Web.Pages.Student;

public sealed class ResultsModel(ResultStore store) : PageModel
{
    public ResultSummary Summary { get; private set; } = null!;
    public List<SelectListItem> Terms { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int? termId)
    {
        // The signed-in account determines whose results are read.
        if (!int.TryParse(User.FindFirst("student_id")?.Value, out int studentId))
        {
            return Forbid();
        }

        var student = await store.FindStudentAsync(studentId);
        if (student is null)
        {
            return Forbid();
        }

        var terms = await store.TermsAsync();
        var results = await store.ResultsAsync(studentId);
        // Default to the latest semester with results when no semester is selected.
        var selected = termId.HasValue
            ? terms.SingleOrDefault(term => term.Id == termId)
            : terms.FirstOrDefault(term => results.Any(result => result.TermId == term.Id))
                ?? terms.FirstOrDefault();
        if (termId.HasValue && selected is null)
        {
            return NotFound();
        }

        // Show the selected semester and calculate CGPA across all recorded semesters.
        Summary = ResultSummaries.Create(student, selected, results);
        Terms = terms.Select(term => new SelectListItem(term.Label, term.Id.ToString(), term.Id == selected?.Id)).ToList();
        return Page();
    }
}
