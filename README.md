# Supervisor Validation MVC

A .NET 10 ASP.NET Core MVC app with email one-time-code sign-in, role-specific employee and supervisor forms, account-scoped saved records, and print/PDF exports.

## Run locally

From this directory:

```powershell
dotnet run
```

Open the HTTPS local URL printed by ASP.NET Core.

## Supabase setup

1. Create a Supabase project on its Free plan and copy its Project URL and publishable/anon key.
2. Run `Database/schema.sql` in the Supabase SQL Editor. It creates both tables and their row-level security policies. Re-running it is safe for its policies, but it does not retrofit missing columns onto an older table; use the matching supplemental SQL scripts for existing projects.
3. Run `Database/completed_forms_crud.sql` in the Supabase SQL Editor. It adds employee completed-form storage and the owner-only update/delete policies needed by **My Forms**. This is an additive script and is safe to rerun.
4. Set the project settings locally with .NET user secrets (do not commit keys):

   ```powershell
   dotnet user-secrets init
   dotnet user-secrets set "Supabase:Url" "https://YOUR_PROJECT_REF.supabase.co"
   dotnet user-secrets set "Supabase:AnonKey" "YOUR_PUBLISHABLE_OR_ANON_KEY"
   dotnet user-secrets set "Supabase:ServiceRoleKey" "YOUR_SERVER_ONLY_SECRET_KEY"
   ```

   `ServiceRoleKey` is required for the login account lookup and account creation. Keep it server-side only; never expose it in client-side code or commit it. For deployment, set `Supabase__Url`, `Supabase__AnonKey`, and `Supabase__ServiceRoleKey` in the hosting platform's secret settings.

5. In Supabase Authentication, enable email/password sign-in and email confirmations. Set the **Confirm signup** and **Magic Link** templates to include `{{ .Token }}` so they send numeric codes. Supabase's built-in SMTP is for development only and currently sends only to project team addresses, with a 2-email-per-hour limit. To deliver to other addresses, configure custom SMTP in Supabase. Resend currently offers a free tier of 3,000 emails per month (100 per day) and SMTP relay; it requires a verified sending domain.
6. Run the app. **Create an account** collects an email, role, password, and the emailed verification code. Existing accounts log in with their email and password.

## Saved forms

Use **My Forms** from either role's form page to list, view, edit, and delete completed records belonging to the signed-in account. Saving an employee form stores its completed data before opening the print/PDF view. Supabase row-level security and the user's access token scope all record operations to that account.

The app reads and writes submissions through Supabase REST with the signed-in user's token. `ApplicationDbContext` and the EF migrations are not used by these runtime save paths. Do not run `dotnet ef database update` against a database where `Database/schema.sql` has already created `validation_submissions`; the initial EF migration would try to create that table again. Use one schema setup path consistently. The provided Supabase SQL scripts are the path used by the app's REST integration.

The Supabase project and Resend free tier do not require a paid package in this app. Supabase Free currently includes 500 MB of database storage and 50,000 monthly active users; inactive free projects may pause after one week.

## Project structure

- `Controllers/HomeController.cs` serves the role-specific forms and account-scoped saved-form operations.
- `Models/ValidationFormViewModel.cs` contains the form model, department-role data, and server-side validation.
- `Models/ValidationSubmission.cs`, `Models/EmployeeSubmission.cs`, and `Services/` define Supabase persistence and CRUD operations.
- `Database/schema.sql` creates the existing tables; `Database/completed_forms_crud.sql` adds employee submissions and CRUD row-level security policies.
- `wwwroot/core-task-catalog.json` contains the supplied role-specific task choices (category headings are omitted).
- `Views/Home/Index.cshtml` is the strongly typed Razor form.
- `wwwroot/css/site.css` and `wwwroot/js/validation-form.js` provide the responsive design and dynamic task-row behavior.
