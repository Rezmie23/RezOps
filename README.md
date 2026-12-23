# RezOps

RezOps is an ERP-style application built as a modular monolith on ASP.NET Core 10. Employees can check leave availability, submit and cancel pending applications, and review application history through Razor MVC or the REST API. Managers and HR Administrators review assigned requests through their approval queues. The solution is `RezOps.slnx`.

## Run locally

Use a [.NET 10 SDK](https://learn.microsoft.com/dotnet/core/install/windows), Windows PowerShell, and SQL Server LocalDB. Use an integrated Windows account with permission to create the development database. The default is the existing `FlowERP` database on `(localdb)\MSSQLLocalDB`. The database name and its connection setting retain their Phase 1 names for compatibility.

Run these commands from the repository root to restore dependencies and apply pending migrations. Phase 2 adds the leave tables and catalog. Phase 3 adds approval routes and tasks. Phase 4 adds activity history and notifications. Phase 5 adds the ERP outbox and mock receipts. Existing Identity, employee, and department records stay in the same database.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet tool restore
dotnet restore
dotnet ef database update --project src/EmployeeLeaveManagement.Infrastructure --startup-project src/EmployeeLeaveManagement.Web
```

For a separate SQL Server instance, set `ConnectionStrings:FlowERP` with .NET user secrets for development or with your environment's secret provider. The environment variable equivalent is `ConnectionStrings__FlowERP`. Keep server credentials out of tracked settings.

### Create the development accounts

Set the following keys in the Web project's .NET user secrets. Give each account a distinct password of at least 12 characters with uppercase, lowercase, a digit, and a symbol. On Windows, Visual Studio's **Manage User Secrets** command opens the local JSON file for the project. You can also edit it at `%APPDATA%\Microsoft\UserSecrets\FlowERP.Web-271466e3-08d4-4261-95d4-222e150686b9\secrets.json`.

| Account | Role | User-secrets key |
| --- | --- | --- |
| `employee@flowerp.example` | Employee | `DevelopmentSeed:Passwords:Employee` |
| `manager@flowerp.example` | Manager | `DevelopmentSeed:Passwords:Manager` |
| `hr@flowerp.example` | HR Administrator | `DevelopmentSeed:Passwords:HrAdministrator` |

User-secrets keys can be entered as flat JSON property names with colons or as nested objects. Run the seed command before starting the app.

```powershell
dotnet run --project src/EmployeeLeaveManagement.Web -- --seed-development
dotnet run --project src/EmployeeLeaveManagement.Web
```

Open [RezOps on localhost](http://localhost:5280) and sign in with any seeded account. The seed command adds missing records and preserves existing passwords on reruns. Seeding is available in the Development environment. A workspace with the Phase 1 accounts already provisioned can start the app directly.

## Try the employee leave workflow

1. Sign in as `employee@flowerp.example` and choose **My leave** from the profile. The balance table separates used, remaining, pending, and available working days.
2. Choose **Apply for leave**. Select Annual Leave, enter a weekday with no configured holiday as both dates, and enter a reason. Submit the form and confirm that the details show **Pending Approval** and one working day.
3. Return to **My leave**. Select the application year if needed. Pending days increase and available days decrease by one. Used days stay the same.
4. Try a second request for the same date and confirm that the form rejects the overlap. Open the original application and choose **Cancel application**. Its history remains visible and the reserved day becomes available again.
5. Leave a fresh request pending to continue with the approval walkthrough below. The employee leave area requires the Employee role.

## Try the approval workflow with all three roles

Use the same local database throughout. If you already have the manual test instance on port 5281, use its existing accounts and encrypted credential file. On a fresh development database, the seed command adds the Development department route and its three accounts.

1. **Employee** (`employee@flowerp.example`). Submit one day of Annual Leave on an unused weekday and write down the reference. Details show Manager review awaiting a decision. Pending days increase by one and used days stay the same.
2. **HR Administrator** (`hr@flowerp.example`). Open **Approval queue** before Manager approval and verify that the new reference is absent. **Approval routing** shows the Manager and HR reviewer assigned to each department.
3. **Manager** (`manager@flowerp.example`). Open **Approval queue**, select the reference, and choose **Approve**. The task leaves the Manager queue.
4. **Employee**. Reopen the application. Manager review is approved and HR review awaits a decision. Used days stay the same.
5. **HR Administrator**. Open the same reference from **Approval queue** and choose **Approve**. Return as Employee and verify the **Approved** status. Pending decreases by one and used increases by one. Available stays at its post-submission value.
6. **Rejection check**. Submit a different date and reject it as Manager or, after Manager approval, as HR. The employee sees **Rejected** and the reserved day is available again. A decision note is visible on the employee's application.

HR can update **Approval routing** for any department. Changes apply to new applications and existing pending applications that have no assigned steps. Already-assigned tasks keep their original reviewers.

### Try notifications and audit history

1. Submit a fresh request as Employee. Open **Notifications** for the submission receipt, and open the request for the **Submitted** audit entry.
2. Sign in as the Manager. Their inbox should contain a review request with the same reference. Use **View review** to mark that item read and open the request. Add a decision note, then approve.
3. Sign in as HR. Open the new notification and confirm the Manager's note is under **Approval progress**. Approve with an HR note. The employee and assigned reviewers can see the notes. The request's audit shows **Submitted**, **Manager approved**, and **HR approved**, with the actor and UTC time for each event.

Notifications are available in the app by default. For email delivery, configure an SMTP relay under `LeaveMail`. For example, with a local SMTP capture service already listening on port 1025, set the following process variables before starting the app. The sample accounts use the reserved `.example` domain.

```powershell
$env:LeaveMail__Enabled = 'true'
$env:LeaveMail__Host = '127.0.0.1'
$env:LeaveMail__Port = '1025'
$env:LeaveMail__UseTls = 'false'
$env:LeaveMail__From = 'leave@flowerp.example'
```

For a remote authenticated SMTP provider, use STARTTLS and supply `LeaveMail:UserName` and `LeaveMail:Password` from User Secrets or a deployment secret provider. Submit a fresh request after enabling email. Existing inbox-only entries stay in the inbox.

### Try the mock ERP export

1. Submit fresh leave as Employee and approve it as Manager. As HR, open **ERP exports** and verify the reference has yet to appear.
2. Finalize the same request as HR. Open **ERP exports** and refresh after a few seconds. Find the reference with status **Delivered** and a `SAP-MOCK-` receipt. An application rejected or cancelled before final approval creates no export. Approvals completed before Phase 5 have no export history.
3. To see a retry, set `ErpExport__SimulateFailures=1` before launching a local test instance and finalize a fresh request. The first attempt is simulated as unavailable. Refresh after a few seconds to see delivery with two attempts. HR can requeue a terminal failure using **Retry export** after the failure cause is resolved.

The initial configurable entitlements are Annual 14, Medical 14, Emergency 5, and Unpaid 30 working days per calendar year. These are development defaults. Dates are inclusive. Saturdays, Sundays, and dates in the public holiday table are excluded. Requests across calendar years reserve days against each year's balance. See [DEVELOPMENT.md](DEVELOPMENT.md) for calendar and entitlement configuration.

## Leave REST API

| Method | Route | Purpose |
| --- | --- | --- |
| GET | `/api/leave/types` | List active leave types and their default entitlements |
| GET | `/api/leave/balances?year=2027` | Get the signed-in employee's balances. The omitted year defaults to the current UTC year. |
| GET | `/api/leave/applications` | Get the signed-in employee's application history |
| GET | `/api/leave/applications/{id}` | Get application details, including the reference and status |
| POST | `/api/leave/applications` | Create a pending application and return its details and location |
| POST | `/api/leave/applications/{id}/cancel` | Cancel a pending application |
| GET | `/api/leave/antiforgery` | Obtain the token and header name for POST requests |

Sign in through `/account/login` and keep the Identity cookie. Before a POST, call the antiforgery endpoint with the same cookie session and send the returned token in the named header. To submit, send JSON fields `leaveTypeId`, `startDate`, `endDate`, and `reason`. Use `YYYY-MM-DD` dates. Cancellation takes an empty body. Use the returned application `id` for the details and cancellation routes. The development OpenAPI document is available at [`/openapi/v1.json`](http://localhost:5280/openapi/v1.json).

Invalid submissions return HTTP 400. Overlapping requests, insufficient availability, and ineligible cancellation return HTTP 409. Applications outside the signed-in employee's records return HTTP 404.

## Verify

```powershell
dotnet build RezOps.slnx -c Debug
dotnet build RezOps.slnx -c Release
dotnet ef migrations has-pending-model-changes --project src/EmployeeLeaveManagement.Infrastructure --startup-project src/EmployeeLeaveManagement.Web
dotnet test RezOps.slnx --no-build
```

The xUnit suite uses a uniquely named LocalDB database, applies the migration, seeds accounts with temporary passwords, and drops the test database during cleanup. See [DEVELOPMENT.md](DEVELOPMENT.md) for architecture, verification details, and phase status.
