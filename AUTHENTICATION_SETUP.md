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

Registration collects a department and stores it as user-provided Supabase Auth `user_metadata.department`. After sign-in, the selected department pre-fills blank employee and manager/supervisor forms; an existing draft's department is preserved. This profile value does not grant department access and must not be treated as trusted.

Employee Forms access is limited to the department assigned to the manager or supervisor's Supabase Auth `app_metadata.department`. Set this value through a trusted administrator process (Supabase Auth user management or the Auth Admin API) to an exact department name from `ValidationFormViewModel.DepartmentRoles`, for example `Information Technology`. Do not copy a self-reported `user_metadata.department` value into `app_metadata` without verifying the assignment. After assigning or changing it, have the account sign out and back in so the application refreshes its department claim. Accounts without a valid assignment cannot read employee responses.

The server uses `Supabase:ServiceRoleKey` to query employee submissions filtered by the assigned department. The key must remain in server-side secrets and must never be sent to a browser.

## Password recovery

In Supabase, set **Authentication → URL Configuration → Site URL** to `https://madison88-tms.runasp.net` and add `https://madison88-tms.runasp.net/Auth/ResetPassword` to **Redirect URLs**. For local development, also add `http://localhost:5167/Auth/ResetPassword` and/or `https://localhost:7097/Auth/ResetPassword`. The app explicitly passes the configured absolute reset URL when generating the Supabase action link; Supabase rejects redirects that are not allowlisted, and falls back to Site URL for some errors.

The production default `PasswordRecovery:PublicBaseUrl` is `https://madison88-tms.runasp.net`. If the public domain changes, set `PasswordRecovery__PublicBaseUrl` to its HTTPS origin in the deployment environment. The app intentionally does not derive this URL from the incoming Host header. As a safeguard, production replaces a localhost/loopback setting with the deployed Madison88 URL. The local HTTP and HTTPS launch profiles continue to use `http://localhost:5167` and `https://localhost:7097` in development.

The recovery request is handled by the application: it uses the server-only Supabase service-role key to generate a single-use recovery link, passing the deployed reset URL as `redirect_to` in the request body, then delivers that link through the application's configured `EmailSettings` SMTP account. The service-role key remains server-side and must never be included in a page or browser request. The reset page uses the public Supabase URL and anon/publishable key to verify the recovery token and update the password. The request action is limited to five requests per client IP per minute. SMTP provider sending quotas still apply; the Supabase built-in email quota does not apply to these messages because Supabase Auth does not deliver them.

Password recovery supports Supabase's generated action link, which redirects back with a recovery access token in the URL fragment, as well as a custom template using a one-time recovery token hash. If using a custom reset template, set its link to:

```html
<h2>Reset your password</h2>
<p>Use the link below to choose a new password. This link can only be used once.</p>
<a href="{{ .RedirectTo }}?token_hash={{ .TokenHash }}&amp;type=recovery">Reset password</a>
```

The recovery form shows the same confirmation whether or not an account exists. Ensure SMTP credentials are configured in the hosting environment (for example, `EmailSettings__Host`, `EmailSettings__Port`, `EmailSettings__Email`, and `EmailSettings__Password`).

## Verification-code controls and deployment

Codes are six-digit cryptographically random values, stored only as HMACs, expire after 10 minutes, are single-use, and allow five attempts. A 60-second per-email resend cooldown and a five-request-per-minute per-IP limit are applied. OTP state uses in-memory cache and is intended for a single application instance; use shared distributed cache and shared rate-limit storage before scaling out.
