# Authentication and email setup

## SMTP and one-time-code settings

The registration verification service sends mail with the SMTP settings in the root `EmailSettings` section. The section in `appsettings.json` contains only non-secret defaults; set the sender address, SMTP password or provider app password, and OTP signing key in User Secrets. The project already has a `UserSecretsId`.

From the project directory, run these commands with your actual values:

```powershell
dotnet user-secrets set "EmailSettings:Host" "smtp.gmail.com"
dotnet user-secrets set "EmailSettings:Port" "587"
dotnet user-secrets set "EmailSettings:Email" "YOUR_SENDER_ADDRESS"
dotnet user-secrets set "EmailSettings:Password" "YOUR_SMTP_OR_APP_PASSWORD"
dotnet user-secrets set "Otp:SigningKey" "YOUR_RANDOM_SECRET_AT_LEAST_32_BYTES"
dotnet user-secrets set "Otp:CodeLifetimeMinutes" "10"
dotnet user-secrets set "Otp:MaximumAttempts" "5"
dotnet user-secrets set "Otp:ResendCooldownSeconds" "60"
```

For Gmail, use an app password when required by the account; do not use your normal account password. For another mail provider, use its SMTP host, port, and credentials. Keep all credentials and signing keys out of source control. For deployment, set `EmailSettings__Host`, `EmailSettings__Port`, `EmailSettings__Email`, `EmailSettings__Password`, and `Otp__SigningKey` in the hosting platform's secret store.

## Supabase Auth configuration

Configure the actual project API URL (for example, `https://<project-ref>.supabase.co`), `Supabase:AnonKey`, and server-only `Supabase:ServiceRoleKey`. Do not use the Supabase dashboard URL for `Supabase:Url`. Keep the service-role key only in User Secrets or deployment secrets; it is used to check the Auth user list and create email-confirmed users after OTP verification.

Deployment environment variable names use double underscores:

```text
Supabase__Url
Supabase__AnonKey
Supabase__ServiceRoleKey
```

Password login requires email/password sign-in to be enabled for the Supabase project. Account registration checks use the Supabase Auth admin user list, not the presence of a Microsoft 365 mailbox.

### Manager/supervisor department access

Registration collects a department and stores it as user-provided Supabase Auth `user_metadata.department`. After sign-in, employee, manager, and supervisor forms use this profile department as a locked, server-enforced value; a draft's stored department cannot override it. If a legacy profile has no valid registration department, a valid trusted `app_metadata.department` is used as a fallback. Employee Forms access remains separately limited to the department assigned in trusted Supabase Auth `app_metadata.department`. The self-reported profile value does not grant access to other employees' responses and must not be treated as trusted for authorization.

Employee Forms access is limited to the department assigned to the manager or supervisor's Supabase Auth `app_metadata.department`. Set this value through a trusted administrator process (Supabase Auth user management or the Auth Admin API) to an exact department name from `ValidationFormViewModel.DepartmentRoles`, for example `Information Technology`. Do not copy a self-reported `user_metadata.department` value into `app_metadata` without verifying the assignment. After assigning or changing it, have the account sign out and back in so the application refreshes its department claim. Accounts without a valid assignment cannot read employee responses.

The server uses `Supabase:ServiceRoleKey` to query employee submissions filtered by the assigned department. The key must remain in server-side secrets and must never be sent to a browser.

## Password recovery

Password recovery uses an OTP sent by the application through the configured SMTP account; users do not need to open a password-reset email link. The send endpoint gives the same response whether or not the email belongs to an account. Configure SMTP credentials and `Otp:SigningKey` in User Secrets or deployment secrets.

Recovery codes are six digits, expire after 10 minutes by default, allow five attempts, and have a 60-second per-email resend cooldown. These values can be changed with `Otp:CodeLifetimeMinutes` (5–10), `Otp:MaximumAttempts` (1–10), and `Otp:ResendCooldownSeconds` (30–3600). All recovery requests and verification attempts are also rate-limited by client IP.

After a correct code, the application obtains a Supabase recovery access token server-side and keeps it in a short-lived, one-use server-side grant. The browser receives only an `HttpOnly`, `SameSite=Strict` cookie containing an opaque grant; the Supabase token is never placed in a URL or sent to client-side JavaScript. The Supabase service-role key remains server-side.

OTP and grant state currently use in-memory cache, so the application should run as a single instance. Before scaling to multiple instances, move OTP state and rate-limit storage to shared distributed services with atomic attempt and one-time-consumption operations. SMTP provider sending quotas still apply.

## Verification-code controls and deployment

Codes are six-digit cryptographically random values, stored only as HMACs, expire after 10 minutes, are single-use, and allow five attempts. A 60-second per-email resend cooldown and a five-request-per-minute per-IP limit are applied. OTP state uses in-memory cache and is intended for a single application instance; use shared distributed cache and shared rate-limit storage before scaling out.
