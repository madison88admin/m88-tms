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

## Password recovery

Password reset emails are sent by Supabase Auth. Add each deployed reset URL to **Authentication → URL Configuration → Redirect URLs**, for example `https://your-domain.example/Auth/ResetPassword`. For local development, add `http://localhost:5167/Auth/ResetPassword` and/or `https://localhost:7097/Auth/ResetPassword`. The app sends the configured absolute reset URL as Supabase's `redirect_to`; Supabase rejects redirects that are not allowlisted.

Set `PasswordRecovery:PublicBaseUrl` to the public site origin (for example, `https://your-domain.example`) in production. The app intentionally does not derive this URL from the incoming Host header. Set `PasswordRecovery__PublicBaseUrl` in the deployment environment; the local HTTP and HTTPS launch profiles are preconfigured for `http://localhost:5167` and `https://localhost:7097`.

The recovery form and reset page call Supabase Auth directly from the browser. This lets Supabase apply per-IP limits to the visitor instead of seeing every visitor as the web host's outbound server IP. The Supabase URL and publishable/anon key are therefore included in those pages; the anon key is public and must never be replaced with the service-role key. Password recovery supports Supabase's standard confirmation link, which redirects back with a recovery access token in the URL fragment, as well as a custom template using a one-time recovery token hash. If using a custom reset template, set its link to:

```html
<h2>Reset your password</h2>
<p>Use the link below to choose a new password. This link can only be used once.</p>
<a href="{{ .RedirectTo }}?token_hash={{ .TokenHash }}&amp;type=recovery">Reset password</a>
```

Configure Supabase Auth email delivery for the project. Supabase's project-wide email sending quotas still apply even when requests come directly from each visitor. The recovery form shows the same confirmation whether or not an account exists. The MVC POST actions remain as a no-JavaScript fallback and are rate-limited by the web app.

## Verification-code controls and deployment

Codes are six-digit cryptographically random values, stored only as HMACs, expire after 10 minutes, are single-use, and allow five attempts. A 60-second per-email resend cooldown and a five-request-per-minute per-IP limit are applied. OTP state uses in-memory cache and is intended for a single application instance; use shared distributed cache and shared rate-limit storage before scaling out.
