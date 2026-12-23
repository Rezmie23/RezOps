# RezOps demo walkthrough

[Start the Windows demo](../README.md#run-the-demo-on-windows) on a dedicated database. The screens below show fictional staff working through Engineering and Sales leave requests. SMTP delivery was disabled during capture. The in-app inbox and simulated ERP export still run.

## Sign in and submit

The sign-in form starts blank. Use a demo email and the password generated on your Windows machine.

![RezOps sign-in page with empty email and password fields](screenshots/01-sign-in.png)

Sign in as Nur Aina (`RPO-102`), open **My leave** and apply for two weekdays of annual leave. The submitted request shows **Pending Approval**. The balance reserves two days while the request is open.

![Employee form filled with a fictional annual leave request](screenshots/02-apply-for-leave.png)

[View the submitted request and pending approval status](screenshots/03-submitted-leave.png).

## Open a notification

Open **Notifications** and select **View application**. Returning to the inbox shows the same notification with no **Unread** badge. The assigned Manager and HR see their own notifications as the request moves through the workflow.

| Before opening | After opening |
| --- | --- |
| [Employee inbox with the Unread badge](screenshots/04-notification-unread.png) | [Employee inbox after viewing the request](screenshots/05-notification-read.png) |

## Compare the Manager queues

Create a second request as Sales employee Daniel Tan (`RPO-105`). Sign in as Engineering Manager Lim Jia Wei (`RPO-101`) and Sales Manager Siti Farah (`RPO-104`) in turn. Each queue shows the request assigned to that department. The Sales Manager also receives HTTP 404 when opening the Engineering review link directly.

| Engineering | Sales |
| --- | --- |
| [Lim Jia Wei’s queue shows the Engineering request](screenshots/06-engineering-manager-queue.png) | [Siti Farah’s queue shows the Sales request](screenshots/07-sales-manager-queue.png) |

## Complete HR review and check the outcome

Approve the Engineering request as Lim Jia Wei and enter a decision note. Sign in as Kavitha Nair (`RPO-107`). HR can open the task once the Manager approves and can read the Manager’s note.

![HR review of the Engineering request with the manager note visible](screenshots/08-hr-final-review.png)

Approve as HR. The employee can see both decisions and the audit history, and two pending days become two used days. **ERP exports** shows one delivered mock receipt for the approved request. Rejecting the separate Sales request releases that reservation and produces no export.

[View the approved request and audit history](screenshots/09-approved-leave.png) · [View the HR export receipt](screenshots/10-mock-erp-receipt.png)

## Demo sign-in roster

The initializer creates these fictional accounts. All addresses use the suffix `@rezpeopleops.example`. Retrieve a password by key from the machine-local Windows-encrypted file. [Password retrieval command](../README.md#run-the-demo-on-windows)

| Key | Email alias | Department | Application role |
| --- | --- | --- | --- |
| `RPO-101` | `jiawei.lim` | Engineering | Manager |
| `RPO-102` | `aina.rahman` | Engineering | Employee |
| `RPO-103` | `ravi.subramaniam` | Engineering | Employee |
| `RPO-104` | `farah.ismail` | Sales | Manager |
| `RPO-105` | `daniel.tan` | Sales | Employee |
| `RPO-106` | `harith.omar` | People Operations | Manager |
| `RPO-107` | `kavitha.nair` | People Operations | HR Administrator |
| `RPO-108` | `alyssa.janting` | People Operations | Employee |
| `RPO-109` | `meilin.wong` | Engineering | Employee |
| `RPO-110` | `izzat.azman` | Engineering | Employee |
| `RPO-111` | `nithya.krishnan` | Sales | Employee |
| `RPO-112` | `hakim.yusof` | Sales | Employee |
| `RPO-113` | `izzati.awang` | People Operations | Employee |

Use the [verification matrix](verification.md) for expected behavior beyond the captured workflow.
