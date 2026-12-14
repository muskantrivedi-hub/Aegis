
import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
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
}

@Injectable({
    providedIn: 'root'
})
export class IncidentService {

    private readonly apiUrl = '/api';

    constructor(private http: HttpClient) { }

    // Fetch all incidents
    getIncidents(): Observable<Incident[]> {
        return this.http.get<Incident[]>(
            `${this.apiUrl}/incidents`
        );
    }
    // Create a new incident
    createIncident(incident: {
        title: string;
        description: string;
        serverName: string;
    }): Observable<any> {
        return this.http.post(
            `${this.apiUrl}/incidents`,
            incident
        );
    }
    // Fetch dashboard statistics
    getDashboard(): Observable<DashboardData> {
        return this.http.get<DashboardData>(
            `${this.apiUrl}/dashboard`
        );
    }

    // Fetch a particular incident
    getIncidentById(id: number): Observable<Incident> {
        return this.http.get<Incident>(
            `${this.apiUrl}/incidents/${id}`
        );
    }

    // Fetch server monitoring information
    getServers(): Observable<Server[]> {
        return this.http.get<Server[]>(
            `${this.apiUrl}/servers`
        );
    }

    analyzeIncident(
        id: number,
        metrics: {
            availabilityImpact: number;
            affectedUsers: number;
            businessImportance: number;
            technicalSeverity: number;
        }
    ): Observable<any> {
        return this.http.post(
            `${this.apiUrl}/incidents/${id}/analyze`,
            metrics
        );
    }

    getRecommendations(id: number): Observable<any> {
        return this.http.get(
            `${this.apiUrl}/incidents/${id}/recommendations`
        );
    }

    updateIncidentStatus(id: number, status: string): Observable<any> {
        return this.http.put(
            `${this.apiUrl}/incidents/${id}/status`,
            { status }
        );
    }

    // Assign an incident to an engineer
    assignEngineer(id: number, engineerName: string): Observable<any> {
        return this.http.put(
            `${this.apiUrl}/incidents/${id}/assign`,
            { engineerName }
        );
    }


}
