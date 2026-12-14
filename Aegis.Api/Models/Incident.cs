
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
}
