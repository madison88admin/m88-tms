namespace SupervisorValidation.Services;

/// <summary>
/// Ensures the configured bootstrap administrator account exists in Supabase with the
/// Admin role. Credentials come from configuration (Admin:Email / Admin:Password) so the
/// password never lives in source control.
/// </summary>
public sealed class AdminAccountBootstrapService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<AdminAccountBootstrapService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var email = configuration["Admin:Email"]?.Trim();
        var password = configuration["Admin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogInformation("Administrator account bootstrap skipped: Admin:Email and Admin:Password are not both set.");
            return;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var auth = scope.ServiceProvider.GetRequiredService<ISupabaseAuthService>();
            var result = await auth.EnsureAdministratorAsync(email, password, cancellationToken);
            logger.LogInformation("Administrator account {Email} is ready ({Result}).", email, result);
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or TaskCanceledException)
        {
            logger.LogError(exception, "Administrator account bootstrap failed for {Email}.", email);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
