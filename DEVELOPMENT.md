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

## Phase 2 · Employee leave

The module follows the existing layers. Domain calculates working days and enforces balance and application invariants. Application contains separate submit and cancel commands plus query contracts. Infrastructure implements the contracts in the existing EF Core DbContext. The Razor MVC and REST controllers share the command handlers and return purpose-built models.

| Table | Purpose |
| --- | --- |
| `LeaveTypes` | Editable catalog with an active flag and default annual entitlement |
| `LeaveBalances` | Entitlement and used days keyed by employee, leave type, and year |
| `LeaveApplications` | Application reference, employee, leave type, dates, reason, status, and UTC timestamps |
| `LeaveAllocations` | Working days reserved by each application for each calendar year |
| `PublicHolidays` | Organization-wide excluded dates with a unique date key |

Apply migration `20261217120843_AddLeaveManagement` using the EF commands above. The migration adds the leave tables, indexes, and integrity constraints and inserts the four default catalog rows. It preserves the Identity and organization tables. The catalog rows are inserted by the migration so application data stays editable without EF model seeding. Back up deployed databases before schema changes according to the deployment process.

The Employee role grants access to the employee leave area. Every personal query and command resolves the employee through the signed-in Identity user, and a foreign application ID returns 404. Manager and HR Administrator accounts retain workspace access. Cookie-authenticated MVC and API writes require antiforgery tokens.

Remaining days are entitlement minus used days. Available days are remaining days minus pending allocations. The first successful submission for an employee, type, and year snapshots the then-current catalog default unless an employee balance already exists. Balances without a stored row show the current default. Cancellation retains history and releases its pending days. Only pending requests can be cancelled. Requests that overlap pending or approved date ranges are rejected, even across leave types. Existing allocations retain their working-day counts if the holiday calendar is later edited.

Submission and cancellation share a transaction-owned SQL Server application lock per employee. This serializes overlap checks, allowance checks, and writes even when requests arrive on different application instances. The transaction commits the balance snapshots, application, and yearly allocations together. Phase 3 should use the same employee lock when changing a pending request and transfer its recorded allocations to used days only on final approval.

### Configure development leave rules

Maintain catalog availability and default entitlements in `dbo.LeaveTypes` until the HR administration screens exist. Existing balance rows take precedence over catalog defaults. Maintain the organization-wide calendar in `dbo.PublicHolidays`, using one row per date. For example, these statements set a sample Emergency Leave default and add a sample holiday in the development database.

```sql
UPDATE dbo.LeaveTypes SET DefaultAnnualEntitlement = 5 WHERE Code = N'EMERGENCY';
INSERT INTO dbo.PublicHolidays ([Date], [Name]) VALUES ('2030-01-01', N'Sample public holiday');
```

The holiday calendar starts empty. Configure the dates relevant to the organization. When adjusting a stored employee entitlement through controlled database maintenance, ensure it covers days already used and reserved. Employee and leave administration screens are scheduled for later phases. See [README.md](README.md) for the endpoint list and manual employee workflow.

### Phase 2 verification

- Debug and Release builds completed with zero warnings and errors. All 19 automated cases passed in both configurations, including the six Phase 1 regression cases.
- The additive migration applied to the existing LocalDB database. The pre-migration database, account, employee, and department identifiers still matched afterward. EF Core reported no pending model changes.
- Using the original development credentials, the Employee profile opened the leave area and completed submission, overlap rejection, history, and cancellation through Razor MVC. The cancelled verification application remains in development history. Its reservation was released and used days stayed unchanged.
- The Manager and HR Administrator profiles still loaded, and both roles received HTTP 403 from the employee leave API. The development OpenAPI document included the leave routes.

## Phase 3 · Approval workflow

`ApprovalRoutes` stores one Manager and one distinct HR Administrator assignment per department. The HR-only routing screen uses linked employees with the required Identity roles. A request snapshots both assignees in `ApprovalTasks`. A Manager task starts pending and the HR task activates only after Manager approval. Each reviewer sees only authorized tasks assigned to their employee record. A reviewer cannot review their own leave. Task state and decision notes appear in the employee's request details.

Submission, cancellation, and approval decisions share the same transaction-owned employee lock. HR final approval charges the application's existing per-year allocations to used days and closes the reservation in the same transaction. Rejection at either stage and cancellation while the application is pending release the reservation and close outstanding tasks. Duplicate decisions cannot post a second deduction.

Apply migration `20261219032718_AddApprovalWorkflow` with the existing EF CLI setup. It creates the two approval tables and routes previously pending Development department applications when the original development Manager and HR Administrator accounts exist. Other departments can route older pending applications through **Approval routing**. Development seeding provisions the Development route on a fresh database and preserves a route already configured there.

The employee REST details endpoint includes approval progress. The Phase 3 reviewer queues and route configuration use Razor MVC. The [README approval walkthrough](README.md#try-the-approval-workflow-with-all-three-roles) covers manual testing with all three roles.

Debug and Release builds completed with zero warnings and errors, and all 24 automated cases passed in both configurations. The existing manual-test database retained its account IDs, Identity hashes, employee links, and requests after the migration. At port 5281, all three original logins worked and the previously pending request appeared in the Manager queue. Its HR task was waiting for Manager approval.

## Phase 4 · Notifications and audit history

`LeaveAuditEntries` stores the event, actor, timestamp, and leave application or department. `LeaveNotifications` stores the private inbox and a snapshot of the email subject and body. Approval decisions, submissions, cancellations, and route updates record their activity inside the same SQL transaction as the business change. A rejected command or rolled-back write leaves no activity rows. Historical requests retain their Phase 3 task decisions. Audit history starts when Phase 4 records the next action.

Submission notifies the employee and the Manager. Manager approval notifies the assigned HR reviewer. Final approval or rejection notifies the employee. Cancellation notifies the employee and the reviewer whose active task was closed. Routing a formerly unassigned application notifies its new Manager. The email templates include the reference and next action. Medical reasons and decision notes stay in the role-protected request views.

The inbox uses the authenticated Identity ID for visibility and mark-as-read. An employee sees audit history only for their own applications. Reviewers see history only after their task access check. HR sees the recent route configuration history.

Email is opt-in. A background worker sends queued mail after the leave transaction commits. It takes a SQL lock per message, retries delivery up to five attempts, and records the outcome separately from the request. SMTP delivery is at least once if the relay accepts a message immediately before a process failure prevents the delivery status from committing. This worker serves leave notifications. Phase 5 introduces ERP export and its separate outbox workflow.

Migration `20261223023905_AddLeaveNotifications` adds the two activity tables. Debug and Release builds finished with zero warnings and errors. All 25 automated cases passed in both builds. A separate loopback SMTP check captured the two submission emails and confirmed both delivery records were marked sent. The migration preserved the existing manual-test accounts and requests. Their inboxes and sign-ins were verified at port 5281 with email delivery disabled.

## Phase 5 · ERP export outbox

Migration `20261223033004_AddErpOutbox` adds `ErpOutboxMessages` and `MockErpReceipts`. It starts export tracking from the first final approval recorded after deployment.

Final HR approval writes the outbox message in the same SQL transaction as the leave balance, audit entry, and notification. Each request has one outbox message. Its versioned payload contains the leave reference, employee number, leave type code, date range, working days, yearly allocations, and approval time. Leave reasons, decision notes, and contact details stay in the portal.

The worker picks up due messages after commit and serializes publishing by message ID. It calls an in-process mock ERP adapter whose receipt is committed using a separate database scope. The mock integration models an independent receiver with its own receipt storage. It acknowledges a replay with the same receipt and rejects a duplicate ID carrying a different payload. Automatic retries use bounded backoff and stop after five attempts. The HR export screen displays progress and allows requeueing terminal failures. Set `ErpExport:Enabled` to false to pause dispatch while approvals continue to queue exports.

Opening a notification now marks only the recipient's selected item read, then redirects to the protected application or review page. Review details show both stages' progress and notes to the assigned reviewer. Employee-facing decision notes remain visible to the request owner.

Debug and Release builds completed with zero warnings and errors. All 26 tests passed on LocalDB in both configurations. The integration tests open notifications with each of the three roles, check cross-role notes, and replay an export after the mock accepts it. The replay returns the same receipt. The additive migration preserved the manual-test account hashes, leave applications, and approval records.

## Phase 6 · RezOps

RezOps is the display brand. The solution and repository names continue to identify the same project. The responsive portal gives Employees their balances and recent requests, Managers their assigned work, and HR approval, headcount, and ERP summaries. User- and role-based authorization still governs every feature route.

Employee profile columns store an optional job title, work location, and reporting line. The Development records keep their original IDs, role assignments, and history. The fictional Malaysian demo is provisioned explicitly and idempotently through `--seed-portfolio-demo`. Engineering, Sales, and People Operations each have a named Manager, plus a shared HR Administrator. The scripts configure each database independently with Windows-encrypted demo credentials.

HR can browse and filter the directory, edit work details, adjust leave type defaults, set individual annual entitlements, and maintain the public holiday calendar. Individual changes use the same employee transaction lock as request submission and approval. New defaults apply to future balance snapshots. Existing requests retain their recorded working days after calendar edits.

Migration `20261223040346_AddPortfolioProfiles` adds the three nullable profile fields and reporting relationship. Debug and Release builds both completed with zero warnings and errors. All 28 tests passed in both configurations on local SQL Server Express. The test fixture defaults to LocalDB and accepts an optional `LEAVE_TEST_SQL_SERVER` instance for disposable test databases. Chrome verified the redesigned sign-in and dashboard at desktop width and the dashboard at 390 px without horizontal page overflow.

The manual LocalDB instance failed to start during Phase 6 verification. Its original database files stayed in place, and the Phase 6 migration was exercised on the separate SQL Express preview and integration test databases. The preview accepts the three established development passwords and has its own demo dataset and history.

## Remaining phases

7. Full workflow test coverage, debugging, documentation, and final verification.

Phase 2 exposes the REST API and a development OpenAPI document. Each subsequent phase awaits an explicit instruction.
