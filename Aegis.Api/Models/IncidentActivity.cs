namespace Aegis.Api.Models;

/// <summary>Timestamped audit trail entry for an incident.</summary>
public class IncidentActivity
{
    public int Id { get; set; }

    public int IncidentId { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>Created, Detected, StatusChanged, Assigned, Analyzed, Assessed, Override, Escalated, ConditionCleared, Note.</summary>
    public string Action { get; set; } = string.Empty;

    public string Details { get; set; } = string.Empty;

    public string Actor { get; set; } = "System";
}
