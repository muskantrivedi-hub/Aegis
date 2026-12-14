
using Aegis.Api.DTOs;
using Aegis.Api.Models;

namespace Aegis.Api.Services;

public class IncidentRecommendationService
{
    public IncidentRecommendationResponse GenerateRecommendations(
        Incident incident)
    {
        List<string> recommendations = new();

        switch (incident.Category)
        {
            case "Server":
                recommendations.Add("Check CPU and memory utilization.");
                recommendations.Add("Verify server availability and running services.");
                recommendations.Add("Review server logs for errors.");
                break;

            case "Database":
                recommendations.Add("Check database connectivity.");
                recommendations.Add("Review slow-running SQL queries.");
                recommendations.Add("Check database CPU, memory and connection usage.");
                break;

            case "Network":
                recommendations.Add("Check network connectivity.");
                recommendations.Add("Inspect latency and packet loss.");
                recommendations.Add("Review firewall and network configuration.");
                break;

            case "Security":
                recommendations.Add("Review authentication and access logs.");
                recommendations.Add("Investigate suspicious access attempts.");
                recommendations.Add("Follow your organization's security incident procedure.");
                break;

            case "Application":
                recommendations.Add("Review application error logs.");
                recommendations.Add("Check application service availability.");
                recommendations.Add("Verify recent application deployments or configuration changes.");
                break;

            default:
                recommendations.Add("Collect additional incident details.");
                recommendations.Add("Review system logs to identify the source of the issue.");
                recommendations.Add("Escalate to an engineer for investigation.");
                break;
        }

        if (incident.Severity == "Critical")
        {
            recommendations.Insert(
                0,
                "URGENT: Notify the responsible engineer and investigate immediately."
            );
        }
        else if (incident.Severity == "High")
        {
            recommendations.Insert(
                0,
                "Prioritise this incident for prompt investigation."
            );
        }

        return new IncidentRecommendationResponse
        {
            IncidentId = incident.Id,
            IncidentTitle = incident.Title,
            Category = incident.Category,
            Severity = incident.Severity,
            Recommendations = recommendations
        };
    }
}
