# RezOps verification

## Run the automated suite

From the repository root, run these commands using the .NET 10 SDK. The integration suite creates its own accounts and disposable databases. Setup does not require the demo credentials.

```powershell
dotnet build RezOps.slnx --configuration Debug
dotnet test RezOps.slnx --configuration Debug --no-build
dotnet build RezOps.slnx --configuration Release
dotnet test RezOps.slnx --configuration Release --no-build
dotnet tool restore
dotnet ef migrations has-pending-model-changes --configuration Release --project src/EmployeeLeaveManagement.Infrastructure --startup-project src/EmployeeLeaveManagement.Web --no-build -- --environment Development
```

The default test server is `(localdb)\MSSQLLocalDB`. For another SQL Server development instance, set `LEAVE_TEST_SQL_SERVER` in the current terminal. The Windows account needs database creation permissions. Confirm **28 passed** in each configuration and no pending model changes. The test project is under [tests/EmployeeLeaveManagement.IntegrationTests](../tests/EmployeeLeaveManagement.IntegrationTests).

## Verify from each role

Use a fresh demo database and the [demo roster](demo-walkthrough.md#demo-sign-in-roster). The screenshots use fictional data. Switch accounts by signing out or using separate browser profiles.

| Perspective | Check | Expected result |
| --- | --- | --- |
| Anonymous | Open the protected workspace and submit a login form without its antiforgery token | Protected pages require sign-in. The invalid form is rejected. |
| All 13 demo accounts | Sign in and open the workspace | The correct fictional employee number and role appear. |
| Employee `RPO-102` | Submit two valid weekdays, try an overlapping request and open the inbox item | The original request reserves two days. The overlap is rejected. Opening the inbox item marks it read. |
| Peer employee `RPO-103` | Open another employee’s request URL | The record is unavailable. |
| Engineering Manager `RPO-101` | Open Engineering requests and approve one with a note | Only assigned work is visible. Approval activates HR review and retains the note. |
| Sales employee `RPO-105` and Manager `RPO-104` | Submit a Sales request, compare both Manager queues, then reject it | Sales can review its own request. The Engineering review is unavailable to Sales. Rejection releases the pending days and queues no ERP export. |
| People Operations employee `RPO-108` and Manager `RPO-106` | Submit and review a People Operations request | The request lands with its own Manager. The Engineering request stays out of that queue. |
| HR `RPO-107` | Check the queue before and after Manager approval, open the inbox, and approve | The HR task appears after Manager approval. The Manager note is visible, the notification marks read, and final approval posts the used days. |
| HR export monitor | Check the approved reference and then the rejected references | One delivered mock receipt is shown for the approval. Rejected references are absent. |
| Employee after approval | Read the final status, notes, balances and audit history | Both decisions are visible. The reservation has cleared and exactly two days are used. |

The automated suite also covers non-working days, configured holidays, multi-year allocations, entitlement limits, concurrent submission, cancellation, HR administration, and mock ERP delivery retries and replay. The [technical notes](../DEVELOPMENT.md#employee-api) document the employee-only API and its request token.

These checks exercise the Windows demo, SQL Server persistence, and the local mock ERP adapter. SMTP relay configuration and production deployment need their own environment verification.
