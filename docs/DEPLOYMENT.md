# CED deployment runbook

**Status:** controlled POC deployment guidance only. This is not production approval.

This runbook deliberately follows the repeatable GitHub-driven approach used for ShopPulse—source control, CI validation, environment variables/secrets, build artefacts, host configuration, health checks and post-deploy smoke tests—while respecting CED's different runtime architecture.

## 1. Choose the correct hosting model

CED is a **Blazor Interactive Server web host plus a separate ASP.NET Core REST API**. It is not a static Blazor WebAssembly site. A Cloudflare Pages-only deployment is therefore not a drop-in replacement for the ShopPulse frontend.

The tender proposal identifies DEE-hosted Microsoft infrastructure (Windows Server 2022 + IIS, SQL Server, Entra ID, and supporting Microsoft services) as the target. That target requires additional implementation before it is ready.

| Environment | Recommended approach | Important boundary |
| --- | --- | --- |
| Local / developer POC | Two .NET processes and SQLite | Isolated developer data only |
| Controlled demo | Windows VM / IIS or a supported .NET host; separate Web and API processes; persistent SQLite only for a single-instance non-production demo | Restrict network access; never use demo accounts for real information |
| DEE production target | IIS on approved Windows Server, SQL Server operational database, Entra ID, approved document and analytics services | Not currently supported end-to-end by this repository |

**Do not point multiple API instances at a local SQLite file.** Do not expose the SQLite file over a network share. SQL Server support must be implemented and regression-tested before production hosting.

## 2. ShopPulse-style release flow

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

The current GitHub Actions workflow validates code but does not publish or deploy artefacts. Add a protected deployment workflow only after a target host, environment owners, credentials, approval gates and rollback process are agreed.

## 3. Hosting prerequisites for a controlled Windows/IIS demonstration

- Windows Server / Windows VM supported by the selected .NET 10 hosting runtime.
- IIS with the matching ASP.NET Core Hosting Bundle installed.
- Separate IIS applications/sites or carefully isolated application pools for the Web host and API.
- HTTPS certificates and approved hostnames.
- Persistent, access-restricted application data directory if retaining SQLite for a single-instance demo.
- Firewall rules allowing Web → API traffic and restricting direct public access to API endpoints where possible.
- A platform secret store or protected environment configuration.
- Log collection and a tested backup of the demo database.

The Web host reads `ApiBaseUrl`; configure it to the API's HTTPS base address. The API reads its database connection from `ConnectionStrings:DefaultConnection`, but the current infrastructure implementation always calls `UseSqlite`. A SQL Server connection string alone will **not** switch the provider.

## 4. Required configuration

Never commit these values to Git:

| Setting | Purpose |
| --- | --- |
| `Jwt__SigningKey` | Random signing key of at least 32 bytes for the current JWT demo authentication |
| `ApiBaseUrl` | Absolute HTTPS API base address configured for the Web host |
| `ConnectionStrings__DefaultConnection` | SQLite connection string for isolated demo only; SQL Server support is not yet implemented |
| `CED_DEMO_PASSWORD` | Development seeder input; do not enable shared demo accounts in production |
| `ASPNETCORE_ENVIRONMENT` | Use `Production` for a hosted demonstration; do not enable Development publicly |

Use IIS application-pool environment variables, protected configuration or an approved secret manager. Do not place secrets in appsettings committed to source control, deployment logs or screenshots.

### Important startup behaviour

The API applies migrations and seeds only when `ASPNETCORE_ENVIRONMENT=Development`. A hosted environment will not automatically migrate or seed. This is intentional for controlled deployment, but a release process must explicitly apply a reviewed migration before the new application version starts.

For a POC demo, create the database through the approved deployment process and seed demo data in an isolated setup step. Do not set Production to Development just to trigger seeding.

## 5. Build and publish

Run from the repository root after a clean checkout and successful CI:

```bash
dotnet restore CED.slnx
dotnet test CED.slnx --configuration Release
dotnet publish src/CED.Api/CED.Api.csproj --configuration Release --output ./artifacts/api
dotnet publish src/CED.Web/CED.Web.csproj --configuration Release --output ./artifacts/web
```

Archive the two publish directories as versioned artefacts and record the source commit SHA. Do not deploy from an unreviewed working tree.

## 6. IIS deployment outline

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

## 7. Database release procedure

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

## 8. Post-deployment smoke and regression checks

- [ ] Web host loads over HTTPS and static theme/icon assets render.
- [ ] API health endpoint responds. Note: current `/health` is metadata-only and does not prove DB readiness.
- [ ] API can authenticate against the database; add a real readiness endpoint before production.
- [ ] Provider can sign in, create a draft, add a valid energy record and submit.
- [ ] Reviewer can inspect, start review and request correction.
- [ ] Provider can edit the correction and resubmit.
- [ ] Reviewer can recommend approval.
- [ ] Independent Approver can inspect and approve/reject.
- [ ] Provider and Administrator see the updated status/summary.
- [ ] Invalid credentials, missing fields, forbidden roles and invalid status transitions return safe user-facing messages.
- [ ] Audit events are present for the expected actions.
- [ ] No exception detail, signing key, password or database path appears in browser responses or public logs.
- [ ] Backup and restore procedure has been exercised.

## 9. Rollback

1. Stop or drain traffic from the affected application.
2. Restore the previous Web and API publish artefacts as a matched release pair.
3. If the migration is backward-compatible, restore the previous app version and verify.
4. If a schema change is not backward-compatible, follow the pre-approved database recovery plan; do not blindly downgrade or delete migration history.
5. Restore the last verified database backup only when required and with an approved data-loss decision.
6. Re-run smoke tests and record the incident, release SHA and recovery outcome.

## 10. Production gates still outstanding

- SQL Server provider and migrations.
- Entra ID SSO and individual identities; remove shared demo password.
- Secure server-side session/token lifecycle and CSRF strategy.
- Real database readiness/health checks.
- Secure document storage, scanning, retention and access controls.
- Approved Microsoft 365, Power Platform, Power BI and background job integrations.
- Full business scope (Energy Balance, indicators, ETL and data migration).
- Cross-organisation security tests, browser-driven E2E tests, penetration and performance testing.
- Monitoring, alerting, backup restore, DR and operational ownership.
- DEE UAT, training, handover and formal go-live authorization.

**Deployment decision:** the current repository may be used for an isolated, controlled demonstration after environment-specific verification. It must not be represented as production-ready or as completion of the full DEE tender scope.
