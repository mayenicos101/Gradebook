using System.ComponentModel.DataAnnotations;
using Group14.Results.Core;
using Group14.Results.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Npgsql;

namespace Group14.Results.Web.Pages.Teacher;

public sealed class MarksModel(ResultStore store) : PageModel
{
    // Keep the selected student and semester in the page address.
    [BindProperty(SupportsGet = true)]
    public int? StudentId { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? TermId { get; set; }

    [BindProperty]
    // Bind each row by its course offering ID.
    public Dictionary<int, MarkInput> Inputs { get; set; } = [];

    // Show the save message after redirecting back to the form.
    [TempData]
    public string? Notice { get; set; }

    public List<SelectListItem> Students { get; private set; } = [];
    public List<SelectListItem> SemesterChoices { get; private set; } = [];
    public Term? SelectedSemester { get; private set; }
    public IReadOnlyList<TermCourse> Offerings { get; private set; } = [];
    public ResultSummary? Summary { get; private set; }
    public bool CanEdit => Summary is not null && Offerings.Count > 0;

    public async Task<IActionResult> OnGetAsync(int? termCourseId)
    {
        await LoadAsync(termCourseId);
        FillMissingInputs();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadAsync();
        if (!CanEdit)
        {
            ModelState.AddModelError(string.Empty, "Select a student and a semester with courses.");
        }
        // Reject course IDs from outside the selected semester.
        else if (Inputs.Keys.Except(Offerings.Select(offering => offering.Id)).Any())
        {
            ModelState.AddModelError(string.Empty, "One or more courses do not belong to this semester.");
        }

        if (ModelState.IsValid)
        {
            // Collect complete rows whose marks changed since the form was loaded.
            var changes = Inputs.Where(entry => entry.Value.HasChanges)
                .Select(entry => new CourseMarks(entry.Key, entry.Value.Ca!.Value, entry.Value.Exam!.Value))
                .ToList();
            if (changes.Count == 0)
            {
                Notice = "No marks to update.";
                return RedirectToPage(new { StudentId, TermId });
            }

            try
            {
                int saved = await store.SaveSemesterMarksAsync(StudentId!.Value, TermId!.Value, changes);
                if (saved == changes.Count)
                {
                    Notice = "Marks saved.";
                    return RedirectToPage(new { StudentId, TermId });
                }

                ModelState.AddModelError(string.Empty, "The semester courses changed. Review the list and try again.");
            }
            catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.ForeignKeyViolation)
            {
                ModelState.AddModelError(string.Empty, "The student or a course is no longer available.");
            }
        }

        FillMissingInputs();
        return Page();
    }

    private async Task LoadAsync(int? legacyTermCourseId = null)
    {
        var students = await store.StudentsAsync();
        var terms = await store.TermsAsync();
        Students = students.Select(student => new SelectListItem(
            $"{student.FullName} · {student.MatricNumber}", student.Id.ToString())).ToList();
        SemesterChoices = terms.Select(term => new SelectListItem(term.Label, term.Id.ToString())).ToList();

        var allOfferings = await store.TermCoursesAsync();
        // Resolve older course links to the semester-wide form.
        if (TermId is null && legacyTermCourseId is not null)
        {
            TermId = allOfferings.SingleOrDefault(offering => offering.Id == legacyTermCourseId)?.TermId;
        }

        SelectedSemester = terms.SingleOrDefault(term => term.Id == TermId);
        if (SelectedSemester is null)
        {
            return;
        }

        Offerings = allOfferings.Where(offering => offering.TermId == SelectedSemester.Id).ToList();
        var selectedStudent = students.SingleOrDefault(student => student.Id == StudentId);
        if (selectedStudent is not null)
        {
            var results = await store.ResultsAsync(selectedStudent.Id);
            Summary = ResultSummaries.Create(selectedStudent, SelectedSemester, results);
        }
    }

    private void FillMissingInputs()
    {
        if (!CanEdit)
        {
            return;
        }

        // Fill blank form rows from the database while retaining submitted edits.
        var savedMarks = Summary!.Results.ToDictionary(result => result.OfferingId);
        foreach (var offering in Offerings)
        {
            var saved = savedMarks.GetValueOrDefault(offering.Id);
            Inputs.TryAdd(offering.Id, new MarkInput
            {
                Ca = saved?.CaMark,
                Exam = saved?.ExamMark,
                OriginalCa = saved?.CaMark,
                OriginalExam = saved?.ExamMark
            });
        }
    }

    public sealed class MarkInput : IValidatableObject
    {
        [Range(typeof(decimal), "0", "35", ErrorMessage = "Enter a CA mark between 0 and 35.")]
        public decimal? Ca { get; set; }

        [Range(typeof(decimal), "0", "65", ErrorMessage = "Enter an exam mark between 0 and 65.")]
        public decimal? Exam { get; set; }

        public decimal? OriginalCa { get; set; }
        public decimal? OriginalExam { get; set; }

        // Skip empty and unchanged rows when saving a batch.
        public bool HasChanges => Ca.HasValue && Exam.HasValue && (Ca != OriginalCa || Exam != OriginalExam);

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            // Require both marks when the teacher fills in either field.
            if (Ca is null && Exam is not null)
            {
                yield return new ValidationResult("Enter the CA mark for this course.", [nameof(Ca)]);
            }
            if (Exam is null && Ca is not null)
            {
                yield return new ValidationResult("Enter the exam mark for this course.", [nameof(Exam)]);
            }
            // Allow at most two decimal places for each mark.
            if (Ca is decimal ca && ca != decimal.Round(ca, 2))
            {
                yield return new ValidationResult("Use at most two decimal places.", [nameof(Ca)]);
            }
            if (Exam is decimal exam && exam != decimal.Round(exam, 2))
            {
                yield return new ValidationResult("Use at most two decimal places.", [nameof(Exam)]);
            }
        }
    }
}
