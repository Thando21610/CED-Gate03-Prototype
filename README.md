# Central Energy Database (CED) — Gate 03 Proof of Concept

GreenBDG Africa · Central Energy Database · Gate 03 POC

> **Status:** Functional proof of concept. This repository is not a production deployment. Production hosting, operational controls, external integrations, security review and business acceptance remain outstanding.

## 1. Purpose

The CED POC demonstrates a controlled energy-reporting workflow across four roles:

1. **Provider** — creates energy submissions, adds commodity/flow records and submits reports.
2. **Reviewer** — independently inspects submitted records, requests corrections or recommends approval.
3. **Approver** — independently approves or rejects a report recommended by a reviewer.
4. **Administrator** — monitors organisation-level submission and user-assignment totals.

The workflow enforces organisation scoping and maker-checker separation. A provider cannot review their own submission, and the approver must be different from both the submitting provider and assigned reviewer.

## 2. Solution architecture

The solution is a .NET 10 modular monolith with a separate REST API and Blazor Web App.

| Project | Responsibility |
| --- | --- |
| `src/CED.Domain` | Domain entities, roles, statuses and business rules |
| `src/CED.Application` | Application-layer project and use-case boundary |
| `src/CED.Infrastructure` | EF Core persistence, entity configuration, migrations and demo seeding |
| `src/CED.Api` | REST endpoints, JWT authentication, authorization, rate limiting and API error handling |
| `src/CED.Web.Client` | Blazor pages, role-aware navigation and scoped API client |
| `src/CED.Web` | Interactive server host and API client configuration |
| `tests/CED.Domain.Tests` | Domain behaviour tests |
| `tests/CED.Application.Tests` | Application-layer tests |
| `tests/CED.Api.Tests` | Password hashing and JWT token tests |

**Technology:** .NET 10, ASP.NET Core Minimal APIs, Blazor Interactive Server, EF Core 10, SQLite, JWT bearer authentication and xUnit.

The API currently uses SQLite for the POC. SQL Server 2025 is a potential production target subject to architecture, licensing and infrastructure approval.

## 3. Current capabilities

### Authentication and security

- Password hashes use PBKDF2-SHA256 with per-password salts.
- JWT bearer tokens validate issuer, audience, signing key and expiry.
- Role policies protect Provider, Reviewer, Approver and Administrator routes.
- The token contains the user's organisation scope; workflow queries filter by that scope.
- Login attempts are limited to 10 per minute per client IP.
- Successful login and workflow actions create audit events.
- Login responses are marked `no-store`.
- Unexpected API exceptions are logged with a trace ID and returned as generic problem details; raw exception messages are not returned to API clients.

### Submission workflow

- Providers can create drafts for open reporting periods.
- Each submission can contain up to 100 energy records.
- Records capture commodity, energy flow, quantity and unit.
- Conversion factors are selected by commodity, unit and reporting-period overlap.
- Providers can submit drafts and update records returned for correction.
- Reviewers can inspect energy records, start a review, request corrections or recommend approval.
- Approvers can inspect records and approve or reject eligible submissions.
- Status changes and key actions are recorded in the audit log.

### User interface

- Responsive Blazor workspace with role-aware navigation and dashboards.
- Sign-in page for the four demo roles.
- Provider submission creation, history and correction editing.
- Reviewer queue, record inspection and decision controls.
- Approver queue, record inspection and final decision controls.
- Administrator organisation overview.
- Material Symbols icons, status chips with text, field-level form feedback and dismissible success/warning/error toasts.

## 4. Workflow and statuses

```text
Provider creates Draft
        |
        v
Provider submits
        |
        v
Submitted / Resubmitted
        |
        v
Reviewer starts review
        |
        +---- Request correction ----> CorrectionRequested
        |                                  |
        |                                  v
        |                         Provider edits records
        |                                  |
        |                                  v
        |                              Resubmitted
        |
        +---- Recommend approval ---> RecommendedForApproval
                                           |
                                           v
                                      Approver decision
                                      /             \
                                  Approved         Rejected
```

The domain also supports the `UnderReview` state and tracks the reviewer assigned to the submission. A review decision requires that same reviewer.

## 5. Demo accounts

The development seeder creates these role-specific accounts and assigns them to the demo utility organisation:

| Role | Email |
| --- | --- |
| Provider | `provider@ced.demo` |
| Reviewer | `reviewer@ced.demo` |
| Approver | `approver@ced.demo` |
| Administrator | `admin@ced.demo` |

All four demo accounts use the **same password supplied through the local `CED_DEMO_PASSWORD` setting**. The password is deliberately not stored in source control or printed in this README.

Demo data is illustrative and must not be treated as actual utility or national energy statistics.

## 6. Local setup

### Prerequisites

- .NET SDK 10.0.x
- Git
- SQLite support (included through the EF Core SQLite provider)
- Two terminals for running the API and web host

Clone the repository and restore packages:

```bash
git clone https://github.com/Thando21610/CED-Gate03-Prototype.git
cd CED-Gate03-Prototype
dotnet restore CED.slnx
```

### Configure local secrets

Use .NET User Secrets for local development. Do not commit passwords or JWT signing keys.

```bash
dotnet user-secrets init --project src/CED.Api/CED.Api.csproj
dotnet user-secrets set "CED_DEMO_PASSWORD" "<your-shared-demo-password>" --project src/CED.Api/CED.Api.csproj
dotnet user-secrets set "Jwt:SigningKey" "<at-least-32-byte-random-secret>" --project src/CED.Api/CED.Api.csproj
```

The same configured demo password is used by all four role-specific accounts. The JWT signing key must be at least 32 bytes. In deployed environments, supply equivalent values through the platform's secret manager or environment variables:

- `CED_DEMO_PASSWORD`
- `Jwt__SigningKey`

JWT issuer and audience default to `CED-Gate03` and `CED-Gate03.Client` in `JwtOptions`.

### Run the API

In terminal 1:

```bash
dotnet run --project src/CED.Api/CED.Api.csproj
```

The API development startup applies EF Core migrations and seeds demo data. The default local health endpoint is:

- `http://localhost:5291/health`

OpenAPI is exposed in Development at `/openapi/v1.json`.

### Run the web application

In terminal 2:

```bash
dotnet run --project src/CED.Web/CED.Web.csproj
```

The web host uses `ApiBaseUrl` from `src/CED.Web/appsettings.json`, defaulting to `http://localhost:5291/`. Override it with the `ApiBaseUrl` configuration value when the API is hosted elsewhere.

Open the HTTP or HTTPS address printed by the web host and sign in with one of the demo email addresses above.

## 7. API route summary

All routes except health and login require a valid bearer token unless a role is explicitly stated otherwise.

| Method | Route | Access |
| --- | --- | --- |
| GET | `/health` | Anonymous |
| POST | `/api/auth/login` | Anonymous, rate limited |
| GET | `/api/auth/me` | Authenticated |
| GET | `/api/reference-data` | Authenticated |
| GET | `/api/submissions/mine` | Provider |
| POST | `/api/submissions/` | Provider |
| GET | `/api/submissions/{id}/records` | Owning Provider |
| PUT | `/api/submissions/{id}/records` | Owning Provider, correction requested |
| POST | `/api/submissions/{id}/submit` | Owning Provider |
| GET | `/api/reviews/queue` | Reviewer / Administrator |
| GET | `/api/reviews/{id}/records` | Reviewer / Administrator |
| POST | `/api/reviews/{id}/start` | Reviewer / Administrator |
| POST | `/api/reviews/{id}/decision` | Assigned Reviewer |
| GET | `/api/approvals/queue` | Approver |
| GET | `/api/approvals/{id}/records` | Approver |
| POST | `/api/approvals/{id}/decision` | Approver |
| GET | `/api/admin/overview` | Administrator |

Workflow endpoints enforce organisation scope from the signed JWT. Do not rely on UI navigation as an authorization control.

## 8. Database and migrations

- Local POC provider: SQLite.
- Default database file: `src/CED.Api/ced-gate03.db` (local runtime data; do not commit it).
- EF Core migrations are under `src/CED.Infrastructure/Persistence/Migrations`.
- In Development, the API applies migrations and seeds demo data at startup.
- For controlled environments, run migrations through an approved release process rather than relying on application startup.

Example migration command:

```bash
dotnet ef database update --project src/CED.Infrastructure/CED.Infrastructure.csproj --startup-project src/CED.Api/CED.Api.csproj
```

## 9. Tests and continuous integration

Run the complete test suite:

```bash
dotnet test CED.slnx
```

Build the solution:

```bash
dotnet build CED.slnx --configuration Release
```

GitHub Actions workflow: `.github/workflows/ci.yml`

The workflow restores, builds and tests the full `CED.slnx` on pushes to `main` and `feature/**` branches, and on pull requests targeting `main`. Sprint PRs must pass the workflow before merge.

## 10. POC assumptions and limitations

- The seeded conversion factors are illustrative and are not approved national or regulatory factors. Validate factor provenance, units, effective dates and governance before real reporting.
- External Microsoft Entra ID, SharePoint, Exchange and Power BI integrations are not connected; they remain simulated or out of scope for this POC.
- Document metadata exists in the domain, but a production document upload, malware scanning, retention and storage workflow is not delivered.
- The administrator screen currently provides organisation-level metrics; it is not a full user/organisation management console.
- The browser UI keeps the JWT in an in-memory, circuit-scoped API client. Refreshing the browser or reconnecting a new circuit requires signing in again. A production design needs an approved secure session/token strategy.
- The demo accounts share one configured development password. Production identities must use individual credentials and an approved identity provider.
- SQLite and the local file database are for development and demonstration only.
- No production deployment has been performed. Hosting, secrets, TLS, monitoring, backups, disaster recovery, penetration testing, data protection review, load testing and user acceptance remain outstanding.

## 11. Production-readiness checklist

Before any production deployment:

- [ ] Confirm business rules, workflow states, reporting periods and energy commodity taxonomy with stakeholders.
- [ ] Approve authoritative conversion factors, provenance and versioning.
- [ ] Select and configure the production database and migration strategy.
- [ ] Integrate the approved identity provider and remove shared demo credentials.
- [ ] Implement secure browser sessions/token lifecycle and CSRF protections for the chosen architecture.
- [ ] Complete organisation/user administration and least-privilege access reviews.
- [ ] Implement secure document storage, malware scanning, retention and access controls if required.
- [ ] Replace simulated integrations with approved, tested integrations.
- [ ] Add comprehensive API and end-to-end tests for cross-role and cross-organisation scenarios.
- [ ] Complete accessibility, responsive-device, performance and security testing.
- [ ] Configure production secrets, TLS, logging, alerting, backups and recovery.
- [ ] Complete stakeholder acceptance and formal deployment approval.

---

GreenBDG Africa · Central Energy Database · Gate 03 proof of concept
