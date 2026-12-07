# Central Energy Database (CED) — Gate 03 Proof of Concept

**GreenBDG Africa (Pty) Ltd · Department of Electricity and Energy (DEE) · Energy Planning Chief Directorate**

> **Release status: POC only — not approved for production.** This repository demonstrates selected Gate 03 workflows. It is not the complete 12-month DEE programme, and it does not yet implement every capability described in the project proposal or tender requirements.

## 1. Purpose and proposal alignment

The Central Energy Database (CED) is intended to become an authoritative, governed repository for energy information supporting national energy planning, the Integrated Energy Plan, energy balances, indicators and reporting obligations.

We are using Gate 03 to prove a focused, end-to-end reporting and maker-checker workflow with controlled sample data. We will use this repository to validate user journeys, role boundaries, API integration, responsive experience and deployment approach before expanding the solution. This remains a technical proof of concept; it is not evidence that the full tender scope has been delivered or accepted.

### Prototype capability boundary

| Proposal / TOR capability | Gate 03 POC position |
| --- | --- |
| Role-based provider submission | Implemented for the demonstrated workflow |
| Independent review and approval | Implemented with maker-checker checks |
| Organisation-scoped records | Implemented in the current API workflow |
| Audit events | Implemented for key authentication and workflow actions |
| Commodity, flow and energy record capture | Basic illustrative workflow implemented |
| Conversion to terajoules | Demonstrated using seeded illustrative factors; not approved national factors |
| Energy Balance builder and historical IEA trends | Not implemented |
| Full energy / energy-efficiency indicator engine | Not implemented |
| Excel/PDF historical data migration and ETL | Not implemented |
| Document repository and secure upload | Not implemented; document metadata entity is not a document-management service |
| Microsoft Entra ID SSO | Not integrated; local JWT demo authentication is used |
| SharePoint Online / Exchange Online | Not integrated |
| Power BI dashboards | Not integrated |
| Power Platform forms / automation | Not integrated |
| Hangfire persisted background processing and fail-over | Not implemented |
| Organisation user administration | POC implementation now supports organisation-scoped user creation, role changes and access activation/deactivation with audit events; no cross-organisation directory or external identity integration |
| SQL Server operational store / Azure SQL analytical store | Not implemented; current persistence is SQLite |
| IIS / Windows Server production hosting | Not deployed or verified |
| Production security, performance, DR and UAT | Outstanding |

We will use this capability table as our boundary for demonstrations, tender evidence and release planning. We need to close the outstanding gaps before claiming proposal-wide delivery. All demo energy values and conversion factors are illustrative and must never be presented as official DEE statistics.

## 2. User roles and responsibilities

| Role | What the user does | Main workspace |
| --- | --- | --- |
| **Provider** | Creates a reporting draft, selects an open reporting period, captures commodity/flow/quantity/unit records, saves, submits and responds to correction requests. | Overview and My submissions |
| **Reviewer** | Opens the review queue, inspects submitted records, starts a review, records comments, then requests corrections or recommends approval. | Overview and Review queue |
| **Approver** | Independently inspects a reviewer-recommended submission and records the final approval or rejection. | Overview and Approval queue |
| **Administrator** | Monitors organisation-level submission totals, creates user accounts and role assignments, and activates/deactivates access within the current organisation. | Overview and Administration |

### Maker-checker rules

- A Provider cannot review their own submission.
- The Reviewer must be the reviewer assigned when the review is started.
- An Approver must be different from both the submitting Provider and the assigned Reviewer.
- Workflow records are filtered using the organisation scope in the signed identity token.
- UI visibility is not a security boundary: API authorization and domain checks must enforce the rules.

## 2.1 POC demo accounts

We will use these four seeded role accounts in the isolated `DEMO-UTILITY` organisation to test each workspace and the complete hand-off between roles:

| Role | Demo sign-in |
| --- | --- |
| Provider | `provider@ced.demo` |
| Reviewer | `reviewer@ced.demo` |
| Approver | `approver@ced.demo` |
| Administrator | `admin@ced.demo` |

**Shared POC-only password:** `Demo@2026`. We will configure the API's `CED_DEMO_PASSWORD` to this exact value when seeding a fresh isolated demo database. The seeder aligns all four demo account password hashes to that configured value. Never reuse these accounts or this password for real DEE users or production data.

## 3. End-to-end user journey

We will test this as one connected process, signing out and signing in as the next role at each hand-off. Each user must land on the dashboard for their own role, and the API—not just the navigation—must enforce the role and organisation scope.

1. **Sign in:** each user signs in with their role-specific demo email and the shared development password configured locally.
2. **Provider prepares a report:** select an open reporting period; add at least one energy record; choose commodity and flow; enter a positive quantity and unit; save the draft.
3. **Provider submits:** submit the draft. The report moves to Submitted or Resubmitted and appears in the review queue.
4. **Reviewer starts review:** inspect the record details and start the review. The report moves to Under Review.
5. **Reviewer decides:**
   - Request Correction: comments are required; the Provider edits the returned record set and submits it again.
   - Recommend Approval: comments are required; the report moves to Recommended for Approval.
6. **Approver decides:** inspect the records and approve or reject the recommended submission. The approver is independent of the Provider and Reviewer.
7. **Provider and Administrator track progress:** the Provider sees the final status in submission history; the Administrator sees organisation-level totals.
8. **Audit trail:** key workflow actions are written to audit events for traceability.

### Workflow state diagram

```mermaid
stateDiagram-v2
    [*] --> Draft: Provider creates
    Draft --> Submitted: Provider submits
    Submitted --> UnderReview: Reviewer starts
    Resubmitted --> UnderReview: Reviewer starts
    UnderReview --> CorrectionRequested: Reviewer requests correction
    CorrectionRequested --> Resubmitted: Provider updates and submits
    UnderReview --> RecommendedForApproval: Reviewer recommends
    RecommendedForApproval --> Approved: Independent approver approves
    RecommendedForApproval --> Rejected: Independent approver rejects
    Approved --> [*]
    Rejected --> [*]
```

## 4. Architecture

We are building the POC as a .NET 10 modular monolith split into a Blazor Web host, a REST API and Clean Architecture-oriented projects. We will continue moving use cases into `CED.Application`; today it is a boundary/project shell, so we do not claim that all application orchestration is already implemented there.

### Clean Architecture diagram

```mermaid
flowchart TB
    USER["Provider, Reviewer, Approver, Administrator"]
    WEB["CED.Web - Blazor Interactive Server"]
    CLIENT["CED.Web.Client - role-aware pages and API client"]
    API["CED.Api - REST endpoints, JWT and authorization policies"]
    APP["CED.Application - use-case boundary (partial)"]
    DOMAIN["CED.Domain - entities and business rules"]
    INFRA["CED.Infrastructure - EF Core, migrations and seeding"]
    DB[("SQLite POC database")]

    USER --> WEB
    WEB --> CLIENT
    CLIENT -->|"HTTPS / JSON / bearer token"| API
    API --> APP
    APP --> DOMAIN
    API --> INFRA
    INFRA --> DOMAIN
    INFRA --> DB
```

### Runtime request flow

```mermaid
sequenceDiagram
    actor User
    participant UI as Blazor workspace
    participant Client as CED API client
    participant API as CED REST API
    participant Auth as JWT and role policies
    participant DB as EF Core and SQLite

    User->>UI: Sign in with assigned demo account
    UI->>Client: Submit credentials
    Client->>API: POST /api/auth/login
    API->>DB: Verify password and active organisation assignment
    API-->>Client: Signed token, role and organisation scope
    Client-->>UI: Restore the matching role dashboard
    User->>UI: Perform an allowed role action
    UI->>Client: Send API request
    Client->>API: Bearer token and request
    API->>Auth: Validate identity, role and scope
    Auth-->>API: Authorized principal
    API->>DB: Apply workflow rules and persist change
    DB-->>API: Saved result
    API-->>Client: Success or safe validation response
    Client-->>UI: Show plain-language feedback
```

### Project structure

| Project | Responsibility |
| --- | --- |
| `CED.Domain` | Core entities, roles, statuses and domain behaviour |
| `CED.Application` | Application/use-case boundary; currently limited |
| `CED.Infrastructure` | EF Core context, configurations, migrations and demo seeding |
| `CED.Api` | REST endpoints, JWT, role policies, rate limiting and API error handling |
| `CED.Web.Client` | Blazor pages, role-aware navigation, forms and API client |
| `CED.Web` | Interactive Server host, shared theme assets and API client configuration |
| `CED.Domain.Tests` | Domain behaviour tests |
| `CED.Application.Tests` | Application project tests; currently minimal |
| `CED.Api.Tests` | API authentication and workflow integration tests |

**Technology:** .NET 10, ASP.NET Core Minimal APIs, Blazor Interactive Server, EF Core 10, SQLite, JWT bearer authentication and xUnit.

## 5. UI, home dashboard and session standards

We will use the shared navy / teal / neutral visual theme, Material Symbols iconography, responsive navigation, clear dashboard cards, status chips, tables, loading/empty states, field feedback and dismissible success/warning/error notifications. Our home route provides a public CED introduction before sign-in and a role-aware dashboard after sign-in. The public page explains the POC purpose, capabilities, workflow and role hand-offs. Signed-in Providers see their submission summary; Reviewers see their review queue; Approvers see their approval queue; Administrators see organisation metrics and administration actions. The navigation shows only the signed-in role's permitted workspace and provides a visible Sign out action.

UI acceptance expectations for future changes:

- Keep iconography, spacing, typography, focus states and colours consistent with the shared theme in `src/CED.Web/wwwroot/app.css`.
- Pair status colour with readable status text; never communicate status by colour alone.
- Keep forms short and grouped by task, with clear labels, helpful examples and field-level errors.
- Disable duplicate submissions while an action is in progress and show a clear progress state.
- Use plain-language feedback; do not expose exception messages, stack traces, SQL or internal identifiers to end users.
- Ensure keyboard access, visible focus, semantic labels, responsive small-screen layouts and horizontally scrollable data tables where needed.
- Keep success, warning and error feedback dismissible and associated with the action that caused it.
- Keep notifications out of the way of buttons, form fields and table actions; users must be able to continue working while feedback is visible.
- Restore a valid session after browser refresh, attach the bearer token to authenticated API requests, and clear protected browser storage plus the API authorization header on sign-out or token expiry. An expired/invalid session returns the user to sign-in with a clear message.
- The four seeded demonstration accounts are separate user identities with different role-specific email addresses but share the configured POC-only `CED_DEMO_PASSWORD` (default in automated tests and deployment examples: `Demo@2026`). This is only for isolated demo testing; real users must have individual credentials.
- Route each signed-in user to the correct role dashboard. Navigation visibility is a usability aid, never the authorization boundary; the API must enforce role and organisation scope on every protected operation.

We will use automated browser checks at phone (390px), tablet (768px) and desktop (1440px) widths to exercise sign-in, session restoration, role dashboards, navigation, workflow actions and sign-out. These checks are regression coverage, not a substitute for manual keyboard, screen-reader, contrast and formal DEE accessibility/UAT assessment.

## 6. Local development setup

### Prerequisites

- .NET SDK 10.0.x
- Git
- Two terminals for the API and web host

Clone and restore:

```bash
git clone https://github.com/Thando21610/CED-Gate03-Prototype.git
cd CED-Gate03-Prototype
dotnet restore CED.slnx
```

Configure local secrets (do not commit passwords or signing keys):

```bash
dotnet user-secrets init --project src/CED.Api/CED.Api.csproj
dotnet user-secrets set "CED_DEMO_PASSWORD" "Demo@2026" --project src/CED.Api/CED.Api.csproj
dotnet user-secrets set "Jwt:SigningKey" "<at-least-32-byte-random-secret>" --project src/CED.Api/CED.Api.csproj
```

Run the API in terminal 1:

```bash
dotnet run --project src/CED.Api/CED.Api.csproj
```

In Development, the API applies EF Core migrations and seeds demo data. Set `CED_DEMO_PASSWORD=Demo@2026` in local user-secrets for the shared POC accounts. Liveness: `http://localhost:5291/health`; database readiness: `http://localhost:5291/health/ready`. OpenAPI is exposed in Development at `/openapi/v1.json`.

Run the web host in terminal 2:

```bash
dotnet run --project src/CED.Web/CED.Web.csproj
```

The web host reads `ApiBaseUrl` from `src/CED.Web/appsettings.json` (default `http://localhost:5291/`). Override this configuration for a different API address.

## 7. API route summary

| Method | Route | Access |
| --- | --- | --- |
| GET | `/health` | Anonymous liveness |
| GET | `/health/ready` | Anonymous database connectivity readiness |
| POST | `/api/auth/login` | Anonymous, rate limited |
| GET | `/api/auth/me` | Authenticated |
| GET | `/api/reference-data` | Authenticated |
| GET | `/api/submissions/mine` | Provider |
| POST | `/api/submissions/` | Provider |
| GET | `/api/submissions/{id}/records` | Owning Provider |
| PUT | `/api/submissions/{id}/records` | Owning Provider, saved draft or correction requested |
| POST | `/api/submissions/{id}/submit` | Owning Provider |
| GET | `/api/reviews/queue` | Reviewer / Administrator |
| GET | `/api/reviews/{id}/records` | Reviewer / Administrator |
| POST | `/api/reviews/{id}/start` | Reviewer / Administrator |
| POST | `/api/reviews/{id}/decision` | Assigned Reviewer |
| GET | `/api/approvals/queue` | Approver |
| GET | `/api/approvals/{id}/records` | Approver |
| POST | `/api/approvals/{id}/decision` | Approver |
| GET | `/api/admin/overview` | Administrator |
| GET | `/api/admin/users` | Administrator, current organisation only |
| POST | `/api/admin/users` | Administrator, creates account and current-organisation assignment |
| PUT | `/api/admin/users/{userId}/role` | Administrator, current-organisation assignment |
| PUT | `/api/admin/users/{userId}/status` | Administrator, current-organisation assignment |

All workflow endpoints must enforce the organisation scope from the signed JWT. Refer to endpoint code and tests for the exact authorization behaviour.

## 8. Database and migrations

- Current POC provider: SQLite via EF Core.
- Default database file: `src/CED.Api/ced-gate03.db` (local runtime data; do not commit it).
- Migrations: `src/CED.Infrastructure/Persistence/Migrations`.
- Development startup applies migrations and seeds demo records.
- The current infrastructure registration uses `UseSqlite`; SQL Server is **not** a configuration-only switch today.
- `/health` is a liveness endpoint. `/health/ready` attempts a database connection and returns HTTP 503 when the database cannot be reached.

Apply migrations locally:

```bash
dotnet ef database update --project src/CED.Infrastructure/CED.Infrastructure.csproj --startup-project src/CED.Api/CED.Api.csproj
```

Before production, implement and test a SQL Server provider/configuration path, validate all provider-specific migrations and indexes, choose a controlled migration execution strategy, and add a health/readiness check that actually opens the database connection.

## 9. Tests and CI

Run locally:

```bash
dotnet build CED.slnx --configuration Release
dotnet test CED.slnx --configuration Release
```

GitHub Actions workflow: `.github/workflows/ci.yml`. It restores, builds and tests the solution on pushes to `main` and `feature/**`, and on pull requests to `main`.

The API integration suite includes a Provider → Reviewer → Approver success journey, invalid-credential coverage and a regression check that rejects zero-quantity energy records. Our Playwright browser suite launches the API and Web host, signs in as all four seeded roles, verifies session restoration after refresh, checks role-specific navigation and dashboards, exercises provider field validation and submission, completes a connected Provider → Reviewer → Approver journey, and verifies sign-out at phone, tablet and desktop widths. This is browser smoke/regression coverage, not a substitute for a complete business E2E suite, cross-organisation authorization matrix, migration upgrade/rollback tests, manual accessibility assessment, security testing or UAT.

## 10. Deployment guide

See [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) for a step-by-step, environment-based deployment runbook, including the ShopPulse-style GitHub-to-host workflow and the important hosting differences for this Blazor Interactive Server + API application.

**Do not deploy this POC to a public production environment yet.** The runbook distinguishes a controlled demonstration deployment from a DEE production deployment and lists the required gates.

## 11. Known limitations and release blockers

- Microsoft Entra ID SSO is not integrated; demo JWT authentication is used.
- SharePoint, Exchange, Power BI and Power Platform are not connected.
- No Energy Balance builder, national indicator engine, Excel/PDF ETL migration, or production document repository is delivered.
- No persisted Hangfire background processing or automated fail-over is delivered.
- Administrator capabilities in this POC are organisation-scoped user creation, role assignment changes, access activation/deactivation and reporting metrics. It does not provide a global user directory, organisation provisioning, password reset, or reference-data administration.
- SQLite is the only configured persistence provider.
- The POC restores the active JWT from ASP.NET Core ProtectedSessionStorage after a browser refresh and revalidates it through `/api/auth/me`. The server-side circuit remains in-memory; production still requires a managed Data Protection key ring, tested multi-instance session strategy and formal security review. Production requires an approved secure session strategy.
- Demo users share a password; production requires individual identities and approved identity management.
- Production TLS, secrets, monitoring, backups, disaster recovery, load/performance tests, penetration testing, accessibility assessment, data protection review, UAT and formal acceptance remain outstanding.
- The API exception response must remain generic in every environment, including automated testing; detailed diagnostics belong only in protected server-side logs.

## 12. Production-readiness checklist

- [ ] Confirm requirements, business rules, commodity taxonomy, workflow states and reporting periods with DEE.
- [ ] Approve conversion-factor sources, methodology, units, effective dates, versioning and governance.
- [ ] Complete the Application/use-case layer and remaining functional scope.
- [ ] Implement and test SQL Server operational persistence and Azure SQL analytical architecture where approved.
- [ ] Integrate Entra ID and replace demo credentials with individual identities.
- [ ] Implement secure browser session/token lifecycle and CSRF protections for the selected hosting model.
- [ ] Complete administration, document management, ETL, Energy Balance, indicators and reporting modules.
- [ ] Implement and verify approved Microsoft 365, Power Platform, Power BI and background-job integrations.
- [ ] Complete cross-organisation and role authorization tests, migration tests and browser E2E regression.
- [ ] Complete accessibility, responsive-device, performance, penetration and vulnerability testing.
- [ ] Configure production secrets, TLS, monitoring, alerting, backups, restore tests and disaster recovery.
- [ ] Complete DEV / TEST / PROD environment validation, UAT, training, handover and formal DEE go-live approval.

---

GreenBDG Africa · Central Energy Database · Gate 03 proof of concept
