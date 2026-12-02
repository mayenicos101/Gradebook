using System.ComponentModel.DataAnnotations;
using Group14.Results.Core;
using Group14.Results.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Npgsql;

namespace Group14.Results.Web.Pages.Teacher;

public sealed class RecordsModel(ResultStore store, IPasswordHasher<string> passwordHasher) : PageModel
{
    // Keep the four record forms independent on the same page.
    public StudentForm StudentInput { get; private set; } = new();
    public CourseForm CourseInput { get; private set; } = new();
    public TermForm TermInput { get; private set; } = new();
    public OfferingForm OfferingInput { get; private set; } = new();
    public List<Core.Student> Students { get; private set; } = [];
    public List<Course> Courses { get; private set; } = [];
    public List<Term> Terms { get; private set; } = [];
    public List<TermCourse> Offerings { get; private set; } = [];
    public List<SelectListItem> TermChoices { get; private set; } = [];
    public List<SelectListItem> CourseChoices { get; private set; } = [];
    public Dictionary<int, string> TermLabels { get; private set; } = [];

    [TempData]
    public string? Notice { get; set; }

    public async Task OnGetAsync(int? studentId, int? courseId, int? termId, int? offeringId)
    {
        // Load the catalog, then populate the form requested by an Edit link.
        await LoadAsync();
        if (Students.SingleOrDefault(student => student.Id == studentId) is { } student)
        {
            StudentInput = new StudentForm { Id = student.Id, MatricNumber = student.MatricNumber, FullName = student.FullName };
        }
        if (Courses.SingleOrDefault(course => course.Id == courseId) is { } course)
        {
            CourseInput = new CourseForm { Id = course.Id, Code = course.Code, Name = course.Name };
        }
        if (Terms.SingleOrDefault(term => term.Id == termId) is { } term)
        {
            TermInput = new TermForm { Id = term.Id, StartYear = term.StartYear, Name = term.Name };
        }
        if (Offerings.SingleOrDefault(offering => offering.Id == offeringId) is { } offering)
        {
            OfferingInput = new OfferingForm { TermId = offering.TermId, CourseId = offering.CourseId, Weight = offering.Weight };
        }
    }

    // Creating a student also creates their login and hashes its password.
    public Task<IActionResult> OnPostStudentAsync([Bind(Prefix = nameof(StudentInput))] StudentForm input)
    {
        StudentInput = input;
        return SaveAsync(() => input.Id is int id
                ? store.EditStudentAsync(id, input.MatricNumber, input.FullName)
                : store.AddStudentAsync(input.MatricNumber, input.FullName, input.Username!,
                    passwordHasher.HashPassword(input.Username!, input.Password!)),
            "Student saved.", "That matriculation number or username is already in use.", "students");
    }

    // Send catalog updates to the shared save routine.
    public Task<IActionResult> OnPostCourseAsync([Bind(Prefix = nameof(CourseInput))] CourseForm input)
    {
        CourseInput = input;
        return SaveAsync(() => store.SaveCourseAsync(input.Id, input.Code, input.Name),
            "Course saved.", "That course code is already in use.", "courses");
    }

    // Save the named semester under its academic start year.
    public Task<IActionResult> OnPostTermAsync([Bind(Prefix = nameof(TermInput))] TermForm input)
    {
        TermInput = input;
        return SaveAsync(() => store.SaveTermAsync(input.Id, input.StartYear!.Value, input.Name),
            "Term saved.", "A term with this name already exists for the academic year.", "terms");
    }

    // Assign a catalog course to a semester with its credit weight.
    public Task<IActionResult> OnPostOfferingAsync([Bind(Prefix = nameof(OfferingInput))] OfferingForm input)
    {
        OfferingInput = input;
        return SaveAsync(() => store.SaveTermCourseAsync(input.TermId!.Value, input.CourseId!.Value, input.Weight!.Value),
            "Course offering saved.", "Select an existing term and course.", "offerings");
    }

    // Run the selected save only after validation succeeds.
    private async Task<IActionResult> SaveAsync(Func<Task<int>> save, string notice, string conflict, string fragment)
    {
        if (ModelState.IsValid)
        {
            try
            {
                if (await save() == 1)
                {
                    Notice = notice;
                    return RedirectToPage("/Teacher/Records", pageHandler: null, routeValues: null, fragment: fragment);
                }
                ModelState.AddModelError(string.Empty, "That record is no longer available.");
            }
            // Show a form message when a uniqueness or reference constraint fails.
            catch (PostgresException error) when (error.SqlState is
                PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation)
            {
                ModelState.AddModelError(string.Empty, conflict);
            }
        }

        await LoadAsync();
        return Page();
    }

    // Reload the dropdowns and lists when rendering a form.
    private async Task LoadAsync()
    {
        Students = await store.StudentsAsync();
        Courses = await store.CoursesAsync();
        Terms = await store.TermsAsync();
        Offerings = await store.TermCoursesAsync();
        TermChoices = Terms.Select(term => new SelectListItem(term.Label, term.Id.ToString())).ToList();
        CourseChoices = Courses.Select(course => new SelectListItem($"{course.Code} · {course.Name}", course.Id.ToString())).ToList();
        TermLabels = Terms.ToDictionary(term => term.Id, term => term.Label);
    }

    public sealed class StudentForm : IValidatableObject
    {
        public int? Id { get; set; }
        [Required, StringLength(40), Display(Name = "Matriculation number")]
        public string MatricNumber { get; set; } = "";
        [Required, StringLength(120), Display(Name = "Full name")]
        public string FullName { get; set; } = "";
        [Display(Name = "Student username"), RegularExpression("[a-zA-Z0-9._-]{3,80}",
            ErrorMessage = "Use 3–80 letters, numbers, periods, underscores, or hyphens.")]
        public string? Username { get; set; }
        [Display(Name = "Initial password"), DataType(DataType.Password), StringLength(128, MinimumLength = 12)]
        public string? Password { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            // Require login details only for a new student.
            if (Id is null && string.IsNullOrWhiteSpace(Username))
            {
                yield return new ValidationResult("Enter a username.", [nameof(Username)]);
            }
            if (Id is null && string.IsNullOrWhiteSpace(Password))
            {
                yield return new ValidationResult("Enter an initial password.", [nameof(Password)]);
            }
        }
    }

    public sealed class CourseForm
    {
        public int? Id { get; set; }
        [Required, StringLength(24), Display(Name = "Course code")]
        public string Code { get; set; } = "";
        [Required, StringLength(120), Display(Name = "Course name")]
        public string Name { get; set; } = "";
    }

    public sealed class TermForm
    {
        public int? Id { get; set; }
        [Required, Range(1900, 9998), Display(Name = "Academic year start")]
        public int? StartYear { get; set; }
        [Required, StringLength(40), Display(Name = "Term name")]
        public string Name { get; set; } = "";
    }

    public sealed class OfferingForm
    {
        [Required, Display(Name = "Academic term")]
        public int? TermId { get; set; }
        [Required, Display(Name = "Course")]
        public int? CourseId { get; set; }
        [Required, Range(1, 3), Display(Name = "Course weight")]
        public int? Weight { get; set; }
    }
}
