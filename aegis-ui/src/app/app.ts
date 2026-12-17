import { Component, OnInit, computed } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { OpsStore, fmt } from './services/ops-store';

@Component({
  selector: 'app-root',
  standalone: true,
  templateUrl: './app.html',
  styleUrl: './app.scss',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
})
export class App implements OnInit {
  readonly fmt = fmt;

  // Sidebar navigation
  readonly navigation = [
    { path: '/dashboard', name: 'Dashboard', icon: '◫' },
    { path: '/monitoring', name: 'Live Monitoring', icon: '◉' },
    { path: '/incidents', name: 'Incidents', icon: '⚠' },
    { path: '/investigation', name: 'AI Investigation', icon: '✧' },
    { path: '/root-cause', name: 'Root Cause Analysis', icon: '⌖' },
    { path: '/reports', name: 'Reports', icon: '▥' }
  ];

  readonly monitoringState = computed(() => this.store.monitoring()?.state ?? 'Stopped');
  readonly alertCount = computed(() => this.store.monitoring()?.activeAlerts.length ?? 0);
  readonly criticalAlerts = computed(() =>
    this.store.monitoring()?.activeAlerts.filter(a => a.level === 'Critical').length ?? 0);

  constructor(readonly store: OpsStore) { }

  // Runs when the Angular component starts
  ngOnInit(): void {
    this.store.startPolling(5000);
  }
}
