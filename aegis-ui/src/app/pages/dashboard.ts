import { Component, computed } from '@angular/core';
import { RouterLink } from '@angular/router';
import { OpsStore, fmt } from '../services/ops-store';
import { BarList, Columns, Sparkline } from '../shared/charts';

@Component({
  selector: 'aegis-dashboard',
  standalone: true,
  imports: [RouterLink, BarList, Columns, Sparkline],
  template: `
  <div class="page-heading">
    <div>
      <div class="eyebrow">AEGIS OPERATIONS</div>
      <h1>Operations Dashboard<span>.</span></h1>
      <p>Database-backed incident statistics, server health and active alerts. Refreshes every 5 seconds.</p>
    </div>
    <div class="heading-actions">
      <span class="muted small">Updated {{ store.lastRefresh()?.toLocaleTimeString() ?? '—' }}</span>
      <button class="btn" (click)="store.refreshAll()">↻ Refresh</button>
    </div>
  </div>

  @if (d(); as data) {
  <div class="kpi-grid">
    <a class="kpi" routerLink="/incidents" [queryParams]="{ status: 'Active' }">
      <span class="kpi-label">Active incidents</span>
      <strong class="kpi-value">{{ data.activeIncidents ?? data.openIncidents }}</strong>
      <span class="kpi-foot">{{ data.totalIncidents }} recorded in total</span>
    </a>
    <a class="kpi tone-critical" routerLink="/incidents" [queryParams]="{ status: 'Active', severity: 'Critical' }">
      <span class="kpi-label">Critical (active)</span>
      <strong class="kpi-value">{{ data.criticalIncidents }}</strong>
      <span class="kpi-foot">{{ data.p1Active ?? 0 }} at priority P1</span>
    </a>
    <a class="kpi" routerLink="/incidents" [queryParams]="{ status: 'Open' }">
      <span class="kpi-label">Awaiting acknowledgement</span>
      <strong class="kpi-value">{{ data.openIncidents }}</strong>
      <span class="kpi-foot">{{ data.investigatingIncidents ?? data.inProgressIncidents }} under investigation</span>
    </a>
    <a class="kpi" routerLink="/monitoring">
      <span class="kpi-label">Servers online</span>
      <strong class="kpi-value">{{ data.onlineServers }}/{{ data.totalServers }}</strong>
      <span class="kpi-foot">{{ data.activeAlerts?.length ?? 0 }} threshold alerts active</span>
    </a>
    <div class="kpi">
      <span class="kpi-label">Auto-detected</span>
      <strong class="kpi-value">{{ data.autoDetectedIncidents ?? 0 }}</strong>
      <span class="kpi-foot">{{ data.createdLast24h ?? 0 }} new in last 24 h</span>
    </div>
    <div class="kpi">
      <span class="kpi-label">Resolved / closed</span>
      <strong class="kpi-value">{{ data.resolvedIncidents }}</strong>
      <span class="kpi-foot">{{ data.unassignedIncidents }} active unassigned</span>
    </div>
  </div>

  <div class="grid-3">
    <section class="panel span-2">
      <div class="panel-heading">
        <div>
          <h3>Incidents created – last 24 hours</h3>
          <p>Hourly count from SQL Server</p>
        </div>
      </div>
      <aegis-columns [data]="trend()" [height]="140" [showLabels]="true" />
    </section>
    <section class="panel">
      <div class="panel-heading">
        <div>
          <h3>Active by severity</h3>
          <p>Unresolved incidents</p>
        </div>
      </div>
      <aegis-bar-list [items]="data.activeBySeverity ?? []" />
      <div class="divider"></div>
      <div class="panel-heading compact"><h4>Workflow status</h4></div>
      <aegis-bar-list [items]="data.byStatus ?? []" />
    </section>
  </div>

  <div class="grid-3">
    <section class="panel span-2">
      <div class="panel-heading">
        <div>
          <h3>Server health</h3>
          <p>Latest simulated readings · monitoring {{ data.monitoring?.state?.toLowerCase() }}</p>
        </div>
        <a class="text-link" routerLink="/monitoring">Live monitoring →</a>
      </div>
      <table class="table">
        <thead>
          <tr><th>Server</th><th>Health</th><th>CPU</th><th>Memory</th><th>Disk</th><th>Response</th><th>Avail.</th><th>Trend (CPU)</th><th>Active</th></tr>
        </thead>
        <tbody>
          @for (s of data.serverHealth ?? []; track s.serverName) {
          <tr>
            <td><strong>{{ s.serverName }}</strong><br /><small class="muted">{{ s.role }}</small></td>
            <td><span [class]="'badge health-' + fmt.slug(s.isOnline ? s.healthStatus : 'Critical')">{{ s.isOnline ? s.healthStatus : 'Offline' }}</span></td>
            <td [class.cell-alert]="s.cpuUsage >= 80">{{ s.cpuUsage }}%</td>
            <td [class.cell-alert]="s.memoryUsage >= 80">{{ s.memoryUsage }}%</td>
            <td [class.cell-alert]="s.diskUsage >= 85">{{ s.diskUsage }}%</td>
            <td [class.cell-alert]="s.responseTimeMs >= 1500">{{ s.isOnline ? s.responseTimeMs + ' ms' : '—' }}</td>
            <td [class.cell-alert]="s.availabilityPercent < 99">{{ s.availabilityPercent }}%</td>
            <td class="spark-cell"><aegis-sparkline [values]="cpuHistory(s.serverName)" [max]="100" [warn]="80" [crit]="90" [width]="110" [height]="26" /></td>
            <td>{{ s.activeIncidents }}</td>
          </tr>
          }
        </tbody>
      </table>
    </section>
    <section class="panel">
      <div class="panel-heading">
        <div>
          <h3>Active alerts</h3>
          <p>Thresholds currently breached</p>
        </div>
      </div>
      <ul class="alert-list">
        @for (a of data.activeAlerts ?? []; track a.detectionKey) {
        <li [class]="'alert-item level-' + fmt.slug(a.level)">
          <span class="badge" [class]="'badge sev-' + fmt.slug(a.level === 'Critical' ? 'Critical' : 'Medium')">{{ a.level }}</span>
          <div><strong>{{ a.serverName }}</strong><p>{{ a.metricName }} {{ a.value }}{{ a.unit }}</p></div>
        </li>
        } @empty {
        <li class="muted small">No thresholds breached. All simulated servers within limits.</li>
        }
      </ul>
    </section>
  </div>

  <section class="panel">
    <div class="panel-heading">
      <div>
        <h3>Recent incidents</h3>
        <p>Latest eight records</p>
      </div>
      <a class="text-link" routerLink="/incidents">All incidents →</a>
    </div>
    <table class="table">
      <thead>
        <tr><th>ID</th><th>Incident</th><th>Server</th><th>Source</th><th>Severity</th><th>Priority</th><th>Status</th><th>Created</th></tr>
      </thead>
      <tbody>
        @for (i of data.recentIncidents ?? []; track i.id) {
        <tr class="row-link" [routerLink]="'/incidents'" [queryParams]="{ id: i.id }">
          <td class="mono">{{ fmt.id(i.id) }}</td>
          <td class="ellipsis">{{ i.title }}</td>
          <td class="mono small">{{ i.serverName || '—' }}</td>
          <td><span class="tag">{{ i.source ?? 'Manual' }}</span></td>
          <td><span [class]="'badge sev-' + fmt.slug(i.severity)">{{ i.severity }}</span></td>
          <td class="mono">{{ fmt.priorityShort(i.priority) }}</td>
          <td><span [class]="'status status-' + fmt.slug(fmt.status(i.status))">{{ fmt.status(i.status) }}</span></td>
          <td class="small muted">{{ fmt.ago(i.createdAt) }}</td>
        </tr>
        } @empty {
        <tr><td colspan="8" class="muted">No incidents recorded yet.</td></tr>
        }
      </tbody>
    </table>
  </section>
  } @else {
  <section class="panel"><p class="muted">Loading dashboard from the Aegis API…</p></section>
  }
  `
})
export class DashboardPage {
  readonly fmt = fmt;
  readonly d = computed(() => this.store.dashboard());

  readonly trend = computed(() =>
    (this.d()?.trend24h ?? []).map((t, idx) => ({
      label: idx % 3 === 0 ? new Date(t.hour).getHours().toString().padStart(2, '0') : '',
      value: t.count
    })));

  constructor(readonly store: OpsStore) { }

  cpuHistory(server: string): number[] {
    return (this.store.history()[server] ?? []).slice(-30).map(s => s.cpu);
  }
}
