import { Component, OnInit, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IncidentService, MetricSample, Scenario } from '../services/incident.service';
import { OpsStore, fmt } from '../services/ops-store';
import { Sparkline } from '../shared/charts';

interface MetricView {
  key: keyof MetricSample;
  label: string;
  unit: string;
  warn: number;
  crit: number;
  max: number | null;
  lowerIsWorse?: boolean;
}

@Component({
  selector: 'aegis-monitoring',
  standalone: true,
  imports: [RouterLink, Sparkline],
  template: `
  <div class="page-heading">
    <div>
      <div class="eyebrow">SIMULATED INFRASTRUCTURE</div>
      <h1>Live Monitoring<span>.</span></h1>
      <p>Simulated telemetry for PAYMENT, DATABASE, WEB, STORAGE and NETWORK servers. Threshold breaches create incidents automatically.</p>
    </div>
  </div>

  <section class="panel control-panel">
    <div class="control-state">
      <span [class]="'live-dot big state-' + state().toLowerCase()"></span>
      <div>
        <strong>Monitoring {{ state() }}</strong>
        @if (store.monitoring(); as m) {
        <p class="muted small">Every {{ m.intervalSeconds }}s · {{ m.cycleCount }} cycles · {{ m.incidentsCreated }} incidents created · last cycle {{ fmt.ago(m.lastCycleAt) }}</p>
        }
      </div>
    </div>
    <div class="control-buttons">
      @if (state() === 'Stopped') {
      <button class="btn btn-primary" [disabled]="busy()" (click)="control('start')">▶ Start</button>
      }
      @if (state() === 'Running') {
      <button class="btn" [disabled]="busy()" (click)="control('pause')">❚❚ Pause</button>
      }
      @if (state() === 'Paused') {
      <button class="btn btn-primary" [disabled]="busy()" (click)="control('resume')">▶ Resume</button>
      }
      @if (state() !== 'Stopped') {
      <button class="btn" [disabled]="busy()" (click)="control('stop')">■ Stop</button>
      }
      <button class="btn" [disabled]="busy()" (click)="control('cycle')" title="Run a single monitoring cycle now">Run one cycle</button>
      <button class="btn btn-ghost" [disabled]="busy()" (click)="control('reset')" title="Clear scenarios and restore baseline metrics. Incidents are kept.">Reset metrics</button>
    </div>
  </section>

  <section class="panel">
    <div class="panel-heading">
      <div>
        <h3>Scenario simulator</h3>
        <p>Each scenario injects simulated evidence, runs detection immediately and saves incidents to SQL Server. Re-triggering an active condition does not create duplicates.</p>
      </div>
    </div>
    <div class="scenario-grid">
      @for (s of scenarios(); track s.key) {
      <article class="scenario-card" [class.active]="isActive(s.key)">
        <div class="scenario-top">
          <strong>{{ s.name }}</strong>
          <span class="tag">{{ s.targetRole }}</span>
        </div>
        <p>{{ s.description }}</p>
        <small class="muted">Expect: {{ s.expectedConditions }}</small>
        <button class="btn btn-small" [disabled]="busy()" (click)="trigger(s)">
          {{ triggering() === s.key ? 'Simulating…' : (isActive(s.key) ? 'Re-trigger' : 'Trigger scenario') }}
        </button>
      </article>
      }
    </div>
    @if (lastResult(); as r) {
    <div class="result-box">
      <strong>{{ r.message }}</strong>
      @for (i of r.createdIncidents; track i.id) {
      <div class="result-line">
        <a [routerLink]="'/incidents'" [queryParams]="{ id: i.id }" class="mono">{{ fmt.id(i.id) }}</a>
        {{ i.title }}
        <span [class]="'badge sev-' + fmt.slug(i.severity)">{{ i.severity }}</span>
        <span class="mono small">{{ fmt.priorityShort(i.priority) }}</span>
      </div>
      }
    </div>
    }
  </section>

  <div class="server-grid">
    @for (s of store.servers(); track s.id) {
    <article class="server-card" [class]="'server-card health-border-' + fmt.slug(s.isOnline ? s.healthStatus : 'critical')">
      <div class="server-card-top">
        <div>
          <h4>{{ s.serverName }}</h4>
          <small class="muted">{{ s.role }}</small>
        </div>
        <span [class]="'badge health-' + fmt.slug(s.isOnline ? s.healthStatus : 'Critical')">{{ s.isOnline ? s.healthStatus : 'Offline' }}</span>
      </div>
      @if (scenarioFor(s.serverName); as sc) {
      <div class="scenario-flag">{{ sc.isNaturalDrift ? 'Autonomous anomaly' : 'Scenario' }}: {{ sc.name }} · {{ sc.remainingCycles }} cycles left</div>
      }
      @for (m of metrics; track m.key) {
      <div class="metric-row">
        <div class="metric-head">
          <span>{{ m.label }}</span>
          <strong [class]="'metric-value lvl-' + level(m, current(s, m))">{{ s.isOnline || m.key === 'availability' ? current(s, m) + m.unit : '—' }}</strong>
        </div>
        <aegis-sparkline [values]="series(s.serverName, m.key)" [max]="m.max" [warn]="m.warn" [crit]="m.crit"
          [color]="color(m, current(s, m))" [height]="30" [label]="m.label + ' trend'" />
      </div>
      }
      <small class="muted">Last checked {{ fmt.time(s.lastChecked) }}</small>
    </article>
    }
  </div>

  <div class="grid-2">
    <section class="panel">
      <div class="panel-heading"><div><h3>Detection thresholds</h3><p>Rules applied every monitoring cycle</p></div></div>
      <table class="table">
        <thead><tr><th>Metric</th><th>Warning</th><th>Critical</th></tr></thead>
        <tbody>
          @for (t of store.monitoring()?.thresholds ?? []; track t.key) {
          <tr>
            <td>{{ t.displayName }}</td>
            <td class="mono">{{ t.higherIsWorse ? '≥' : '≤' }} {{ t.warning }}{{ t.unit === '%' ? '%' : ' ' + t.unit }}</td>
            <td class="mono">{{ t.higherIsWorse ? '≥' : '≤' }} {{ t.critical }}{{ t.unit === '%' ? '%' : ' ' + t.unit }}</td>
          </tr>
          }
          <tr><td>Health check</td><td class="mono">—</td><td class="mono">server offline</td></tr>
        </tbody>
      </table>
    </section>
    <section class="panel">
      <div class="panel-heading"><div><h3>Engine events</h3><p>Most recent first (in-memory)</p></div></div>
      <ul class="event-list">
        @for (e of store.monitoring()?.events ?? []; track $index) {
        <li><span class="mono small muted">{{ timeOnly(e.timestamp) }}</span> {{ e.message }}</li>
        } @empty {
        <li class="muted small">No events yet. Start monitoring or trigger a scenario.</li>
        }
      </ul>
    </section>
  </div>
  `
})
export class MonitoringPage implements OnInit {
  readonly fmt = fmt;
  readonly scenarios = signal<Scenario[]>([]);
  readonly busy = signal(false);
  readonly triggering = signal<string | null>(null);
  readonly lastResult = signal<any>(null);
  readonly state = computed(() => this.store.monitoring()?.state ?? 'Stopped');

  readonly metrics: MetricView[] = [
    { key: 'cpu', label: 'CPU', unit: '%', warn: 80, crit: 90, max: 100 },
    { key: 'memory', label: 'Memory', unit: '%', warn: 80, crit: 90, max: 100 },
    { key: 'disk', label: 'Disk', unit: '%', warn: 85, crit: 95, max: 100 },
    { key: 'latencyMs', label: 'Network latency', unit: ' ms', warn: 150, crit: 400, max: null },
    { key: 'packetLoss', label: 'Packet loss', unit: '%', warn: 2, crit: 10, max: null },
    { key: 'responseTimeMs', label: 'Response time', unit: ' ms', warn: 1500, crit: 4000, max: null },
    { key: 'availability', label: 'Availability', unit: '%', warn: 99, crit: 95, max: 100, lowerIsWorse: true }
  ];

  constructor(readonly store: OpsStore, private api: IncidentService) { }

  ngOnInit(): void {
    this.api.getScenarios().subscribe({ next: s => this.scenarios.set(s) });
    this.store.refreshMonitoring();
    this.store.refreshServers();
  }

  control(action: 'start' | 'pause' | 'resume' | 'stop' | 'cycle' | 'reset'): void {
    this.busy.set(true);
    this.api.controlMonitoring(action).subscribe({
      next: r => {
        this.busy.set(false);
        const messages: Record<string, string> = {
          start: 'Monitoring started.', pause: 'Monitoring paused.', resume: 'Monitoring resumed.',
          stop: 'Monitoring stopped.', reset: 'Metrics restored to baseline. Incidents were kept.',
          cycle: `Cycle complete: ${r?.newIncidents ?? 0} new incident(s).`
        };
        this.store.notify(messages[action]);
        this.store.refreshAll();
      },
      error: e => {
        this.busy.set(false);
        this.store.notify(e.error?.message ?? 'Monitoring control failed.', 'error');
      }
    });
  }

  trigger(s: Scenario): void {
    this.busy.set(true);
    this.triggering.set(s.key);
    this.api.triggerScenario(s.key).subscribe({
      next: r => {
        this.busy.set(false);
        this.triggering.set(null);
        this.lastResult.set(r);
        this.store.notify(r.message);
        this.store.refreshAll();
      },
      error: e => {
        this.busy.set(false);
        this.triggering.set(null);
        this.store.notify(e.error?.message ?? 'Scenario failed.', 'error');
      }
    });
  }

  isActive(key: string): boolean {
    return (this.store.monitoring()?.activeScenarios ?? []).some(s => s.key === key);
  }

  scenarioFor(server: string) {
    return (this.store.monitoring()?.activeScenarios ?? []).find(s => s.server === server) ?? null;
  }

  series(server: string, key: keyof MetricSample): number[] {
    return (this.store.history()[server] ?? []).slice(-40).map(s => Number(s[key]));
  }

  current(s: any, m: MetricView): number {
    const map: Record<string, number> = {
      cpu: s.cpuUsage, memory: s.memoryUsage, disk: s.diskUsage, latencyMs: s.networkLatencyMs ?? 0,
      packetLoss: s.packetLossPercent ?? 0, responseTimeMs: s.responseTimeMs ?? 0, availability: s.availabilityPercent ?? 100
    };
    return map[m.key as string] ?? 0;
  }

  level(m: MetricView, v: number): string {
    if (m.lowerIsWorse) return v <= m.crit ? 'critical' : v <= m.warn ? 'warning' : 'ok';
    return v >= m.crit ? 'critical' : v >= m.warn ? 'warning' : 'ok';
  }

  color(m: MetricView, v: number): string {
    const l = this.level(m, v);
    return l === 'critical' ? '#ff6b81' : l === 'warning' ? '#f5b544' : '#55d9ed';
  }

  timeOnly(ts: string): string {
    const d = new Date(ts);
    return isNaN(d.getTime()) ? '' : d.toLocaleTimeString();
  }
}
