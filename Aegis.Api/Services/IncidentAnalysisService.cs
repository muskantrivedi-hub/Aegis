
namespace Aegis.Api.Services;

public class IncidentAnalysisService
{
    public string ClassifyIncident(string description)
    {
        string text = description.ToLower();

        if (text.Contains("database") ||
            text.Contains("sql") ||
            text.Contains("query"))
        {
            return "Database";
        }

        if (text.Contains("network") ||
            text.Contains("connection") ||
            text.Contains("latency"))
        {
            return "Network";
        }

        if (text.Contains("security") ||
            text.Contains("unauthorized") ||
            text.Contains("attack"))
        {
            return "Security";
        }

        if (text.Contains("server") ||
            text.Contains("cpu") ||
            text.Contains("memory") ||
            text.Contains("disk"))
        {
            return "Server";
        }

        if (text.Contains("application") ||
            text.Contains("software") ||
            text.Contains("website") ||
            text.Contains("payment"))
        {
            return "Application";
        }

        return "Unclassified";
    }
}
