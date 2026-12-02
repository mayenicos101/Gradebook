using Group14.Results.Core;

// Exercise both sides of the grade boundaries, including decimal totals.
(decimal Total, string Letter, int GradePoint)[] gradeCases =
[
    (0m, "F", 0), (39.99m, "F", 0), (40m, "E", 1), (45.99m, "E", 1),
    (46m, "D", 2), (49.99m, "D", 2), (50m, "C", 3), (59.99m, "C", 3),
    (60m, "B", 4), (69.99m, "B", 4), (70m, "A", 5), (100m, "A", 5)
];

foreach (var (total, letter, points) in gradeCases)
{
    decimal ca = Math.Min(total, GradeCalculator.MaximumCaMark);
    var grade = GradeCalculator.CalculateCourseGrade(ca, total - ca);
    Check(grade == new CourseGrade(total, letter, points), $"Score {total} gives {letter} and {points} points");
}

// Reject invalid marks, grade points and course weights.
Check(Rejects(() => GradeCalculator.CalculateCourseGrade(35.01m, 30)), "CA over 35 is rejected");
Check(Rejects(() => GradeCalculator.CalculateCourseGrade(-1, 10)), "Negative CA is rejected");
Check(Rejects(() => GradeCalculator.CalculateCourseGrade(30, 65.01m)), "Exam over 65 is rejected");
Check(Rejects(() => GradeCalculator.CalculateCourseGrade(10, -1)), "Negative exam is rejected");
Check(Rejects(() => GradeCalculator.CalculateWeightedGpa([(5, 4)])), "A weight above 3 is rejected");
Check(Rejects(() => GradeCalculator.CalculateWeightedGpa([(6, 1)])), "A grade point above 5 is rejected");
Check(GradeCalculator.CalculateWeightedGpa([]) is null, "No results yield an empty GPA");
Check(GradeCalculator.CalculateWeightedGpa([(0, 3)]) == 0, "A recorded failing result yields a zero GPA");

// Use terms with different course weights to check the CGPA calculation.
var student = new Student(1, "G14-001", "Test Student", "test.student");
var firstTerm = new Term(1, 2026, "First term");
var secondTerm = new Term(2, 2026, "Second term");
CourseResult[] results =
[
    new(firstTerm.Id, "CSC101", "Programming", 3, 32, 53),
    new(firstTerm.Id, "MAT101", "Mathematics", 1, 22, 33),
    new(secondTerm.Id, "CSC102", "Data Structures", 2, 25, 36)
];

var first = ResultSummaries.Create(student, firstTerm, results);
var second = ResultSummaries.Create(student, secondTerm, results);
Check(first.Results.Count == 2 && first.TermGpa == 4.5m, "First-term GPA is 4.50 across two weighted courses");
Check(second.Results.Count == 1 && second.TermGpa == 4m, "Second-term GPA is 4.00");
Check(first.CumulativeGpa == 26m / 6m && first.CumulativeGpa == second.CumulativeGpa,
    "CGPA weights all courses and stays the same when changing the selected term");

// Report every assertion and return a failing process code if any check fails.
static void Check(bool passed, string description)
{
    Console.WriteLine($"[{(passed ? "PASS" : "FAIL")}] {description}");
    if (!passed)
    {
        Environment.ExitCode = 1;
    }
}

static bool Rejects(Action act)
{
    try
    {
        act();
        return false;
    }
    catch (ArgumentOutOfRangeException)
    {
        return true;
    }
}
