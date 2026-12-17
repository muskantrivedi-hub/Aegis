
import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';

// Structure of an incident returned by the backend
export interface Incident {
    id: number;
    title: string;
    description: string;
    category: string;
    severity: string;
    priority: string;
    status: string;
    serverName: string;
    assignedEngineer: string;
    createdAt: string;
    aiAnalysis?: string | null;
    source?: string;
    detectionKey?: string | null;
    metricSnapshot?: string | null;
    severityReason?: string | null;
    priorityReason?: string | null;
    severityOverridden?: boolean;
    priorityOverridden?: boolean;
    aiAnalysisSource?: string | null;
    aiAnalyzedAt?: string | null;
    updatedAt?: string | null;
    acknowledgedAt?: string | null;
    resolvedAt?: string | null;
    closedAt?: string | null;
}

export interface LabelCount { label: string; count: number; }

export interface DetectedCondition {
    serverName: string;
    role: string;
    metricKey: string;
    metricName: string;
    level: string;
    value: number;
    unit: string;
    description: string;
    detectionKey: string;
}

// Structure of dashboard statistics
export interface DashboardData {
    totalIncidents: number;
    criticalIncidents: number;
    openIncidents: number;
    inProgressIncidents: number;
    resolvedIncidents: number;
    unassignedIncidents: number;
    totalServers: number;
    onlineServers: number;
    offlineServers: number;
    activeIncidents?: number;
    acknowledgedIncidents?: number;
    investigatingIncidents?: number;
    closedIncidents?: number;
    p1Active?: number;
    autoDetectedIncidents?: number;
    createdLast24h?: number;
    activeBySeverity?: LabelCount[];
    byStatus?: LabelCount[];
    trend24h?: { hour: string; count: number }[];
    serverHealth?: {
        serverName: string; role: string; healthStatus: string; isOnline: boolean;
        cpuUsage: number; memoryUsage: number; diskUsage: number;
        responseTimeMs: number; availabilityPercent: number; activeIncidents: number;
    }[];
    activeAlerts?: DetectedCondition[];
    recentIncidents?: Incident[];
    monitoring?: { state: string; lastCycleAt: string | null; cycleCount: number; activeScenarios: number };
    generatedAt?: string;
}

// Structure of server information returned by the backend
export interface Server {
    id: number;
    serverName: string;
    cpuUsage: number;
    memoryUsage: number;
    diskUsage: number;
    isOnline: boolean;
    lastChecked: string;
    role?: string;
    networkLatencyMs?: number;
    packetLossPercent?: number;
    responseTimeMs?: number;
    availabilityPercent?: number;
    healthStatus?: string;
}

export interface MetricSample {
    timestamp: string;
    cpu: number;
    memory: number;
    disk: number;
    latencyMs: number;
    packetLoss: number;
    responseTimeMs: number;
    availability: number;
    online: boolean;
}

export interface MonitoringStatus {
    state: 'Stopped' | 'Running' | 'Paused';
    startedAt: string | null;
    lastCycleAt: string | null;
    cycleCount: number;
    incidentsCreated: number;
    intervalSeconds: number;
    simulated: boolean;
    activeScenarios: { server: string; key: string; name: string; remainingCycles: number; startedAt: string; isNaturalDrift: boolean }[];
    activeAlerts: DetectedCondition[];
    thresholds: { key: string; displayName: string; unit: string; warning: number; critical: number; higherIsWorse: boolean }[];
    events: { timestamp: string; message: string }[];
}

export interface Scenario {
    key: string;
    name: string;
    description: string;
    targetRole: string;
    expectedConditions: string;
    durationCycles: number;
}

export interface Activity {
    id: number;
    incidentId: number;
    timestamp: string;
    action: string;
    details: string;
    actor: string;
}

export interface IncidentDetails {
    incident: Incident;
    activity: Activity[];
    server: Server | null;
    allowedStatuses: string[];
    severityLevels: string[];
    priorityLevels: string[];
}

export interface Hypothesis { title: string; rationale: string; likelihood: string; }

export interface Assessment {
    severity: string;
    severityPoints: number;
    severityReasons: string[];
    priority: string;
    impact: string;
    urgency: string;
    priorityReasons: string[];
    analystScore: number | null;
    severityOverridden: boolean;
    priorityOverridden: boolean;
}

export interface AnalysisResult {
    incidentId: number;
    incidentTitle: string;
    category: string;
    serverName: string;
    severityScore: number;
    severity: string;
    priority: string;
    status: string;
    assessment: Assessment;
    aiAnalysis: string;
    analysisSource: 'Gemini' | 'Fallback';
    analysisModel: string;
    fallbackReason: string | null;
    geminiConfigured: boolean;
    structured: { hypotheses: Hypothesis[]; evidence: string[]; investigationSteps: string[]; recommendations: string[] };
    contextUsed: string;
    generatedAt: string;
    message: string;
}

export interface RootCauseData {
    incident: Incident;
    role: string;
    server: Server | null;
    currentConditions: DetectedCondition[];
    trigger: { metric: string | null; level: string | null; value: number | null; readings: string | null; scenario: string | null };
    evidence: string[];
    hypotheses: Hypothesis[];
    investigationSteps: string[];
    correlatedTimeline: { id: number; title: string; serverName: string; severity: string; status: string; createdAt: string; isCurrent: boolean }[];
    metricHistory: MetricSample[];
    activity: Activity[];
    assessment: Assessment;
    lastAnalysis: { source: string | null; generatedAt: string | null };
    note: string;
}

export interface ReportSummary {
    days: number;
    since: string;
    total: number;
    resolved: number;
    active: number;
    autoDetected: number;
    analysed: number;
    analysedByGemini: number;
    analysedByFallback: number;
    humanOverrides: number;
    mttaMinutes: number | null;
    mttrMinutes: number | null;
    mttaSample: number;
    mttrSample: number;
    bySeverity: LabelCount[];
    byPriority: LabelCount[];
    byStatus: LabelCount[];
    byCategory: LabelCount[];
    bySource: LabelCount[];
    byServer: LabelCount[];
    daily: { date: string; created: number; resolved: number }[];
}

export interface IncidentFilters {
    search?: string;
    status?: string;
    severity?: string;
    priority?: string;
    category?: string;
    server?: string;
    source?: string;
}

@Injectable({
    providedIn: 'root'
})
export class IncidentService {

    private readonly apiUrl = '/api';

    constructor(private http: HttpClient) { }

    // Fetch incidents (optionally filtered)
    getIncidents(filters: IncidentFilters = {}): Observable<Incident[]> {
        let params = new HttpParams();
        for (const [key, value] of Object.entries(filters)) {
            if (value) params = params.set(key, value);
        }
        return this.http.get<Incident[]>(`${this.apiUrl}/incidents`, { params });
    }

    // Create a new incident
    createIncident(incident: {
        title: string;
        description: string;
        serverName: string;
    }): Observable<Incident> {
        return this.http.post<Incident>(`${this.apiUrl}/incidents`, incident);
    }

    // Fetch dashboard statistics
    getDashboard(): Observable<DashboardData> {
        return this.http.get<DashboardData>(`${this.apiUrl}/dashboard`);
    }

    // Fetch a particular incident
    getIncidentById(id: number): Observable<Incident> {
        return this.http.get<Incident>(`${this.apiUrl}/incidents/${id}`);
    }

    getIncidentDetails(id: number): Observable<IncidentDetails> {
        return this.http.get<IncidentDetails>(`${this.apiUrl}/incidents/${id}/details`);
    }

    // Fetch server monitoring information
    getServers(): Observable<Server[]> {
        return this.http.get<Server[]>(`${this.apiUrl}/servers`);
    }

    analyzeIncident(
        id: number,
        metrics?: {
            availabilityImpact: number;
            affectedUsers: number;
            businessImportance: number;
            technicalSeverity: number;
        }
    ): Observable<AnalysisResult> {
        return this.http.post<AnalysisResult>(`${this.apiUrl}/incidents/${id}/analyze`, metrics ?? {});
    }

    getRecommendations(id: number): Observable<any> {
        return this.http.get(`${this.apiUrl}/incidents/${id}/recommendations`);
    }

    getRootCause(id: number): Observable<RootCauseData> {
        return this.http.get<RootCauseData>(`${this.apiUrl}/incidents/${id}/rca`);
    }

    updateIncidentStatus(id: number, status: string, note?: string): Observable<any> {
        return this.http.put(`${this.apiUrl}/incidents/${id}/status`, { status, note });
    }

    // Assign an incident to an engineer
    assignEngineer(id: number, engineerName: string): Observable<any> {
        return this.http.put(`${this.apiUrl}/incidents/${id}/assign`, { engineerName });
    }

    overrideAssessment(id: number, body: { severity?: string; priority?: string; reason?: string; clearOverrides?: boolean }): Observable<any> {
        return this.http.put(`${this.apiUrl}/incidents/${id}/assessment`, body);
    }

    reassess(id: number): Observable<any> {
        return this.http.post(`${this.apiUrl}/incidents/${id}/assess`, {});
    }

    addNote(id: number, note: string): Observable<Activity> {
        return this.http.post<Activity>(`${this.apiUrl}/incidents/${id}/notes`, { note });
    }

    // ---- Monitoring and scenarios ----
    getMonitoringStatus(): Observable<MonitoringStatus> {
        return this.http.get<MonitoringStatus>(`${this.apiUrl}/monitoring/status`);
    }

    controlMonitoring(action: 'start' | 'pause' | 'resume' | 'stop' | 'cycle' | 'reset'): Observable<any> {
        return this.http.post(`${this.apiUrl}/monitoring/${action}`, {});
    }

    getMetricHistory(): Observable<Record<string, MetricSample[]>> {
        return this.http.get<Record<string, MetricSample[]>>(`${this.apiUrl}/monitoring/history`);
    }

    getScenarios(): Observable<Scenario[]> {
        return this.http.get<Scenario[]>(`${this.apiUrl}/monitoring/scenarios`);
    }

    triggerScenario(key: string): Observable<any> {
        return this.http.post(`${this.apiUrl}/monitoring/scenarios/${key}`, {});
    }

    getReport(days: number): Observable<ReportSummary> {
        return this.http.get<ReportSummary>(`${this.apiUrl}/reports/summary`, { params: { days } });
    }
}
