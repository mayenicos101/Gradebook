# Group 14 Student Grade and Result Management System

This C# web app lets a teacher enter coursework and exam marks. Students can sign in to see their own results, semester GPA, and cumulative GPA.

## Choose a download

- **Standard setup** uses the source on the [main branch](https://github.com/mayenicos101/Gradebook/tree/main). The first dependency restore downloads the PostgreSQL driver from NuGet.
- **Offline setup** uses the [offline-driver branch](https://github.com/mayenicos101/Gradebook/tree/codex/offline-driver). Its `OfflinePackages` folder supplies the driver for the offline restore command in step 3.

On the branch you want, select **Code → Download ZIP**. Both versions require PostgreSQL and the .NET SDK.

## First run on Windows

### 1. Install the prerequisites and open the project

- Install the **.NET 10 SDK**. [Microsoft download](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
- Install **PostgreSQL**. These instructions use PostgreSQL 18 on port `5432`. During installation, choose a password for the `postgres` administrator account. [PostgreSQL Windows installer](https://www.postgresql.org/download/windows/)

Extract the project ZIP. Open the `Group14.Results` folder that contains `Group14.Results.slnx`. Right-click inside that folder and choose **Open in Terminal** to open PowerShell there.

### 2. Create the database once

Make sure the PostgreSQL service is running. Press **Win + R**, type `services.msc`, and look for the PostgreSQL service, such as `postgresql-x64-18`. If it is stopped, choose **Start**.

In PowerShell, open the PostgreSQL command prompt:

```powershell
& "$env:ProgramFiles\PostgreSQL\18\bin\psql.exe" -h 127.0.0.1 -p 5432 -U postgres -d postgres -W
```

If PostgreSQL is installed in a different directory or on a different port, use its actual location and port. At the password prompt, enter the PostgreSQL administrator password from installation.

At the `postgres=#` prompt, enter the following lines **one at a time**. The second line asks you to choose and confirm a new database password for `group14_app`. The last line returns you to PowerShell.

```text
CREATE ROLE group14_app LOGIN;
\password group14_app
CREATE DATABASE group14_results OWNER group14_app;
\q
```

### 3. Restore the project dependencies

If your project folder has an **OfflinePackages** folder, run this command. It uses the PostgreSQL driver supplied in the ZIP.

```powershell
dotnet restore .\Group14.Results.slnx --source .\OfflinePackages -m:1
```

If your project folder has no **OfflinePackages** folder, run this while online to download the driver:

```powershell
dotnet restore .\Group14.Results.slnx -m:1
```

### 4. Connect the app to the database

In PowerShell, paste the block below. At the prompt, enter the **database password you chose for `group14_app`** in step 2. PowerShell hides what you type.

```powershell
$db = [System.Data.Common.DbConnectionStringBuilder]::new()
$db.set_ConnectionString('Host=127.0.0.1;Port=5432;Database=group14_results;Username=group14_app')
$dbPassword = Read-Host 'Database password for group14_app' -AsSecureString
$db['Password'] = [System.Net.NetworkCredential]::new('', $dbPassword).Password
$env:ConnectionStrings__Results = $db.get_ConnectionString()
Remove-Variable db, dbPassword
```

If you used a different host, port, database name, or database username, adjust the connection details on the second line. The app creates its own tables the first time it connects.

### 5. Create a teacher login and start the app

Run the block below **once** for this database. Choose a new **website password** of 12–128 characters at the prompt. The website username is `teacher`.

```powershell
$env:Group14Bootstrap__Username = 'teacher'
$teacherPassword = Read-Host 'Choose a teacher password (12 to 128 characters)' -AsSecureString
$env:Group14Bootstrap__Password = [System.Net.NetworkCredential]::new('', $teacherPassword).Password
dotnet run --project .\Group14.Results.Web --no-restore -- --create-teacher
Remove-Item Env:Group14Bootstrap__Password
Remove-Variable teacherPassword
```

After you see **Teacher account created.**, run:

```powershell
dotnet run --project .\Group14.Results.Web --no-restore
```

When PowerShell says **Now listening on**, open [http://localhost:5189](http://localhost:5189) and sign in as **teacher** with the website password you just chose. Keep PowerShell open while you use the app. Press **Ctrl+C** to stop it.

**Next time you open the app**, start PostgreSQL, open PowerShell in the project folder, repeat step 4 to connect to the database, then run the website command above. Your account and marks are saved in PostgreSQL.

## Try the teacher and student views

1. Sign in as **teacher**. Open **Academic records** and add a sample student with a fictional name, matriculation number, username, and initial password of at least 12 characters.
2. Open **Marks**, select **First Semester** and the student, and click **View courses**. You can also view a semester’s courses before selecting a student.
3. Enter **30 in CA** and **45 in Exam** for **COS 101**. In the same table, enter **20 in CA** and **35 in Exam** for **PHY 107**. Click **Save marks** once to save both courses. The totals should be **75/100 (A)** and **55/100 (C)**, giving a semester GPA of **4.50**.
4. Sign out. Sign in with the sample student’s username and initial password to see their results, semester GPA, and CGPA. Student accounts have read-only access to their own results.

Saved marks are filled in when you select the same student and semester again. Leave both fields blank to skip a course. If you enter one mark for a course, enter the other before saving. Correct any highlighted entries before saving the whole list.

The two semester lists are preloaded for **2026/2027**. First Semester has seven courses. Second Semester has eight, including **Linear Algebra for Computer Scientists (PAU-CSC 114)**. Teachers can manage courses and weights in **Academic records**. To preload a different year, set `$env:Curriculum__StartYear = '2025'` before the first run for that year, for example for 2025/2026. The import runs once per academic year and adds new offerings while preserving existing records.

## Grading and GPA

Teachers collate CA marks before entering them. The app adds the **CA mark out of 35** and the **exam mark out of 65**. Marks can have up to two decimal places. A total of 69.99 earns a B because the grade uses the actual total.

| Minimum total | Grade | Grade points |
| --- | --- | --- |
| 70 | A | 5 |
| 60 | B | 4 |
| 50 | C | 3 |
| 46 | D | 2 |
| 40 | E | 1 |
| 0 | F | 0 |

To calculate GPA, multiply each course’s grade points by its weight, add those products, and divide by the sum of the weights. Course weights are 1, 2, or 3. **Semester GPA** uses the selected semester. **CGPA** uses all recorded semesters. Both display two decimal places. A dash indicates that there are no marks to calculate from.

## If setup stops

| What you see | What to check |
| --- | --- |
| `dotnet` is unavailable | Install the .NET 10 SDK, then reopen PowerShell. |
| `NU1301` while restoring | Use the `OfflinePackages` command in step 3 if you have the full offline ZIP. |
| PostgreSQL connection refused | Start the PostgreSQL service and confirm the port in step 4. |
| Password authentication failed for `group14_app` | Repeat step 4 with the database password from step 2. |
| Teacher account setup requests a username and password | Repeat step 5 and choose a website password of 12–128 characters. |
| That username already exists | Start the app and use the existing teacher password. |

## Source code and checks

- `Group14.Results.Core` defines academic records and calculates grades and GPAs.
- `Group14.Results.Web/Pages` contains sign-in and the teacher and student screens.
- `Group14.Results.Web/Data` defines the PostgreSQL tables, course import, and data access. The database stores original marks. The app calculates grades and GPAs when displaying results.
- `Group14.Results.Checks` tests grade boundaries, invalid marks and weights, and GPA across semesters. These checks can run without PostgreSQL.

After restoring dependencies, run the following from the project folder:

```powershell
dotnet build .\Group14.Results.slnx --no-restore -m:1
dotnet run --project .\Group14.Results.Checks --no-restore
```

This setup runs locally. For a hosted installation, use HTTPS and set the connection string in the hosting environment. Keep passwords and real student records out of the repository.
