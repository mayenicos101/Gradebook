-- Add the two semesters for the configured academic year.
INSERT INTO terms (start_year, name)
VALUES (@year, 'First Semester'), (@year, 'Second Semester')
ON CONFLICT (start_year, name) DO NOTHING;

-- Define the starter courses and weights for each semester.
WITH curriculum (semester, code, name, weight) AS (
    VALUES
        ('First Semester', 'PHY 107', 'General Practical Physics I', 1),
        ('First Semester', 'COS 101', 'Introduction to Computer Sciences', 3),
        ('First Semester', 'PAU-CSC 111', 'Introduction to Software Packages', 3),
        ('First Semester', 'MTH 101.', 'Elementary Mathematics I', 2),
        ('First Semester', 'PHY 101.', 'General Physics I (Mechanics)', 2),
        ('First Semester', 'STA 111', 'Descriptive Statistics', 3),
        ('First Semester', 'PAU-CSC 192', 'Introduction to Christian Theology.', 2),
        ('Second Semester', 'PAU-CSC 114', 'Linear Algebra for Computer Scientists', 2),
        ('Second Semester', 'MTH. 102', 'Elementary Mathematics II (Calculus)', 2),
        ('Second Semester', 'PAU-CSC 112', 'UI/UX Design Essentials', 3),
        ('Second Semester', 'COS 102', 'Introduction to Problem Solving.', 3),
        ('Second Semester', 'PHY 102.', 'General Physics II (CSC)', 2),
        ('Second Semester', 'GST 111(CSC)', 'Communication in English (CSC)', 2),
        ('Second Semester', 'PHY 108 (ENG)', 'General Physics Practical II', 1),
        ('Second Semester', 'GST 112(SST)', 'Nigerian Peoples and Culture(SST)', 2)
),
-- Keep existing catalog records when their codes already exist.
new_courses AS (
    INSERT INTO courses (code, name)
    SELECT code, name FROM curriculum
    ON CONFLICT (code) DO NOTHING
    RETURNING id, code
),
available_courses AS (
    SELECT id, code FROM new_courses
    UNION ALL
    SELECT existing.id, existing.code
    FROM courses AS existing JOIN curriculum USING (code)
)
-- Assign the courses to their semesters without changing existing weights.
INSERT INTO term_courses (term_id, course_id, weight)
SELECT terms.id, available_courses.id, curriculum.weight
FROM curriculum
JOIN available_courses USING (code)
JOIN terms ON terms.start_year = @year AND terms.name = curriculum.semester
ON CONFLICT (term_id, course_id) DO NOTHING;
