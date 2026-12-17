using System.Text;
using Aegis.Api.Services.Monitoring;

namespace Aegis.Api.Services.AI;

public class RootCauseHypothesis
{
    public string Title { get; set; } = string.Empty;
    public string Rationale { get; set; } = string.Empty;
    public string Likelihood { get; set; } = "Possible";
}

public class StructuredAnalysis
{
    public string Summary { get; set; } = string.Empty;
    public List<string> Evidence { get; set; } = new();
    public List<RootCauseHypothesis> Hypotheses { get; set; } = new();
    public string BusinessImpact { get; set; } = string.Empty;
    public List<string> SeverityReasoning { get; set; } = new();
    public List<string> InvestigationSteps { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public List<string> Limitations { get; set; } = new();

    public string ToText()
    {
        var sb = new StringBuilder();
        sb.AppendLine("## 1. Incident Summary");
        sb.AppendLine(Summary).AppendLine();
        sb.AppendLine("## 2. Observed Evidence");
        Evidence.ForEach(e => sb.AppendLine($"- {e}"));
        sb.AppendLine();
        sb.AppendLine("## 3. Root-Cause Hypotheses (unconfirmed)");
        for (int i = 0; i < Hypotheses.Count; i++)
            sb.AppendLine($"{i + 1}. [{Hypotheses[i].Likelihood}] {Hypotheses[i].Title} – {Hypotheses[i].Rationale}");
        sb.AppendLine();
        sb.AppendLine("## 4. Business Impact");
        sb.AppendLine(BusinessImpact).AppendLine();
        sb.AppendLine("## 5. Severity and Priority Reasoning");
        SeverityReasoning.ForEach(r => sb.AppendLine($"- {r}"));
        sb.AppendLine();
        sb.AppendLine("## 6. Investigation Steps");
        for (int i = 0; i < InvestigationSteps.Count; i++) sb.AppendLine($"{i + 1}. {InvestigationSteps[i]}");
        sb.AppendLine();
        sb.AppendLine("## 7. Resolution Recommendations (require human approval)");
        for (int i = 0; i < Recommendations.Count; i++) sb.AppendLine($"{i + 1}. {Recommendations[i]}");
        sb.AppendLine();
        sb.AppendLine("## 8. Confidence and Limitations");
        Limitations.ForEach(l => sb.AppendLine($"- {l}"));
        return sb.ToString().TrimEnd();
    }
}

/// <summary>
/// Deterministic, context-aware analysis used when Gemini is not configured or fails.
/// It only reasons from evidence Aegis actually holds and labels every cause as a hypothesis.
/// </summary>
public class FallbackAnalysisEngine
{
    private record Playbook(
        (string Title, string Rationale)[] Hypotheses,
        string[] Investigation,
        string[] Remediation);

    private static readonly Dictionary<string, Playbook> Playbooks = new()
    {
        ["cpu"] = new(
            new[]
            {
                ("Runaway or stuck process consuming CPU", "CPU is above threshold while other resources may be normal."),
                ("Traffic surge beyond current capacity", "Sustained load would raise CPU and response time together."),
                ("Inefficient code path or recent deployment regression", "A new release can introduce expensive loops or queries."),
            },
            new[]
            {
                "List top processes by CPU on {server} and record the process IDs and owners.",
                "Compare request rate and response time for {server} against the last normal period.",
                "Check deployment and configuration change history for {server} in the last 24 hours.",
            },
            new[]
            {
                "If a single process is responsible, restart or recycle it after confirming it is safe to do so.",
                "If load-driven, scale out the tier or enable rate limiting while the cause is confirmed.",
                "If a release is implicated, plan a controlled rollback through change management.",
            }),
        ["memory"] = new(
            new[]
            {
                ("Memory leak in the application process", "Memory rising steadily without matching load suggests unreleased objects."),
                ("Cache or session growth without eviction", "Unbounded caches gradually consume available memory."),
                ("Workload larger than provisioned memory", "Legitimate demand may exceed the configured capacity."),
            },
            new[]
            {
                "Capture memory usage per process on {server} and identify the largest consumers.",
                "Review garbage-collection / heap metrics and application logs for out-of-memory warnings.",
                "Compare memory trend with request volume to distinguish leak from load.",
            },
            new[]
            {
                "Schedule a controlled restart of the affected service to recover memory (approved maintenance).",
                "Cap cache sizes or session lifetimes if they are confirmed as the cause.",
                "Raise a defect for the development team if a leak is confirmed; add memory alerts at 80%.",
            }),
        ["disk"] = new(
            new[]
            {
                ("Log files or backups accumulating without rotation", "Disk usage grows steadily on storage volumes when rotation fails."),
                ("Large temporary or export files left behind", "Batch jobs can leave large files on the volume."),
                ("Capacity planning gap", "Normal data growth may have reached provisioned capacity."),
            },
            new[]
            {
                "Identify the largest directories and files on {server}.",
                "Verify log-rotation and backup-retention jobs ran successfully.",
                "Check growth rate over the last days to estimate time until the volume is full.",
            },
            new[]
            {
                "Archive or remove confirmed-obsolete files after approval from the data owner.",
                "Fix or re-enable log rotation and backup retention policies.",
                "Request additional capacity if growth is legitimate.",
            }),
        ["latency"] = new(
            new[]
            {
                ("Network congestion or saturated link", "High latency without packet loss often indicates congestion."),
                ("Routing or DNS change", "A path change can add latency between tiers."),
                ("Overloaded downstream dependency", "A slow dependency can appear as network delay."),
            },
            new[]
            {
                "Measure round-trip time from {server} to its main dependencies.",
                "Review interface utilisation and recent routing / firewall changes.",
                "Check whether other servers show the same latency increase (shared path).",
            },
            new[]
            {
                "Re-route or prioritise critical traffic once the congested path is confirmed.",
                "Revert a recent network change through change management if it is implicated.",
            }),
        ["packetloss"] = new(
            new[]
            {
                ("Faulty interface, cable or upstream link", "Sustained packet loss usually points to a physical or link-level fault."),
                ("Gateway or firewall overload", "Dropped packets occur when a device exceeds its throughput."),
                ("Misconfiguration after a network change", "MTU or routing errors can cause loss."),
            },
            new[]
            {
                "Check interface error and drop counters on {server}.",
                "Trace the path to identify where loss begins.",
                "Review network change records and device CPU on the gateway.",
            },
            new[]
            {
                "Fail over to a redundant link or gateway if one is available (with approval).",
                "Engage the network team / provider with the trace results.",
            }),
        ["responsetime"] = new(
            new[]
            {
                ("Slow dependency (database, payment provider or external API)", "Response time is high; check whether resources on the server itself are normal."),
                ("Thread-pool or connection-pool exhaustion", "Requests queue when workers or connections run out."),
                ("Application regression after deployment", "Code changes can introduce slow paths."),
            },
            new[]
            {
                "Break down response time for {server} by endpoint and by dependency call.",
                "Check connection-pool, thread-pool and queue metrics.",
                "Correlate the start time with deployments and with incidents on dependent servers.",
            },
            new[]
            {
                "Increase timeouts/pool limits only as a temporary measure once exhaustion is confirmed.",
                "Roll back a recent release through change management if it is implicated.",
                "Fix or fail over the slow dependency once identified.",
            }),
        ["availability"] = new(
            new[]
            {
                ("Partial service failure (some instances unhealthy)", "Availability is reduced but the server still responds."),
                ("Dependency outage affecting a share of requests", "Requests depending on a failed component fail."),
                ("Health-check or load-balancer misconfiguration", "Instances can be marked unhealthy incorrectly."),
            },
            new[]
            {
                "Check which instances or endpoints of {server} are failing health checks.",
                "Review error rates and the status of upstream dependencies.",
                "Verify load-balancer health-check configuration.",
            },
            new[]
            {
                "Remove unhealthy instances from rotation and restore capacity (with approval).",
                "Activate the documented failover or degraded-mode procedure for this service.",
            }),
        [MonitoringThresholds.OfflineKey] = new(
            new[]
            {
                ("Service or host crash", "The server stopped responding to health checks."),
                ("Network isolation of the host", "The host may be running but unreachable."),
                ("Planned maintenance or restart not communicated", "Unannounced maintenance can appear as an outage."),
            },
            new[]
            {
                "Confirm reachability of {server} from a second location (ping / port check).",
                "Check the host console / hypervisor and service logs for crash or shutdown events.",
                "Verify the change calendar for planned maintenance.",
            },
            new[]
            {
                "Follow the service recovery runbook (restart or failover) after approval.",
                "Notify dependent service owners and stakeholders of the outage.",
            }),
        ["Database"] = new(
            new[]
            {
                ("Blocking queries or deadlocks", "Database incidents frequently stem from lock contention."),
                ("Connection-pool exhaustion", "Applications cannot obtain connections under load."),
                ("Resource pressure on the database host", "CPU, memory or I/O saturation slows queries."),
            },
            new[]
            {
                "Check active sessions, blocking chains and long-running queries.",
                "Review connection counts against the configured pool size.",
                "Review database error log for failovers or I/O warnings.",
            },
            new[]
            {
                "Terminate a confirmed blocking session only with DBA approval.",
                "Tune or index the slow query identified during investigation.",
            }),
        ["Network"] = new(
            new[]
            {
                ("Connectivity fault between tiers", "Reported symptoms indicate a network path problem."),
                ("Firewall or DNS change", "Recent configuration changes commonly break connectivity."),
            },
            new[]
            {
                "Test connectivity and name resolution from the affected server.",
                "Review recent firewall, DNS and routing changes.",
            },
            new[] { "Revert a confirmed faulty network change through change management." }),
        ["Security"] = new(
            new[]
            {
                ("Unauthorised access attempt", "The report mentions security-related symptoms."),
                ("Compromised or misused credentials", "Unusual access may indicate credential misuse."),
            },
            new[]
            {
                "Preserve logs and review authentication and access records.",
                "Identify affected accounts, source addresses and time window.",
            },
            new[]
            {
                "Follow the organisation's security incident response procedure.",
                "Disable or reset affected credentials only via the security team.",
            }),
        ["Storage"] = new(
            new[] { ("Storage capacity or I/O problem", "The report refers to storage symptoms.") },
            new[] { "Check volume capacity, I/O latency and backup job status on {server}." },
            new[] { "Free or extend capacity after approval; repair failed backup jobs." }),
        ["Server"] = new(
            new[] { ("Resource exhaustion on the host", "The report refers to server resource symptoms.") },
            new[] { "Check CPU, memory and disk utilisation and the system event log on {server}." },
            new[] { "Recover resources through an approved restart or scale-out." }),
        ["Application"] = new(
            new[]
            {
                ("Application error or regression", "Application-level symptoms are reported."),
                ("Failing downstream dependency", "Payment, database or API dependencies may be failing."),
            },
            new[]
            {
                "Review application error logs and HTTP error rates for {server}.",
                "Check recent deployments and the health of dependencies.",
            },
            new[] { "Roll back or hot-fix a confirmed faulty release through change management." }),
        ["Unclassified"] = new(
            new[] { ("Insufficient information to form a specific hypothesis", "The incident report lacks technical detail.") },
            new[]
            {
                "Collect symptoms: affected users, error messages, start time and recent changes.",
                "Identify the affected server and add it to the incident record.",
            },
            new[] { "Escalate to the on-call engineer once more detail is gathered." }),
    };

    public StructuredAnalysis Analyze(IncidentContext ctx)
    {
        var i = ctx.Incident;
        var analysis = new StructuredAnalysis();
        string server = string.IsNullOrWhiteSpace(i.ServerName) ? "the affected server" : i.ServerName;

        // ---- Evidence (facts only) ----
        analysis.Evidence.Add($"Reported: \"{i.Title}\" – {Truncate(i.Description, 220)}");
        if (ctx.TriggerMetric != null)
            analysis.Evidence.Add($"Peak reading at detection: {MetricLabel(ctx.TriggerMetric, ctx.TriggerValue)} ({ctx.TriggerLevel}) on {server}{(ctx.Scenario != null ? $", raised by simulator scenario '{ctx.Scenario}'" : "")}.");
        if (ctx.Server != null)
        {
            var s = ctx.Server;
            analysis.Evidence.Add(s.IsOnline
                ? $"Current simulated readings on {s.ServerName}: CPU {s.CpuUsage}%, memory {s.MemoryUsage}%, disk {s.DiskUsage}%, latency {s.NetworkLatencyMs} ms, packet loss {s.PacketLossPercent}%, response {s.ResponseTimeMs} ms, availability {s.AvailabilityPercent}%."
                : $"{s.ServerName} is currently offline in simulated monitoring.");
            analysis.Evidence.Add(ctx.CurrentConditions.Count == 0
                ? "No thresholds are currently breached on this server (condition may have cleared)."
                : "Currently breached: " + string.Join("; ", ctx.CurrentConditions.Select(c => $"{c.MetricName} {c.Level} ({c.Value}{c.Unit})")) + ".");
        }
        else
        {
            analysis.Evidence.Add($"No monitoring data is available for '{server}'; analysis is based on the report text only.");
        }
        var relatedOther = ctx.RelatedIncidents.Where(r => r.ServerName != i.ServerName).ToList();
        if (relatedOther.Count > 0)
            analysis.Evidence.Add($"{relatedOther.Count} other unresolved incident(s) on other servers in the last 2 hours: " +
                                  string.Join(", ", relatedOther.Take(4).Select(r => $"{r.ServerName} ({r.Title})")) + ".");

        // ---- Hypotheses ----
        var keys = new List<string>();
        if (ctx.TriggerMetric != null) keys.Add(ctx.TriggerMetric);
        keys.AddRange(ctx.CurrentConditions.Select(c => c.MetricKey).Where(k => !keys.Contains(k)));
        // Availability, offline and response time are symptoms; resource and network
        // breaches are more likely causes, so rank them first.
        var symptomKeys = new[] { "availability", "responsetime", MonitoringThresholds.OfflineKey };
        keys = keys.OrderBy(k => symptomKeys.Contains(k) ? 1 : 0).ToList();
        string? roleKey = ctx.Role switch
        {
            "DATABASE" => "Database",
            "NETWORK" => keys.Any(k => k is "latency" or "packetloss") ? null : "packetloss",
            "STORAGE" => keys.Contains("disk") ? null : "Storage",
            _ => null
        };
        if (roleKey != null && !keys.Contains(roleKey))
        {
            // Network/storage causes outrank generic availability symptoms on those roles;
            // an offline database keeps "host crash" first and adds database causes second.
            bool leadWithRole = roleKey != "Database" && keys.Count > 0 && symptomKeys.Contains(keys[0]);
            keys.Insert(leadWithRole ? 0 : Math.Min(1, keys.Count), roleKey);
        }
        if (keys.Count == 0) keys.Add(Playbooks.ContainsKey(i.Category) ? i.Category : "Unclassified");

        string text = $"{i.Title} {i.Description}".ToLowerInvariant();
        bool primary = true;
        foreach (var key in keys.Take(2))
        {
            if (!Playbooks.TryGetValue(key, out var pb)) continue;
            foreach (var (title, rationale) in pb.Hypotheses)
            {
                if (analysis.Hypotheses.Any(h => h.Title == title)) continue;
                analysis.Hypotheses.Add(new RootCauseHypothesis
                {
                    Title = title,
                    Rationale = rationale,
                    Likelihood = primary && analysis.Hypotheses.Count == 0 ? "More likely" : "Possible"
                });
            }
            analysis.InvestigationSteps.AddRange(pb.Investigation.Select(s => s.Replace("{server}", server)));
            analysis.Recommendations.AddRange(pb.Remediation);
            primary = false;
        }

        // Context-specific refinements based on actual evidence.
        var s2 = ctx.Server;
        if (s2 != null && ctx.TriggerMetric == "responsetime" && s2.IsOnline && s2.CpuUsage < 80 && s2.MemoryUsage < 80)
        {
            analysis.Hypotheses.Insert(0, new RootCauseHypothesis
            {
                Title = "Slow downstream dependency rather than local resource exhaustion",
                Rationale = $"Response time is high while CPU ({s2.CpuUsage}%) and memory ({s2.MemoryUsage}%) on {s2.ServerName} are within normal range.",
                Likelihood = "More likely"
            });
            analysis.Hypotheses.Skip(1).ToList().ForEach(h => h.Likelihood = "Possible");
        }
        if (ctx.Role != "DATABASE" && ctx.RelatedIncidents.Any(r => r.ServerName.Contains("DATABASE", StringComparison.OrdinalIgnoreCase)))
        {
            analysis.Hypotheses.Add(new RootCauseHypothesis
            {
                Title = "Knock-on effect of the concurrent database incident",
                Rationale = "An unresolved database incident exists in the same time window; dependent tiers often degrade as a result.",
                Likelihood = "Possible"
            });
        }
        if (ctx.Role != "NETWORK" && ctx.RelatedIncidents.Any(r => r.ServerName.Contains("NETWORK", StringComparison.OrdinalIgnoreCase)))
        {
            analysis.Hypotheses.Add(new RootCauseHypothesis
            {
                Title = "Knock-on effect of the concurrent network incident",
                Rationale = "A network gateway incident is open in the same window and affects all tiers.",
                Likelihood = "Possible"
            });
        }
        if (text.Contains("payment") || ctx.Role == "PAYMENT")
        {
            analysis.InvestigationSteps.Add("Check the payment provider status page and the transaction failure/decline rate.");
        }
        if (text.Contains("deploy") || text.Contains("release") || text.Contains("update"))
        {
            analysis.Hypotheses.Insert(0, new RootCauseHypothesis
            {
                Title = "Recent deployment or configuration change",
                Rationale = "The report mentions a deployment/update close to the start of the incident.",
                Likelihood = "More likely"
            });
        }

        // ---- Summary / impact / reasoning ----
        analysis.Summary =
            $"{i.Severity} {i.Category.ToLowerInvariant()} incident on {server} ({ctx.Role}). " +
            (ctx.TriggerMetric != null
                ? $"Detected by {(i.Source == "Scenario" ? "the scenario simulator" : "simulated monitoring")} when {MetricLabel(ctx.TriggerMetric, ctx.TriggerValue)} ({ctx.TriggerLevel}). "
                : $"Reported manually. ") +
            $"Current status: {i.Status}.";

        analysis.BusinessImpact = ctx.Role switch
        {
            "PAYMENT" => $"Payment processing on {server} is affected: customers may be unable to complete transactions, causing direct revenue loss and support contacts.",
            "DATABASE" => $"The primary database ({server}) is a shared dependency; payment and web services that rely on it are likely degraded.",
            "WEB" => $"The customer-facing web tier ({server}) is affected: users may see slow pages or errors.",
            "STORAGE" => $"Storage on {server} is affected: backups, file uploads and log writing may fail if capacity runs out.",
            "NETWORK" => $"The network gateway ({server}) is a shared dependency: all tiers may experience latency or connection failures.",
            _ => $"Impact on {server} has not been established; confirm affected users and services."
        };

        analysis.SeverityReasoning.Add($"Severity {ctx.Assessment.Severity}: " + string.Join(" ", ctx.Assessment.SeverityReasons));
        analysis.SeverityReasoning.Add($"Priority {ctx.Assessment.Priority}: " + string.Join(" ", ctx.Assessment.PriorityReasons));

        analysis.Recommendations.Add("Record the confirmed root cause and actions in the incident activity log before resolving.");

        analysis.Limitations.Add("Generated by the Aegis rule-based engine (not Gemini). Hypotheses are derived from thresholds and keywords, not from direct access to servers.");
        analysis.Limitations.Add("Metrics are simulated. No root cause is confirmed until an engineer verifies it.");
        analysis.Limitations.Add("No remediation has been executed. All actions require human approval and change management.");

        analysis.InvestigationSteps = analysis.InvestigationSteps.Distinct().ToList();
        analysis.Recommendations = analysis.Recommendations.Distinct().ToList();
        return analysis;
    }

    private static string MetricLabel(string? key, double? value)
    {
        if (key == MonitoringThresholds.OfflineKey) return "the server stopped responding (offline)";
        var t = key == null ? null : MonitoringThresholds.Find(key);
        return t == null ? $"{key} reached {value}" : $"{t.DisplayName.ToLowerInvariant()} reached {value}{t.Unit}";
    }

    private static string Truncate(string value, int length) =>
        value.Length <= length ? value : value[..length] + "…";
}
