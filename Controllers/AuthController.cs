using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SupervisorValidation.Models;
using SupervisorValidation.Services;

namespace SupervisorValidation.Controllers;

[AllowAnonymous]
public sealed class AuthController(
    ISupabaseAuthService auth,
    IEmailVerificationService emailVerification,
    IOptions<PasswordRecoveryOptions> passwordRecoveryOptions,
    IOptions<SupabaseOptions> supabaseOptions,
    IWebHostEnvironment environment,
    ILogger<AuthController> logger) : Controller
{
    private const string ProductionPasswordRecoveryBaseUrl = "https://madison88-tms.runasp.net";
    private const string PasswordResetPath = "/Auth/ResetPassword";
    private readonly PasswordRecoveryOptions _passwordRecovery = passwordRecoveryOptions.Value;
    private readonly SupabaseOptions _supabase = supabaseOptions.Value;

    [HttpGet]
    public IActionResult Landing() => View(new LoginViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("form-actions")]
    public async Task<IActionResult> Landing(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);

        bool accountExists;
        try
        {
            accountExists = await auth.AccountExistsAsync(model.Email, cancellationToken);
        }
        catch (SupabaseAuthException exception)
        {
            logger.LogWarning("Supabase account lookup failed with HTTP status {StatusCode}.", exception.StatusCode);
            ModelState.AddModelError(string.Empty, "Could not connect to the authentication service. Please try again.");
            return View(model);
        }
        catch (HttpRequestException)
        {
            logger.LogWarning("Login account lookup could not reach Supabase.");
            ModelState.AddModelError(string.Empty, "Could not connect to the authentication service. Please try again.");
            return View(model);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError("Login account lookup configuration is incomplete or invalid: {ConfigurationError}", exception.Message);
            ModelState.AddModelError(string.Empty, "Login is temporarily unavailable. Please try again later.");
            return View(model);
        }

        if (!accountExists)
        {
            ModelState.AddModelError(string.Empty, "Account not registered in this form yet");
            return View(model);
        }

        try
        {
            var session = await auth.SignInWithPasswordAsync(model.Email, model.Password, cancellationToken);
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, session.UserId.ToString()),
                new(ClaimTypes.Email, session.Email),
                new("supabase_access_token", session.AccessToken),
                new("account_type", session.AccountType)
            };
            if (!string.IsNullOrWhiteSpace(session.Department))
                claims.Add(new Claim("department", session.Department));
            if (!string.IsNullOrWhiteSpace(session.ProfileDepartment))
                claims.Add(new Claim("profile_department", session.ProfileDepartment));
            await HttpContext.SignInAsync("SupervisorCookie", new ClaimsPrincipal(new ClaimsIdentity(claims, "SupervisorCookie")));
            return session.AccountType == "Employee"
                ? RedirectToAction("Employee", "Home")
                : RedirectToAction("Index", "Home");
        }
        catch (SupabaseAuthException exception) when (exception.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Unauthorized)
        {
            ModelState.AddModelError(string.Empty, "The email or password is incorrect.");
            return View(model);
        }
        catch (SupabaseAuthException exception)
        {
            logger.LogWarning("Supabase rejected login with HTTP status {StatusCode}.", exception.StatusCode);
            ModelState.AddModelError(string.Empty, "Could not connect to the authentication service. Please try again.");
            return View(model);
        }
        catch (HttpRequestException)
        {
            logger.LogWarning("Login request could not be completed by the Supabase authentication service.");
            ModelState.AddModelError(string.Empty, "Could not connect to the authentication service. Please try again.");
            return View(model);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError("Login configuration is incomplete or invalid: {ConfigurationError}", exception.Message);
            ModelState.AddModelError(string.Empty, "Login is temporarily unavailable. Please try again later.");
            return View(model);
        }
    }

    [HttpGet]
    public IActionResult ForgotPassword()
    {
        return View(new ForgotPasswordViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("password-recovery-request")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);

        try
        {
            await SendPasswordResetEmailAsync(model.Email, cancellationToken);
            TempData["PasswordResetNotice"] = "If an account exists for that email, a password reset link will be sent shortly.";
            return RedirectToAction(nameof(ForgotPassword));
        }
        catch (SupabaseAuthException exception)
        {
            logger.LogWarning("Supabase password recovery request failed with HTTP status {StatusCode}.", exception.StatusCode);
            ModelState.AddModelError(string.Empty, "Password recovery is temporarily unavailable. Please try again later.");
            return View(model);
        }
        catch (EmailDeliveryException exception)
        {
            logger.LogError(exception, "SMTP delivery of a password recovery email failed.");
            ModelState.AddModelError(string.Empty, "Password recovery is temporarily unavailable. Please try again later.");
            return View(model);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Password recovery request could not reach Supabase.");
            ModelState.AddModelError(string.Empty, "Password recovery is temporarily unavailable. Please try again later.");
            return View(model);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError("Password recovery configuration is incomplete or invalid: {ConfigurationError}", exception.Message);
            ModelState.AddModelError(string.Empty, "Password recovery is temporarily unavailable. Please try again later.");
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("password-recovery-request")]
    public async Task<IActionResult> RequestPasswordReset([FromForm] ForgotPasswordViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "Enter a valid email address." });

        try
        {
            await SendPasswordResetEmailAsync(model.Email, cancellationToken);
            return Ok(new { message = "If an account exists for that email, a password reset link will be sent shortly." });
        }
        catch (SupabaseAuthException exception)
        {
            logger.LogWarning("Supabase recovery-link generation failed with HTTP status {StatusCode}.", exception.StatusCode);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Password recovery is temporarily unavailable. Please try again later."
            });
        }
        catch (EmailDeliveryException exception)
        {
            logger.LogError(exception, "SMTP delivery of a password recovery email failed.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Password recovery is temporarily unavailable. Please try again later."
            });
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Password recovery request could not reach Supabase.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Password recovery is temporarily unavailable. Please try again later."
            });
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError("Password recovery configuration is incomplete or invalid: {ConfigurationError}", exception.Message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Password recovery is temporarily unavailable. Please try again later."
            });
        }
    }

    [HttpGet]
    public IActionResult ResetPassword([FromQuery(Name = "token_hash")] string? tokenHash, [FromQuery] string? type)
    {
        SetPasswordResetSecurityHeaders();
        SetPasswordRecoveryClientSettings();
        var linkIsValid = type == "recovery" && !string.IsNullOrWhiteSpace(tokenHash) && tokenHash.Length <= 2048;
        ViewData["ResetLinkValid"] = linkIsValid;
        ViewData["CanResolveRecoveryFromFragment"] = !linkIsValid;
        if (!linkIsValid)
            ViewData["ResetLinkMessage"] = "This password reset link is invalid, expired, or already used. Request a new link to continue.";
        return View(new ResetPasswordViewModel { TokenHash = linkIsValid ? tokenHash! : string.Empty });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("password-reset")]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model, CancellationToken cancellationToken)
    {
        SetPasswordResetSecurityHeaders();
        SetPasswordRecoveryClientSettings();
        var hasTokenHash = !string.IsNullOrWhiteSpace(model.TokenHash) && model.TokenHash.Length <= 2048;
        var hasAccessToken = !string.IsNullOrWhiteSpace(model.RecoveryAccessToken) && model.RecoveryAccessToken.Length <= 4096;
        var linkIsValid = hasTokenHash ^ hasAccessToken;
        ViewData["ResetLinkValid"] = linkIsValid;
        if (!linkIsValid)
            ViewData["ResetLinkMessage"] = "This password reset link is invalid, expired, or already used. Request a new link to continue.";

        if (!ModelState.IsValid) return View(model);

        try
        {
            if (hasTokenHash)
                await auth.ResetPasswordAsync(model.TokenHash, model.Password, cancellationToken);
            else
                await auth.ResetPasswordWithAccessTokenAsync(model.RecoveryAccessToken, model.Password, cancellationToken);
            TempData["AuthSuccess"] = "Your password has been changed. You can now log in.";
            return RedirectToAction(nameof(Landing));
        }
        catch (SupabaseRecoveryTokenException exception)
        {
            logger.LogInformation("Supabase rejected a password reset token with HTTP status {StatusCode}.", exception.StatusCode);
            ViewData["ResetLinkValid"] = false;
            ViewData["CanResolveRecoveryFromFragment"] = false;
            ViewData["ResetLinkMessage"] = "This password reset link is invalid, expired, or already used. Request a new link to continue.";
            return View(model);
        }
        catch (SupabasePasswordVerificationException exception)
        {
            logger.LogWarning(exception, "Supabase accepted a password update, but sign-in with the new password could not be verified.");
            ViewData["ResetLinkValid"] = false;
            ViewData["CanResolveRecoveryFromFragment"] = false;
            ViewData["ResetLinkMessage"] = "Supabase accepted the password update, but we could not verify the new password. Try signing in with it; if it still does not work, request a new reset link.";
            return View(model);
        }
        catch (SupabaseAuthException exception)
        {
            logger.LogWarning("Supabase password update failed with HTTP status {StatusCode}.", exception.StatusCode);
            ViewData["ResetLinkValid"] = false;
            ViewData["CanResolveRecoveryFromFragment"] = false;
            ViewData["ResetLinkMessage"] = "The password could not be changed right now. Request a new reset link and try again.";
            return View(model);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Password reset request could not reach Supabase.");
            ViewData["ResetLinkValid"] = false;
            ViewData["CanResolveRecoveryFromFragment"] = false;
            ViewData["ResetLinkMessage"] = "The password could not be changed right now. Request a new reset link and try again.";
            return View(model);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError("Password reset configuration is incomplete or invalid: {ConfigurationError}", exception.Message);
            ViewData["ResetLinkValid"] = false;
            ViewData["CanResolveRecoveryFromFragment"] = false;
            ViewData["ResetLinkMessage"] = "Password recovery is temporarily unavailable. Request a new reset link and try again later.";
            return View(model);
        }
    }

    [HttpGet]
    public IActionResult Register() => View(new RegistrationViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("otp")]
    public async Task<IActionResult> CheckRegistrationEmail([FromForm] RegistrationCodeRequest model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "Enter a valid email address." });

        try
        {
            var exists = await auth.AccountExistsAsync(model.Email, cancellationToken);
            return Ok(new
            {
                exists,
                message = exists ? "An account with this email is already registered." : string.Empty
            });
        }
        catch (SupabaseAuthException exception)
        {
            logger.LogWarning("Registration email lookup failed with HTTP status {StatusCode}.", exception.StatusCode);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Could not check this email right now. Please try again." });
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Could not check this email right now. Please try again." });
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError("Registration email lookup configuration is incomplete or invalid: {ConfigurationError}", exception.Message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Email validation is temporarily unavailable." });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("otp")]
    public async Task<IActionResult> SendRegistrationCode([FromForm] RegistrationCodeRequest model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "Enter a valid email address before requesting a code." });

        try
        {
            if (await auth.AccountExistsAsync(model.Email, cancellationToken))
                return Conflict(new { message = "An account with this email is already registered." });

            await emailVerification.SendCodeAsync(model.Email, cancellationToken);
            return Ok(new { message = "A verification code has been sent to your email address.", retryAfterSeconds = 60 });
        }
        catch (OtpRateLimitException exception)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new
            {
                message = exception.Message,
                retryAfterSeconds = exception.RetryAfterSeconds
            });
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = exception.Message });
        }
        catch (EmailDeliveryException exception)
        {
            logger.LogError(exception, "SMTP delivery of a registration verification code failed.");
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                message = exception.Message,
                smtpStatus = exception.SmtpStatusCode.ToString()
            });
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { message = "The verification email could not be delivered. Please try again later." });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("form-actions")]
    public async Task<IActionResult> Register(RegistrationViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);

        try
        {
            if (await auth.AccountExistsAsync(model.Email, cancellationToken))
            {
                ModelState.AddModelError(nameof(model.Email), "An account with this email is already registered.");
                return View(model);
            }

            var result = await emailVerification.VerifyCodeAsync(model.Email, model.Code, cancellationToken);
            if (result != OtpVerificationResult.Verified)
            {
                var message = result switch
                {
                    OtpVerificationResult.AttemptsExceeded => "Too many incorrect attempts. Request a new verification code.",
                    OtpVerificationResult.NotFoundOrExpired => "The verification code is missing or expired. Request a new code.",
                    _ => "The verification code is incorrect. Check the code and try again."
                };
                ModelState.AddModelError(nameof(model.Code), message);
                return View(model);
            }

            await auth.CreateAccountAsync(model.Email, model.Password, model.Role, model.Department, cancellationToken);
            TempData["AuthSuccess"] = "Your account has been created. You can now log in.";
            return RedirectToAction(nameof(Landing));
        }
        catch (SupabaseAuthException exception)
        {
            ModelState.AddModelError(string.Empty, $"The account could not be created: {exception.Message}");
            return View(model);
        }
        catch (HttpRequestException)
        {
            ModelState.AddModelError(string.Empty, "Could not connect to the account service. Request a new code and try again.");
            return View(model);
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("form-actions")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync("SupervisorCookie");
        return RedirectToAction(nameof(Landing));
    }

    private void SetPasswordResetSecurityHeaders()
    {
        Response.Headers["Cache-Control"] = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
    }

    private async Task SendPasswordResetEmailAsync(string email, CancellationToken cancellationToken)
    {
        if (!await auth.AccountExistsAsync(email, cancellationToken))
            return;

        var redirectUrl = GetPasswordResetUrl();
        var resetLink = await auth.GeneratePasswordRecoveryLinkAsync(email, redirectUrl, cancellationToken);
        await emailVerification.SendPasswordResetLinkAsync(email, resetLink, cancellationToken);
    }

    private void SetPasswordRecoveryClientSettings()
    {
        ViewData["SupabaseUrl"] = _supabase.Url;
        ViewData["SupabaseAnonKey"] = _supabase.AnonKey;
        try
        {
            ViewData["PasswordRecoveryRedirectUrl"] = GetPasswordResetUrl();
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError("Password recovery configuration is incomplete or invalid: {ConfigurationError}", exception.Message);
            ViewData["PasswordRecoveryRedirectUrl"] = string.Empty;
        }
    }

    private string GetPasswordResetUrl()
    {
        var publicBaseUrl = _passwordRecovery.PublicBaseUrl;
        if (!environment.IsDevelopment()
            && Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var configuredUri)
            && configuredUri.IsLoopback)
        {
            logger.LogWarning(
                "PasswordRecovery:PublicBaseUrl points to localhost in production. Using the deployed Madison88 URL instead.");
            publicBaseUrl = ProductionPasswordRecoveryBaseUrl;
        }

        if (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var baseUri)
            || string.IsNullOrWhiteSpace(baseUri.Host)
            || (baseUri.Scheme != Uri.UriSchemeHttps
                && !(environment.IsDevelopment() && baseUri.Scheme == Uri.UriSchemeHttp))
            || !string.IsNullOrEmpty(baseUri.UserInfo)
            || !string.IsNullOrEmpty(baseUri.Query)
            || !string.IsNullOrEmpty(baseUri.Fragment))
        {
            throw new InvalidOperationException(
                "PasswordRecovery:PublicBaseUrl must be an absolute HTTPS URL without query or fragment; HTTP is allowed only in development.");
        }

        var resetPath = baseUri.AbsolutePath.TrimEnd('/');
        while (resetPath.EndsWith(PasswordResetPath, StringComparison.OrdinalIgnoreCase)
            && resetPath[..^PasswordResetPath.Length].EndsWith(PasswordResetPath, StringComparison.OrdinalIgnoreCase))
        {
            resetPath = resetPath[..^PasswordResetPath.Length];
        }

        if (!resetPath.EndsWith(PasswordResetPath, StringComparison.OrdinalIgnoreCase))
            resetPath += PasswordResetPath;

        var resetUri = new UriBuilder(baseUri) { Path = resetPath };
        return resetUri.Uri.AbsoluteUri;
    }
}

public sealed class RegistrationCodeRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.EmailAddress]
    [System.ComponentModel.DataAnnotations.StringLength(254)]
    public string Email { get; set; } = string.Empty;
}
