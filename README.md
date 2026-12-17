# RezOps

RezOps is an ERP-style application built as a modular monolith on ASP.NET Core 10. Phase 1 provides the SQL Server schema, Identity sign-in, role enforcement, and a Razor MVC profile page. The solution is `RezOps.slnx`, and `RezOps` is the intended repository name.

## Run locally

Use a [.NET 10 SDK](https://learn.microsoft.com/dotnet/core/install/windows), Windows PowerShell, and SQL Server LocalDB. Use an integrated Windows account with permission to create the development database. The default is the existing `FlowERP` database on `(localdb)\MSSQLLocalDB`. The database name and its connection setting retain their Phase 1 names for compatibility.

Run these commands from the repository root to restore dependencies and apply the initial migration.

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

## Verify

```powershell
dotnet build RezOps.slnx
dotnet ef migrations has-pending-model-changes --project src/EmployeeLeaveManagement.Infrastructure --startup-project src/EmployeeLeaveManagement.Web
dotnet test RezOps.slnx --no-build
```

The xUnit suite uses a uniquely named LocalDB database, applies the migration, seeds accounts with temporary passwords, and drops the test database during cleanup. See [DEVELOPMENT.md](DEVELOPMENT.md) for architecture, verification details, and phase status.
