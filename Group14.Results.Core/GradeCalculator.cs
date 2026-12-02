namespace Group14.Results.Core;

// A course grade contains the total score, letter and grade points.
public readonly record struct CourseGrade(decimal Total, string Letter, int GradePoint);

// Share the same grading rules between the teacher and student views.
public static class GradeCalculator
{
    public const decimal MaximumCaMark = 35m;
    public const decimal MaximumExamMark = 65m;

    public static CourseGrade CalculateCourseGrade(decimal caMark, decimal examMark)
    {
        // Validate each mark against its own maximum before adding them.
        if (caMark is < 0 or > MaximumCaMark)
        {
            throw new ArgumentOutOfRangeException(nameof(caMark), "CA must be between 0 and 35.");
        }

        if (examMark is < 0 or > MaximumExamMark)
        {
            throw new ArgumentOutOfRangeException(nameof(examMark), "Exam must be between 0 and 65.");
        }

        // Check grade thresholds from highest to lowest using the exact total.
        decimal total = caMark + examMark;
        return total switch
        {
            >= 70m => new CourseGrade(total, "A", 5),
            >= 60m => new CourseGrade(total, "B", 4),
            >= 50m => new CourseGrade(total, "C", 3),
            >= 46m => new CourseGrade(total, "D", 2),
            >= 40m => new CourseGrade(total, "E", 1),
            _ => new CourseGrade(total, "F", 0)
        };
    }

    public static decimal? CalculateWeightedGpa(IEnumerable<(int GradePoint, int CourseWeight)> courses)
    {
        // Accumulate weighted points and course weights separately.
        decimal totalWeightedGradePoints = 0;
        decimal totalCourseWeight = 0;

        foreach (var (gradePoint, courseWeight) in courses)
        {
            if (gradePoint is < 0 or > 5)
            {
                throw new ArgumentOutOfRangeException(nameof(courses), "Grade points must be between 0 and 5.");
            }

            if (courseWeight is < 1 or > 3)
            {
                throw new ArgumentOutOfRangeException(nameof(courses), "Course weights must be 1, 2, or 3.");
            }

            totalWeightedGradePoints += gradePoint * courseWeight;
            totalCourseWeight += courseWeight;
        }

        // Return an empty GPA when no courses have recorded results.
        return totalCourseWeight == 0 ? null : totalWeightedGradePoints / totalCourseWeight;
    }
}
