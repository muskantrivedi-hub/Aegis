
using Aegis.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Aegis.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ServersController : ControllerBase
{
    private readonly ServerMonitoringService _monitoringService;
    private readonly ServerIncidentDetectionService _detectionService;

    public ServersController(
        ServerMonitoringService monitoringService,
        ServerIncidentDetectionService detectionService)
    {
        _monitoringService = monitoringService;
        _detectionService = detectionService;
    }

    // GET: api/servers
    [HttpGet]
    public async Task<IActionResult> GetServers()
    {
        var servers = await _monitoringService.GenerateServerMetrics();

        return Ok(servers);
    }

    // POST: api/servers/detect-incidents
    [HttpPost("detect-incidents")]
    public async Task<IActionResult> DetectIncidents()
    {
        var incidents = await _detectionService.DetectIncidents();

        return Ok(new
        {
            totalDetected = incidents.Count,
            incidents = incidents,
            message = incidents.Count > 0
                ? "New server incidents detected successfully."
                : "No new server incidents detected."
        });
    }
}
