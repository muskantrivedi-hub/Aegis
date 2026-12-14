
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
}
