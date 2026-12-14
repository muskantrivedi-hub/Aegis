
using Microsoft.EntityFrameworkCore;
using Aegis.Api.Data;
using Aegis.Api.Models;

namespace Aegis.Api.Services;

public class ServerMonitoringService
{
    private readonly AegisDbContext _context;

    public ServerMonitoringService(AegisDbContext context)
    {
        _context = context;
    }

    public async Task<List<Server>> GenerateServerMetrics()
    {
        var servers = await _context.Servers.ToListAsync();

        // Create predictable sample servers only on first startup.
        if (servers.Count == 0)
        {
            servers = new List<Server>
            {
                new Server
                {
                    ServerName = "PAYMENT-SERVER-01",
                    CpuUsage = 35,
                    MemoryUsage = 48,
                    DiskUsage = 52,
                    IsOnline = true,
                    LastChecked = DateTime.UtcNow
                },
                new Server
                {
                    ServerName = "DATABASE-SERVER-01",
                    CpuUsage = 45,
                    MemoryUsage = 55,
                    DiskUsage = 60,
                    IsOnline = true,
                    LastChecked = DateTime.UtcNow
                },
                new Server
                {
                    ServerName = "WEB-SERVER-01",
                    CpuUsage = 28,
                    MemoryUsage = 40,
                    DiskUsage = 45,
                    IsOnline = true,
                    LastChecked = DateTime.UtcNow
                }
            };

            _context.Servers.AddRange(servers);
            await _context.SaveChangesAsync();
        }

        // Existing readings are preserved.
        return servers;
    }
}
