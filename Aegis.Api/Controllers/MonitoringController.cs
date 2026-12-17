using Aegis.Api.Services;
using Aegis.Api.Services.Monitoring;
using Microsoft.AspNetCore.Mvc;

namespace Aegis.Api.Controllers;

/// <summary>Controls for the simulated monitoring engine and scenario simulator.</summary>
[ApiController]
[Route("api/[controller]")]
public class MonitoringController : ControllerBase
{
    private readonly MonitoringState _state;
    private readonly MonitoringEngine _engine;
    private readonly ServerMonitoringService _servers;

    public MonitoringController(MonitoringState state, MonitoringEngine engine, ServerMonitoringService servers)
    {
        _state = state;
        _engine = engine;
        _servers = servers;
    }

    // GET: api/monitoring/status
    [HttpGet("status")]
    public async Task<IActionResult> GetStatus()
    {
        var servers = await _servers.EnsureServersAsync();
        var alerts = servers
            .SelectMany(MonitoringThresholds.Evaluate)
            .OrderByDescending(c => c.Level == "Critical")
            .ToList();

        return Ok(new
        {
            state = _state.State.ToString(),
            startedAt = _state.StartedAt,
            lastCycleAt = _state.LastCycleAt,
            cycleCount = _state.CycleCount,
            incidentsCreated = _state.IncidentsCreated,
            intervalSeconds = _state.Interval.TotalSeconds,
            simulated = true,
            activeScenarios = _state.ActiveScenarios().Select(kv => new
            {
                server = kv.Key,
                kv.Value.Key,
                kv.Value.Name,
                kv.Value.RemainingCycles,
                kv.Value.StartedAt,
                kv.Value.IsNaturalDrift
            }),
            activeAlerts = alerts,
            thresholds = MonitoringThresholds.All.Select(t => new { t.Key, t.DisplayName, unit = t.Unit.Trim(), t.Warning, t.Critical, t.HigherIsWorse }),
            events = _state.RecentEvents()
        });
    }

    [HttpPost("start")]
    public IActionResult Start() { _state.Start(); return Ok(new { state = _state.State.ToString() }); }

    [HttpPost("pause")]
    public IActionResult Pause() { _state.Pause(); return Ok(new { state = _state.State.ToString() }); }

    [HttpPost("resume")]
    public IActionResult Resume() { _state.Resume(); return Ok(new { state = _state.State.ToString() }); }

    [HttpPost("stop")]
    public IActionResult Stop() { _state.Stop(); return Ok(new { state = _state.State.ToString() }); }

    // POST: api/monitoring/cycle – run one cycle immediately (works in any state).
    [HttpPost("cycle")]
    public async Task<IActionResult> RunCycle()
    {
        int created = await _engine.RunCycleAsync();
        return Ok(new { newIncidents = created, cycleCount = _state.CycleCount });
    }

    // GET: api/monitoring/history?server=WEB-SERVER-01
    [HttpGet("history")]
    public IActionResult History([FromQuery] string? server)
    {
        if (!string.IsNullOrWhiteSpace(server)) return Ok(_state.GetHistory(server));
        return Ok(_state.GetAllHistory());
    }

    // GET: api/monitoring/scenarios
    [HttpGet("scenarios")]
    public IActionResult Scenarios() => Ok(ScenarioCatalog.All);

    // POST: api/monitoring/scenarios/payment-outage
    [HttpPost("scenarios/{key}")]
    public async Task<IActionResult> TriggerScenario(string key)
    {
        var result = await _engine.TriggerScenarioAsync(key);
        if (result == null) return NotFound(new { message = $"Unknown scenario '{key}' or no server with the required role." });
        return Ok(result);
    }

    // POST: api/monitoring/reset – clear scenarios and restore baseline metrics (incidents are kept).
    [HttpPost("reset")]
    public async Task<IActionResult> Reset()
    {
        await _engine.ResetAsync();
        return Ok(new { message = "Scenarios cleared and servers restored to baseline. Existing incidents were not modified." });
    }
}
