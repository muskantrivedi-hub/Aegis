\# Aegis – AI-Powered IT Incident Management System



Aegis is an AI-powered IT incident management platform designed to help organizations monitor server health, identify IT incidents, prioritize issues, and recommend troubleshooting actions through a centralized dashboard.



\## Live Demo



\*\*Website:\*\* http://aegis-platform.runasp.net



\*\*GitHub Repository:\*\* https://github.com/muskantrivedi-hub/Aegis



\## Project Overview



IT teams often face challenges identifying, classifying, and resolving technical incidents quickly. Aegis provides a centralized incident management solution that helps organize incidents, assess their severity, assign priorities, and recommend possible resolution steps.



The project combines a C# decision engine with optional Gemini AI analysis and a web-based monitoring dashboard.



\## Key Features



\- \*\*Incident Management:\*\* Create, view, and manage IT incidents.

\- \*\*AI-Based Analysis:\*\* Analyze incidents and generate troubleshooting recommendations.

\- \*\*Severity Classification:\*\* Categorize incidents according to their severity.

\- \*\*Priority Assignment:\*\* Identify incidents requiring immediate attention.

\- \*\*Server Monitoring:\*\* View the status of simulated servers and detect potential issues.

\- \*\*Engineer Assignment:\*\* Assign incidents to responsible engineers.

\- \*\*Dashboard:\*\* View incident statistics and operational status.

\- \*\*Reports:\*\* Access incident reporting information.

\- \*\*Fallback Analysis:\*\* Continue using rule-based analysis when Gemini API access is not configured.



\## Technology Stack



| Component | Technology |

|---|---|

| Frontend | Angular, TypeScript |

| Backend | C#, ASP.NET Core Web API |

| Database | Microsoft SQL Server |

| ORM | Entity Framework Core |

| AI Integration | Google Gemini API (optional) |

| Hosting | MonsterASP.NET |

| Version Control | Git and GitHub |



\## System Architecture



1\. The Angular frontend provides the user interface.

2\. The ASP.NET Core Web API handles application requests and business logic.

3\. Entity Framework Core manages communication with SQL Server.

4\. The incident analysis services classify incidents and generate recommendations.

5\. Gemini AI can provide additional analysis when an API key is configured.

6\. A rule-based fallback engine supports analysis without Gemini API access.



\## Main Application Modules



\- Dashboard

\- Incident Management

\- Server Monitoring

\- AI Analysis

\- Reports



\## Running the Project Locally



\### Prerequisites



\- .NET SDK 10

\- Node.js and npm

\- Angular CLI

\- Microsoft SQL Server

\- Git



\### 1. Clone the Repository



```bash

git clone https://github.com/muskantrivedi-hub/Aegis.git

cd Aegis

```



\### 2. Configure the Backend



Configure your SQL Server connection string using .NET User Secrets or an environment variable. Do not commit credentials to GitHub.



For example, from the `Aegis.Api` directory:



```bash

dotnet user-secrets init

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "YOUR\_SQL\_SERVER\_CONNECTION\_STRING"

```



Gemini API configuration is optional:



```bash

dotnet user-secrets set "Gemini:ApiKey" "YOUR\_GEMINI\_API\_KEY"

```



\### 3. Apply Database Migrations



```bash

dotnet ef database update

```



\### 4. Run the Backend



```bash

dotnet run

```



\### 5. Run the Angular Frontend



Open another terminal:



```bash

cd aegis-ui

npm install

npm start

```



The local frontend and backend addresses depend on the development configuration.



\## API Endpoints



| Method | Endpoint | Purpose |

|---|---|---|

| GET | `/api/incidents` | Retrieve incidents |

| POST | `/api/incidents` | Create an incident |

| GET | `/api/dashboard` | Retrieve dashboard statistics |

| GET | `/api/servers` | Retrieve server information |

| POST | `/api/servers/detect-incidents` | Detect simulated server incidents |

| GET | `/api/reports` | Retrieve report information |

| POST | `/api/incidents/{id}/analyze` | Analyze an incident |

| GET | `/api/incidents/{id}/recommendations` | Retrieve recommendations |



\## Demo Scope



Aegis includes simulated server monitoring for demonstration purposes. It is intended to demonstrate incident detection, classification, prioritization, assignment, and resolution workflows. It does not claim to monitor actual enterprise infrastructure.



\## Future Enhancements



\- Integration with real infrastructure monitoring tools.

\- Advanced predictive analytics.

\- Role-based access control.

\- Email and notification integrations.

\- Enhanced reporting and analytics.



\## Project Purpose



Aegis was developed as an IT incident management solution to demonstrate how AI-assisted analysis, automated decision logic, and modern web technologies can support faster and more organized incident response.



\---



\*\*Aegis – Detect. Analyze. Resolve.\*\*

