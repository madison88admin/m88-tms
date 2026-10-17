using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SupervisorValidation.Models;
using SupervisorValidation.Services;

namespace SupervisorValidation.Controllers;

[AllowAnonymous]
public sealed class AuthController(
    ISupabaseAuthService auth,
    IEmailVerificationService emailVerification,
    ILogger<AuthController> logger) : Controller
{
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

            await auth.CreateAccountAsync(model.Email, model.Password, model.Role, cancellationToken);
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
}

public sealed class RegistrationCodeRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.EmailAddress]
    [System.ComponentModel.DataAnnotations.StringLength(254)]
    public string Email { get; set; } = string.Empty;
}
