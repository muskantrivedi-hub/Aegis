import { Injectable, computed, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import {
  DashboardData,
  Incident,
  IncidentService,
  MetricSample,
  MonitoringStatus,
  Server
} from './incident.service';

/**
 * Shared, signal-based application state. Polls the backend so the
 * dashboard, monitoring and incident views stay current after new
 * incidents and status changes.
 */
@Injectable({ providedIn: 'root' })
export class OpsStore {
  readonly dashboard = signal<DashboardData | null>(null);
  readonly incidents = signal<Incident[]>([]);
  readonly servers = signal<Server[]>([]);
  readonly monitoring = signal<MonitoringStatus | null>(null);
  readonly history = signal<Record<string, MetricSample[]>>({});
  readonly backendError = signal<string>('');
  readonly lastRefresh = signal<Date | null>(null);
  readonly toast = signal<{ text: string; kind: 'ok' | 'error' } | null>(null);

  readonly activeIncidents = computed(() =>
    this.incidents().filter(i => i.status !== 'Resolved' && i.status !== 'Closed'));

  private timer: ReturnType<typeof setInterval> | null = null;
  private toastTimer: ReturnType<typeof setTimeout> | null = null;

  constructor(private api: IncidentService) { }

  startPolling(intervalMs = 5000): void {
    if (this.timer) return;
    this.refreshAll();
    this.timer = setInterval(() => this.refreshAll(), intervalMs);
  }

  refreshAll(): void {
    this.refreshDashboard();
    this.refreshIncidents();
    this.refreshMonitoring();
    this.refreshServers();
  }

  refreshDashboard(): void {
    this.api.getDashboard().subscribe({
      next: d => {
        this.dashboard.set(d);
        this.backendError.set('');
        this.lastRefresh.set(new Date());
      },
      error: e => this.backendError.set(describeApiError(e, 'dashboard'))
    });
  }

  refreshIncidents(): void {
    this.api.getIncidents().subscribe({
      next: list => this.incidents.set(list),
      error: e => this.backendError.set(describeApiError(e, 'incidents'))
    });
  }

  refreshServers(): void {
    this.api.getServers().subscribe({ next: s => this.servers.set(s), error: () => { } });
  }

  refreshMonitoring(): void {
    this.api.getMonitoringStatus().subscribe({ next: m => this.monitoring.set(m), error: () => { } });
    this.api.getMetricHistory().subscribe({ next: h => this.history.set(h), error: () => { } });
  }

  notify(text: string, kind: 'ok' | 'error' = 'ok'): void {
    this.toast.set({ text, kind });
    if (this.toastTimer) clearTimeout(this.toastTimer);
    this.toastTimer = setTimeout(() => this.toast.set(null), 4500);
  }
}

/** Explains a failed API call: unreachable backend vs. an error returned by the API. */
export function describeApiError(error: unknown, what: string): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0 || error.status === 502 || error.status === 504) {
      return `Unable to load ${what}: the Aegis API is not reachable. Make sure the backend is running (http://localhost:5283 when developing locally).`;
    }
    const detail = typeof error.error === 'object' && error.error?.message ? ` – ${error.error.message}` : '';
    return `Unable to load ${what}: the Aegis API returned HTTP ${error.status}${detail}. Check the backend log (for example, missing database migrations).`;
  }
  return `Unable to load ${what} from the backend.`;
}

/** Shared formatting helpers used by templates. */
export const fmt = {
  id: (id: number) => `INC-${String(id).padStart(3, '0')}`,
  time: (value?: string | null) => {
    if (!value) return '—';
    const d = new Date(value);
    return isNaN(d.getTime()) ? '—' : d.toLocaleString();
  },
  ago: (value?: string | null) => {
    if (!value) return '—';
    const d = new Date(value);
    if (isNaN(d.getTime())) return '—';
    const s = Math.max(0, Math.round((Date.now() - d.getTime()) / 1000));
    if (s < 60) return `${s}s ago`;
    const m = Math.round(s / 60);
    if (m < 60) return `${m}m ago`;
    const h = Math.round(m / 60);
    if (h < 48) return `${h}h ago`;
    return `${Math.round(h / 24)}d ago`;
  },
  status: (s: string) => (s === 'In Progress' ? 'Investigating' : s),
  slug: (s?: string | null) => (s ?? '').toLowerCase().replace(/[^a-z0-9]+/g, '-'),
  priorityShort: (p?: string | null) => (p ?? '').split(' ')[0] || '—'
};
