import { Component, OnInit, computed, effect, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IncidentService, ReportSummary } from '../services/incident.service';
import { OpsStore, fmt } from '../services/ops-store';
import { BarList, Columns } from '../shared/charts';

@Component({
  selector: 'aegis-reports',
  standalone: true,
  imports: [FormsModule, BarList, Columns],
  template: `
  <div class="page-heading">
    <div>
      <div class="eyebrow">AEGIS REPORTING</div>
      <h1>Reports<span>.</span></h1>
      <p>Operational summary calculated from incident records in SQL Server.</p>
    </div>
    <div class="heading-actions">
      <select [ngModel]="days()" (ngModelChange)="days.set(+$event)">
        <option [ngValue]="1">Last 24 hours</option>
        <option [ngValue]="7">Last 7 days</option>
        <option [ngValue]="30">Last 30 days</option>
        <option [ngValue]="90">Last 90 days</option>
      </select>
      <button class="btn" (click)="exportCsv()">⇩ Export incidents (CSV)</button>
    </div>
  </div>

  @if (report(); as r) {
  <div class="kpi-grid">
    <div class="kpi"><span class="kpi-label">Incidents</span><strong class="kpi-value">{{ r.total }}</strong><span class="kpi-foot">{{ r.active }} active · {{ r.resolved }} resolved/closed</span></div>
    <div class="kpi"><span class="kpi-label">Auto-detected</span><strong class="kpi-value">{{ pct(r.autoDetected, r.total) }}%</strong><span class="kpi-foot">{{ r.autoDetected }} by monitoring or scenarios</span></div>
    <div class="kpi"><span class="kpi-label">Mean time to acknowledge</span><strong class="kpi-value">{{ duration(r.mttaMinutes) }}</strong><span class="kpi-foot">from {{ r.mttaSample }} acknowledged incidents</span></div>
    <div class="kpi"><span class="kpi-label">Mean time to resolve</span><strong class="kpi-value">{{ duration(r.mttrMinutes) }}</strong><span class="kpi-foot">from {{ r.mttrSample }} resolved incidents</span></div>
    <div class="kpi"><span class="kpi-label">AI investigations</span><strong class="kpi-value">{{ r.analysed }}</strong><span class="kpi-foot">{{ r.analysedByGemini }} Gemini · {{ r.analysedByFallback }} fallback</span></div>
    <div class="kpi"><span class="kpi-label">Human overrides</span><strong class="kpi-value">{{ r.humanOverrides }}</strong><span class="kpi-foot">severity or priority changed by a person</span></div>
  </div>

  <section class="panel">
    <div class="panel-heading">
      <div><h3>Created vs resolved per day</h3><p><span class="legend a"></span> created <span class="legend b"></span> resolved</p></div>
    </div>
    <aegis-columns [data]="daily()" [height]="150" />
  </section>

  <div class="grid-3">
    <section class="panel"><div class="panel-heading"><div><h3>By severity</h3></div></div><aegis-bar-list [items]="r.bySeverity" /></section>
    <section class="panel"><div class="panel-heading"><div><h3>By priority</h3></div></div><aegis-bar-list [items]="r.byPriority" /></section>
    <section class="panel"><div class="panel-heading"><div><h3>By status</h3></div></div><aegis-bar-list [items]="r.byStatus" /></section>
    <section class="panel"><div class="panel-heading"><div><h3>By category</h3></div></div><aegis-bar-list [items]="r.byCategory" /></section>
    <section class="panel"><div class="panel-heading"><div><h3>By server</h3></div></div><aegis-bar-list [items]="r.byServer" /></section>
    <section class="panel"><div class="panel-heading"><div><h3>By source</h3></div></div><aegis-bar-list [items]="r.bySource" /></section>
  </div>
  <p class="muted small">MTTA/MTTR use timestamps recorded since the workflow upgrade; incidents created earlier have no acknowledgement or resolution times.</p>
  } @else {
  <section class="panel"><p class="muted">Loading report…</p></section>
  }
  `
})
export class ReportsPage implements OnInit {
  readonly days = signal(7);
  readonly report = signal<ReportSummary | null>(null);

  readonly daily = computed(() => {
    const r = this.report();
    if (!r) return [];
    const every = r.daily.length > 14 ? Math.ceil(r.daily.length / 10) : 1;
    return r.daily.map((d, i) => ({
      label: i % every === 0 ? new Date(d.date).toLocaleDateString(undefined, { day: '2-digit', month: 'short' }) : '',
      value: d.created,
      value2: d.resolved
    }));
  });

  constructor(private api: IncidentService, private store: OpsStore) {
    effect(() => {
      const days = this.days();
      this.store.incidents();
      this.api.getReport(days).subscribe({ next: r => this.report.set(r) });
    });
  }

  ngOnInit(): void { }

  pct(part: number, total: number): number {
    return total === 0 ? 0 : Math.round((part / total) * 100);
  }

  duration(minutes: number | null): string {
    if (minutes === null || minutes === undefined) return '—';
    if (minutes < 60) return `${minutes.toFixed(1)} min`;
    if (minutes < 60 * 48) return `${(minutes / 60).toFixed(1)} h`;
    return `${(minutes / 1440).toFixed(1)} d`;
  }

  exportCsv(): void {
    const rows = this.store.incidents();
    const header = ['Id', 'Title', 'Server', 'Category', 'Severity', 'Priority', 'Status', 'Source', 'AssignedEngineer', 'CreatedAtUtc', 'AcknowledgedAtUtc', 'ResolvedAtUtc', 'ClosedAtUtc', 'AnalysisSource'];
    const esc = (v: unknown) => `"${String(v ?? '').replace(/"/g, '""')}"`;
    const lines = rows.map(i => [
      fmt.id(i.id), i.title, i.serverName, i.category, i.severity, i.priority, fmt.status(i.status), i.source ?? 'Manual',
      i.assignedEngineer, i.createdAt, i.acknowledgedAt, i.resolvedAt, i.closedAt, i.aiAnalysisSource
    ].map(esc).join(','));
    const blob = new Blob([[header.join(','), ...lines].join('\r\n')], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `aegis-incidents-${new Date().toISOString().slice(0, 10)}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }
}
