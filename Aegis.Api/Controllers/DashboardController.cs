
using Aegis.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Aegis.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DashboardController : ControllerBase
{
    private readonly AegisDbContext _context;

    public DashboardController(AegisDbContext context)
    {
        _context = context;
    }

    // GET: api/dashboard
    [HttpGet]
    public async Task<IActionResult> GetDashboard()
    {
        var totalIncidents = await _context.Incidents.CountAsync();

        var criticalIncidents = await _context.Incidents
            .CountAsync(i => i.Severity == "Critical" &&
                             i.Status != "Resolved" &&
                             i.Status != "Closed");

        var openIncidents = await _context.Incidents
            .CountAsync(i => i.Status == "Open");

        var inProgressIncidents = await _context.Incidents
            .CountAsync(i => i.Status == "In Progress");

        var resolvedIncidents = await _context.Incidents
            .CountAsync(i => i.Status == "Resolved" ||
                             i.Status == "Closed");

        var unassignedIncidents = await _context.Incidents
            .CountAsync(i => i.AssignedEngineer == "Unassigned");

        var totalServers = await _context.Servers.CountAsync();

        var onlineServers = await _context.Servers
            .CountAsync(s => s.IsOnline);

        var offlineServers = totalServers - onlineServers;

        return Ok(new
        {
            totalIncidents,
            criticalIncidents,
            openIncidents,
            inProgressIncidents,
            resolvedIncidents,
            unassignedIncidents,
            totalServers,
            onlineServers,
            offlineServers
        });
    }
}
