import { Routes } from '@angular/router';
import { DashboardPage } from './pages/dashboard';
import { MonitoringPage } from './pages/monitoring';
import { IncidentsPage } from './pages/incidents';
import { InvestigationPage } from './pages/investigation';
import { RootCausePage } from './pages/root-cause';
import { ReportsPage } from './pages/reports';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  { path: 'dashboard', component: DashboardPage, title: 'Aegis · Dashboard' },
  { path: 'monitoring', component: MonitoringPage, title: 'Aegis · Live Monitoring' },
  { path: 'incidents', component: IncidentsPage, title: 'Aegis · Incidents' },
  { path: 'investigation', component: InvestigationPage, title: 'Aegis · AI Investigation' },
  { path: 'root-cause', component: RootCausePage, title: 'Aegis · Root Cause Analysis' },
  { path: 'reports', component: ReportsPage, title: 'Aegis · Reports' },
  { path: '**', redirectTo: 'dashboard' }
];
