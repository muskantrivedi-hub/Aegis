
namespace Aegis.Api.Models;

/// <summary>Optional analyst impact values (0-100). Omit all four to analyse using evidence only.</summary>
public class IncidentAnalysisRequest
{
    public double? AvailabilityImpact { get; set; }

    public double? AffectedUsers { get; set; }

    public double? BusinessImportance { get; set; }

    public double? TechnicalSeverity { get; set; }

    public string? Actor { get; set; }
}
