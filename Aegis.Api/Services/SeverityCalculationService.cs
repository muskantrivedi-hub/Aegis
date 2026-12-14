
namespace Aegis.Api.Services;

public class SeverityCalculationService
{
    public double CalculateSeverityScore(
        double availabilityImpact,
        double affectedUsers,
        double businessImportance,
        double technicalSeverity)
    {
        double score =
            (availabilityImpact * 0.35) +
            (affectedUsers * 0.25) +
            (businessImportance * 0.25) +
            (technicalSeverity * 0.15);

        return Math.Round(score, 2);
    }

    public string GetSeverityLevel(double score)
    {
        if (score >= 75)
            return "Critical";

        if (score >= 50)
            return "High";

        if (score >= 25)
            return "Medium";

        return "Low";
    }

    public string GetPriority(string severity)
    {
        return severity switch
        {
            "Critical" => "P1 - Immediate",
            "High" => "P2 - Urgent",
            "Medium" => "P3 - Normal",
            "Low" => "P4 - Low",
            _ => "Unassigned"
        };
    }
}
