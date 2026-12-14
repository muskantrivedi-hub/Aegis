
using Aegis.Api.Data;
using Aegis.Api.Models;
using Aegis.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Aegis.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class IncidentsController : ControllerBase
{
    private readonly AegisDbContext _context;
    private readonly IncidentAnalysisService _analysisService;
    private readonly SeverityCalculationService _severityService;
    private readonly IncidentRecommendationService _recommendationService;
    private readonly GeminiAIService _geminiAIService;

    public IncidentsController(
    AegisDbContext context,
    IncidentAnalysisService analysisService,
    SeverityCalculationService severityService,
    IncidentRecommendationService recommendationService,
    GeminiAIService geminiAIService)
{
    _context = context;
    _analysisService = analysisService;
    _severityService = severityService;
    _recommendationService = recommendationService;
    _geminiAIService = geminiAIService;
}

    // GET: api/incidents
    [HttpGet]
    public async Task<IActionResult> GetIncidents()
    {
        var incidents = await _context.Incidents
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

    // POST: api/incidents
    [HttpPost]
    public async Task<IActionResult> CreateIncident(Incident incident)
    {
        incident.Id = 0;
        incident.CreatedAt = DateTime.UtcNow;
        incident.Status = "Open";

        _context.Incidents.Add(incident);
        await _context.SaveChangesAsync();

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
        IncidentAnalysisRequest request)
    {
        var values = new[]
        {
            request.AvailabilityImpact,
            request.AffectedUsers,
            request.BusinessImportance,
            request.TechnicalSeverity
        };

        if (values.Any(v => v < 0 || v > 100))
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

        string category = _analysisService.ClassifyIncident(incident.Description);

double score = _severityService.CalculateSeverityScore(
    request.AvailabilityImpact,
    request.AffectedUsers,
    request.BusinessImportance,
    request.TechnicalSeverity
);

string severity = _severityService.GetSeverityLevel(score);
string priority = _severityService.GetPriority(severity);

// Get AI analysis from Gemini
string aiAnalysis;

try
{
    aiAnalysis = await _geminiAIService.AnalyzeIncidentAsync(
        incident.Title,
        incident.Description,
        incident.ServerName
    );
}
catch (Exception ex)
{
    Console.WriteLine(
        $"GEMINI ERROR: {ex.GetType().Name} - {ex.Message}"
    );

    Console.WriteLine(
        "Using Aegis rule-based recommendation engine as fallback."
    );

    var fallback = _recommendationService.GenerateRecommendations(incident);

    aiAnalysis =
        "AI SERVICE STATUS: Gemini temporarily unavailable.\n\n" +
        "AEGIS FALLBACK ANALYSIS:\n\n" +
        "Incident Category: " + fallback.Category + "\n" +
        "Severity: " + fallback.Severity + "\n\n" +
        "Recommended Troubleshooting Steps:\n" +
        string.Join("\n", fallback.Recommendations.Select(
            (recommendation, index) => $"{index + 1}. {recommendation}"
        )) +
        "\n\nSafety Note: " + fallback.SafetyNote;
}
        incident.Category = category;
        incident.Severity = severity;
        incident.Priority = priority;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            incidentId = incident.Id,
            incidentTitle = incident.Title,
            category = category,
            severityScore = score,
            severity = severity,
            priority = priority,
            status = incident.Status,
            aiAnalysis,
            message = "Incident analysis completed successfully."
        });
    }
    // GET: api/incidents/1/recommendations
[HttpGet("{id}/recommendations")]
public async Task<IActionResult> GetRecommendations(int id)
{
    var incident = await _context.Incidents
        .FirstOrDefaultAsync(i => i.Id == id);

    if (incident == null)
    {
        return NotFound(new
        {
            message = "Incident not found."
        });
    }

    var response = _recommendationService
        .GenerateRecommendations(incident);

    return Ok(response);
}

// PUT: api/incidents/1/status
[HttpPut("{id}/status")]
public async Task<IActionResult> UpdateIncidentStatus(
    int id,
    IncidentStatusRequest request)
{
    var allowedStatuses = new[]
    {
        "Open",
        "Acknowledged",
        "In Progress",
        "Resolved",
        "Closed"
    };

    if (!allowedStatuses.Contains(request.Status))
    {
        return BadRequest(new
        {
            message = "Invalid status. Please provide a valid incident status."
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

    incident.Status = request.Status;

    await _context.SaveChangesAsync();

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

    incident.AssignedEngineer = request.EngineerName.Trim();

    await _context.SaveChangesAsync();

    return Ok(new
    {
        incidentId = incident.Id,
        title = incident.Title,
        assignedEngineer = incident.AssignedEngineer,
        message = "Engineer assigned successfully."
    });
}

}
