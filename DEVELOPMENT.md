# RezOps development

## Phase 1 · Foundation

The solution contains four production projects and an xUnit integration test project.

| Project | Responsibility |
| --- | --- |
| `EmployeeLeaveManagement.Domain` | Employee and Department entities and domain invariants |
| `EmployeeLeaveManagement.Application` | Feature contracts, the sign-in command, the current-employee query, and role identifiers |
| `EmployeeLeaveManagement.Infrastructure` | SQL Server EF Core persistence, entity configuration, migrations, Identity adapters, and development seeding |
| `EmployeeLeaveManagement.Web` | ASP.NET Core composition root, thin MVC controllers, and Razor views |
| `EmployeeLeaveManagement.IntegrationTests` | HTTP, authorization, and persistence tests against SQL Server LocalDB |

Domain has no project dependencies. Application depends on Domain. Infrastructure implements the Application interfaces and maps the domain to SQL Server. Web composes Application and Infrastructure. Features group entry points around account access and the employee profile, with separate sign-in and employee read paths.

The database uses a single DbContext for Identity and organization tables. Each employee belongs to a required department and links to a unique Identity user. Department codes and employee numbers are unique. Restrictive foreign keys preserve employee references during account and department deletion. The initial migration and model snapshot live in Infrastructure.

Identity uses application cookies, a role policy for the workspace, password lockout, anti-forgery validation on form posts, and local-only sign-in redirects. The workspace takes the Identity user ID from the authenticated session and retrieves that employee's profile. The explicit development seed command provisions the three role accounts and their profiles within one database transaction. Schema upgrades are applied through the EF CLI.

## Local environment

The machine originally had SDK 9.0.102. SDK 10.0.405 was installed under the ignored `.local/dotnet` workspace directory. The solution targets .NET 10. The SQL Server 2019 LocalDB instance `MSSQLLocalDB` is used for integration tests and local application verification.

From the repository root, use the following to select the workspace SDK for the current PowerShell session. A system-installed .NET 10 SDK also works.

```powershell
$env:Path = "$PWD\.local\dotnet;$env:Path"
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet build RezOps.slnx
dotnet tool restore
dotnet ef migrations list --project src/EmployeeLeaveManagement.Infrastructure --startup-project src/EmployeeLeaveManagement.Web --no-build
dotnet ef database update --project src/EmployeeLeaveManagement.Infrastructure --startup-project src/EmployeeLeaveManagement.Web --no-build
dotnet ef migrations has-pending-model-changes --project src/EmployeeLeaveManagement.Infrastructure --startup-project src/EmployeeLeaveManagement.Web --no-build
dotnet test RezOps.slnx --no-build
dotnet run --project src/EmployeeLeaveManagement.Web --no-build -- --seed-development
dotnet run --project src/EmployeeLeaveManagement.Web --no-build
```

See [README.md](README.md) for account names and password configuration.

## Phase 1 verification

- Built all five projects on SDK 10.0.405 with zero errors and zero warnings.
- Applied `20261217100527_InitialFoundation` to a new `FlowERP` database. EF Core reported no pending model changes.
- Ran the development seeder twice. SQL Server contained one department and three employee profiles, with one account assigned to each required role.
- Passed all six xUnit integration cases, covering migration and repeatable seeding, sign-in and sign-out for each role, denial for an account without a workforce role, and rejection of a login POST without an anti-forgery token.
- Ran Kestrel on port 5280 and checked all three seeded logins, their SQL-backed profiles, and Bootstrap stylesheet delivery over HTTP.

## Project rename

Phase 1 commit `b7a0df0` used the FlowERP name. The display name is now RezOps. The solution, project assemblies, and namespaces use `EmployeeLeaveManagement`. The intended repository name is `RezOps`.

The existing `FlowERP` database, `ConnectionStrings:FlowERP` key, User Secrets ID, and `@flowerp.example` development accounts retain their original identifiers. The migration keeps its original ID and SQL operations. Its namespace and model metadata reference the renamed CLR types. Existing browser sessions may require a new sign-in after the web project path changes.

The renamed solution built with zero warnings and errors, and all six xUnit integration cases passed. EF Core found the original applied migration and reported no pending model changes. The existing LocalDB database and its account, employee, and department records matched the pre-rename baseline. The renamed web project loaded the original User Secrets and signed in successfully with each of the three existing role accounts.

## Remaining phases

2. Employee administration, leave types, balances, and applications.
3. Configurable approval routing and approval tasks.
4. Email templates, notifications, and audit history.
5. Outbox processing and mock ERP/SAP integration.
6. Dashboards and administration interfaces.
7. Full workflow test coverage, debugging, documentation, and final verification.

REST endpoints and Swagger will be introduced with business workflows. Each subsequent phase awaits an explicit instruction.
