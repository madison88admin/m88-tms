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

## Verification-code controls and deployment

Codes are six-digit cryptographically random values, stored only as HMACs, expire after 10 minutes, are single-use, and allow five attempts. A 60-second per-email resend cooldown and a five-request-per-minute per-IP limit are applied. OTP state uses in-memory cache and is intended for a single application instance; use shared distributed cache and shared rate-limit storage before scaling out.
