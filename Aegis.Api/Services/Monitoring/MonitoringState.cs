using System.Collections.Concurrent;

namespace Aegis.Api.Services.Monitoring;

public enum MonitoringRunState
{
    Stopped,
    Running,
    Paused
}

/// <summary>Metric overrides a scenario applies to one server while it is active.</summary>
public class ScenarioEffect
{
    public double? Cpu { get; init; }
    public double? Memory { get; init; }
    public double? Disk { get; init; }
    public double? LatencyMs { get; init; }
    public double? PacketLoss { get; init; }
    public double? ResponseTimeMs { get; init; }
    public double? Availability { get; init; }
    public bool? Online { get; init; }
}

public class ActiveScenario
{
    public string Key { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string ServerRole { get; init; } = string.Empty;
    public ScenarioEffect Effect { get; init; } = new();
    public int RemainingCycles { get; set; }
    public DateTime StartedAt { get; init; } = DateTime.UtcNow;
    public bool IsNaturalDrift { get; init; }
}

public record MetricSample(
    DateTime Timestamp,
    double Cpu,
    double Memory,
    double Disk,
    double LatencyMs,
    double PacketLoss,
    double ResponseTimeMs,
    double Availability,
    bool Online);

/// <summary>
/// In-memory state for the simulated monitoring engine (singleton).
/// Metric history is intentionally kept in memory only, so the database
/// does not grow with telemetry samples.
/// </summary>
public class MonitoringState
{
    private const int MaxSamplesPerServer = 120;
    private readonly object _lock = new();
    private readonly ConcurrentDictionary<string, List<MetricSample>> _history = new();
    private readonly ConcurrentDictionary<string, ActiveScenario> _scenarios = new();
    private readonly List<string> _events = new();

    public MonitoringRunState State { get; private set; } = MonitoringRunState.Stopped;
    public DateTime? StartedAt { get; private set; }
    public DateTime? LastCycleAt { get; private set; }
    public long CycleCount { get; private set; }
    public int IncidentsCreated { get; private set; }
    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(10);
    public double NaturalAnomalyChance { get; set; } = 0.03;

    public void Start()
    {
        lock (_lock)
        {
            if (State == MonitoringRunState.Stopped) StartedAt = DateTime.UtcNow;
            State = MonitoringRunState.Running;
            AddEvent("Monitoring started.");
        }
    }

    public void Pause()
    {
        lock (_lock)
        {
            if (State != MonitoringRunState.Running) return;
            State = MonitoringRunState.Paused;
            AddEvent("Monitoring paused.");
        }
    }

    public void Resume()
    {
        lock (_lock)
        {
            if (State != MonitoringRunState.Paused) return;
            State = MonitoringRunState.Running;
            AddEvent("Monitoring resumed.");
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            State = MonitoringRunState.Stopped;
            StartedAt = null;
            AddEvent("Monitoring stopped.");
        }
    }

    public void RecordCycle(int newIncidents)
    {
        lock (_lock)
        {
            LastCycleAt = DateTime.UtcNow;
            CycleCount++;
            IncidentsCreated += newIncidents;
        }
    }

    public void AddSample(string serverName, MetricSample sample)
    {
        var list = _history.GetOrAdd(serverName, _ => new List<MetricSample>());
        lock (list)
        {
            list.Add(sample);
            if (list.Count > MaxSamplesPerServer) list.RemoveAt(0);
        }
    }

    public List<MetricSample> GetHistory(string serverName)
    {
        if (!_history.TryGetValue(serverName, out var list)) return new List<MetricSample>();
        lock (list) return list.ToList();
    }

    public Dictionary<string, List<MetricSample>> GetAllHistory() =>
        _history.Keys.ToDictionary(k => k, GetHistory);

    public void SetScenario(string serverName, ActiveScenario scenario) =>
        _scenarios[serverName] = scenario;

    public ActiveScenario? GetScenario(string serverName) =>
        _scenarios.TryGetValue(serverName, out var s) ? s : null;

    public void ClearScenario(string serverName) => _scenarios.TryRemove(serverName, out _);

    public void ClearAllScenarios() => _scenarios.Clear();

    public Dictionary<string, ActiveScenario> ActiveScenarios() =>
        _scenarios.ToDictionary(kv => kv.Key, kv => kv.Value);

    public void AddEvent(string message)
    {
        lock (_events)
        {
            _events.Add($"{DateTime.UtcNow:O}|{message}");
            if (_events.Count > 50) _events.RemoveAt(0);
        }
    }

    public List<object> RecentEvents()
    {
        lock (_events)
        {
            return _events
                .Select(e =>
                {
                    var parts = e.Split('|', 2);
                    return (object)new { timestamp = parts[0], message = parts[1] };
                })
                .Reverse()
                .ToList();
        }
    }
}
