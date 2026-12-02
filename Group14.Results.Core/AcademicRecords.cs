namespace Group14.Results.Core;

// Student identity and the username linked to their record.
public sealed record Student(int Id, string MatricNumber, string FullName, string Username);
// Catalog details shared by all offerings of the same course.
public sealed record Course(int Id, string Code, string Name);
// The start year identifies the academic session.
public sealed record Term(int Id, int StartYear, string Name)
{
    public string Label => $"{StartYear}/{StartYear + 1} · {Name}";
}

// A course offering carries its weight for a specific semester.
public sealed record TermCourse(int Id, int TermId, int CourseId, int Weight, string Code, string Name);

// Keep the original marks and calculate the grade when requested.
public sealed record CourseResult(
    int TermId, string Code, string CourseName, int Weight, decimal CaMark, decimal ExamMark)
{
    public int OfferingId { get; init; }
    public CourseGrade Grade => GradeCalculator.CalculateCourseGrade(CaMark, ExamMark);
}

// Show one semester's courses alongside both GPA values.
public sealed record ResultSummary(
    Student Student, Term? Term, IReadOnlyList<CourseResult> Results, decimal? TermGpa, decimal? CumulativeGpa);

public static class ResultSummaries
{
    public static ResultSummary Create(Student student, Term? term, IReadOnlyList<CourseResult> allResults)
    {
        // Use the selected semester for term GPA and the full result history for CGPA.
        var termResults = allResults.Where(result => result.TermId == term?.Id).ToArray();
        return new ResultSummary(student, term, termResults, CalculateGpa(termResults), CalculateGpa(allResults));
    }

    private static decimal? CalculateGpa(IEnumerable<CourseResult> results)
    {
        return GradeCalculator.CalculateWeightedGpa(results.Select(result => (result.Grade.GradePoint, result.Weight)));
    }
}
