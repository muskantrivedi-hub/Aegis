
namespace Aegis.Api.Models;

public class IncidentAnalysisRequest
{
    public double AvailabilityImpact { get; set; }

    public double AffectedUsers { get; set; }

    public double BusinessImportance { get; set; }

    public double TechnicalSeverity { get; set; }
}
