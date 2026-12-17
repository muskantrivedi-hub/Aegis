
using Aegis.Api.Services.Monitoring;

namespace Aegis.Api.Services;

/// <summary>
/// Drives the simulated monitoring engine. It only does work while the
/// engine is Running (controlled through api/monitoring/start|pause|resume|stop).
/// </summary>
public class ServerMonitoringBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ServerMonitoringBackgroundService> _logger;
    private readonly MonitoringState _state;

    public ServerMonitoringBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<ServerMonitoringBackgroundService> logger,
        MonitoringState state)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _state = state;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Aegis simulated monitoring host ready (state: {State}, interval: {Interval}s).",
            _state.State, _state.Interval.TotalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_state.Interval, stoppingToken);

                if (_state.State != MonitoringRunState.Running) continue;

                using var scope = _scopeFactory.CreateScope();
                var engine = scope.ServiceProvider.GetRequiredService<MonitoringEngine>();
                int created = await engine.RunCycleAsync();

                _logger.LogInformation("Monitoring cycle completed. New incidents: {Count}", created);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred during Aegis monitoring.");
            }
        }

        _logger.LogInformation("Aegis background server monitoring stopped.");
    }
}
