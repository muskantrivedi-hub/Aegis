# Aegis – Presentation Notes

Notes for presenting the Aegis hackathon upgrade. Everything described here is what is actually implemented on the `aegis-hackathon-upgrade` branch.

## 1. One-line pitch

Aegis is an AI-assisted IT operations platform that watches (simulated) infrastructure, turns threshold breaches into well-evidenced incidents automatically, explains how serious and how urgent each one is, and helps engineers investigate – without ever taking actions on its own.

## 2. Problem

- Operations teams receive many alerts. Turning an alert into a useful incident (evidence, severity, priority, owner) is manual and inconsistent.
- AI assistants often give generic advice that ignores the actual incident, or state guesses as facts.
- Automated tools that "self-heal" are risky without human approval.

## 3. What we built

| Capability | Implementation |
|---|---|
| Simulated monitoring | `ServerMonitoringService` evolves CPU, memory, disk, latency, packet loss, response time and availability for five role-based servers (PAYMENT, DATABASE, WEB, STORAGE, NETWORK) with a bounded random walk. A hosted background service runs cycles only while the engine is **Running** (start/pause/resume/stop). |
| Autonomous detection | `ServerIncidentDetectionService` applies warning/critical thresholds every cycle, saves incidents to SQL Server with a JSON evidence snapshot, and logs a `Detected` activity. |
| Duplicate prevention | Each condition has a `DetectionKey` (`SERVER|metric`). While an incident for that key is unresolved, repeated detections update evidence (keeping the peak reading) instead of creating new incidents. Incidents created before the upgrade are matched by their legacy titles. |
| Escalation, not silent change | A worsening condition escalates severity and logs `Escalated`. A recovered condition logs `ConditionCleared` but is **never auto-resolved** – a human verifies and resolves. |
| Scenario simulator | Seven scenarios inject evidence on the right server role, run detection immediately and return the created incidents. Re-triggering an active scenario reports "duplicates prevented". |
| Assessment rules | `IncidentAssessmentService`: severity points (detected level, availability at detection or now, report language for manual incidents, optional analyst impact score) → Critical/High/Medium/Low. Priority is separate: business impact from the server role × urgency from severity → P1–P4. Each fired rule is stored as an explanation. Human overrides need a reason, are logged, and are respected by later recalculations. |
| Workflow | Open → Acknowledged → Investigating → Resolved → Closed (+ reopen), with timestamps that power MTTA/MTTR, assignment, notes and a full activity history. |
| AI investigation | `IncidentInvestigationService` builds an `IncidentContext` (title, description, category, source, server role, detection snapshot, current readings, current breaches, assessment, related incidents, recent activity) and sends it to Gemini with strict rules: cite the evidence, rank hypotheses, never confirm a root cause, never recommend automatic destructive actions. |
| Fallback | If Gemini is not configured, errors, returns nothing or exceeds the timeout, `FallbackAnalysisEngine` produces the same eight-section report from evidence-based playbooks. The UI labels it **Rule-based fallback** and shows the reason. |
| Root cause workspace | Trigger, metric history charts, ranked hypotheses, evidence, correlated incidents in a ±2 h window, and activity. |
| Dashboard and reports | Live, database-backed statistics; trend, severity and status charts; server health; alerts; MTTA/MTTR; breakdowns; CSV export. |

## 4. Why the AI analysis was previously "the same for every incident" (and the fix)

Root causes found in the original code:

1. The fallback ran **before** the incident was classified, so new incidents always used the generic *Unclassified* recommendations.
2. Classification used only the description, not the title or server.
3. Gemini received only title, description and server name – no category, metrics, assessment or related incidents.
4. The analysis text was never saved to the incident.

Fixes: classification uses title + description + server role (monitoring incidents use the breached metric); Gemini and the fallback both receive the full `IncidentContext`; the fallback reasons from the actual trigger metric, current breaches, server role and correlated incidents; results are saved with their source (`Gemini`/`Fallback`) and timestamp.

Verified during testing: a network-gateway availability incident produced a Gemini report citing 18% packet loss and 650 ms latency and the correlated payment incidents; fallback reports for different incidents produced different top hypotheses (memory leak, slow downstream dependency, host crash, network congestion, recent deployment).

## 5. Responsible-AI and safety points to mention

- Monitoring data is **simulated** and labelled as such throughout the UI.
- Every hypothesis is labelled *unconfirmed*; the report ends with confidence and limitations.
- Aegis never executes remediation; recommendations are marked "require human approval".
- Severity and priority are rule-based and explainable; AI does not change them.
- Humans can override assessments, and the override and reason are audited.
- The Gemini API key is read from configuration/user secrets and never logged or returned.
- Monitoring is stopped by default after deployment (`Monitoring:AutoStart=false`).

## 6. Architecture (talk track)

Angular (signals + router) polls the ASP.NET Core API every five seconds. The API has controllers for incidents, monitoring, dashboard and reports. A singleton `MonitoringState` holds the engine state and in-memory metric history; a hosted background service drives `MonitoringEngine` cycles. Detection, assessment and investigation are separate services. SQL Server stores incidents (with evidence snapshots and assessment reasons), servers and the activity log via EF Core; the upgrade migration is purely additive.

## 7. Five-minute demo script

**Before the demo:** run the API and UI locally (see README). Optionally resolve or close older open incidents so new detections stand out. Have Gemini configured; if Gemini is slow, the fallback is the expected behaviour – show the label.

| Time | Action | What to say |
|---|---|---|
| 0:00 – 0:30 | Open **Dashboard**. | "Everything here is live from SQL Server: active and critical incidents, P1 count, server health and active alerts." |
| 0:30 – 1:15 | Go to **Live Monitoring**, click **Start**. Point at the sparklines and the cycle counter. | "Five simulated servers with seven metrics each. The engine runs every few seconds; thresholds are listed at the bottom. It can pause, resume and stop." |
| 1:15 – 2:00 | Trigger **Payment outage**. Show the result box with the new incidents. Click **Re-trigger**. | "The scenario injects evidence, detection runs immediately and incidents are saved. Re-triggering doesn't create duplicates – one open incident per server and condition." |
| 2:00 – 2:45 | Open the new incident in **Incidents**. Show detection evidence, assessment explanations, then **Acknowledge** and **Start investigation**. Optionally override priority with a reason. | "Severity and priority are calculated separately with transparent rules – every point is explained. A human can override with a reason; it's audited in the activity history." |
| 2:45 – 3:45 | Click **AI investigation** → **Run investigation**. Show the source badge, hypotheses and the advisory, then expand *Exact context sent*. | "Gemini receives this incident's real data – metrics at detection, current readings, related incidents. Hypotheses are ranked and unconfirmed. If Gemini is unavailable, Aegis produces a labelled rule-based analysis instead." |
| 3:45 – 4:30 | Open **Root Cause Analysis** for the same incident. | "Trigger, metric history, ranked hypotheses and incidents in the same time window – that's how an engineer separates cause from symptom." |
| 4:30 – 5:00 | **Resolve** the incident, show **Reports** (MTTA/MTTR, created vs resolved, CSV). | "Status timestamps feed MTTA and MTTR. Aegis detects faster, prioritises smarter and helps resolve better – with humans in control." |

Backup plan: if monitoring or Gemini misbehave, use **Run one cycle** and the scenario buttons (they work even when monitoring is stopped); the fallback analysis is fully offline.

## 8. Honest limitations (if asked)

- Telemetry is simulated; there is no agent or real monitoring integration.
- Metric history lives in memory and resets on restart (incidents, evidence and activity are persisted).
- No authentication/RBAC yet; controls are open to anyone who can reach the API.
- Gemini latency depends on Google's service load; long waits fall back to rules after the configured timeout.
- Monitoring state is per API instance.

## 9. Possible next steps

Real telemetry sources, authentication and approvals, notifications/on-call integration, persisted time series and SLA tracking, and learning from resolved incidents to improve hypothesis ranking.
