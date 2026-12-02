-- Group all application tables in a dedicated schema.
CREATE SCHEMA IF NOT EXISTS group14;

CREATE TABLE IF NOT EXISTS students (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    matric_number varchar(40) NOT NULL UNIQUE,
    full_name varchar(120) NOT NULL
);

-- Store password hashes and link each student login to one record.
CREATE TABLE IF NOT EXISTS user_accounts (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    username varchar(80) NOT NULL UNIQUE,
    password_hash text NOT NULL,
    role varchar(10) NOT NULL CHECK (role IN ('Teacher', 'Student')),
    student_id integer UNIQUE REFERENCES students (id),
    CHECK ((role = 'Student') = (student_id IS NOT NULL))
);

CREATE TABLE IF NOT EXISTS courses (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    code varchar(24) NOT NULL UNIQUE,
    name varchar(120) NOT NULL
);

CREATE TABLE IF NOT EXISTS terms (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    start_year integer NOT NULL CHECK (start_year BETWEEN 1900 AND 9998),
    name varchar(40) NOT NULL,
    UNIQUE (start_year, name)
);

-- Store each course's weight for one semester.
CREATE TABLE IF NOT EXISTS term_courses (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    term_id integer NOT NULL REFERENCES terms (id),
    course_id integer NOT NULL REFERENCES courses (id),
    weight integer NOT NULL CHECK (weight BETWEEN 1 AND 3),
    UNIQUE (term_id, course_id)
);

-- Store one CA and exam pair per student and offering.
CREATE TABLE IF NOT EXISTS results (
    student_id integer NOT NULL REFERENCES students (id),
    term_course_id integer NOT NULL REFERENCES term_courses (id),
    ca_mark numeric NOT NULL CHECK (ca_mark BETWEEN 0 AND 35 AND ca_mark = round(ca_mark, 2)),
    exam_mark numeric NOT NULL CHECK (exam_mark BETWEEN 0 AND 65 AND exam_mark = round(exam_mark, 2)),
    PRIMARY KEY (student_id, term_course_id)
);

-- Record which academic years have received the starter courses.
CREATE TABLE IF NOT EXISTS curriculum_imports (
    start_year integer PRIMARY KEY CHECK (start_year BETWEEN 1900 AND 9998)
);
