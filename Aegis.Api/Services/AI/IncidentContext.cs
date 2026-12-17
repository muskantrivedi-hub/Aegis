using System.Text;
using System.Text.Json;
using Aegis.Api.Models;
using Aegis.Api.Services.Monitoring;

namespace Aegis.Api.Services.AI;

/// <summary>Everything Aegis knows about one incident, passed to Gemini and to the fallback engine.</summary>
public class IncidentContext
{
    public Incident Incident { get; init; } = new();
    public Server? Server { get; init; }
    public string Role { get; init; } = "GENERAL";
    public AssessmentResult Assessment { get; init; } = new();

    /// <summary>Metric that triggered the incident (from the detection snapshot), if any.</summary>
    public string? TriggerMetric { get; init; }
    public string? TriggerLevel { get; init; }
    public double? TriggerValue { get; init; }
    public string? SnapshotReadings { get; init; }
    public string? Scenario { get; init; }

    public List<DetectedCondition> CurrentConditions { get; init; } = new();
    public List<Incident> RelatedIncidents { get; init; } = new();
    public List<IncidentActivity> Activity { get; init; } = new();

    public static IncidentContext Build(
        Incident incident,
        Server? server,
        AssessmentResult assessment,
        List<Incident> related,
        List<IncidentActivity> activity)
    {
        string? metric = null, level = null, readings = null, scenario = null;
        double? value = null;

        if (!string.IsNullOrWhiteSpace(incident.MetricSnapshot))
        {
            try
            {
                using var doc = JsonDocument.Parse(incident.MetricSnapshot);
                var root = doc.RootElement;
                metric = root.TryGetProperty("metric", out var m) ? m.GetString() : null;
                level = root.TryGetProperty("level", out var l) ? l.GetString() : null;
                value = root.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
                scenario = root.TryGetProperty("scenario", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
                if (root.TryGetProperty("readings", out var r))
                {
                    readings = string.Join(", ", r.EnumerateObject().Select(p => $"{p.Name}={p.Value}"));
                }
            }
            catch (JsonException)
            {
                // Snapshot is advisory only; ignore malformed data.
            }
        }

        return new IncidentContext
        {
            Incident = incident,
            Server = server,
            Role = server?.Role ?? MonitoringThresholds.InferRole(incident.ServerName),
            Assessment = assessment,
            TriggerMetric = metric,
            TriggerLevel = level,
            TriggerValue = value,
            SnapshotReadings = readings,
            Scenario = scenario,
            CurrentConditions = server != null ? MonitoringThresholds.Evaluate(server) : new(),
            RelatedIncidents = related,
            Activity = activity
        };
    }

    /// <summary>Plain-text rendering of the context, used in the Gemini prompt and returned to the UI.</summary>
    public string Describe()
    {
        var sb = new StringBuilder();
        var i = Incident;
        sb.AppendLine($"Incident ID: INC-{i.Id:000}");
        sb.AppendLine($"Title: {i.Title}");
        sb.AppendLine($"Description: {i.Description}");
        sb.AppendLine($"Category: {i.Category}");
        sb.AppendLine($"Source: {i.Source}{(Scenario != null ? $" (scenario: {Scenario})" : "")}");
        sb.AppendLine($"Status: {i.Status}; assigned to: {i.AssignedEngineer}");
        sb.AppendLine($"Created (UTC): {i.CreatedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Server: {(string.IsNullOrWhiteSpace(i.ServerName) ? "not specified" : i.ServerName)} – role {Role}: {MonitoringThresholds.RoleDescription(Role)}");

        if (TriggerMetric != null)
            sb.AppendLine($"Detection trigger: {TriggerMetric} = {TriggerValue} ({TriggerLevel})");
        if (SnapshotReadings != null)
            sb.AppendLine($"Readings captured at detection: {SnapshotReadings}");

        if (Server != null)
        {
            var s = Server;
            sb.AppendLine(s.IsOnline
                ? $"Current simulated readings: CPU {s.CpuUsage}%, memory {s.MemoryUsage}%, disk {s.DiskUsage}%, latency {s.NetworkLatencyMs} ms, packet loss {s.PacketLossPercent}%, response time {s.ResponseTimeMs} ms, availability {s.AvailabilityPercent}% (checked {s.LastChecked:HH:mm:ss} UTC)"
                : $"Current simulated readings: server OFFLINE (checked {s.LastChecked:HH:mm:ss} UTC)");
            sb.AppendLine(CurrentConditions.Count == 0
                ? "Current threshold breaches: none"
                : "Current threshold breaches: " + string.Join("; ", CurrentConditions.Select(c => $"{c.MetricName} {c.Level} ({c.Value}{c.Unit})")));
        }
        else
        {
            sb.AppendLine("Monitoring data: none available for this server name.");
        }

        sb.AppendLine($"Rule-based severity: {Assessment.Severity} ({string.Join(" ", Assessment.SeverityReasons)})");
        sb.AppendLine($"Rule-based priority: {Assessment.Priority} ({string.Join(" ", Assessment.PriorityReasons)})");

        if (RelatedIncidents.Count > 0)
        {
            sb.AppendLine("Other unresolved incidents in the last 2 hours:");
            foreach (var r in RelatedIncidents.Take(6))
                sb.AppendLine($"- INC-{r.Id:000} {r.Title} [{r.Severity}, {r.Status}] at {r.CreatedAt:HH:mm} UTC");
        }

        if (Activity.Count > 0)
        {
            sb.AppendLine("Recent activity:");
            foreach (var a in Activity.OrderByDescending(a => a.Timestamp).Take(6))
                sb.AppendLine($"- {a.Timestamp:HH:mm:ss} {a.Action}: {a.Details}");
        }

        return sb.ToString();
    }
}
