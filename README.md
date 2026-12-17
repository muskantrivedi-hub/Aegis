# Aegis – AI-Assisted IT Operations and Incident Management

Aegis is a simulated IT operations and incident management platform. It monitors a set of **simulated** servers, detects threshold breaches, automatically records incidents in SQL Server, assesses severity and priority with transparent rules, and supports engineers with Gemini-powered (or rule-based fallback) investigation – while keeping every decision and remediation in human hands.

> **Scope:** all infrastructure telemetry in Aegis is simulated. Aegis does not connect to, monitor, or change real servers, and it never executes remediation commands.

## Live Demo

- **Website:** http://aegis-platform.runasp.net
- **GitHub Repository:** https://github.com/muskantrivedi-hub/Aegis

The live site runs the version deployed from `main`. The features below are on the `aegis-hackathon-upgrade` branch until it is deployed (see *Deploying the upgrade*).

## Key Features

| Area | What it does |
|---|---|
| **Dashboard** | Database-backed KPIs (active, critical, P1, awaiting acknowledgement, auto-detected), 24-hour incident trend, severity and workflow breakdowns, server health with CPU trend, active threshold alerts and recent incidents. Refreshes every 5 seconds. |
| **Live Monitoring** | Simulated PAYMENT, DATABASE, WEB, STORAGE and NETWORK servers with evolving CPU, memory, disk, network latency, packet loss, response time and availability. Start, pause/resume, stop, run-one-cycle and reset controls. Occasional autonomous anomalies. |
| **Scenario Simulator** | Seven repeatable scenarios – payment outage, database failure, CPU overload, memory exhaustion, disk critical, network failure, application timeout – that inject evidence, run detection and create incidents in SQL Server immediately. |
| **Automatic incident creation** | Warning/critical thresholds create incidents with a metric snapshot as evidence. One unresolved incident per *server + condition* (duplicate prevention, including incidents created before the upgrade). Worsening conditions escalate the existing incident; recovered conditions are noted but never auto-resolved. |
| **Intelligent assessment** | Separate, explainable C# rules for **severity** (technical seriousness) and **priority** (impact × urgency matrix). Every rule that fires is shown. Humans can override either value with a mandatory reason; overrides are respected by all later recalculations. |
| **Incident workflow** | Open → Acknowledged → Investigating → Resolved → Closed (with reopen). Timestamps (acknowledged/resolved/closed), assignment, notes and a full activity history are persisted. Search and filter by text, ID, status, severity, priority, source and server. |
| **AI Investigation** | Gemini receives the selected incident's title, description, category, server role, captured and current metrics, threshold breaches, assessment, related incidents and activity. Output: summary, evidence, ranked *unconfirmed* hypotheses, impact, severity/priority reasoning, investigation steps and recommendations requiring approval. Output is labelled **Gemini** or **Rule-based fallback** with the reason. |
| **Root Cause Analysis** | Per-incident workspace: detection trigger, metric history charts, ranked hypotheses, evidence, correlated incidents (±2 h) and activity. |
| **Reports** | Created vs resolved per day, MTTA/MTTR, breakdowns by severity, priority, status, category, server and source, AI usage and human overrides, CSV export. |

## Technology Stack

| Component | Technology |
|---|---|
| Frontend | Angular 22 (standalone components, signals, router), TypeScript |
| Backend | C#, ASP.NET Core Web API on .NET 10 |
| Database | Microsoft SQL Server |
| ORM | Entity Framework Core 10 (additive migrations) |
| AI Integration | Google Gemini via `Google.GenAI` (optional) |
| Hosting | MonsterASP.NET (live site); Docker Compose configuration included |

No new NuGet or npm packages were added for the upgrade; charts are lightweight SVG components.

## Architecture

```
Angular UI (Dashboard · Live Monitoring · Incidents · AI Investigation · Root Cause · Reports)
        │  polls /api every 5 s
        ▼
ASP.NET Core API
  ├─ IncidentsController     CRUD, filters, workflow, overrides, notes, analyze, RCA
  ├─ MonitoringController    start/pause/resume/stop, cycle, history, scenarios, reset
  ├─ DashboardController     KPIs, health, alerts, trend
  ├─ ReportsController       summary, MTTA/MTTR, breakdowns
  │
  ├─ ServerMonitoringBackgroundService ──► MonitoringEngine (runs only when state = Running)
  │        ServerMonitoringService        simulated metric random walk + scenario targets
  │        ServerIncidentDetectionService thresholds → dedupe by DetectionKey → incidents + activity
  ├─ IncidentAssessmentService            severity rules + priority matrix (+ human overrides)
  ├─ IncidentInvestigationService         builds IncidentContext → Gemini → fallback → persist
  │        GeminiAIService                timeout, retry on server error, never logs the key
  │        FallbackAnalysisEngine         evidence-based playbooks, hypotheses labelled unconfirmed
  └─ MonitoringState (singleton)          run state, active scenarios, in-memory metric history
        │
        ▼
SQL Server: Incidents · Servers · IncidentActivities
```

## Running the Project Locally

### Prerequisites

- .NET SDK 10, `dotnet-ef` tool
- Node.js and npm
- Microsoft SQL Server (Express is fine)

### 1. Configure the backend

Configure secrets with .NET User Secrets or environment variables. Never commit credentials.

```bash
cd Aegis.Api
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "YOUR_SQL_SERVER_CONNECTION_STRING"
dotnet user-secrets set "Gemini:ApiKey" "YOUR_GEMINI_API_KEY"   # optional
```

> **Caution:** user secrets override `appsettings.json`. If your user secrets point to the hosted database, local runs and `dotnet ef database update` will use it. For local testing, override the connection for that session, e.g. PowerShell: `$env:ConnectionStrings__DefaultConnection = "Server=localhost\SQLEXPRESS;Database=AegisDB;Trusted_Connection=True;TrustServerCertificate=True;"`.

Optional settings (appsettings, user secrets or environment variables):

| Setting | Default | Purpose |
|---|---|---|
| `Monitoring:AutoStart` | `false` | Start simulated monitoring automatically on startup. Off by default so a deployment never generates incidents on its own. |
| `Monitoring:IntervalSeconds` | `10` | Seconds between monitoring cycles (3–300). |
| `Monitoring:NaturalAnomalyChance` | `0.03` | Chance per server per cycle of an autonomous warning-level anomaly. |
| `Gemini:Model` | `gemini-3.8-flash` | Gemini model name. |
| `Gemini:TimeoutSeconds` | `45` | After this, the rule-based fallback is used. |

### 2. Apply database migrations

The upgrade adds one migration, `HackathonUpgradeMonitoringWorkflow`. It is **additive only**: new nullable/defaulted columns on `Incidents` and `Servers`, one new table `IncidentActivities`, and two indexes. Existing rows are preserved (existing incidents get `Source = 'Manual'`).

```bash
cd Aegis.Api
dotnet ef database update
# or explicitly target a database:
dotnet ef database update --connection "YOUR_CONNECTION_STRING"
```

### 3. Run the backend

Recommended for local development – forces a **local** SQL Server database for this run, even if user secrets contain the hosted connection string:

```powershell
.\scripts\run-local.ps1                              # AegisDB on localhost\SQLEXPRESS
.\scripts\run-local.ps1 -Database AegisDB_UpgradeTest
.\scripts\run-local.ps1 -Migrate                     # apply pending migrations to the local DB first
```

Or directly (uses whatever connection your configuration resolves to):

```bash
cd Aegis.Api
dotnet run --launch-profile http     # http://localhost:5283
```

On startup the API logs whether the connected database is up to date or which migrations are missing.

**Troubleshooting "Unable to load incidents"** – the UI now states the cause:
- *API is not reachable* → the backend is not running on port 5283 (the dev proxy returns 502).
- *API returned HTTP 500* → usually the connected database is missing the upgrade migration; check the startup log, then run `.\scripts\run-local.ps1 -Migrate` against a local database.

### 4. Run the Angular frontend

```bash
cd aegis-ui
npm install
npm start                            # http://localhost:4200, /api is proxied to :5283
```

### Tests and builds

```bash
cd Aegis.Api && dotnet build
cd aegis-ui  && npx ng build && npx ng test --watch=false
```

## API Endpoints

| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/api/incidents?search=&status=&severity=&priority=&category=&server=&source=` | List/filter incidents (`status=Active` = unresolved) |
| POST | `/api/incidents` | Create an incident (auto classification + assessment) |
| GET | `/api/incidents/{id}` · `/details` · `/activity` | Incident, details with activity, activity only |
| PUT | `/api/incidents/{id}/status` | Workflow transition (`{ status, note }`) |
| PUT | `/api/incidents/{id}/assign` | Assign engineer |
| POST | `/api/incidents/{id}/analyze` | AI investigation (optional analyst impact values) |
| GET | `/api/incidents/{id}/rca` | Root-cause workspace data |
| GET | `/api/incidents/{id}/recommendations` | Context-specific recommendations |
| POST | `/api/incidents/{id}/assess` | Recalculate rule-based severity/priority |
| PUT | `/api/incidents/{id}/assessment` | Human override (`{ severity, priority, reason }` or `{ clearOverrides: true }`) |
| POST | `/api/incidents/{id}/notes` | Add a timeline note |
| GET | `/api/dashboard` | Dashboard data |
| GET | `/api/servers` | Simulated server readings |
| POST | `/api/servers/detect-incidents` | Run detection on current readings |
| GET | `/api/monitoring/status` · `/history` · `/scenarios` | Engine state, metric history, scenario catalog |
| POST | `/api/monitoring/start` · `pause` · `resume` · `stop` · `cycle` · `reset` | Monitoring controls |
| POST | `/api/monitoring/scenarios/{key}` | Trigger a scenario |
| GET | `/api/reports/summary?days=7` | Report summary |
| GET | `/api/health` | Health check |

## Deploying the upgrade (when you decide to)

1. Back up the production database.
2. Apply the additive migration to production **before** deploying the new API (the new code reads the new columns).
3. Build the Angular app (`npx ng build`) and publish it with the API as before (the API serves `wwwroot`).
4. Leave `Monitoring:AutoStart` at `false` unless continuous simulated incident generation is wanted on the live site.

## Limitations

- Monitoring is simulated; there is no agent, SNMP, cloud API or log ingestion.
- Metric history is kept in memory (last 120 samples per server) and resets when the API restarts; incidents, evidence snapshots and activity are persisted.
- No authentication or role-based access control (as before); monitoring and scenario controls are open to anyone who can reach the API.
- AI output is advisory. Hypotheses are never confirmed by Aegis; Gemini response time depends on Google's service load, and the fallback is used after the timeout. If Gemini rejects requests (for example, free-tier quota exceeded), Aegis falls back immediately, shows the reason, and pauses Gemini calls for 10 minutes.
- Monitoring state (running/paused) is per API process; it is not shared across multiple instances.

## Future Enhancements

- Real telemetry sources (Prometheus, Azure Monitor, Windows performance counters).
- Authentication and role-based access control for operators and approvers.
- Notifications (email, Teams, Slack) and on-call schedules.
- Persisted metric time series and SLA tracking.

---

**Aegis – Detect faster. Prioritise smarter. Resolve better.**
