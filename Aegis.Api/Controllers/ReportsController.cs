using Aegis.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Aegis.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly AegisDbContext _context;

    public ReportsController(AegisDbContext context)
    {
        _context = context;
    }

    // GET: api/reports/summary?days=7
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] int days = 7)
    {
        days = Math.Clamp(days, 1, 90);
        var since = DateTime.UtcNow.Date.AddDays(-(days - 1));

        var incidents = await _context.Incidents.AsNoTracking()
            .Where(i => i.CreatedAt >= since)
            .ToListAsync();

        static double? AverageMinutes(IEnumerable<TimeSpan> spans)
        {
            var list = spans.ToList();
            return list.Count == 0 ? null : Math.Round(list.Average(s => s.TotalMinutes), 1);
        }

        var mtta = AverageMinutes(incidents.Where(i => i.AcknowledgedAt.HasValue).Select(i => i.AcknowledgedAt!.Value - i.CreatedAt));
        var mttr = AverageMinutes(incidents.Where(i => i.ResolvedAt.HasValue).Select(i => i.ResolvedAt!.Value - i.CreatedAt));

        object Group(Func<Models.Incident, string> key) => incidents
            .GroupBy(i => string.IsNullOrWhiteSpace(key(i)) ? "Unspecified" : key(i))
            .Select(g => new { label = g.Key, count = g.Count() })
            .OrderByDescending(g => g.count)
            .ToList();

        var daily = Enumerable.Range(0, days)
            .Select(d => since.AddDays(d))
            .Select(day => new
            {
                date = day,
                created = incidents.Count(i => i.CreatedAt.Date == day),
                resolved = incidents.Count(i => i.ResolvedAt.HasValue && i.ResolvedAt.Value.Date == day)
            });

        return Ok(new
        {
            days,
            since,
            total = incidents.Count,
            resolved = incidents.Count(i => i.Status is "Resolved" or "Closed"),
            active = incidents.Count(i => i.Status is not ("Resolved" or "Closed")),
            autoDetected = incidents.Count(i => i.Source is "Monitoring" or "Scenario"),
            analysed = incidents.Count(i => i.AIAnalyzedAt.HasValue),
            analysedByGemini = incidents.Count(i => i.AIAnalysisSource == "Gemini"),
            analysedByFallback = incidents.Count(i => i.AIAnalysisSource == "Fallback"),
            humanOverrides = incidents.Count(i => i.SeverityOverridden || i.PriorityOverridden),
            mttaMinutes = mtta,
            mttrMinutes = mttr,
            mttaSample = incidents.Count(i => i.AcknowledgedAt.HasValue),
            mttrSample = incidents.Count(i => i.ResolvedAt.HasValue),
            bySeverity = Group(i => i.Severity),
            byPriority = Group(i => i.Priority),
            byStatus = Group(i => i.Status == "In Progress" ? "Investigating" : i.Status),
            byCategory = Group(i => i.Category),
            bySource = Group(i => i.Source),
            byServer = Group(i => i.ServerName),
            daily
        });
    }
}
