
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aegis.Api.Services;

public class ServerMonitoringBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ServerMonitoringBackgroundService> _logger;

    public ServerMonitoringBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<ServerMonitoringBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Aegis background server monitoring started.");

        using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(30));

        // Run the first monitoring cycle immediately.
        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();

                var monitoringService =
                    scope.ServiceProvider
                        .GetRequiredService<ServerMonitoringService>();

                var detectionService =
                    scope.ServiceProvider
                        .GetRequiredService<ServerIncidentDetectionService>();

                // Generate simulated server readings.
                await monitoringService.GenerateServerMetrics();

                // Detect and save new incidents.
                var incidents =
                    await detectionService.DetectIncidents();

                _logger.LogInformation(
                    "Monitoring cycle completed. New incidents: {Count}",
                    incidents.Count);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "An error occurred during Aegis monitoring.");
            }

        } while (await timer.WaitForNextTickAsync(stoppingToken));

        _logger.LogInformation(
            "Aegis background server monitoring stopped.");
    }
}
