
using Aegis.Api.Data;
using Aegis.Api.Models;
using Aegis.Api.Services;
using Aegis.Api.Services.Monitoring;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Aegis.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DashboardController : ControllerBase
{
    private readonly AegisDbContext _context;
    private readonly MonitoringState _monitoring;
    private readonly ServerMonitoringService _servers;

    public DashboardController(AegisDbContext context, MonitoringState monitoring, ServerMonitoringService servers)
    {
        _context = context;
        _monitoring = monitoring;
        _servers = servers;
    }

    private static bool IsActive(Incident i) => i.Status != "Resolved" && i.Status != "Closed";
    private static bool IsInvestigating(Incident i) => i.Status is "Investigating" or "In Progress";

    // GET: api/dashboard
    [HttpGet]
    public async Task<IActionResult> GetDashboard()
    {
        var incidents = await _context.Incidents.AsNoTracking().ToListAsync();
        var servers = await _servers.EnsureServersAsync();
        var active = incidents.Where(IsActive).ToList();
        var now = DateTime.UtcNow;

        var trend = Enumerable.Range(0, 24)
            .Select(h => now.AddHours(-23 + h))
            .Select(hour => new
            {
                hour = new DateTime(hour.Year, hour.Month, hour.Day, hour.Hour, 0, 0, DateTimeKind.Utc),
                count = incidents.Count(i =>
                    i.CreatedAt >= new DateTime(hour.Year, hour.Month, hour.Day, hour.Hour, 0, 0) &&
                    i.CreatedAt < new DateTime(hour.Year, hour.Month, hour.Day, hour.Hour, 0, 0).AddHours(1))
            })
            .ToList();

        var alerts = servers.SelectMany(MonitoringThresholds.Evaluate)
            .OrderByDescending(c => c.Level == "Critical")
            .ToList();

        return Ok(new
        {
            // Original fields (kept for compatibility)
            totalIncidents = incidents.Count,
            criticalIncidents = active.Count(i => i.Severity == "Critical"),
            openIncidents = incidents.Count(i => i.Status == "Open"),
            inProgressIncidents = incidents.Count(IsInvestigating),
            resolvedIncidents = incidents.Count(i => i.Status is "Resolved" or "Closed"),
            unassignedIncidents = active.Count(i => i.AssignedEngineer == "Unassigned"),
            totalServers = servers.Count,
            onlineServers = servers.Count(s => s.IsOnline),
            offlineServers = servers.Count(s => !s.IsOnline),

            // Upgrade fields
            activeIncidents = active.Count,
            acknowledgedIncidents = incidents.Count(i => i.Status == "Acknowledged"),
            investigatingIncidents = incidents.Count(IsInvestigating),
            closedIncidents = incidents.Count(i => i.Status == "Closed"),
            p1Active = active.Count(i => i.Priority.StartsWith("P1")),
            autoDetectedIncidents = incidents.Count(i => i.Source is "Monitoring" or "Scenario"),
            createdLast24h = incidents.Count(i => i.CreatedAt >= now.AddHours(-24)),
            activeBySeverity = new[] { "Critical", "High", "Medium", "Low" }
                .Select(s => new { label = s, count = active.Count(i => i.Severity == s) }),
            byStatus = IncidentsController.Statuses
                .Select(s => new { label = s, count = s == "Investigating" ? incidents.Count(IsInvestigating) : incidents.Count(i => i.Status == s) }),
            trend24h = trend,
            serverHealth = servers.Select(s => new
            {
                s.ServerName,
                s.Role,
                s.HealthStatus,
                s.IsOnline,
                s.CpuUsage,
                s.MemoryUsage,
                s.DiskUsage,
                s.ResponseTimeMs,
                s.AvailabilityPercent,
                activeIncidents = active.Count(i => i.ServerName == s.ServerName)
            }),
            activeAlerts = alerts,
            recentIncidents = incidents.OrderByDescending(i => i.CreatedAt).Take(8),
            monitoring = new
            {
                state = _monitoring.State.ToString(),
                lastCycleAt = _monitoring.LastCycleAt,
                cycleCount = _monitoring.CycleCount,
                activeScenarios = _monitoring.ActiveScenarios().Count
            },
            generatedAt = now
        });
    }
}
