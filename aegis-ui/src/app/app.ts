import { FormsModule } from '@angular/forms';
import { Component, OnInit, ChangeDetectorRef } from '@angular/core';
import {
  IncidentService,
  Incident,
  DashboardData,
  Server
} from './services/incident.service';

@Component({
  selector: 'app-root',
  standalone: true,
  templateUrl: './app.html',
  styleUrl: './app.scss',
  imports: [FormsModule],
})
export class App implements OnInit {

  activePage = 'Overview';

  // Dashboard data received from backend
  dashboardData: DashboardData | null = null;

  selectedIncidentId: number | null = null;

  analysisResult: any = null;

  recommendations: string[] = [];

  isAnalyzing = false;

  newIncident = {
    title: '',
    description: '',
    serverName: ''
  };

  isCreatingIncident = false;

  analysisError = '';

  availabilityImpact = 90;
  affectedUsers = 80;
  businessImportance = 90;
  technicalSeverity = 85;

  // Loading and error states
  isLoading = true;
  errorMessage = '';

  constructor(
    private incidentService: IncidentService,
    private cdr: ChangeDetectorRef
  ) { }

  // Sidebar navigation
  navigation = [
    { name: 'Overview', icon: '◫' },
    { name: 'Incidents', icon: '⚠' },
    { name: 'Server Monitoring', icon: '▤' },
    { name: 'AI Analysis', icon: '✧' },
    { name: 'Reports', icon: '▥' }
  ];

  // Incident records displayed in the UI
  incidents: {
    id: string;
    numericId: number;
    title: string;
    server: string;
    category: string;
    severity: string;
    status: string;
    assignedEngineer: string;
    engineerDraft: string;
    time: string;
  }[] = [];

  // Server information remains sample data for now
  servers: {

    name: string;
    cpu: number;
    memory: number;
    disk: number;
    online: boolean;
    lastChecked: string;
  }[] = [];

  // Dashboard summary cards
  stats = [
    {
      label: 'Total Incidents',
      value: '00',
      change: 'Loading from database',
      icon: '⚠',
      type: 'blue'
    },
    {
      label: 'Critical Incidents',
      value: '00',
      change: 'Require attention',
      icon: '!',
      type: 'red'
    },
    {
      label: 'Open Incidents',
      value: '00',
      change: 'Awaiting action',
      icon: '◷',
      type: 'orange'
    },
    {
      label: 'Servers Online',
      value: '00/00',
      change: 'Server information',
      icon: '▣',
      type: 'green'
    }
  ];

  // Runs when the Angular component starts
  ngOnInit(): void {
    this.loadIncidents();
    this.loadDashboard();
    this.loadServers();
  }

  // Fetch incidents from the backend
  loadIncidents(): void {
    this.incidentService.getIncidents().subscribe({
      next: (data: Incident[]) => {
        this.incidents = data.map((incident) => ({
          id: `INC-${String(incident.id).padStart(3, '0')}`,
          numericId: incident.id,
          title: incident.title,
          server: incident.serverName,
          category: incident.category,
          severity: incident.severity,
          status: incident.status,
          time: this.formatTime(incident.createdAt),
          assignedEngineer: incident.assignedEngineer || 'Unassigned',
          engineerDraft: incident.assignedEngineer || ''
        }));

        if (this.incidents.length > 0 && this.selectedIncidentId === null) {
          this.selectedIncidentId = this.incidents[0].numericId;
        }

        this.isLoading = false;
      },
      error: (error) => {
        console.error('Failed to load incidents:', error);
        this.errorMessage = 'Unable to load incidents from the backend.';
        this.isLoading = false;
      }
    });
  }

  // Fetch dashboard statistics from the backend
  loadDashboard(): void {
    this.incidentService.getDashboard().subscribe({
      next: (data: DashboardData) => {
        this.dashboardData = data;
        this.updateDashboardStats();
      },
      error: (error) => {
        console.error('Failed to load dashboard:', error);
        this.errorMessage = 'Unable to load dashboard statistics.';
      }
    });
  }

  // Fetch live simulated server metrics from the backend
  loadServers(): void {
    this.incidentService.getServers().subscribe({
      next: (data: Server[]) => {
        this.servers = data.map((server) => ({
          name: server.serverName,
          cpu: server.cpuUsage,
          memory: server.memoryUsage,
          disk: server.diskUsage,
          online: server.isOnline,
          lastChecked: server.lastChecked
        }));

        console.log('Server monitoring data loaded:', this.servers);
      },
      error: (error) => {
        console.error('Failed to load server data:', error);
        this.errorMessage = 'Unable to load server monitoring data.';
      }
    });
  }

  // Update dashboard cards using live API data
  updateDashboardStats(): void {
    if (!this.dashboardData) {
      return;
    }

    const data = this.dashboardData;

    this.stats = [
      {
        label: 'Total Incidents',
        value: String(data.totalIncidents).padStart(2, '0'),
        change: 'Across all systems',
        icon: '⚠',
        type: 'blue'
      },
      {
        label: 'Critical Incidents',
        value: String(data.criticalIncidents).padStart(2, '0'),
        change: 'Require attention',
        icon: '!',
        type: 'red'
      },
      {
        label: 'Open Incidents',
        value: String(data.openIncidents).padStart(2, '0'),
        change: 'Awaiting action',
        icon: '◷',
        type: 'orange'
      },
      {
        label: 'Servers Online',
        value: `${data.onlineServers}/${data.totalServers}`,
        change: 'Live server statistics',
        icon: '▣',
        type: 'green'
      }
    ];
  }

  // Format incident creation time
  formatTime(dateValue: string): string {
    if (!dateValue) {
      return 'Unknown';
    }

    const date = new Date(dateValue);

    if (isNaN(date.getTime())) {
      return 'Unknown';
    }

    return date.toLocaleString();
  }

  // Automatically calculate critical incidents
  get criticalIncidentsCount(): number {
    return this.dashboardData?.criticalIncidents ??
      this.incidents.filter(i => i.severity === 'Critical').length;
  }

  // Automatically calculate open incidents
  get openIncidentsCount(): number {
    return this.dashboardData?.openIncidents ??
      this.incidents.filter(i => i.status === 'Open').length;
  }

  // Automatically calculate incidents in progress
  get inProgressCount(): number {
    return this.dashboardData?.inProgressIncidents ??
      this.incidents.filter(i => i.status === 'In Progress').length;
  }

  // Total incidents
  get totalIncidentsCount(): number {
    return this.dashboardData?.totalIncidents ?? this.incidents.length;
  }

  // Online servers
  get onlineServersCount(): number {
    return this.dashboardData?.onlineServers ??
      this.servers.filter(server => server.online).length;
  }

  // Offline servers
  get offlineServersCount(): number {
    return this.dashboardData?.offlineServers ??
      this.servers.filter(server => !server.online).length;
  }



  analyzeSelectedIncident(): void {
    if (this.selectedIncidentId === null) {
      this.analysisError = 'Please select an incident first.';
      return;
    }

    this.isAnalyzing = true;
    this.analysisError = '';
    this.analysisResult = null;
    this.recommendations = [];

    const incidentId = this.selectedIncidentId;

    const metrics = {
      availabilityImpact: this.availabilityImpact,
      affectedUsers: this.affectedUsers,
      businessImportance: this.businessImportance,
      technicalSeverity: this.technicalSeverity
    };

    this.incidentService.analyzeIncident(incidentId, metrics).subscribe({
      next: (result) => {
        console.log('ANALYSIS RESULT:', result);

        this.analysisResult = result;
        this.isAnalyzing = false;

        this.cdr.detectChanges();

        this.loadIncidentRecommendations(incidentId);
        this.loadIncidents();
        this.loadDashboard();
      },
      error: (error) => {
        console.error('Incident analysis failed:', error);

        this.analysisError =
          error.error?.message || 'Unable to analyse this incident.';

        this.isAnalyzing = false;
        this.cdr.detectChanges();
      }
    });
  }

  loadIncidentRecommendations(id: number): void {
    this.incidentService.getRecommendations(id).subscribe({
      next: (result) => {
        console.log('RECOMMENDATIONS:', result);
        this.recommendations = result.recommendations || [];
        this.cdr.detectChanges();
      },
      error: (error) => {
        console.error('Failed to load recommendations:', error);
        this.recommendations = [];
        this.cdr.detectChanges();
      }
    });
  }


  // Assign an engineer to an incident
  assignEngineer(incident: any): void {
    const engineerName = incident.engineerDraft.trim();

    if (!engineerName) {
      alert('Please enter an engineer name.');
      return;
    }

    this.incidentService
      .assignEngineer(incident.numericId, engineerName)
      .subscribe({
        next: () => {
          alert(`Incident assigned to ${engineerName} successfully.`);
          this.loadIncidents();
          this.loadDashboard();
        },
        error: (error) => {
          console.error('Engineer assignment failed:', error);
          alert(error.error?.message || 'Unable to assign engineer.');
        }
      });
  }

  // Update incident status
  updateIncidentStatus(incidentId: number, status: string): void {
    this.incidentService
      .updateIncidentStatus(incidentId, status)
      .subscribe({
        next: () => {
          this.loadIncidents();
          this.loadDashboard();
        },
        error: (error) => {
          console.error('Status update failed:', error);
          alert(error.error?.message || 'Unable to update incident status.');
        }
      });
  }

  createIncident(): void {
    if (
      !this.newIncident.title.trim() ||
      !this.newIncident.description.trim() ||
      !this.newIncident.serverName.trim()
    ) {
      alert('Please fill in all incident details.');
      return;
    }

    this.isCreatingIncident = true;

    this.incidentService.createIncident(this.newIncident).subscribe({
      next: () => {
        alert('New incident created successfully!');

        this.newIncident = {
          title: '',
          description: '',
          serverName: ''
        };

        this.isCreatingIncident = false;
        this.loadIncidents();
        this.loadDashboard();
      },
      error: (error) => {
        console.error('Incident creation failed:', error);
        alert(error.error?.message || 'Unable to create incident.');
        this.isCreatingIncident = false;
      }
    });
  }
  // Sidebar navigation handler
  selectPage(page: string): void {
    this.activePage = page;
  }
}

