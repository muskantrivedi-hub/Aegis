import { Component, OnDestroy, OnInit, computed, effect, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { Incident, IncidentDetails, IncidentFilters, IncidentService } from '../services/incident.service';
import { OpsStore, fmt } from '../services/ops-store';

@Component({
  selector: 'aegis-incidents',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './incidents.html'
})
export class IncidentsPage implements OnInit, OnDestroy {
  readonly fmt = fmt;
  readonly statuses = ['Open', 'Acknowledged', 'Investigating', 'Resolved', 'Closed'];
  readonly severities = ['Critical', 'High', 'Medium', 'Low'];
  readonly priorities = ['P1 - Immediate', 'P2 - Urgent', 'P3 - Normal', 'P4 - Low'];
  readonly sources = ['Manual', 'Monitoring', 'Scenario'];

  filters: IncidentFilters = { status: '', severity: '', priority: '', source: '', server: '', search: '' };
  readonly results = signal<Incident[]>([]);
  readonly loading = signal(false);
  readonly selectedId = signal<number | null>(null);
  readonly details = signal<IncidentDetails | null>(null);
  readonly showCreate = signal(false);
  readonly busy = signal(false);

  newIncident = { title: '', description: '', serverName: '' };
  statusNote = '';
  engineerDraft = '';
  noteDraft = '';
  override = { severity: '', priority: '', reason: '' };

  readonly serverNames = computed(() => this.store.servers().map(s => s.serverName));
  readonly snapshot = computed(() => {
    const raw = this.details()?.incident.metricSnapshot;
    if (!raw) return null;
    try { return JSON.parse(raw); } catch { return null; }
  });

  private sub?: Subscription;
  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  constructor(
    readonly store: OpsStore,
    private api: IncidentService,
    private route: ActivatedRoute,
    private router: Router
  ) {
    // Re-run the filtered query whenever the polled incident list changes
    // (new detections or status changes elsewhere).
    effect(() => {
      this.store.incidents();
      this.load(false);
      const id = this.selectedId();
      if (id !== null) this.loadDetails(id, false);
    });
  }

  ngOnInit(): void {
    this.sub = this.route.queryParamMap.subscribe(params => {
      this.filters.status = params.get('status') ?? this.filters.status ?? '';
      this.filters.severity = params.get('severity') ?? this.filters.severity ?? '';
      const id = params.get('id');
      this.load(true);
      if (id) this.select(+id);
    });
  }

  ngOnDestroy(): void {
    this.sub?.unsubscribe();
  }

  load(showSpinner = true): void {
    if (showSpinner) this.loading.set(true);
    this.api.getIncidents(this.filters).subscribe({
      next: list => {
        this.results.set(list);
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
  }

  onSearch(): void {
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.load(), 300);
  }

  clearFilters(): void {
    this.filters = { status: '', severity: '', priority: '', source: '', server: '', search: '' };
    this.router.navigate([], { queryParams: {} });
    this.load();
  }

  select(id: number): void {
    this.selectedId.set(id);
    this.statusNote = '';
    this.noteDraft = '';
    this.loadDetails(id, true);
  }

  closeDetails(): void {
    this.selectedId.set(null);
    this.details.set(null);
    this.router.navigate([], { queryParams: { id: null }, queryParamsHandling: 'merge' });
  }

  private loadDetails(id: number, resetForms: boolean): void {
    this.api.getIncidentDetails(id).subscribe({
      next: d => {
        this.details.set(d);
        if (resetForms) {
          this.engineerDraft = d.incident.assignedEngineer === 'Unassigned' ? '' : d.incident.assignedEngineer;
          this.override = { severity: d.incident.severity, priority: d.incident.priority, reason: '' };
        }
      },
      error: () => this.store.notify('Unable to load incident details.', 'error')
    });
  }

  createIncident(): void {
    if (!this.newIncident.title.trim() || !this.newIncident.description.trim()) {
      this.store.notify('Title and description are required.', 'error');
      return;
    }
    this.busy.set(true);
    this.api.createIncident(this.newIncident).subscribe({
      next: created => {
        this.busy.set(false);
        this.newIncident = { title: '', description: '', serverName: '' };
        this.showCreate.set(false);
        this.store.notify(`${fmt.id(created.id)} created · assessed ${created.severity} / ${created.priority}.`);
        this.store.refreshAll();
        this.select(created.id);
      },
      error: e => {
        this.busy.set(false);
        this.store.notify(e.error?.message ?? 'Unable to create incident.', 'error');
      }
    });
  }

  setStatus(status: string): void {
    const id = this.selectedId();
    if (id === null) return;
    this.busy.set(true);
    this.api.updateIncidentStatus(id, status, this.statusNote || undefined).subscribe({
      next: () => {
        this.busy.set(false);
        this.statusNote = '';
        this.store.notify(`${fmt.id(id)} moved to ${status}.`);
        this.store.refreshAll();
        this.loadDetails(id, false);
      },
      error: e => {
        this.busy.set(false);
        this.store.notify(e.error?.message ?? 'Unable to update status.', 'error');
      }
    });
  }

  assign(): void {
    const id = this.selectedId();
    if (id === null || !this.engineerDraft.trim()) return;
    this.api.assignEngineer(id, this.engineerDraft.trim()).subscribe({
      next: () => {
        this.store.notify(`Assigned to ${this.engineerDraft.trim()}.`);
        this.store.refreshAll();
        this.loadDetails(id, false);
      },
      error: e => this.store.notify(e.error?.message ?? 'Unable to assign engineer.', 'error')
    });
  }

  addNote(): void {
    const id = this.selectedId();
    if (id === null || !this.noteDraft.trim()) return;
    this.api.addNote(id, this.noteDraft.trim()).subscribe({
      next: () => {
        this.noteDraft = '';
        this.loadDetails(id, false);
      },
      error: e => this.store.notify(e.error?.message ?? 'Unable to add note.', 'error')
    });
  }

  saveOverride(): void {
    const d = this.details();
    if (!d) return;
    const body: { severity?: string; priority?: string; reason: string } = { reason: this.override.reason };
    if (this.override.severity !== d.incident.severity) body.severity = this.override.severity;
    if (this.override.priority !== d.incident.priority) body.priority = this.override.priority;
    if (!body.severity && !body.priority) {
      this.store.notify('Change severity or priority before saving an override.', 'error');
      return;
    }
    this.api.overrideAssessment(d.incident.id, body).subscribe({
      next: () => {
        this.store.notify('Human override saved and logged.');
        this.store.refreshAll();
        this.loadDetails(d.incident.id, true);
      },
      error: e => this.store.notify(e.error?.message ?? 'Override failed.', 'error')
    });
  }

  clearOverride(): void {
    const d = this.details();
    if (!d) return;
    this.api.overrideAssessment(d.incident.id, { clearOverrides: true }).subscribe({
      next: () => {
        this.store.notify('Overrides cleared; rule-based assessment restored.');
        this.store.refreshAll();
        this.loadDetails(d.incident.id, true);
      },
      error: e => this.store.notify(e.error?.message ?? 'Unable to clear override.', 'error')
    });
  }

  reassess(): void {
    const id = this.selectedId();
    if (id === null) return;
    this.api.reassess(id).subscribe({
      next: () => {
        this.store.notify('Rule-based assessment recalculated.');
        this.store.refreshAll();
        this.loadDetails(id, true);
      },
      error: e => this.store.notify(e.error?.message ?? 'Reassessment failed.', 'error')
    });
  }

  /** Workflow actions offered for the current status. */
  nextActions(status: string): string[] {
    switch (fmt.status(status)) {
      case 'Open': return ['Acknowledged', 'Investigating', 'Resolved'];
      case 'Acknowledged': return ['Investigating', 'Resolved'];
      case 'Investigating': return ['Resolved'];
      case 'Resolved': return ['Closed', 'Open'];
      case 'Closed': return ['Open'];
      default: return this.statuses;
    }
  }

  actionLabel(target: string, current: string): string {
    if (target === 'Open' && ['Resolved', 'Closed'].includes(fmt.status(current))) return 'Reopen';
    return { Acknowledged: 'Acknowledge', Investigating: 'Start investigation', Resolved: 'Resolve', Closed: 'Close', Open: 'Reopen' }[target] ?? target;
  }

  lines(text?: string | null): string[] {
    return (text ?? '').split('\n').filter(l => l.trim().length > 0);
  }
}
