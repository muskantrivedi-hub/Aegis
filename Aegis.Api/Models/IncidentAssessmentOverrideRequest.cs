namespace Aegis.Api.Models;

/// <summary>Human override of the rule-based severity and/or priority.</summary>
public class IncidentAssessmentOverrideRequest
{
    public string? Severity { get; set; }

    public string? Priority { get; set; }

    /// <summary>Remove existing overrides and return to rule-based values.</summary>
    public bool ClearOverrides { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string? Actor { get; set; }
}

public class IncidentNoteRequest
{
    public string Note { get; set; } = string.Empty;

    public string? Actor { get; set; }
}
