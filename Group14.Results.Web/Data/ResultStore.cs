using Group14.Results.Core;
using Npgsql;

namespace Group14.Results.Web.Data;

public sealed record Account(int Id, string Username, string Role, int? StudentId, string PasswordHash);
public sealed record CourseMarks(int OfferingId, decimal Ca, decimal Exam);

// Read and write Gradebook records through PostgreSQL.
public sealed class ResultStore(NpgsqlDataSource dataSource)
{
    public const string TeacherRole = "Teacher";
    public const string StudentRole = "Student";

    public async Task InitializeAsync(int curriculumStartYear)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        // Serialize schema initialization if two instances start at the same time.
        await using var schema = new NpgsqlCommand(
            "SELECT pg_advisory_xact_lock(14140206);" + await ReadScriptAsync("Schema.sql"), connection, transaction);
        await schema.ExecuteNonQueryAsync();

        // Import once per year so a restart does not undo teachers' changes.
        await using var recordImport = new NpgsqlCommand(
            """
            INSERT INTO curriculum_imports (start_year) VALUES (@year)
            ON CONFLICT (start_year) DO NOTHING
            """, connection, transaction);
        recordImport.Parameters.AddWithValue("year", curriculumStartYear);
        if (await recordImport.ExecuteNonQueryAsync() == 1)
        {
            await using var curriculum = new NpgsqlCommand(
                await ReadScriptAsync("Curriculum.sql"), connection, transaction);
            curriculum.Parameters.AddWithValue("year", curriculumStartYear);
            await curriculum.ExecuteNonQueryAsync();
        }

        // Commit the schema and initial course import together.
        await transaction.CommitAsync();
    }

    // Load the SQL scripts embedded in the web project.
    private static async Task<string> ReadScriptAsync(string name)
    {
        await using var resource = typeof(ResultStore).Assembly.GetManifestResourceStream(
            $"Group14.Results.Web.Data.{name}") ?? throw new InvalidOperationException($"Missing {name}.");
        using var reader = new StreamReader(resource);
        return await reader.ReadToEndAsync();
    }

    // Look up accounts by their normalized usernames.
    public async Task<Account?> FindAccountAsync(string username)
    {
        var accounts = await ReadAsync(
            """
            SELECT id, username, role, student_id, password_hash
            FROM user_accounts WHERE username = @username
            """,
            row => new Account(row.GetInt32(0), row.GetString(1), row.GetString(2),
                row.IsDBNull(3) ? null : row.GetInt32(3), row.GetString(4)),
            ("username", NormalizeUsername(username)));
        return accounts.SingleOrDefault();
    }

    // Insert a teacher account only when its username is free.
    public Task<int> AddTeacherAsync(string username, string hash) => ExecuteAsync(
        """
        INSERT INTO user_accounts (username, password_hash, role)
        VALUES (@username, @hash, 'Teacher')
        ON CONFLICT (username) DO NOTHING
        """,
        ("username", NormalizeUsername(username)), ("hash", hash));

    // Pair each student record with its login for teacher menus.
    public Task<List<Student>> StudentsAsync() => ReadAsync(
        """
        SELECT s.id, s.matric_number, s.full_name, u.username
        FROM students s JOIN user_accounts u ON u.student_id = s.id
        ORDER BY s.full_name, s.matric_number
        """, ReadStudent);

    public async Task<Student?> FindStudentAsync(int id)
    {
        var students = await ReadAsync(
            """
            SELECT s.id, s.matric_number, s.full_name, u.username
            FROM students s JOIN user_accounts u ON u.student_id = s.id
            WHERE s.id = @id
            """, ReadStudent, ("id", id));
        return students.SingleOrDefault();
    }

    // Create the student and their login in a single statement.
    public Task<int> AddStudentAsync(string matricNumber, string fullName, string username, string hash) =>
        ExecuteAsync(
            """
            WITH new_student AS (
                INSERT INTO students (matric_number, full_name)
                VALUES (@matric, @name) RETURNING id
            )
            INSERT INTO user_accounts (username, password_hash, role, student_id)
            SELECT @username, @hash, 'Student', id FROM new_student
            """,
            ("matric", matricNumber.Trim().ToUpperInvariant()), ("name", fullName.Trim()),
            ("username", NormalizeUsername(username)), ("hash", hash));

    // Update the academic identity on the existing student record.
    public Task<int> EditStudentAsync(int id, string matricNumber, string fullName) => ExecuteAsync(
        "UPDATE students SET matric_number = @matric, full_name = @name WHERE id = @id",
        ("matric", matricNumber.Trim().ToUpperInvariant()), ("name", fullName.Trim()), ("id", id));

    public Task<List<Course>> CoursesAsync() => ReadAsync(
        "SELECT id, code, name FROM courses ORDER BY code",
        row => new Course(row.GetInt32(0), row.GetString(1), row.GetString(2)));

    // Use an ID to update a course or add a course when no ID is supplied.
    public Task<int> SaveCourseAsync(int? id, string code, string name) => id is int courseId
        ? ExecuteAsync("UPDATE courses SET code = @code, name = @name WHERE id = @id",
            ("id", courseId), ("code", code.Trim().ToUpperInvariant()), ("name", name.Trim()))
        : ExecuteAsync("INSERT INTO courses (code, name) VALUES (@code, @name)",
            ("code", code.Trim().ToUpperInvariant()), ("name", name.Trim()));

    // List recent academic sessions first for semester menus.
    public Task<List<Term>> TermsAsync() => ReadAsync(
        "SELECT id, start_year, name FROM terms ORDER BY start_year DESC, id DESC",
        row => new Term(row.GetInt32(0), row.GetInt32(1), row.GetString(2)));

    public Task<int> SaveTermAsync(int? id, int startYear, string name) => id is int termId
        ? ExecuteAsync("UPDATE terms SET start_year = @year, name = @name WHERE id = @id",
            ("id", termId), ("year", startYear), ("name", name.Trim()))
        : ExecuteAsync("INSERT INTO terms (start_year, name) VALUES (@year, @name)",
            ("year", startYear), ("name", name.Trim()));

    public Task<List<TermCourse>> TermCoursesAsync() => ReadAsync(
        """
        SELECT tc.id, tc.term_id, tc.course_id, tc.weight, c.code, c.name
        FROM term_courses tc JOIN courses c ON c.id = tc.course_id
        ORDER BY c.code
        """,
        row => new TermCourse(row.GetInt32(0), row.GetInt32(1), row.GetInt32(2), row.GetInt32(3),
            row.GetString(4), row.GetString(5)));

    // Store one weight per course and semester.
    public Task<int> SaveTermCourseAsync(int termId, int courseId, int weight) => ExecuteAsync(
        """
        INSERT INTO term_courses (term_id, course_id, weight) VALUES (@term, @course, @weight)
        ON CONFLICT (term_id, course_id) DO UPDATE SET weight = EXCLUDED.weight
        """, ("term", termId), ("course", courseId), ("weight", weight));

    // Save the entire batch only if all submitted offerings belong to the semester.
    public Task<int> SaveSemesterMarksAsync(int studentId, int termId, IReadOnlyList<CourseMarks> marks) => ExecuteAsync(
        """
        WITH eligible AS (
            SELECT tc.id, submitted.ca, submitted.exam
            FROM unnest(@offerings, @ca, @exam) AS submitted(offering, ca, exam)
            JOIN term_courses tc ON tc.id = submitted.offering AND tc.term_id = @term
        )
        INSERT INTO results (student_id, term_course_id, ca_mark, exam_mark)
        SELECT @student, id, ca, exam
        FROM eligible
        WHERE (SELECT count(*) FROM eligible) = cardinality(@offerings)
        ORDER BY id
        ON CONFLICT (student_id, term_course_id)
        DO UPDATE SET ca_mark = EXCLUDED.ca_mark, exam_mark = EXCLUDED.exam_mark
        """,
        ("student", studentId), ("term", termId),
        ("offerings", marks.Select(mark => mark.OfferingId).ToArray()),
        ("ca", marks.Select(mark => mark.Ca).ToArray()),
        ("exam", marks.Select(mark => mark.Exam).ToArray()));

    // Read all semesters for the student so the app can calculate CGPA.
    public Task<List<CourseResult>> ResultsAsync(int studentId) => ReadAsync(
        """
        SELECT tc.term_id, c.code, c.name, tc.weight, r.ca_mark, r.exam_mark, tc.id
        FROM results r JOIN term_courses tc ON tc.id = r.term_course_id
        JOIN courses c ON c.id = tc.course_id
        WHERE r.student_id = @student
        ORDER BY c.code
        """,
        row => new CourseResult(row.GetInt32(0), row.GetString(1), row.GetString(2), row.GetInt32(3),
            row.GetDecimal(4), row.GetDecimal(5)) { OfferingId = row.GetInt32(6) },
        ("student", studentId));

    public static string NormalizeUsername(string username) => username.Trim().ToLowerInvariant();

    private static Student ReadStudent(NpgsqlDataReader row) =>
        new(row.GetInt32(0), row.GetString(1), row.GetString(2), row.GetString(3));

    private async Task<List<T>> ReadAsync<T>(
        string sql, Func<NpgsqlDataReader, T> map, params (string Name, object Value)[] parameters)
    {
        await using var command = CreateCommand(sql, parameters);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<T>();
        while (await reader.ReadAsync())
        {
            rows.Add(map(reader));
        }

        return rows;
    }

    private async Task<int> ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = CreateCommand(sql, parameters);
        return await command.ExecuteNonQueryAsync();
    }

    private NpgsqlCommand CreateCommand(string sql, (string Name, object Value)[] parameters)
    {
        var command = dataSource.CreateCommand(sql);
        // Bind values as query parameters before sending SQL to PostgreSQL.
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }
}
