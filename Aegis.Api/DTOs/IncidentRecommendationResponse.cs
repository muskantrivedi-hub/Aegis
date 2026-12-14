namespace Aegis.Api.DTOs;

public class IncidentRecommendationResponse
{
    public int IncidentId { get; set; }

    public string IncidentTitle { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public string Severity { get; set; } = string.Empty;

    public List<string> Recommendations { get; set; } = new();

    public string SafetyNote { get; set; } =
        "These recommendations are advisory. Verify each action before implementation.";
}