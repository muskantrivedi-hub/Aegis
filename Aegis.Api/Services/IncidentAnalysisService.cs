
namespace Aegis.Api.Services;

/// <summary>Keyword-based incident classification using title, description and server role.</summary>
public class IncidentAnalysisService
{
    // Kept for backward compatibility with existing callers.
    public string ClassifyIncident(string description) =>
        ClassifyIncident(string.Empty, description, null);

    public string ClassifyIncident(string title, string description, string? serverRole)
    {
        string text = $"{title} {description}".ToLowerInvariant();

        if (ContainsAny(text, "security", "unauthorized", "unauthorised", "attack", "breach", "malware", "brute force", "phishing"))
            return "Security";

        if (ContainsAny(text, "database", "sql", "query", "deadlock", "connection pool", "replication"))
            return "Database";

        if (ContainsAny(text, "packet loss", "network", "latency", "dns", "firewall", "gateway", "unreachable", "connection refused"))
            return "Network";

        if (ContainsAny(text, "disk", "storage", "volume", "filesystem", "file system", "backup", "inode"))
            return "Storage";

        if (ContainsAny(text, "cpu", "memory", "ram", "heap", "server offline", "reboot", "process"))
            return "Server";

        if (ContainsAny(text, "application", "software", "website", "payment", "checkout", "api", "timeout", "response time", "http", "500", "deploy"))
            return "Application";

        return serverRole switch
        {
            "DATABASE" => "Database",
            "NETWORK" => "Network",
            "STORAGE" => "Storage",
            "PAYMENT" or "WEB" => "Application",
            _ => "Unclassified"
        };
    }

    private static bool ContainsAny(string text, params string[] words) =>
        words.Any(text.Contains);
}
