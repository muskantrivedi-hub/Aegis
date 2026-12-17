namespace Aegis.Api.Services.Monitoring;

/// <summary>Runs one monitoring cycle and triggers scenarios. Scoped; uses the singleton MonitoringState.</summary>
public class MonitoringEngine
{
    private static readonly SemaphoreSlim CycleLock = new(1, 1);

    private readonly ServerMonitoringService _monitoring;
    private readonly ServerIncidentDetectionService _detection;
    private readonly MonitoringState _state;

    public MonitoringEngine(
        ServerMonitoringService monitoring,
        ServerIncidentDetectionService detection,
        MonitoringState state)
    {
        _monitoring = monitoring;
        _detection = detection;
        _state = state;
    }

    /// <summary>Simulate metrics, detect threshold breaches and persist new incidents.</summary>
    public async Task<int> RunCycleAsync()
    {
        await CycleLock.WaitAsync();
        try
        {
            await _monitoring.SimulateCycleAsync();
            var created = await _detection.DetectIncidentsAsync("Monitoring", null);
            _state.RecordCycle(created.Count);
            foreach (var incident in created)
                _state.AddEvent($"Incident INC-{incident.Id:000} created: {incident.Title} [{incident.Severity}].");
            return created.Count;
        }
        finally
        {
            CycleLock.Release();
        }
    }

    public async Task<object?> TriggerScenarioAsync(string key)
    {
        var definition = ScenarioCatalog.Find(key);
        if (definition == null) return null;

        await CycleLock.WaitAsync();
        try
        {
            var servers = await _monitoring.EnsureServersAsync();
            var target = servers.FirstOrDefault(s => s.Role == definition.TargetRole);
            if (target == null) return null;

            _state.SetScenario(target.ServerName, new ActiveScenario
            {
                Key = definition.Key,
                Name = definition.Name,
                ServerRole = definition.TargetRole,
                Effect = definition.Effect,
                RemainingCycles = definition.DurationCycles
            });

            // Apply the evidence immediately and detect in the same request,
            // so the scenario works even when continuous monitoring is stopped.
            var server = await _monitoring.ApplyScenarioAsync(target.ServerName, definition.Effect);
            var created = await _detection.DetectIncidentsAsync("Scenario", definition.Name);
            _state.RecordCycle(created.Count);
            _state.AddEvent($"Scenario '{definition.Name}' triggered on {target.ServerName}; {created.Count} new incident(s).");
            foreach (var incident in created)
                _state.AddEvent($"Incident INC-{incident.Id:000} created: {incident.Title} [{incident.Severity}].");

            return new
            {
                scenario = definition,
                server,
                conditions = server == null ? new List<DetectedCondition>() : MonitoringThresholds.Evaluate(server),
                createdIncidents = created,
                duplicatesSuppressed = created.Count == 0,
                message = created.Count > 0
                    ? $"{definition.Name} simulated on {target.ServerName}: {created.Count} incident(s) created."
                    : $"{definition.Name} simulated on {target.ServerName}: conditions already tracked by open incidents (duplicates prevented)."
            };
        }
        finally
        {
            CycleLock.Release();
        }
    }

    public async Task ResetAsync()
    {
        await CycleLock.WaitAsync();
        try
        {
            _state.ClearAllScenarios();
            await _monitoring.ResetToBaselineAsync();
            _state.AddEvent("All scenarios cleared; servers returned to baseline.");
        }
        finally
        {
            CycleLock.Release();
        }
    }
}
