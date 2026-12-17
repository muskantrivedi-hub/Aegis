
using Aegis.Api.Data;
using Aegis.Api.DTOs;
using Aegis.Api.Models;
using Aegis.Api.Services;
using Aegis.Api.Services.AI;
using Aegis.Api.Services.Monitoring;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Aegis.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class IncidentsController : ControllerBase
{
    /// <summary>Supported workflow states. "In Progress" (pre-upgrade) is accepted as an alias of Investigating.</summary>
    public static readonly string[] Statuses = { "Open", "Acknowledged", "Investigating", "Resolved", "Closed" };

    private readonly AegisDbContext _context;
    private readonly IncidentAnalysisService _analysisService;
    private readonly IncidentAssessmentService _assessmentService;
    private readonly IncidentInvestigationService _investigation;
    private readonly FallbackAnalysisEngine _fallback;

    public IncidentsController(
        AegisDbContext context,
        IncidentAnalysisService analysisService,
        IncidentAssessmentService assessmentService,
        IncidentInvestigationService investigation,
        FallbackAnalysisEngine fallback)
    {
        _context = context;
        _analysisService = analysisService;
        _assessmentService = assessmentService;
        _investigation = investigation;
        _fallback = fallback;
    }

    // GET: api/incidents?search=&status=&severity=&priority=&category=&server=&source=
    [HttpGet]
    public async Task<IActionResult> GetIncidents(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? severity,
        [FromQuery] string? priority,
        [FromQuery] string? category,
        [FromQuery] string? server,
        [FromQuery] string? source)
    {
        var query = _context.Incidents.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            int.TryParse(term.ToUpperInvariant().Replace("INC-", ""), out int id);
            query = query.Where(i =>
                i.Title.Contains(term) ||
                i.Description.Contains(term) ||
                i.ServerName.Contains(term) ||
                i.AssignedEngineer.Contains(term) ||
                (id > 0 && i.Id == id));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (status == "Active")
                query = query.Where(i => i.Status != "Resolved" && i.Status != "Closed");
            else if (status == "Investigating")
                query = query.Where(i => i.Status == "Investigating" || i.Status == "In Progress");
            else
                query = query.Where(i => i.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(severity)) query = query.Where(i => i.Severity == severity);
        if (!string.IsNullOrWhiteSpace(priority)) query = query.Where(i => i.Priority == priority);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(i => i.Category == category);
        if (!string.IsNullOrWhiteSpace(server)) query = query.Where(i => i.ServerName == server);
        if (!string.IsNullOrWhiteSpace(source)) query = query.Where(i => i.Source == source);

        var incidents = await query
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync();

        return Ok(incidents);
    }

    // GET: api/incidents/1
    [HttpGet("{id}")]
    public async Task<IActionResult> GetIncident(int id)
    {
        var incident = await _context.Incidents
            .FirstOrDefaultAsync(i => i.Id == id);

        if (incident == null)
        {
            return NotFound(new { message = "Incident not found." });
        }

        return Ok(incident);
    }

    // GET: api/incidents/1/details – incident, activity history and server snapshot
    [HttpGet("{id}/details")]
    public async Task<IActionResult> GetIncidentDetails(int id)
    {
        var incident = await _context.Incidents.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id);
        if (incident == null) return NotFound(new { message = "Incident not found." });

        var activity = await _context.IncidentActivities.AsNoTracking()
            .Where(a => a.IncidentId == id)
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync();

        var server = await _context.Servers.AsNoTracking()
            .FirstOrDefaultAsync(s => s.ServerName == incident.ServerName);

        return Ok(new
        {
            incident,
            activity,
            server,
            allowedStatuses = Statuses,
            severityLevels = IncidentAssessmentService.SeverityLevels,
            priorityLevels = IncidentAssessmentService.PriorityLevels
        });
    }

    // POST: api/incidents
    [HttpPost]
    public async Task<IActionResult> CreateIncident(Incident incident)
    {
        if (string.IsNullOrWhiteSpace(incident.Title) || string.IsNullOrWhiteSpace(incident.Description))
        {
            return BadRequest(new { message = "Title and description are required." });
        }

        incident.Id = 0;
        incident.CreatedAt = DateTime.UtcNow;
        incident.Status = "Open";
        incident.Source = "Manual";
        incident.DetectionKey = null;
        incident.MetricSnapshot = null;
        incident.AIAnalysis = null;
        incident.AIAnalysisSource = null;
        incident.SeverityOverridden = false;
        incident.PriorityOverridden = false;
        incident.Title = incident.Title.Trim();
        incident.Description = incident.Description.Trim();
        incident.ServerName = (incident.ServerName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(incident.AssignedEngineer)) incident.AssignedEngineer = "Unassigned";

        var server = await _context.Servers.AsNoTracking()
            .FirstOrDefaultAsync(s => s.ServerName == incident.ServerName);

        incident.Category = _analysisService.ClassifyIncident(
            incident.Title, incident.Description, server?.Role ?? MonitoringThresholds.InferRole(incident.ServerName));
        IncidentAssessmentService.Apply(incident, _assessmentService.Assess(incident, server));

        _context.Incidents.Add(incident);
        await _context.SaveChangesAsync();

        await LogAsync(incident.Id, "Created",
            $"Reported manually. Category {incident.Category}; rule-based assessment {incident.Severity} / {incident.Priority}.",
            "Operator");

        return CreatedAtAction(
            nameof(GetIncident),
            new { id = incident.Id },
            incident
        );
    }

    // POST: api/incidents/1/analyze
    [HttpPost("{id}/analyze")]
    public async Task<IActionResult> AnalyzeIncident(
        int id,
        [FromBody] IncidentAnalysisRequest? request)
    {
        request ??= new IncidentAnalysisRequest();

        var values = new[]
        {
            request.AvailabilityImpact,
            request.AffectedUsers,
            request.BusinessImportance,
            request.TechnicalSeverity
        };

        if (values.Any(v => v.HasValue && (v < 0 || v > 100)))
        {
            return BadRequest(new
            {
                message = "All analysis values must be between 0 and 100."
            });
        }

        var incident = await _context.Incidents
            .FirstOrDefaultAsync(i => i.Id == id);

        if (incident == null)
        {
            return NotFound(new { message = "Incident not found." });
        }

        AnalystImpact? analyst = values.All(v => v.HasValue)
            ? new AnalystImpact(request.AvailabilityImpact!.Value, request.AffectedUsers!.Value,
                request.BusinessImportance!.Value, request.TechnicalSeverity!.Value)
            : null;

        var result = await _investigation.AnalyzeAsync(incident, analyst, request.Actor ?? "Operator");
        return Ok(result);
    }

    // GET: api/incidents/1/rca
    [HttpGet("{id}/rca")]
    public async Task<IActionResult> GetRootCause(int id)
    {
        var incident = await _context.Incidents.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id);
        if (incident == null) return NotFound(new { message = "Incident not found." });

        return Ok(await _investigation.RootCauseAsync(incident));
    }

    // GET: api/incidents/1/recommendations
    [HttpGet("{id}/recommendations")]
    public async Task<IActionResult> GetRecommendations(int id)
    {
        var incident = await _context.Incidents.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == id);

        if (incident == null)
        {
            return NotFound(new
            {
                message = "Incident not found."
            });
        }

        var ctx = await _investigation.BuildContextAsync(incident);
        var structured = _fallback.Analyze(ctx);

        var recommendations = new List<string>();
        if (incident.Severity == "Critical")
            recommendations.Add("URGENT: Notify the responsible engineer and investigate immediately.");
        else if (incident.Severity == "High")
            recommendations.Add("Prioritise this incident for prompt investigation.");
        recommendations.AddRange(structured.InvestigationSteps);
        recommendations.AddRange(structured.Recommendations);

        return Ok(new IncidentRecommendationResponse
        {
            IncidentId = incident.Id,
            IncidentTitle = incident.Title,
            Category = incident.Category,
            Severity = incident.Severity,
            Recommendations = recommendations
        });
    }

    // PUT: api/incidents/1/status
    [HttpPut("{id}/status")]
    public async Task<IActionResult> UpdateIncidentStatus(
        int id,
        IncidentStatusRequest request)
    {
        string newStatus = request.Status == "In Progress" ? "Investigating" : request.Status;

        if (!Statuses.Contains(newStatus))
        {
            return BadRequest(new
            {
                message = $"Invalid status. Allowed values: {string.Join(", ", Statuses)}."
            });
        }

        var incident = await _context.Incidents
            .FirstOrDefaultAsync(i => i.Id == id);

        if (incident == null)
        {
            return NotFound(new
            {
                message = "Incident not found."
            });
        }

        string previous = incident.Status;
        if (previous == newStatus)
        {
            return Ok(new { incidentId = incident.Id, title = incident.Title, status = incident.Status, message = "Status unchanged." });
        }

        var now = DateTime.UtcNow;
        incident.Status = newStatus;
        incident.UpdatedAt = now;

        switch (newStatus)
        {
            case "Acknowledged":
            case "Investigating":
                incident.AcknowledgedAt ??= now;
                break;
            case "Resolved":
                incident.AcknowledgedAt ??= now;
                incident.ResolvedAt = now;
                break;
            case "Closed":
                incident.AcknowledgedAt ??= now;
                incident.ResolvedAt ??= now;
                incident.ClosedAt = now;
                break;
            case "Open":
                // Re-opened: clear resolution timestamps.
                incident.ResolvedAt = null;
                incident.ClosedAt = null;
                break;
        }

        await _context.SaveChangesAsync();

        string details = $"Status changed from {previous} to {newStatus}.";
        if (!string.IsNullOrWhiteSpace(request.Note)) details += $" Note: {request.Note.Trim()}";
        await LogAsync(incident.Id, "StatusChanged", details, request.Actor ?? "Operator");

        return Ok(new
        {
            incidentId = incident.Id,
            title = incident.Title,
            status = incident.Status,
            message = "Incident status updated successfully."
        });
    }

    // PUT: api/incidents/1/assign
    [HttpPut("{id}/assign")]
    public async Task<IActionResult> AssignEngineer(
        int id,
        IncidentAssignmentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.EngineerName))
        {
            return BadRequest(new
            {
                message = "Engineer name is required."
            });
        }

        var incident = await _context.Incidents
            .FirstOrDefaultAsync(i => i.Id == id);

        if (incident == null)
        {
            return NotFound(new
            {
                message = "Incident not found."
            });
        }

        string previous = incident.AssignedEngineer;
        incident.AssignedEngineer = request.EngineerName.Trim();
        incident.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await LogAsync(incident.Id, "Assigned", $"Assigned to {incident.AssignedEngineer} (was {previous}).", "Operator");

        return Ok(new
        {
            incidentId = incident.Id,
            title = incident.Title,
            assignedEngineer = incident.AssignedEngineer,
            message = "Engineer assigned successfully."
        });
    }

    // POST: api/incidents/1/assess – recalculate rule-based severity/priority (overrides respected)
    [HttpPost("{id}/assess")]
    public async Task<IActionResult> Reassess(int id)
    {
        var incident = await _context.Incidents.FirstOrDefaultAsync(i => i.Id == id);
        if (incident == null) return NotFound(new { message = "Incident not found." });

        var ctx = await _investigation.BuildContextAsync(incident);
        string before = $"{incident.Severity} / {incident.Priority}";
        IncidentAssessmentService.Apply(incident, ctx.Assessment);
        incident.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        await LogAsync(id, "Assessed", $"Rule-based reassessment: {before} → {incident.Severity} / {incident.Priority}.", "Aegis Rules");

        return Ok(new { incident, assessment = ctx.Assessment });
    }

    // PUT: api/incidents/1/assessment – human override of severity and/or priority
    [HttpPut("{id}/assessment")]
    public async Task<IActionResult> OverrideAssessment(int id, IncidentAssessmentOverrideRequest request)
    {
        var incident = await _context.Incidents.FirstOrDefaultAsync(i => i.Id == id);
        if (incident == null) return NotFound(new { message = "Incident not found." });

        string actor = string.IsNullOrWhiteSpace(request.Actor) ? "Operator" : request.Actor.Trim();

        if (request.ClearOverrides)
        {
            incident.SeverityOverridden = false;
            incident.PriorityOverridden = false;
            var ctx = await _investigation.BuildContextAsync(incident);
            IncidentAssessmentService.Apply(incident, ctx.Assessment);
            incident.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            await LogAsync(id, "Override", $"Overrides cleared; rule-based values restored: {incident.Severity} / {incident.Priority}.", actor);
            return Ok(new { incident, assessment = ctx.Assessment });
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
            return BadRequest(new { message = "A reason is required for a human override." });

        if (request.Severity != null && !IncidentAssessmentService.SeverityLevels.Contains(request.Severity))
            return BadRequest(new { message = $"Severity must be one of: {string.Join(", ", IncidentAssessmentService.SeverityLevels)}." });

        if (request.Priority != null && !IncidentAssessmentService.PriorityLevels.Contains(request.Priority))
            return BadRequest(new { message = $"Priority must be one of: {string.Join(", ", IncidentAssessmentService.PriorityLevels)}." });

        if (request.Severity == null && request.Priority == null)
            return BadRequest(new { message = "Provide a severity and/or priority to override." });

        var changes = new List<string>();
        if (request.Severity != null && request.Severity != incident.Severity)
        {
            changes.Add($"severity {incident.Severity} → {request.Severity}");
            incident.Severity = request.Severity;
            incident.SeverityOverridden = true;
        }
        if (request.Priority != null && request.Priority != incident.Priority)
        {
            changes.Add($"priority {incident.Priority} → {request.Priority}");
            incident.Priority = request.Priority;
            incident.PriorityOverridden = true;
        }

        if (changes.Count == 0)
            return Ok(new { incident, message = "No change." });

        incident.SeverityReason = (incident.SeverityReason ?? "") + (request.Severity != null ? $"\nHuman override by {actor}: {request.Reason.Trim()}" : "");
        incident.PriorityReason = (incident.PriorityReason ?? "") + (request.Priority != null ? $"\nHuman override by {actor}: {request.Reason.Trim()}" : "");
        incident.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        await LogAsync(id, "Override", $"Human override: {string.Join(", ", changes)}. Reason: {request.Reason.Trim()}", actor);

        return Ok(new { incident, message = "Override saved." });
    }

    // POST: api/incidents/1/notes
    [HttpPost("{id}/notes")]
    public async Task<IActionResult> AddNote(int id, IncidentNoteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Note)) return BadRequest(new { message = "Note text is required." });
        if (!await _context.Incidents.AnyAsync(i => i.Id == id)) return NotFound(new { message = "Incident not found." });

        var activity = await LogAsync(id, "Note", request.Note.Trim(), string.IsNullOrWhiteSpace(request.Actor) ? "Operator" : request.Actor.Trim());
        return Ok(activity);
    }

    // GET: api/incidents/1/activity
    [HttpGet("{id}/activity")]
    public async Task<IActionResult> GetActivity(int id)
    {
        var activity = await _context.IncidentActivities.AsNoTracking()
            .Where(a => a.IncidentId == id)
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync();
        return Ok(activity);
    }

    private async Task<IncidentActivity> LogAsync(int incidentId, string action, string details, string actor)
    {
        var activity = new IncidentActivity
        {
            IncidentId = incidentId,
            Action = action,
            Details = details,
            Actor = actor,
            Timestamp = DateTime.UtcNow
        };
        _context.IncidentActivities.Add(activity);
        await _context.SaveChangesAsync();
        return activity;
    }
}
