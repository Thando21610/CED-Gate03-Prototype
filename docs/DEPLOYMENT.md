# CED deployment runbook

**Status:** controlled POC deployment guidance only. This is not production approval.

We will follow the repeatable GitHub-driven approach we used for ShopPulse—source control, PR checks, protected secrets, versioned build artefacts, host configuration, health checks and post-deployment smoke tests—while respecting CED's different runtime architecture.

## 1. Choose the correct hosting model

CED is a **Blazor Interactive Server web host plus a separate ASP.NET Core REST API**. It is not a static Blazor WebAssembly site. A Cloudflare Pages-only deployment is therefore not a drop-in replacement for the ShopPulse frontend.

The tender proposal identifies DEE-hosted Microsoft infrastructure (Windows Server 2022 + IIS, SQL Server, Entra ID, and supporting Microsoft services) as the target. That target requires additional implementation before it is ready.

| Environment | Recommended approach | Important boundary |
| --- | --- | --- |
| Local / developer POC | Two .NET processes and SQLite | Isolated developer data only |
| Controlled demo | Windows VM / IIS or a supported .NET host; separate Web and API processes; persistent SQLite only for a single-instance non-production demo | Restrict network access; never use demo accounts for real information |
| DEE production target | IIS on approved Windows Server, SQL Server operational database, Entra ID, approved document and analytics services | Not currently supported end-to-end by this repository |

**Do not point multiple API instances at a local SQLite file.** Do not expose the SQLite file over a network share. SQL Server support must be implemented and regression-tested before production hosting.

## 2. GitHub branch and pull-request validation

We will work on short-lived feature branches and open pull requests into `main`. Each PR must show a clean diff, a successful Release build, passing automated tests and passing browser acceptance checks before review and merge. We will not merge a failing workflow or deploy directly from an unreviewed branch. The GitHub Actions workflow is `.github/workflows/ci.yml`.

## 3. ShopPulse-style release flow

```mermaid
flowchart TD
    A["Commit / Pull Request"] --> B["GitHub Actions: restore, Release build, tests"]
    B --> C{"All checks pass?"}
    C -- No --> D["Fix branch; rerun checks"]
    D --> B
    C -- Yes --> E["Review and merge to main"]
    E --> F["Create versioned publish artefacts"]
    F --> G["Deploy to isolated TEST / demo environment"]
    G --> H["Configure secrets and API endpoint"]
    H --> I["Apply approved database migration"]
    I --> J["Health + login + role workflow smoke tests"]
    J --> K{"Accepted?"}
    K -- No --> L["Rollback application artefact; preserve/restore DB safely"]
    K -- Yes --> M["Record release and approval"]
```

Our GitHub Actions workflow restores, builds and tests the .NET solution, then runs Playwright browser smoke scenarios against the API and Web host at phone, tablet and desktop sizes. It checks the four demo roles, session restoration, role navigation, core provider/reviewer/approver workflow and sign-out. It does not yet publish or deploy artefacts. We will add a protected deployment workflow only after the target host, environment owners, credentials, approval gates and rollback process are agreed.

## 4. Hosting prerequisites for a controlled Windows/IIS demonstration

- Windows Server / Windows VM supported by the selected .NET 10 hosting runtime.
- IIS with the matching ASP.NET Core Hosting Bundle installed.
- Separate IIS applications/sites or carefully isolated application pools for the Web host and API.
- HTTPS certificates and approved hostnames.
- Persistent, access-restricted application data directory if retaining SQLite for a single-instance demo.
- Firewall rules allowing Web → API traffic and restricting direct public access to API endpoints where possible.
- A platform secret store or protected environment configuration.
- Log collection and a tested backup of the demo database.

The Web host reads `ApiBaseUrl`; configure it to the API's HTTPS base address. The API reads its database connection from `ConnectionStrings:DefaultConnection`, but the current infrastructure implementation always calls `UseSqlite`. A SQL Server connection string alone will **not** switch the provider.

## 5. Required configuration

Never commit these values to Git:

| Setting | Purpose |
| --- | --- |
| `Jwt__SigningKey` | Random signing key of at least 32 bytes for the current JWT demo authentication |
| `DataProtection__KeysPath` | Persistent Web-service directory for protected browser-session keys (optional for ephemeral POC sessions) |
| `ApiBaseUrl` | Absolute HTTPS API base address configured for the Web host |
| `ConnectionStrings__DefaultConnection` | SQLite connection string for isolated demo only; SQL Server support is not yet implemented |
| `CED_DEMO_PASSWORD` | Isolated POC seeder input only; never use shared demo accounts in production |
| `CED_ENABLE_DEMO_SEEDING` | Opt-in seeding flag for an isolated Staging demo only |
| `ASPNETCORE_ENVIRONMENT` | `Staging` for the isolated Railway POC; `Production` only after release gates; never expose Development publicly |

We will use IIS application-pool environment variables, protected configuration or an approved secret manager. We will never place secrets in appsettings committed to source control, deployment logs or screenshots.

### Important startup behaviour

The API applies migrations and seeds automatically in `Development`. For a controlled, isolated Railway POC only, it also supports opt-in seeding when `ASPNETCORE_ENVIRONMENT=Staging` and `CED_ENABLE_DEMO_SEEDING=true`. The flag is ignored in `Production`. Set `CED_DEMO_PASSWORD=Demo@2026` to align the four seeded role accounts. Never enable demo seeding for production or a database containing real information.

## 6. Release builds and publish artefacts

Run from the repository root after a clean checkout and successful CI:

```bash
dotnet restore CED.slnx
dotnet test CED.slnx --configuration Release
dotnet publish src/CED.Api/CED.Api.csproj --configuration Release --output ./artifacts/api
dotnet publish src/CED.Web/CED.Web.csproj --configuration Release --output ./artifacts/web
```

We will archive the two publish directories as versioned artefacts, attach checksums where our release process requires them, and record the source commit SHA. We will not deploy from an unreviewed working tree.

## 7. IIS setup and application configuration

1. Install IIS and the .NET 10 ASP.NET Core Hosting Bundle; verify the runtime is supported by the server.
2. Create separate deployment directories and application pools for API and Web.
3. Publish the API and Web projects to their respective directories.
4. Configure the API application pool identity with access only to its required data and log directories.
5. Configure API secrets and database connection through protected environment configuration.
6. Configure Web `ApiBaseUrl` to the API HTTPS URL.
7. Bind both IIS sites/apps to HTTPS certificates and approved hostnames.
8. Restrict direct API access as required by the network design; allow the Web host to reach the API.
9. Start the API, then the Web host; inspect server-side logs for startup and database errors.
10. Keep the previous versioned publish artefacts available for rollback.

This outline must be validated on the actual DEE/IIS baseline before it becomes an operational procedure. IIS URL/path-base, application-pool identity, hosting bundle, TLS, firewall and logging settings are environment-specific.

## 8. Database migration and backup

For the current SQLite POC:

- Use a single-instance, persistent local disk.
- Back up the database file while the application is stopped or using a consistent SQLite backup method.
- Verify the backup by restoring it to a separate test location.
- Apply migrations using the approved release command and the correct startup configuration.
- Confirm the expected schema and run role-workflow smoke tests.

Current migration command (for a configured local environment):

```bash
dotnet ef database update --project src/CED.Infrastructure/CED.Infrastructure.csproj --startup-project src/CED.Api/CED.Api.csproj
```

Before SQL Server production use, implement a provider-selection abstraction, SQL Server packages and provider-specific migration strategy; verify indexes, constraints, date/time handling, transactions, concurrency and migration rollback/forward recovery. Do not run SQLite migrations against SQL Server.

## 9. Post-deployment smoke tests

- [ ] Web host loads over HTTPS and static theme/icon assets render.
- [ ] API `/health` liveness endpoint responds.
- [ ] API `/health/ready` returns HTTP 200 only when the database can be reached; verify HTTP 503 with the database unavailable.
- [ ] Provider can sign in, create a draft, add a valid energy record and submit.
- [ ] Reviewer can inspect, start review and request correction.
- [ ] Provider can edit the correction and resubmit.
- [ ] Reviewer can recommend approval.
- [ ] Independent Approver can inspect and approve/reject.
- [ ] Provider and Administrator see the updated status/summary.
- [ ] Invalid credentials, missing fields, forbidden roles and invalid status transitions return safe user-facing messages.
- [ ] Each role's direct URL access is restricted; manually entering another role's route returns the user to their own dashboard.
- [ ] Sign out clears the protected browser session and API authorization header; refreshing afterwards must not restore the signed-in workspace.
- [ ] Expired or rejected sessions clear protected browser state and return the user to sign-in with a plain-language message.
- [ ] Verify the seeded Provider, Reviewer, Approver and Administrator accounts use distinct email identities and the same isolated POC-only password.
- [ ] Audit events are present for the expected actions.
- [ ] No exception detail, signing key, password or database path appears in browser responses or public logs.
- [ ] Backup and restore procedure has been exercised.

## 10. Rollback procedures

1. Stop or drain traffic from the affected application.
2. Restore the previous Web and API publish artefacts as a matched release pair.
3. If the migration is backward-compatible, restore the previous app version and verify.
4. If a schema change is not backward-compatible, follow the pre-approved database recovery plan; do not blindly downgrade or delete migration history.
5. Restore the last verified database backup only when required and with an approved data-loss decision.
6. Re-run smoke tests and record the incident, release SHA and recovery outcome.

## 11. Controlled Railway + Cloudflare POC deployment

The current .NET architecture can be hosted as two Railway services from this repository: one for the Interactive Server Web host and one for the API. Use a Railway persistent volume for the API's SQLite file and keep the API to **one replica**. Do not use Cloudflare Pages as the host for the current Interactive Server app; Pages is for static assets/sites or a future separately re-architected WebAssembly frontend.

### Railway services

1. Create a private Railway project linked to this GitHub repository.
2. Create an **API** service using the repository root as build context and `deploy/Dockerfile.api` as its Dockerfile path.
3. Attach a persistent volume mounted at `/data`. Keep one API replica while using SQLite.
4. Set API variables:

   | Variable | POC test value / purpose |
   | --- | --- |
   | `ASPNETCORE_ENVIRONMENT` | `Staging` |
   | `ASPNETCORE_HTTP_PORTS` | `8080` |
   | `ConnectionStrings__DefaultConnection` | `Data Source=/data/ced-gate03.db` |
   | `CED_ENABLE_DEMO_SEEDING` | `true` (isolated test database only) |
   | `CED_DEMO_PASSWORD` | `Demo@2026` (POC demo accounts only) |
   | `Jwt__SigningKey` | A unique random secret of at least 32 bytes; generate and store in Railway variables, never in Git |

5. Deploy the API and verify both `/health` and `/health/ready` on its Railway HTTPS domain. Check logs for migrations and seed completion.
6. Create a **Web** service from the same repository using `deploy/Dockerfile.web` and set `ApiBaseUrl` to the API's HTTPS origin, including the trailing slash. Set `ASPNETCORE_ENVIRONMENT=Staging` and `ASPNETCORE_HTTP_PORTS=8080`.
7. Attach a separate persistent Web volume mounted at `/data` and set `DataProtection__KeysPath=/data/dp-keys` if browser sessions must survive Web restarts. Restrict access to this volume and use an approved key-encryption mechanism for production.
8. Deploy Web and verify that its root route loads the CED dashboard entry point and `/login` works. Keep one Web replica for the POC because interactive server circuits are in-memory; multi-replica hosting needs a tested SignalR scale-out/session strategy.
9. Add the Railway-provided Web hostname as a custom domain in Cloudflare DNS using the CNAME target Railway supplies. Complete Railway domain verification first, use Cloudflare SSL/TLS **Full (strict)**, and verify SignalR/WebSocket connectivity through the proxy. Do not configure a Cloudflare Pages project for this server-rendered app.

### Demo login verification

Sign in separately as `provider@ced.demo`, `reviewer@ced.demo`, `approver@ced.demo` and `admin@ced.demo`, using the POC-only password `Demo@2026`. Complete the provider → reviewer → provider correction/resubmission → reviewer recommendation → independent approver decision journey. Verify each role sees only its permitted navigation and that API requests return 403 for prohibited role/route combinations. Delete the test Railway volume/database before reusing the environment for a clean acceptance run.

### Important hosting boundaries

- SQLite requires persistent storage and a single API replica. It is only a temporary POC deployment choice, not the DEE production database design.
- The Web service makes server-to-server API calls; keep the API HTTPS URL in Railway variables and do not place the JWT signing key in the Web service.
- Use Railway variables for secrets. Never add them to GitHub files, Docker build arguments, screenshots or logs.
- Cloudflare is the DNS/edge layer; Railway runs both .NET processes. Cloudflare Pages is not the runtime for this Interactive Server application.
- The repository's Dockerfiles are build/deploy packaging only. Run browser, security, backup/restore and workflow acceptance tests before sharing the test URL.

## 12. Production gates still outstanding

- SQL Server provider and migrations.
- Entra ID SSO and individual identities; remove shared demo password.
- Production session/token lifecycle (including server-side revocation or refresh-token rotation; current sign-out clears the browser-held token but does not provide a JWT denylist), persistent and rotated Data Protection keys, multi-instance circuit strategy and formal CSRF/XSS security review.
- Real database readiness/health checks.
- Secure document storage, scanning, retention and access controls.
- Approved Microsoft 365, Power Platform, Power BI and background job integrations.
- Full business scope (Energy Balance, indicators, ETL and data migration).
- Cross-organisation security tests, browser-driven E2E tests, penetration and performance testing.
- Monitoring, alerting, backup restore, DR and operational ownership.
- DEE UAT, training, handover and formal go-live authorization.

**Deployment decision:** the current repository may be used for an isolated, controlled Railway demonstration after the Docker build, live browser, database backup/restore and workflow acceptance checks have passed. It must not be represented as production-ready or as completion of the full DEE tender scope.
