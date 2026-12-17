
using System.Text.Json;
using Aegis.Api.Data;
using Aegis.Api.Models;
using Aegis.Api.Services.Monitoring;
using Microsoft.EntityFrameworkCore;

namespace Aegis.Api.Services;

/// <summary>
/// Turns simulated threshold breaches into persisted incidents.
/// One unresolved incident per server + condition (DetectionKey); repeated
/// detections update evidence instead of creating duplicates.
/// </summary>
public class ServerIncidentDetectionService
{
    private static readonly JsonSerializerOptions SnapshotJson = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly AegisDbContext _context;
    private readonly IncidentAssessmentService _assessment;
    private readonly IncidentAnalysisService _classifier;

    public ServerIncidentDetectionService(
        AegisDbContext context,
        IncidentAssessmentService assessment,
        IncidentAnalysisService classifier)
    {
        _context = context;
        _assessment = assessment;
        _classifier = classifier;
    }

    // Kept for the existing POST api/servers/detect-incidents endpoint.
    public Task<List<Incident>> DetectIncidents() => DetectIncidentsAsync("Monitoring", null);

    public async Task<List<Incident>> DetectIncidentsAsync(string source, string? scenarioName)
    {
        var servers = await _context.Servers.ToListAsync();
        var openIncidents = await _context.Incidents
            .Where(i => i.Status != "Resolved" && i.Status != "Closed")
            .ToListAsync();

        var created = new List<Incident>();
        var activities = new List<(Incident Incident, IncidentActivity Activity)>();

        foreach (var server in servers)
        {
            var conditions = MonitoringThresholds.Evaluate(server);
            var activeKeys = conditions.Select(c => c.DetectionKey).ToHashSet();

            foreach (var condition in conditions)
            {
                var existing = FindOpenIncident(openIncidents, server, condition);
                string snapshot = BuildSnapshot(server, condition, scenarioName);

                if (existing != null)
                {
                    existing.DetectionKey ??= condition.DetectionKey;

                    // Keep the worst (peak) evidence; do not overwrite a critical
                    // snapshot with a weaker reading as the condition recovers.
                    if (IsWorseOrEqualEvidence(condition, existing.MetricSnapshot))
                        existing.MetricSnapshot = snapshot;

                    var previousSeverity = existing.Severity;
                    var assessment = _assessment.Assess(existing, server, condition);

                    // Only escalate automatically; never silently downgrade an
                    // assessment that an analyst may have reviewed.
                    if (Rank(assessment.Severity) > Rank(previousSeverity))
                    {
                        IncidentAssessmentService.Apply(existing, assessment);
                        existing.UpdatedAt = DateTime.UtcNow;
                        if (existing.Source is "Monitoring" or "Scenario")
                            existing.Title = BuildTitle(condition);
                        activities.Add((existing, new IncidentActivity
                        {
                            Action = "Escalated",
                            Details = $"Condition worsened: {condition.Description} Severity {previousSeverity} → {existing.Severity}; priority {existing.Priority}.",
                            Actor = "Aegis Monitor"
                        }));
                    }
                    continue;
                }

                var incident = new Incident
                {
                    Title = BuildTitle(condition),
                    Description = BuildDescription(server, condition, scenarioName),
                    ServerName = server.ServerName,
                    Status = "Open",
                    AssignedEngineer = "Unassigned",
                    Source = source,
                    DetectionKey = condition.DetectionKey,
                    MetricSnapshot = snapshot,
                    CreatedAt = DateTime.UtcNow
                };
                incident.Category = CategoryFor(condition, server.Role);
                IncidentAssessmentService.Apply(incident, _assessment.Assess(incident, server, condition));

                created.Add(incident);
                openIncidents.Add(incident);
                activities.Add((incident, new IncidentActivity
                {
                    Action = "Detected",
                    Details = $"{(scenarioName != null ? $"Scenario '{scenarioName}': " : "")}{condition.Description} Auto-assessed {incident.Severity} / {incident.Priority}.",
                    Actor = "Aegis Monitor"
                }));
            }

            // Note when a previously detected condition is no longer breaching.
            // Incidents are NOT auto-resolved: a human must verify and resolve.
            foreach (var incident in openIncidents.Where(i =>
                         i.ServerName == server.ServerName &&
                         i.DetectionKey != null &&
                         !activeKeys.Contains(i.DetectionKey) &&
                         i.Id != 0))
            {
                bool alreadyNoted = await _context.IncidentActivities.AnyAsync(a =>
                    a.IncidentId == incident.Id &&
                    a.Action == "ConditionCleared" &&
                    a.Timestamp > (incident.UpdatedAt ?? incident.CreatedAt));

                if (alreadyNoted) continue;

                incident.UpdatedAt = DateTime.UtcNow;
                activities.Add((incident, new IncidentActivity
                {
                    Action = "ConditionCleared",
                    Details = "Monitored condition is back within thresholds. Incident remains open for human verification before resolution.",
                    Actor = "Aegis Monitor"
                }));
            }
        }

        if (created.Count > 0) _context.Incidents.AddRange(created);
        await _context.SaveChangesAsync();

        foreach (var (incident, activity) in activities)
        {
            activity.IncidentId = incident.Id;
            activity.Timestamp = DateTime.UtcNow;
            _context.IncidentActivities.Add(activity);
        }
        if (activities.Count > 0) await _context.SaveChangesAsync();

        return created;
    }

    private static Incident? FindOpenIncident(List<Incident> open, Server server, DetectedCondition condition)
    {
        var byKey = open.FirstOrDefault(i => i.DetectionKey == condition.DetectionKey);
        if (byKey != null) return byKey;

        // Incidents created before the upgrade have no DetectionKey; match their legacy titles.
        string? legacyPrefix = condition.MetricKey switch
        {
            "cpu" => "CPU Usage",
            "memory" => "Memory Usage",
            "disk" => "Disk Usage",
            MonitoringThresholds.OfflineKey => "Server Offline",
            _ => null
        };
        if (legacyPrefix == null) return null;

        return open
            .Where(i => i.DetectionKey == null && i.ServerName == server.ServerName &&
                        i.Title.Contains(legacyPrefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(i => i.CreatedAt)
            .FirstOrDefault();
    }

    private static string BuildTitle(DetectedCondition c) => c.MetricKey switch
    {
        MonitoringThresholds.OfflineKey => $"Server offline: {c.ServerName}",
        "availability" => $"Availability degraded ({c.Value}%): {c.ServerName}",
        _ => $"{c.MetricName} {c.Level.ToLowerInvariant()} ({c.Value}{c.Unit}): {c.ServerName}"
    };

    private static string BuildDescription(Server s, DetectedCondition c, string? scenario)
    {
        string origin = scenario != null
            ? $"Raised by the Aegis scenario simulator ('{scenario}')."
            : "Raised automatically by Aegis simulated monitoring.";

        string readings = s.IsOnline
            ? $"Readings at detection: CPU {s.CpuUsage}%, memory {s.MemoryUsage}%, disk {s.DiskUsage}%, latency {s.NetworkLatencyMs} ms, packet loss {s.PacketLossPercent}%, response time {s.ResponseTimeMs} ms, availability {s.AvailabilityPercent}%."
            : "Server did not respond to the health check; no resource readings available.";

        return $"{c.Description} {readings} Server role: {MonitoringThresholds.RoleDescription(s.Role)}. {origin}";
    }

    private static string BuildSnapshot(Server s, DetectedCondition c, string? scenario) =>
        JsonSerializer.Serialize(new
        {
            capturedAt = DateTime.UtcNow,
            server = s.ServerName,
            role = s.Role,
            metric = c.MetricKey,
            metricName = c.MetricName,
            level = c.Level,
            value = c.Value,
            unit = c.Unit.Trim(),
            scenario,
            readings = new
            {
                cpu = s.CpuUsage,
                memory = s.MemoryUsage,
                disk = s.DiskUsage,
                latencyMs = s.NetworkLatencyMs,
                packetLoss = s.PacketLossPercent,
                responseTimeMs = s.ResponseTimeMs,
                availability = s.AvailabilityPercent,
                online = s.IsOnline
            }
        }, SnapshotJson);

    /// <summary>Category from the breached metric (the description contains every reading, so keyword matching would mislead).</summary>
    private static string CategoryFor(DetectedCondition c, string role) => (c.MetricKey, role) switch
    {
        (_, "DATABASE") when c.MetricKey is MonitoringThresholds.OfflineKey or "availability" or "responsetime" => "Database",
        (_, "NETWORK") when c.MetricKey is MonitoringThresholds.OfflineKey or "availability" => "Network",
        ("latency" or "packetloss", _) => "Network",
        ("disk", _) => "Storage",
        ("cpu" or "memory" or MonitoringThresholds.OfflineKey, _) => "Server",
        ("responsetime" or "availability", _) => "Application",
        _ => "Unclassified"
    };

    /// <summary>True when the new reading is at a higher level, or at the same level with a worse value.</summary>
    private static bool IsWorseOrEqualEvidence(DetectedCondition condition, string? snapshot)
    {
        int newRank = LevelRank(condition.Level), oldRank = LevelRank(SnapshotLevel(snapshot));
        if (newRank != oldRank) return newRank > oldRank;

        double? oldValue = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(snapshot))
            {
                using var doc = JsonDocument.Parse(snapshot);
                if (doc.RootElement.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number)
                    oldValue = v.GetDouble();
            }
        }
        catch (JsonException) { }

        if (oldValue == null) return true;
        bool higherIsWorse = MonitoringThresholds.Find(condition.MetricKey)?.HigherIsWorse ?? true;
        return higherIsWorse ? condition.Value >= oldValue : condition.Value <= oldValue;
    }

    private static int LevelRank(string? level) => level switch { "Critical" => 2, "Warning" => 1, _ => 0 };

    private static string? SnapshotLevel(string? snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot)) return null;
        if (snapshot.Contains("\"level\":\"Critical\"")) return "Critical";
        if (snapshot.Contains("\"level\":\"Warning\"")) return "Warning";
        return null;
    }

    private static int Rank(string severity) => severity switch
    {
        "Critical" => 4,
        "High" => 3,
        "Medium" => 2,
        "Low" => 1,
        _ => 0
    };
}
