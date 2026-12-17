using Aegis.Api.Models;
using Aegis.Api.Services.Monitoring;

namespace Aegis.Api.Services;

/// <summary>Optional analyst-supplied impact values (0-100) from the AI Investigation page.</summary>
public record AnalystImpact(double AvailabilityImpact, double AffectedUsers, double BusinessImportance, double TechnicalSeverity);

public class AssessmentResult
{
    public string Severity { get; set; } = "Low";
    public int SeverityPoints { get; set; }
    public List<string> SeverityReasons { get; set; } = new();

    public string Priority { get; set; } = "P4 - Low";
    public string Impact { get; set; } = "Low";
    public string Urgency { get; set; } = "Low";
    public List<string> PriorityReasons { get; set; } = new();

    public double? AnalystScore { get; set; }
    public bool SeverityOverridden { get; set; }
    public bool PriorityOverridden { get; set; }
}

/// <summary>
/// Transparent, rule-based severity and priority assessment.
/// Severity = technical seriousness of the failure.
/// Priority = how quickly the business needs it handled (impact x urgency matrix).
/// The two are calculated separately and each rule that fires is explained.
/// Human overrides are always respected.
/// </summary>
public class IncidentAssessmentService
{
    private static readonly string[] ServiceLossWords =
        { "outage", "down", "offline", "unavailable", "failure", "failed", "fails", "crash", "not responding", "unreachable", "http 500", "cannot", "unable to" };

    private static readonly string[] DegradationWords =
        { "slow", "timeout", "timed out", "degraded", "latency", "error", "high", "spike", "intermittent", "warning" };

    private readonly SeverityCalculationService _severityCalculation;

    public IncidentAssessmentService(SeverityCalculationService severityCalculation)
    {
        _severityCalculation = severityCalculation;
    }

    public AssessmentResult Assess(
        Incident incident,
        Server? server,
        DetectedCondition? condition = null,
        AnalystImpact? analyst = null)
    {
        var result = new AssessmentResult();
        string role = server?.Role ?? MonitoringThresholds.InferRole(incident.ServerName);

        // ---------- Severity (technical) ----------
        int signalPoints = 0;
        string signalReason = "No strong failure signal in the evidence (+0).";

        string? level = condition?.Level ?? LevelFromSnapshot(incident.MetricSnapshot);
        if (level == "Critical")
        {
            signalPoints = 4;
            signalReason = $"Monitoring detected a CRITICAL threshold breach{ConditionText(condition)} (+4).";
        }
        else if (level == "Warning")
        {
            signalPoints = 2;
            signalReason = $"Monitoring detected a WARNING threshold breach{ConditionText(condition)} (+2).";
        }

        // Keyword rules apply only to human-written reports. Auto-detected incidents
        // are judged on metric evidence (their generated text would bias the rules).
        bool manualReport = incident.DetectionKey == null;
        string text = manualReport ? $"{incident.Title} {incident.Description}".ToLowerInvariant() : string.Empty;
        string? lossWord = manualReport ? ServiceLossWords.FirstOrDefault(text.Contains) : null;
        string? degradeWord = manualReport ? DegradationWords.FirstOrDefault(text.Contains) : null;

        if (lossWord != null && signalPoints < 3)
        {
            signalPoints = 3;
            signalReason = $"Report describes loss of service (\"{lossWord}\") (+3).";
        }
        else if (degradeWord != null && signalPoints < 1)
        {
            signalPoints = 1;
            signalReason = $"Report describes degraded service (\"{degradeWord}\") (+1).";
        }

        result.SeverityPoints += signalPoints;
        result.SeverityReasons.Add(signalReason);

        if (server != null)
        {
            // Use the worse of the current reading and the reading captured at
            // detection, so a recovering server does not silently downgrade an incident.
            var (snapAvailability, snapOnline) = ReadingsFromSnapshot(incident.MetricSnapshot);
            bool online = server.IsOnline && snapOnline != false;
            double availability = Math.Min(server.AvailabilityPercent, snapAvailability ?? 100);
            string when = availability < server.AvailabilityPercent || (server.IsOnline && !online) ? " at detection" : "";

            if (!online || availability < 95)
            {
                result.SeverityPoints += 2;
                result.SeverityReasons.Add(online
                    ? $"{server.ServerName} availability was {availability}%{when} (< 95%) (+2)."
                    : $"{server.ServerName} was offline{when} (+2).");
            }
            else if (availability < 99)
            {
                result.SeverityPoints += 1;
                result.SeverityReasons.Add($"{server.ServerName} availability was {availability}%{when} (< 99%) (+1).");
            }
            else
            {
                result.SeverityReasons.Add($"{server.ServerName} is online with {availability}% availability (+0).");
            }
        }
        else if (!string.IsNullOrWhiteSpace(incident.ServerName))
        {
            result.SeverityReasons.Add($"No monitoring data for '{incident.ServerName}'; availability not assessed (+0).");
        }

        if (analyst != null)
        {
            double score = _severityCalculation.CalculateSeverityScore(
                analyst.AvailabilityImpact, analyst.AffectedUsers,
                analyst.BusinessImportance, analyst.TechnicalSeverity);
            result.AnalystScore = score;

            if (score >= 75)
            {
                result.SeverityPoints += 2;
                result.SeverityReasons.Add($"Analyst impact score {score}/100 (≥ 75) (+2).");
            }
            else if (score >= 50)
            {
                result.SeverityPoints += 1;
                result.SeverityReasons.Add($"Analyst impact score {score}/100 (≥ 50) (+1).");
            }
            else if (score < 25)
            {
                result.SeverityPoints -= 1;
                result.SeverityReasons.Add($"Analyst impact score {score}/100 (< 25) (−1).");
            }
            else
            {
                result.SeverityReasons.Add($"Analyst impact score {score}/100 (+0).");
            }
        }

        result.Severity = result.SeverityPoints switch
        {
            >= 6 => "Critical",
            >= 4 => "High",
            >= 2 => "Medium",
            _ => "Low"
        };
        result.SeverityReasons.Add($"Total {result.SeverityPoints} points → {result.Severity} (Critical ≥ 6, High ≥ 4, Medium ≥ 2).");

        if (incident.SeverityOverridden)
        {
            result.SeverityReasons.Add($"Human override in place: severity kept as {incident.Severity} (rule result was {result.Severity}).");
            result.Severity = incident.Severity;
            result.SeverityOverridden = true;
        }

        // ---------- Priority (business) ----------
        int impactLevel = role switch
        {
            "PAYMENT" or "DATABASE" or "NETWORK" => 3,
            "WEB" or "STORAGE" => 2,
            _ => 1
        };
        result.PriorityReasons.Add($"Business impact from service role {role} – {MonitoringThresholds.RoleDescription(role)} → {LevelName(impactLevel)}.");

        if (analyst != null)
        {
            if (analyst.AffectedUsers >= 70 || analyst.BusinessImportance >= 70)
            {
                if (impactLevel < 3)
                {
                    impactLevel++;
                    result.PriorityReasons.Add($"Analyst reports wide user impact or high business importance → impact raised to {LevelName(impactLevel)}.");
                }
            }
            else if (analyst.AffectedUsers <= 30 && analyst.BusinessImportance <= 30 && impactLevel > 1)
            {
                impactLevel--;
                result.PriorityReasons.Add($"Analyst reports limited users and low business importance → impact lowered to {LevelName(impactLevel)}.");
            }
        }

        int urgencyLevel = result.Severity switch
        {
            "Critical" or "High" => 3,
            "Medium" => 2,
            _ => 1
        };
        result.PriorityReasons.Add($"Urgency from severity {result.Severity} → {LevelName(urgencyLevel)}.");

        if (incident.Status is "Resolved" or "Closed")
        {
            urgencyLevel = 1;
            result.PriorityReasons.Add($"Incident is {incident.Status} → urgency Low.");
        }

        result.Impact = LevelName(impactLevel);
        result.Urgency = LevelName(urgencyLevel);

        int p = (impactLevel, urgencyLevel) switch
        {
            (3, 3) => 1,
            (3, 2) or (2, 3) => 2,
            (3, 1) or (2, 2) or (1, 3) => 3,
            _ => 4
        };
        result.Priority = PriorityLabel(p);
        result.PriorityReasons.Add($"Impact {result.Impact} × Urgency {result.Urgency} → {result.Priority}.");

        if (incident.PriorityOverridden)
        {
            result.PriorityReasons.Add($"Human override in place: priority kept as {incident.Priority} (rule result was {result.Priority}).");
            result.Priority = incident.Priority;
            result.PriorityOverridden = true;
        }

        return result;
    }

    /// <summary>Writes the assessment to the incident (overrides are preserved by Assess).</summary>
    public static void Apply(Incident incident, AssessmentResult result)
    {
        incident.Severity = result.Severity;
        incident.Priority = result.Priority;
        incident.SeverityReason = string.Join("\n", result.SeverityReasons);
        incident.PriorityReason = string.Join("\n", result.PriorityReasons);
    }

    public static string PriorityLabel(int p) => p switch
    {
        1 => "P1 - Immediate",
        2 => "P2 - Urgent",
        3 => "P3 - Normal",
        _ => "P4 - Low"
    };

    public static readonly string[] SeverityLevels = { "Critical", "High", "Medium", "Low" };
    public static readonly string[] PriorityLevels = { "P1 - Immediate", "P2 - Urgent", "P3 - Normal", "P4 - Low" };

    private static string LevelName(int level) => level switch { 3 => "High", 2 => "Medium", _ => "Low" };

    private static string ConditionText(DetectedCondition? c) =>
        c == null ? "" : $" – {c.MetricName} {c.Value}{c.Unit}";

    private static (double? Availability, bool? Online) ReadingsFromSnapshot(string? snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot)) return (null, null);
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(snapshot);
            if (!doc.RootElement.TryGetProperty("readings", out var r)) return (null, null);
            double? availability = r.TryGetProperty("availability", out var a) && a.ValueKind == System.Text.Json.JsonValueKind.Number ? a.GetDouble() : null;
            bool? online = r.TryGetProperty("online", out var o) && o.ValueKind is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False ? o.GetBoolean() : null;
            return (availability, online);
        }
        catch (System.Text.Json.JsonException)
        {
            return (null, null);
        }
    }

    private static string? LevelFromSnapshot(string? snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot)) return null;
        if (snapshot.Contains("\"level\":\"Critical\"")) return "Critical";
        if (snapshot.Contains("\"level\":\"Warning\"")) return "Warning";
        return null;
    }
}
