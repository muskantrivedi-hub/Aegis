
namespace Aegis.Api.Models;

public class IncidentStatusRequest
{
    public string Status { get; set; } = string.Empty;

    public string? Note { get; set; }

    public string? Actor { get; set; }
}
