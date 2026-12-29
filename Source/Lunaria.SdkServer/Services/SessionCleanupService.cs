namespace Lunaria.SdkServer.Services;

public sealed class SessionCleanupService(
    SessionStore sessions,
    ILogger<SessionCleanupService> logger,
    TimeProvider? timeProvider = null
) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(300);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider ?? TimeProvider.System);

        while (true)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
                    return;
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                var removed = sessions.RemoveExpired();

                if (removed > 0)
                    logger.LogDebug("expired {Count} SDK sessions", removed);
            }
            catch (Exception ex)
            {
                // An exception that leaves ExecuteAsync stops the whole server.
                logger.LogWarning(ex, "could not remove expired SDK sessions, trying again in {Interval}", Interval);
            }
        }
    }
}
