import { Component, OnDestroy, OnInit, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { IncidentService, MetricSample, RootCauseData } from '../services/incident.service';
import { OpsStore, fmt } from '../services/ops-store';
import { Sparkline } from '../shared/charts';

const METRIC_FIELDS: Record<string, { field: keyof MetricSample; label: string; unit: string; warn: number; crit: number; max: number | null }> = {
  cpu: { field: 'cpu', label: 'CPU', unit: '%', warn: 80, crit: 90, max: 100 },
  memory: { field: 'memory', label: 'Memory', unit: '%', warn: 80, crit: 90, max: 100 },
  disk: { field: 'disk', label: 'Disk', unit: '%', warn: 85, crit: 95, max: 100 },
  latency: { field: 'latencyMs', label: 'Latency', unit: ' ms', warn: 150, crit: 400, max: null },
  packetloss: { field: 'packetLoss', label: 'Packet loss', unit: '%', warn: 2, crit: 10, max: null },
  responsetime: { field: 'responseTimeMs', label: 'Response time', unit: ' ms', warn: 1500, crit: 4000, max: null },
  availability: { field: 'availability', label: 'Availability', unit: '%', warn: 99, crit: 95, max: 100 }
};

@Component({
  selector: 'aegis-root-cause',
  standalone: true,
  imports: [FormsModule, RouterLink, Sparkline],
  template: `
  <div class="page-heading">
    <div>
      <div class="eyebrow">ROOT CAUSE ANALYSIS</div>
      <h1>Root Cause Analysis<span>.</span></h1>
      <p>Evidence, ranked hypotheses, correlated incidents and metric history for one incident. Hypotheses are unconfirmed until an engineer verifies them.</p>
    </div>
  </div>

  <section class="panel">
    <label class="field">Incident
      <select [ngModel]="selectedId()" (ngModelChange)="choose($event)">
        <option [ngValue]="null" disabled>Select an incident</option>
        @for (i of store.incidents(); track i.id) {
        <option [ngValue]="i.id">{{ fmt.id(i.id) }} · {{ i.title }} · {{ fmt.status(i.status) }}</option>
        }
      </select>
    </label>
  </section>

  @if (data(); as d) {
  <div class="grid-3">
    <section class="panel">
      <div class="panel-heading"><div><h3>Trigger</h3><p>{{ d.incident.source ?? 'Manual' }} incident on {{ d.incident.serverName || 'unspecified server' }} ({{ d.role }})</p></div></div>
      @if (d.trigger.metric) {
      <div class="trigger-box">
        <span class="muted small">{{ metricLabel(d.trigger.metric) }}</span>
        <strong>{{ d.trigger.value }}</strong>
        <span [class]="'badge sev-' + (d.trigger.level === 'Critical' ? 'critical' : 'medium')">{{ d.trigger.level }}</span>
        @if (d.trigger.scenario) { <small class="muted">Scenario: {{ d.trigger.scenario }}</small> }
      </div>
      } @else {
      <p class="muted small">Manually reported – no automated detection trigger. Analysis relies on the report text and any current server readings.</p>
      }
      <h4>Currently breached on this server</h4>
      <ul class="plain">
        @for (c of d.currentConditions; track c.detectionKey) {
        <li><span [class]="'badge sev-' + (c.level === 'Critical' ? 'critical' : 'medium')">{{ c.level }}</span> {{ c.metricName }} {{ c.value }}{{ c.unit }}</li>
        } @empty {
        <li class="muted small">None – condition may have recovered.</li>
        }
      </ul>
    </section>

    <section class="panel span-2">
      <div class="panel-heading"><div><h3>Metric history · {{ d.incident.serverName || '—' }}</h3><p>Recent simulated samples (in-memory, since API start)</p></div></div>
      @if (d.metricHistory.length > 0) {
      <div class="history-grid">
        @for (m of chartMetrics(); track m) {
        <div class="history-item" [class.primary]="m === d.trigger.metric">
          <div class="metric-head"><span>{{ fields[m].label }}</span><strong>{{ last(d.metricHistory, m) }}{{ fields[m].unit }}</strong></div>
          <aegis-sparkline [values]="series(d.metricHistory, m)" [max]="fields[m].max" [warn]="fields[m].warn" [crit]="fields[m].crit" [height]="44" />
        </div>
        }
      </div>
      } @else {
      <p class="muted small">No samples recorded yet for this server. Start monitoring or trigger a scenario to collect history.</p>
      }
    </section>
  </div>

  <div class="grid-2">
    <section class="panel">
      <div class="panel-heading"><div><h3>Root-cause hypotheses</h3><p>Ranked by Aegis rules from the available evidence</p></div></div>
      <ol class="hypotheses">
        @for (h of d.hypotheses; track $index) {
        <li>
          <div class="hyp-head"><strong>{{ h.title }}</strong><span [class]="'tag ' + (h.likelihood === 'More likely' ? 'tag-strong' : '')">{{ h.likelihood }}</span></div>
          <p class="small muted">{{ h.rationale }}</p>
        </li>
        }
      </ol>
      <p class="small muted">{{ d.note }}</p>
    </section>
    <section class="panel">
      <div class="panel-heading"><div><h3>Evidence</h3><p>Facts held by Aegis</p></div></div>
      <ul class="plain evidence">
        @for (e of d.evidence; track $index) { <li>{{ e }}</li> }
      </ul>
      <h4>Investigation steps</h4>
      <ol class="steps">
        @for (s of d.investigationSteps; track $index) { <li>{{ s }}</li> }
      </ol>
    </section>
  </div>

  <div class="grid-2">
    <section class="panel">
      <div class="panel-heading"><div><h3>Correlated incidents (±2 h)</h3><p>Unresolved incidents around the same time help separate cause from symptom</p></div></div>
      <ol class="timeline">
        @for (t of d.correlatedTimeline; track t.id) {
        <li [class.current]="t.isCurrent">
          <span [class]="'tl-dot sev-dot-' + fmt.slug(t.severity)"></span>
          <div>
            <div class="tl-head"><a [routerLink]="'/root-cause'" [queryParams]="{ id: t.id }" class="mono">{{ fmt.id(t.id) }}</a> <span class="muted small">{{ fmt.time(t.createdAt) }} · {{ t.serverName }}</span></div>
            <p class="small">{{ t.title }} <span [class]="'badge sev-' + fmt.slug(t.severity)">{{ t.severity }}</span>@if (t.isCurrent) { <span class="tag">this incident</span> }</p>
          </div>
        </li>
        }
      </ol>
    </section>
    <section class="panel">
      <div class="panel-heading">
        <div><h3>Activity</h3><p>Most recent first</p></div>
        <a class="btn btn-small" routerLink="/investigation" [queryParams]="{ id: d.incident.id }">✧ Run AI investigation</a>
      </div>
      <ol class="timeline">
        @for (a of d.activity; track a.id) {
        <li><span [class]="'tl-dot act-' + fmt.slug(a.action)"></span><div><div class="tl-head"><strong>{{ a.action }}</strong> <span class="muted small">{{ fmt.time(a.timestamp) }}</span></div><p class="small">{{ a.details }}</p></div></li>
        } @empty {
        <li class="muted small">No activity yet.</li>
        }
      </ol>
    </section>
  </div>
  } @else if (selectedId() !== null) {
  <section class="panel"><p class="muted">Loading root-cause workspace…</p></section>
  }
  `
})
export class RootCausePage implements OnInit, OnDestroy {
  readonly fmt = fmt;
  readonly fields = METRIC_FIELDS;
  readonly selectedId = signal<number | null>(null);
  readonly data = signal<RootCauseData | null>(null);

  readonly chartMetrics = computed(() => {
    const d = this.data();
    const base = ['cpu', 'memory', 'responsetime', 'availability', 'latency', 'packetloss', 'disk'];
    const trigger = d?.trigger.metric;
    if (trigger && METRIC_FIELDS[trigger]) {
      return [trigger, ...base.filter(m => m !== trigger)].slice(0, 6);
    }
    return base.slice(0, 6);
  });

  private sub?: Subscription;

  constructor(
    readonly store: OpsStore,
    private api: IncidentService,
    private route: ActivatedRoute,
    private router: Router
  ) { }

  ngOnInit(): void {
    this.sub = this.route.queryParamMap.subscribe(p => {
      const id = p.get('id');
      if (id) {
        this.selectedId.set(+id);
        this.data.set(null);
        this.api.getRootCause(+id).subscribe({
          next: d => this.data.set(d),
          error: () => this.store.notify('Unable to load root-cause data.', 'error')
        });
      }
    });
  }

  ngOnDestroy(): void {
    this.sub?.unsubscribe();
  }

  choose(id: number): void {
    this.router.navigate([], { queryParams: { id } });
  }

  series(history: MetricSample[], metric: string): number[] {
    const f = METRIC_FIELDS[metric]?.field;
    return f ? history.map(h => Number(h[f])) : [];
  }

  last(history: MetricSample[], metric: string): number | string {
    const s = this.series(history, metric);
    return s.length ? s[s.length - 1] : '—';
  }

  metricLabel(key: string): string {
    if (key === 'offline') return 'Health check';
    return METRIC_FIELDS[key]?.label ?? key;
  }
}
