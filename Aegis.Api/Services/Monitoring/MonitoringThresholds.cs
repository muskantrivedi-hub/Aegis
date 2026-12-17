using Aegis.Api.Models;

namespace Aegis.Api.Services.Monitoring;

/// <summary>A single threshold rule for one simulated metric.</summary>
public record MetricThreshold(
    string Key,
    string DisplayName,
    string Unit,
    double Warning,
    double Critical,
    bool HigherIsWorse,
    Func<Server, double> Read)
{
    public string? Evaluate(Server server)
    {
        double value = Read(server);

        if (HigherIsWorse)
        {
            if (value >= Critical) return "Critical";
            if (value >= Warning) return "Warning";
        }
        else
        {
            if (value <= Critical) return "Critical";
            if (value <= Warning) return "Warning";
        }

        return null;
    }

    public string Describe(Server server)
    {
        double value = Math.Round(Read(server), 1);
        string comparator = HigherIsWorse ? "≥" : "≤";
        return $"{DisplayName} is {value}{Unit} (warning {comparator} {Warning}{Unit}, critical {comparator} {Critical}{Unit}).";
    }
}

/// <summary>A threshold breach detected on a server during a monitoring cycle.</summary>
public record DetectedCondition(
    string ServerName,
    string Role,
    string MetricKey,
    string MetricName,
    string Level,
    double Value,
    string Unit,
    string Description)
{
    public string DetectionKey => $"{ServerName}|{MetricKey}";
}

public static class MonitoringThresholds
{
    public const string OfflineKey = "offline";

    public static readonly IReadOnlyList<MetricThreshold> All = new List<MetricThreshold>
    {
        new("cpu", "CPU usage", "%", 80, 90, true, s => s.CpuUsage),
        new("memory", "Memory usage", "%", 80, 90, true, s => s.MemoryUsage),
        new("disk", "Disk usage", "%", 85, 95, true, s => s.DiskUsage),
        new("latency", "Network latency", " ms", 150, 400, true, s => s.NetworkLatencyMs),
        new("packetloss", "Packet loss", "%", 2, 10, true, s => s.PacketLossPercent),
        new("responsetime", "Response time", " ms", 1500, 4000, true, s => s.ResponseTimeMs),
        new("availability", "Availability", "%", 99, 95, false, s => s.AvailabilityPercent),
    };

    public static MetricThreshold? Find(string key) =>
        All.FirstOrDefault(t => t.Key == key);

    /// <summary>Evaluates every threshold for a server. An offline server yields a single critical condition.</summary>
    public static List<DetectedCondition> Evaluate(Server server)
    {
        var results = new List<DetectedCondition>();

        if (!server.IsOnline)
        {
            results.Add(new DetectedCondition(
                server.ServerName,
                server.Role,
                OfflineKey,
                "Server availability",
                "Critical",
                0,
                "",
                $"Server {server.ServerName} is not responding to simulated health checks (offline)."));
            return results;
        }

        foreach (var threshold in All)
        {
            string? level = threshold.Evaluate(server);
            if (level == null) continue;

            results.Add(new DetectedCondition(
                server.ServerName,
                server.Role,
                threshold.Key,
                threshold.DisplayName,
                level,
                Math.Round(threshold.Read(server), 1),
                threshold.Unit,
                threshold.Describe(server)));
        }

        return results;
    }

    public static string HealthStatus(Server server)
    {
        var conditions = Evaluate(server);
        if (conditions.Any(c => c.Level == "Critical")) return "Critical";
        if (conditions.Any(c => c.Level == "Warning")) return "Warning";
        return "Healthy";
    }

    public static string InferRole(string serverName)
    {
        string name = serverName.ToUpperInvariant();
        if (name.Contains("PAY")) return "PAYMENT";
        if (name.Contains("DB") || name.Contains("DATABASE") || name.Contains("SQL")) return "DATABASE";
        if (name.Contains("WEB") || name.Contains("APP")) return "WEB";
        if (name.Contains("STOR") || name.Contains("FILE") || name.Contains("NAS")) return "STORAGE";
        if (name.Contains("NET") || name.Contains("GATEWAY") || name.Contains("ROUTER") || name.Contains("LB")) return "NETWORK";
        return "GENERAL";
    }

    public static string RoleDescription(string role) => role switch
    {
        "PAYMENT" => "payment processing (revenue-critical, customer-facing)",
        "DATABASE" => "primary database (shared dependency for payment and web tiers)",
        "WEB" => "customer-facing web/application tier",
        "STORAGE" => "file and backup storage",
        "NETWORK" => "network gateway (shared dependency for all tiers)",
        _ => "general-purpose server"
    };
}
