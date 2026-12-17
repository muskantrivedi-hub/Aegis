
namespace Aegis.Api.Models;

public class Server
{
    public int Id { get; set; }

    public string ServerName { get; set; } = string.Empty;

    public double CpuUsage { get; set; }

    public double MemoryUsage { get; set; }

    public double DiskUsage { get; set; }

    public bool IsOnline { get; set; } = true;

    public DateTime LastChecked { get; set; } = DateTime.UtcNow;

    // ---- Hackathon upgrade (additive) ----

    /// <summary>PAYMENT, DATABASE, WEB, STORAGE or NETWORK.</summary>
    public string Role { get; set; } = "GENERAL";

    public double NetworkLatencyMs { get; set; }

    public double PacketLossPercent { get; set; }

    public double ResponseTimeMs { get; set; }

    public double AvailabilityPercent { get; set; } = 100;

    /// <summary>Healthy, Warning or Critical (derived from thresholds).</summary>
    public string HealthStatus { get; set; } = "Healthy";
}
