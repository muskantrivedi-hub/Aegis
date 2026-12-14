
using Aegis.Api.Data;
using Aegis.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Aegis.Api.Services;

public class ServerIncidentDetectionService
{
    private readonly AegisDbContext _context;

    public ServerIncidentDetectionService(AegisDbContext context)
    {
        _context = context;
    }

    public async Task<List<Incident>> DetectIncidents()
    {
        var servers = await _context.Servers.ToListAsync();

        var newIncidents = new List<Incident>();

        foreach (var server in servers)
        {
            var issues = new List<(string Type, string Description, string Severity)>();

            if (!server.IsOnline)
            {
                issues.Add((
                    "Server Offline",
                    $"Server {server.ServerName} is currently offline.",
                    "Critical"
                ));
            }
            else
            {
                if (server.CpuUsage >= 90)
                {
                    issues.Add(("CPU Usage",
                        $"CPU usage has reached {server.CpuUsage}%.", "Critical"));
                }
                else if (server.CpuUsage >= 80)
                {
                    issues.Add(("CPU Usage",
                        $"CPU usage has reached {server.CpuUsage}%.", "High"));
                }

                if (server.MemoryUsage >= 90)
                {
                    issues.Add(("Memory Usage",
                        $"Memory usage has reached {server.MemoryUsage}%.", "Critical"));
                }
                else if (server.MemoryUsage >= 80)
                {
                    issues.Add(("Memory Usage",
                        $"Memory usage has reached {server.MemoryUsage}%.", "High"));
                }

                if (server.DiskUsage >= 95)
                {
                    issues.Add(("Disk Usage",
                        $"Disk usage has reached {server.DiskUsage}%.", "Critical"));
                }
                else if (server.DiskUsage >= 80)
                {
                    issues.Add(("Disk Usage",
                        $"Disk usage has reached {server.DiskUsage}%.", "High"));
                }
            }

            foreach (var issue in issues)
            {
                var existingIncident = await _context.Incidents
                    .Where(i =>
                        i.ServerName == server.ServerName &&
                        i.Title.Contains(issue.Type) &&
                        i.Status != "Resolved" &&
                        i.Status != "Closed")
                    .OrderBy(i => i.CreatedAt)
                    .FirstOrDefaultAsync();

                string priority = issue.Severity switch
                {
                    "Critical" => "P1 - Immediate",
                    "High" => "P2 - Urgent",
                    _ => "Unassigned"
                };

                if (existingIncident != null)
                {
                    existingIncident.Severity = issue.Severity;
                    existingIncident.Priority = priority;
                    existingIncident.Description = issue.Description;
                }
                else
                {
                    var incident = new Incident
                    {
                        Title = $"{issue.Type}: {server.ServerName}",
                        Description = issue.Description,
                        Category = "Server",
                        Severity = issue.Severity,
                        Priority = priority,
                        Status = "Open",
                        ServerName = server.ServerName,
                        AssignedEngineer = "Unassigned",
                        CreatedAt = DateTime.UtcNow
                    };

                    newIncidents.Add(incident);
                }
            }
        }

        if (newIncidents.Count > 0)
        {
            _context.Incidents.AddRange(newIncidents);
        }

        await _context.SaveChangesAsync();

        return newIncidents;
    }
}
