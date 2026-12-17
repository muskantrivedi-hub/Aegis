import { Component, OnDestroy, OnInit, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { AnalysisResult, Incident, IncidentService } from '../services/incident.service';
import { OpsStore, fmt } from '../services/ops-store';
import { renderMarkdown } from '../shared/markdown';

@Component({
  selector: 'aegis-investigation',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
  <div class="page-heading">
    <div>
      <div class="eyebrow">AEGIS INTELLIGENCE ENGINE</div>
      <h1>AI Investigation<span>.</span></h1>
      <p>Gemini receives this incident's title, description, category, server, metrics, assessment and related incidents. If Gemini is unavailable, a contextual rule-based analysis is produced and clearly labelled.</p>
    </div>
  </div>

  <section class="panel">
    <div class="investigate-bar">
      <label class="field grow">Incident
        <select [ngModel]="selectedId()" (ngModelChange)="choose($event)">
          <option [ngValue]="null" disabled>Select an incident</option>
          @for (i of store.incidents(); track i.id) {
          <option [ngValue]="i.id">{{ fmt.id(i.id) }} · {{ i.title }} · {{ fmt.status(i.status) }}</option>
          }
        </select>
      </label>
      <label class="check"><input type="checkbox" [(ngModel)]="useImpact" /> Include analyst impact assessment</label>
      <button class="btn btn-primary" [disabled]="analyzing() || selectedId() === null" (click)="analyze()">
        {{ analyzing() ? 'Analysing…' : '✧ Run investigation' }}
      </button>
    </div>

    @if (useImpact) {
    <div class="slider-grid">
      @for (s of sliders; track s.key) {
      <label class="slider">
        <span>{{ s.label }} <strong>{{ impact[s.key] }}</strong></span>
        <input type="range" min="0" max="100" [(ngModel)]="impact[s.key]" />
        <small class="muted">{{ s.hint }}</small>
      </label>
      }
    </div>
    }

    @if (analyzing()) {
    <p class="muted small">Asking Gemini with full incident context… This can take up to the configured timeout; the rule-based fallback is used automatically if Gemini does not answer.</p>
    }
    @if (error()) { <p class="error-text">{{ error() }}</p> }
  </section>

  @if (incident(); as inc) {
  <div class="grid-3">
    <section class="panel">
      <div class="panel-heading"><div><h3>Incident context</h3><p>What the analysis is based on</p></div></div>
      <dl class="meta">
        <dt>Incident</dt><dd class="mono">{{ fmt.id(inc.id) }}</dd>
        <dt>Server</dt><dd class="mono">{{ inc.serverName || '—' }}</dd>
        <dt>Category</dt><dd>{{ inc.category }}</dd>
        <dt>Source</dt><dd>{{ inc.source ?? 'Manual' }}</dd>
        <dt>Severity</dt><dd><span [class]="'badge sev-' + fmt.slug(inc.severity)">{{ inc.severity }}</span></dd>
        <dt>Priority</dt><dd class="mono">{{ inc.priority }}</dd>
        <dt>Status</dt><dd>{{ fmt.status(inc.status) }}</dd>
      </dl>
      <p class="small">{{ inc.description }}</p>
      <div class="btn-row">
        <a class="btn btn-small" routerLink="/incidents" [queryParams]="{ id: inc.id }">Open incident</a>
        <a class="btn btn-small" routerLink="/root-cause" [queryParams]="{ id: inc.id }">Root cause view</a>
      </div>
    </section>

    <section class="panel span-2">
      @if (result(); as r) {
      <div class="analysis-head">
        <div>
          <h3>Investigation report</h3>
          <p class="muted small">Generated {{ fmt.time(r.generatedAt) }} · {{ r.analysisModel }}</p>
        </div>
        <span [class]="'source-badge ' + (r.analysisSource === 'Gemini' ? 'src-gemini' : 'src-fallback')">
          {{ r.analysisSource === 'Gemini' ? '✧ Gemini AI' : '⚙ Rule-based fallback' }}
        </span>
      </div>
      @if (r.analysisSource === 'Fallback') {
      <div class="banner banner-warn">Gemini was not used: {{ r.fallbackReason }} The analysis below is produced by Aegis rules from this incident's evidence.</div>
      }
      <div class="markdown" [innerHTML]="html()"></div>
      <div class="advisory"><strong>Advisory only.</strong> Root causes are hypotheses until verified by an engineer. Aegis never executes remediation; every action requires human approval.</div>
      <details class="context-details">
        <summary>Exact context sent to the analysis engine</summary>
        <pre>{{ r.contextUsed }}</pre>
      </details>
      } @else if (analyzing()) {
      <div class="empty-state">
        <h3>Investigation in progress…</h3>
        <p class="muted">Sending this incident's context to Gemini. If Gemini is slow or unavailable, Aegis will produce a labelled rule-based analysis instead.</p>
      </div>
      } @else if (inc.aiAnalysis) {
      <div class="analysis-head">
        <div>
          <h3>Last saved investigation</h3>
          <p class="muted small">{{ inc.aiAnalyzedAt ? fmt.time(inc.aiAnalyzedAt) : 'Saved before the upgrade' }}</p>
        </div>
        @if (inc.aiAnalysisSource) {
        <span [class]="'source-badge ' + (inc.aiAnalysisSource === 'Gemini' ? 'src-gemini' : 'src-fallback')">
          {{ inc.aiAnalysisSource === 'Gemini' ? '✧ Gemini AI' : '⚙ Rule-based fallback' }}
        </span>
        }
      </div>
      <div class="markdown" [innerHTML]="savedHtml()"></div>
      <div class="advisory"><strong>Advisory only.</strong> Re-run the investigation to refresh it with current evidence.</div>
      } @else {
      <div class="empty-state">
        <h3>No investigation yet</h3>
        <p class="muted">Run the investigation to generate incident-specific hypotheses, evidence, impact, severity reasoning and recommended next steps.</p>
      </div>
      }
    </section>
  </div>

  @if (result(); as r) {
  <section class="panel">
    <div class="panel-heading"><div><h3>Severity and priority (Aegis rules)</h3><p>Calculated separately · overrides are respected</p></div></div>
    <div class="grid-2 tight">
      <div class="reason-block">
        <strong>Severity {{ r.assessment.severity }}</strong> <span class="muted small">({{ r.assessment.severityPoints }} points{{ r.assessment.analystScore !== null ? ', analyst score ' + r.assessment.analystScore : '' }})</span>
        <ul>@for (l of r.assessment.severityReasons; track $index) { <li>{{ l }}</li> }</ul>
      </div>
      <div class="reason-block">
        <strong>Priority {{ r.assessment.priority }}</strong> <span class="muted small">(impact {{ r.assessment.impact }} × urgency {{ r.assessment.urgency }})</span>
        <ul>@for (l of r.assessment.priorityReasons; track $index) { <li>{{ l }}</li> }</ul>
      </div>
    </div>
  </section>
  }
  }
  `
})
export class InvestigationPage implements OnInit, OnDestroy {
  readonly fmt = fmt;
  readonly selectedId = signal<number | null>(null);
  readonly result = signal<AnalysisResult | null>(null);
  readonly analyzing = signal(false);
  readonly error = signal('');
  readonly fetched = signal<Incident | null>(null);

  useImpact = false;
  impact: Record<'availabilityImpact' | 'affectedUsers' | 'businessImportance' | 'technicalSeverity', number> = {
    availabilityImpact: 70, affectedUsers: 60, businessImportance: 80, technicalSeverity: 70
  };
  readonly sliders: { key: keyof InvestigationPage['impact']; label: string; hint: string }[] = [
    { key: 'availabilityImpact', label: 'Availability impact', hint: 'Effect on service availability' },
    { key: 'affectedUsers', label: 'Affected users', hint: 'Scale of user impact' },
    { key: 'businessImportance', label: 'Business importance', hint: 'Importance of the affected service' },
    { key: 'technicalSeverity', label: 'Technical severity', hint: 'Seriousness of the failure' }
  ];

  readonly incident = computed(() => {
    const id = this.selectedId();
    return this.store.incidents().find(i => i.id === id) ?? this.fetched();
  });
  readonly html = computed(() => renderMarkdown(this.result()?.aiAnalysis));
  readonly savedHtml = computed(() => renderMarkdown(this.incident()?.aiAnalysis));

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
      if (id) this.load(+id);
    });
  }

  ngOnDestroy(): void {
    this.sub?.unsubscribe();
  }

  choose(id: number): void {
    this.router.navigate([], { queryParams: { id } });
  }

  private load(id: number): void {
    if (this.selectedId() !== id) this.result.set(null);
    this.selectedId.set(id);
    this.error.set('');
    this.api.getIncidentById(id).subscribe({ next: i => this.fetched.set(i), error: () => this.error.set('Incident not found.') });
  }

  analyze(): void {
    const id = this.selectedId();
    if (id === null) return;
    this.analyzing.set(true);
    this.error.set('');
    this.result.set(null);
    this.api.analyzeIncident(id, this.useImpact ? { ...this.impact } : undefined).subscribe({
      next: r => {
        this.result.set(r);
        this.analyzing.set(false);
        this.store.notify(r.analysisSource === 'Gemini' ? 'Gemini investigation complete.' : 'Fallback investigation complete (Gemini unavailable).');
        this.store.refreshAll();
      },
      error: e => {
        this.analyzing.set(false);
        this.error.set(e.error?.message ?? 'Unable to analyse this incident.');
      }
    });
  }
}
