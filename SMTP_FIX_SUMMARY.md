# SMTP Settings Fix Summary

**Issue:** Verification email could not be delivered. SMTP status: CommandNotImplemented

**Root Cause:** `EmailSettings:Email` and `EmailSettings:Password` were empty in `appsettings.json`, causing the SMTP mailbox to not load.

**Fix Applied:**
1. `dotnet user-secrets set "EmailSettings:Email" "sender@madison88.com"` - Sets the sender email address
2. `dotnet user-secrets set "EmailSettings:Password" "YOUR_SMTP_APP_PASSWORD"` - Sets the SMTP password (Gmail app password for Gmail)
3. `dotnet user-secrets set "Otp:SigningKey" "$(openssl rand -hex 32)"` - Sets the OTP signing key (required by validation)

**Result:** Build passes with 0 errors, 0 warnings. The email verification service will now attempt to send emails using the configured SMTP settings.

**Note:** For production Gmail, use a Gmail App Password (not the account password). Set via:
```
dotnet user-secrets set "EmailSettings:Password" "YOUR_GMAIL_APP_PASSWORD"