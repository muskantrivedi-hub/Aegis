
using Microsoft.EntityFrameworkCore;
using Aegis.Api.Data;
using Aegis.Api.Models;
using Aegis.Api.Services.Monitoring;

namespace Aegis.Api.Services;

/// <summary>
/// Simulated infrastructure telemetry. Nothing here touches real servers:
/// metrics are generated with a bounded random walk around per-role baselines,
/// optionally pushed towards scenario targets.
/// </summary>
public class ServerMonitoringService
{
    private readonly AegisDbContext _context;
    private readonly MonitoringState _state;

    private record Baseline(double Cpu, double Memory, double Disk, double Latency, double Loss, double Response);

    private static readonly Dictionary<string, Baseline> Baselines = new()
    {
        ["PAYMENT"] = new(35, 50, 55, 22, 0, 220),
        ["DATABASE"] = new(45, 60, 62, 8, 0, 40),
        ["WEB"] = new(30, 42, 45, 25, 0, 180),
        ["STORAGE"] = new(20, 35, 70, 12, 0, 60),
        ["NETWORK"] = new(25, 30, 30, 18, 0.1, 35),
        ["GENERAL"] = new(30, 45, 50, 20, 0, 150),
    };

    private static readonly (string Name, string Role)[] DefaultServers =
    {
        ("PAYMENT-SERVER-01", "PAYMENT"),
        ("DATABASE-SERVER-01", "DATABASE"),
        ("WEB-SERVER-01", "WEB"),
        ("STORAGE-SERVER-01", "STORAGE"),
        ("NETWORK-GATEWAY-01", "NETWORK"),
    };

    public ServerMonitoringService(AegisDbContext context, MonitoringState state)
    {
        _context = context;
        _state = state;
    }

    /// <summary>
    /// Returns the current server readings. Kept for the existing
    /// GET api/servers endpoint; it only seeds missing simulated servers
    /// and never changes readings.
    /// </summary>
    public async Task<List<Server>> GenerateServerMetrics()
    {
        return await EnsureServersAsync();
    }

    /// <summary>Adds any missing simulated servers and initialises the new metric fields on existing rows.</summary>
    public async Task<List<Server>> EnsureServersAsync()
    {
        if (_seeded)
            return await _context.Servers.OrderBy(s => s.Id).ToListAsync();

        // Several requests arrive in parallel when the UI loads; seed only once per process.
        await SeedLock.WaitAsync();
        try
        {
            var result = await SeedServersAsync();
            _seeded = true;
            return result;
        }
        finally
        {
            SeedLock.Release();
        }
    }

    private static readonly SemaphoreSlim SeedLock = new(1, 1);
    private static volatile bool _seeded;

    private async Task<List<Server>> SeedServersAsync()
    {
        var servers = await _context.Servers.OrderBy(s => s.Id).ToListAsync();
        bool changed = false;

        foreach (var (name, role) in DefaultServers)
        {
            if (servers.Any(s => s.ServerName.Equals(name, StringComparison.OrdinalIgnoreCase)))
                continue;

            var b = Baselines[role];
            var server = new Server
            {
                ServerName = name,
                Role = role,
                CpuUsage = b.Cpu,
                MemoryUsage = b.Memory,
                DiskUsage = b.Disk,
                NetworkLatencyMs = b.Latency,
                PacketLossPercent = b.Loss,
                ResponseTimeMs = b.Response,
                AvailabilityPercent = 100,
                IsOnline = true,
                HealthStatus = "Healthy",
                LastChecked = DateTime.UtcNow
            };
            _context.Servers.Add(server);
            servers.Add(server);
            changed = true;
        }

        foreach (var server in servers)
        {
            if (string.IsNullOrWhiteSpace(server.Role) || server.Role == "GENERAL")
            {
                string inferred = MonitoringThresholds.InferRole(server.ServerName);
                if (inferred != server.Role)
                {
                    server.Role = inferred;
                    changed = true;
                }
            }

            // Rows created before the upgrade have no network/response readings yet.
            if (server.ResponseTimeMs <= 0 && server.NetworkLatencyMs <= 0 && server.IsOnline)
            {
                var b = BaselineFor(server.Role);
                server.NetworkLatencyMs = b.Latency;
                server.PacketLossPercent = b.Loss;
                server.ResponseTimeMs = b.Response;
                server.AvailabilityPercent = 100;
                server.HealthStatus = MonitoringThresholds.HealthStatus(server);
                changed = true;
            }
        }

        if (changed) await _context.SaveChangesAsync();
        return servers;
    }

    /// <summary>Advances every simulated server by one monitoring cycle and saves the readings.</summary>
    public async Task<List<Server>> SimulateCycleAsync()
    {
        var servers = await EnsureServersAsync();

        foreach (var server in servers)
        {
            var scenario = _state.GetScenario(server.ServerName);

            if (scenario == null && Random.Shared.NextDouble() < _state.NaturalAnomalyChance)
            {
                var drift = ScenarioCatalog.NaturalDrifts[Random.Shared.Next(ScenarioCatalog.NaturalDrifts.Count)];
                scenario = new ActiveScenario
                {
                    Key = "natural-drift",
                    Name = drift.Name,
                    ServerRole = server.Role,
                    Effect = drift.Effect,
                    RemainingCycles = 5,
                    IsNaturalDrift = true
                };
                _state.SetScenario(server.ServerName, scenario);
                _state.AddEvent($"Autonomous anomaly started on {server.ServerName}: {drift.Name}.");
            }

            Evolve(server, scenario);

            if (scenario != null)
            {
                scenario.RemainingCycles--;
                if (scenario.RemainingCycles <= 0)
                {
                    _state.ClearScenario(server.ServerName);
                    _state.AddEvent($"{scenario.Name} on {server.ServerName} ended; metrics recovering.");
                }
            }
        }

        await _context.SaveChangesAsync();
        RecordSamples(servers);
        return servers;
    }

    /// <summary>Immediately applies scenario values so detection has evidence in the same request.</summary>
    public async Task<Server?> ApplyScenarioAsync(string serverName, ScenarioEffect effect)
    {
        var server = await _context.Servers.FirstOrDefaultAsync(s => s.ServerName == serverName);
        if (server == null) return null;

        if (effect.Cpu.HasValue) server.CpuUsage = effect.Cpu.Value;
        if (effect.Memory.HasValue) server.MemoryUsage = effect.Memory.Value;
        if (effect.Disk.HasValue) server.DiskUsage = effect.Disk.Value;
        if (effect.LatencyMs.HasValue) server.NetworkLatencyMs = effect.LatencyMs.Value;
        if (effect.PacketLoss.HasValue) server.PacketLossPercent = effect.PacketLoss.Value;
        if (effect.ResponseTimeMs.HasValue) server.ResponseTimeMs = effect.ResponseTimeMs.Value;
        if (effect.Availability.HasValue) server.AvailabilityPercent = effect.Availability.Value;
        if (effect.Online.HasValue) server.IsOnline = effect.Online.Value;
        if (!server.IsOnline) server.ResponseTimeMs = 0;

        server.LastChecked = DateTime.UtcNow;
        server.HealthStatus = MonitoringThresholds.HealthStatus(server);

        await _context.SaveChangesAsync();
        RecordSamples(new List<Server> { server });
        return server;
    }

    /// <summary>Returns every server to its healthy baseline (used by the scenario reset control).</summary>
    public async Task<List<Server>> ResetToBaselineAsync()
    {
        var servers = await EnsureServersAsync();
        foreach (var server in servers)
        {
            var b = BaselineFor(server.Role);
            server.CpuUsage = b.Cpu;
            server.MemoryUsage = b.Memory;
            server.DiskUsage = b.Disk;
            server.NetworkLatencyMs = b.Latency;
            server.PacketLossPercent = b.Loss;
            server.ResponseTimeMs = b.Response;
            server.AvailabilityPercent = 100;
            server.IsOnline = true;
            server.HealthStatus = "Healthy";
            server.LastChecked = DateTime.UtcNow;
        }
        await _context.SaveChangesAsync();
        RecordSamples(servers);
        return servers;
    }

    private void Evolve(Server server, ActiveScenario? scenario)
    {
        var b = BaselineFor(server.Role);
        var e = scenario?.Effect;
        double pull = scenario != null ? 0.6 : 0.35;

        server.CpuUsage = Step(server.CpuUsage, e?.Cpu ?? b.Cpu, pull, 4, 1, 100);
        server.MemoryUsage = Step(server.MemoryUsage, e?.Memory ?? b.Memory, pull, 2, 1, 100);
        server.DiskUsage = Step(server.DiskUsage, e?.Disk ?? b.Disk, pull * 0.8, 0.3, 1, 100);
        server.NetworkLatencyMs = Step(server.NetworkLatencyMs, e?.LatencyMs ?? b.Latency, pull, Math.Max(2, b.Latency * 0.15), 1, 5000);
        server.PacketLossPercent = Step(server.PacketLossPercent, e?.PacketLoss ?? b.Loss, pull, 0.05, 0, 100);
        server.ResponseTimeMs = Step(server.ResponseTimeMs, e?.ResponseTimeMs ?? b.Response, pull, Math.Max(5, b.Response * 0.1), 1, 60000);
        server.AvailabilityPercent = Step(server.AvailabilityPercent, e?.Availability ?? 100, pull, 0, 0, 100);
        bool wasOffline = !server.IsOnline;
        server.IsOnline = e?.Online ?? true;

        if (wasOffline && server.IsOnline)
        {
            // Host came back: health checks succeed again immediately.
            server.AvailabilityPercent = e?.Availability ?? 100;
            server.ResponseTimeMs = e?.ResponseTimeMs ?? b.Response;
        }

        if (!server.IsOnline)
        {
            server.AvailabilityPercent = 0;
            server.ResponseTimeMs = 0;
        }

        server.LastChecked = DateTime.UtcNow;
        server.HealthStatus = MonitoringThresholds.HealthStatus(server);
    }

    private static double Step(double current, double target, double pull, double noise, double min, double max)
    {
        double next = current + (target - current) * pull + (Random.Shared.NextDouble() * 2 - 1) * noise;
        if (Math.Abs(target - next) < 0.05) next = target;
        return Math.Round(Math.Clamp(next, min, max), 1);
    }

    private void RecordSamples(IEnumerable<Server> servers)
    {
        foreach (var s in servers)
        {
            _state.AddSample(s.ServerName, new MetricSample(
                DateTime.UtcNow, s.CpuUsage, s.MemoryUsage, s.DiskUsage,
                s.NetworkLatencyMs, s.PacketLossPercent, s.ResponseTimeMs,
                s.AvailabilityPercent, s.IsOnline));
        }
    }

    private static Baseline BaselineFor(string role) =>
        Baselines.TryGetValue(role, out var b) ? b : Baselines["GENERAL"];
}
