
namespace Aegis.Api.Models;

public class Incident
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Category { get; set; } = "Unclassified";

    public string Severity { get; set; } = "Pending";

    public string Priority { get; set; } = "Pending";

    public string Status { get; set; } = "Open";

    public string ServerName { get; set; } = string.Empty;

    public string AssignedEngineer { get; set; } = "Unassigned";

    public string? AIAnalysis { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ---- Hackathon upgrade (all additive, nullable or defaulted) ----

    /// <summary>Manual, Monitoring or Scenario.</summary>
    public string Source { get; set; } = "Manual";

    /// <summary>Server + condition key used to prevent duplicate unresolved incidents.</summary>
    public string? DetectionKey { get; set; }

    /// <summary>JSON snapshot of the metrics observed when the condition was detected.</summary>
    public string? MetricSnapshot { get; set; }

    public string? SeverityReason { get; set; }

    public string? PriorityReason { get; set; }

    public bool SeverityOverridden { get; set; }

    public bool PriorityOverridden { get; set; }

    /// <summary>Gemini or Fallback.</summary>
    public string? AIAnalysisSource { get; set; }

    public DateTime? AIAnalyzedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public DateTime? AcknowledgedAt { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public DateTime? ClosedAt { get; set; }
}
