# RezOps

**Employee leave and approval management · v1.0**

RezOps manages employee leave for a fictional Malaysian organization. Employees request leave, department managers review it, and HR makes the final decision. Final approval updates the leave balance and queues an export to a simulated ERP receiver.

![RezOps employee leave request showing Pending Approval, Manager review, and audit history](docs/screenshots/03-submitted-leave.png)

[Walk through the demo with screenshots](docs/demo-walkthrough.md)

## What you can do

| Role | Workspace |
| --- | --- |
| Employee | Check annual balances, submit or cancel pending leave, and follow decisions, notes and notifications. |
| Manager | Review the queue assigned to the Manager's department route, then approve or reject with an optional note. |
| HR Administrator | Make the final decision, maintain people and leave settings, configure routing, and monitor ERP exports. |

Nur Aina submits a one-day Engineering request. Lim Jia Wei approves it as Engineering Manager, then Kavitha Nair reviews it as HR Administrator. The request reserves a day while pending. Final approval records the used day, queues one export and adds the decision to the request history. The Sales Manager cannot see the Engineering request in their queue.

The application validates working days, public holidays, overlapping dates and available balances. Requests spanning two calendar years keep a separate allocation for each year. Rejections and cancellations release the reservation.

## Stack and architecture

- **Web** — ASP.NET Core 10, Razor MVC, Bootstrap, cookie authentication with ASP.NET Core Identity, and an employee REST API.
- **Application and domain** — CQRS-style feature handlers for submission, approval and related workflows, plus domain rules for leave balances and request state.
- **Infrastructure** — EF Core migrations and Microsoft SQL Server. The final approval writes the balance, decision, audit and outbox entry in one transaction.
- **Verification** — xUnit with disposable SQL Server integration databases. Tests exercise Identity, role isolation, working-day rules, concurrent submissions, two-stage approvals and ERP replay.

See [DEVELOPMENT.md](DEVELOPMENT.md) for the solution layout, design decisions and implementation history.

## Run the demo on Windows

You’ll need Git, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), PowerShell and [SQL Server Express LocalDB](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/sql-server-express-localdb). Use your Windows account with permission to create a development database.

Run these commands from the repository root. Choose a new demo database name if `RezOpsDemo` is already in use, and use the same name in both commands.

```powershell
.\scripts\Initialize-RezDemo.ps1 -Database RezOpsDemo
.\scripts\Start-RezOps.ps1 -Database RezOpsDemo
```

The initializer restores the EF tool and project dependencies, applies migrations and seeds 13 fictional staff in Engineering, Sales and People Operations. It generates separate passwords and saves them in a Windows-encrypted file at `.local/portfolio/RezOpsDemo.clixml`. The file is tied to the Windows user and machine that generated it. Rerunning setup preserves existing passwords.

Open [http://127.0.0.1:5281](http://127.0.0.1:5281). Use a separate PowerShell window to retrieve the password for the next role.

| Demo login | Credential key | Role |
| --- | --- | --- |
| `aina.rahman@rezpeopleops.example` | `RPO-102` | Engineering employee |
| `jiawei.lim@rezpeopleops.example` | `RPO-101` | Engineering Manager |
| `farah.ismail@rezpeopleops.example` | `RPO-104` | Sales Manager |
| `kavitha.nair@rezpeopleops.example` | `RPO-107` | HR Administrator |

```powershell
$demo = Import-Clixml -LiteralPath '.\.local\portfolio\RezOpsDemo.clixml'
$demo['RPO-102'].GetNetworkCredential().Password | Set-Clipboard
```

### Try the approval workflow

Paste the password into the form and sign out when switching roles. The [demo walkthrough](docs/demo-walkthrough.md) lists all 13 fictional sign-ins and shows the employee request, Manager queues, HR decision, and mock ERP receipt.

The startup script keeps the application in the current terminal. Use **Ctrl+C** there to stop it. The scripts accept `-Server` for another development SQL Server instance, and the startup script accepts `-Port` for another local port.

## Configuration

| Setting | Purpose |
| --- | --- |
| `ConnectionStrings:FlowERP` | SQL Server connection used by the application. The scripts supply an Integrated Security connection for the selected database. `FlowERP` is the legacy key name. |
| `LeaveMail:Enabled` | Enables optional SMTP delivery. The inbox works with email disabled, which is the default. |
| `ErpExport:Enabled` | Controls dispatch to the local mock receiver. `ErpExport:SimulateFailures` can exercise retries in development. |

ASP.NET Core reads environment variables with double underscores for nested keys. Use .NET User Secrets or a deployment secret provider for credentials. The project's tracked `UserSecretsId` identifies the local store. The seeded `.example` addresses are fictional.

The employee REST API exposes leave types, balances, submissions, details and cancellations. The [development OpenAPI document](http://127.0.0.1:5281/openapi/v1.json) describes the payloads. See the [API and configuration notes](DEVELOPMENT.md#employee-api) for authentication and request tokens.

## Build and test

```powershell
dotnet tool restore
dotnet build RezOps.slnx --configuration Debug
dotnet build RezOps.slnx --configuration Release
dotnet test RezOps.slnx --configuration Debug --no-build
dotnet test RezOps.slnx --configuration Release --no-build
dotnet publish src/EmployeeLeaveManagement.Web --configuration Release
```

Tests create and clean up uniquely named databases on LocalDB. Set `LEAVE_TEST_SQL_SERVER` to select a different development SQL Server instance with database creation permissions. The suite supplies its own test accounts and does not require the demo or a private database.

## Integration scope and limitations

The ERP page is a monitor for simulated delivery. HR can inspect receipt and retry state and requeue a failed export. The receiver is a local mock with independent receipt persistence. A real SAP integration would need an authenticated adapter, company and leave-type mappings, and reconciliation.

The workflow has fixed Manager and HR approval stages and one shared holiday calendar. The Windows demo uses loopback HTTP and development database settings.

[Feature overview](docs/features.md) · [Development notes](DEVELOPMENT.md) · [Verification matrix](docs/verification.md)
