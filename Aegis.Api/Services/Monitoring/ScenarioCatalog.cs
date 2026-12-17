namespace Aegis.Api.Services.Monitoring;

public record ScenarioDefinition(
    string Key,
    string Name,
    string Description,
    string TargetRole,
    string ExpectedConditions,
    ScenarioEffect Effect,
    int DurationCycles = 12);

/// <summary>Repeatable failure scenarios for the simulator.</summary>
public static class ScenarioCatalog
{
    public static readonly IReadOnlyList<ScenarioDefinition> All = new List<ScenarioDefinition>
    {
        new("payment-outage", "Payment outage",
            "Payment service degrades: availability drops and transaction responses time out.",
            "PAYMENT", "Availability critical, response time critical",
            new ScenarioEffect { Availability = 72, ResponseTimeMs = 8500, Cpu = 68 }),

        new("database-failure", "Database failure",
            "The primary database stops responding to health checks.",
            "DATABASE", "Server offline (critical)",
            new ScenarioEffect { Online = false, Availability = 0 }),

        new("cpu-overload", "CPU overload",
            "A runaway workload saturates the web tier CPU and slows responses.",
            "WEB", "CPU critical, response time warning",
            new ScenarioEffect { Cpu = 97, ResponseTimeMs = 2300 }),

        new("memory-exhaustion", "Memory exhaustion",
            "Payment service memory grows steadily until the heap is nearly exhausted.",
            "PAYMENT", "Memory critical",
            new ScenarioEffect { Memory = 95.5, Cpu = 74 }),

        new("disk-critical", "Disk critical",
            "Storage volume fills up with backup and log files.",
            "STORAGE", "Disk critical",
            new ScenarioEffect { Disk = 97.5 }),

        new("network-failure", "Network failure",
            "The network gateway shows heavy packet loss and very high latency.",
            "NETWORK", "Packet loss critical, latency critical, availability critical",
            new ScenarioEffect { PacketLoss = 18, LatencyMs = 650, Availability = 88 }),

        new("application-timeout", "Application timeout",
            "Web requests exceed the timeout budget while infrastructure resources look normal.",
            "WEB", "Response time critical",
            new ScenarioEffect { ResponseTimeMs = 6200 }),
    };

    public static ScenarioDefinition? Find(string key) =>
        All.FirstOrDefault(s => s.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Mild warning-level drifts used for autonomous, unscripted anomalies.</summary>
    public static readonly IReadOnlyList<(string Name, ScenarioEffect Effect)> NaturalDrifts = new List<(string, ScenarioEffect)>
    {
        ("CPU drift", new ScenarioEffect { Cpu = 84 }),
        ("Memory drift", new ScenarioEffect { Memory = 83 }),
        ("Latency drift", new ScenarioEffect { LatencyMs = 190 }),
        ("Slow responses", new ScenarioEffect { ResponseTimeMs = 1900 }),
        ("Disk growth", new ScenarioEffect { Disk = 88 }),
    };
}
