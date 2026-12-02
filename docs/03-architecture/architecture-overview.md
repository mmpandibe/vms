# Architecture overview

Status: approved by Muthu on 30 November 2026 (Stage 2). References such as ALC-05 are in `../01-requirements/requirements.md`. Decisions such as A-03 are in `decisions.md`.

## 1. System

```mermaid
flowchart LR
  subgraph Browser
    UI["Angular 22 app"]
  end
  subgraph Server["VMS server"]
    API[".NET 10 API, modular"]
    JOBS["Background services"]
  end
  DB[("SQL Server: VMS data")]
  KEYS[("SQL Server: wrapped keys")]
  FILES["Encrypted file store"]
  MK["Master key store"]
  AI["AI agent (fake first)"]
  EXT["SMART, nCollab, WMS"]
  MAIL["Email service"]
  UI -- "HTTPS, secure cookie" --> API
  API --> DB
  API --> KEYS
  API --> FILES
  API --> MK
  JOBS --> DB
  JOBS --> KEYS
  JOBS -- "redacted text only" --> AI
  JOBS --> MAIL
  EXT -- "signed API calls" --> API
  JOBS -- "signed events" --> EXT
```

The browser talks only to the API. Only the server reaches the databases, the file store, the key store, AI and email (GEN-02).

## 2. Style

One application split into modules, deployed as one unit (A-01, GEN-01). The API and the background services share the same modules.

Rules between modules:

- A module owns its tables. Another module never reads them directly.
- Modules call each other through small public interfaces, or react to events saved in the outbox.
- A build test fails if a module references another module's internals.

## 3. Modules

| Module | Responsibility | Requirements |
|---|---|---|
| Identity | Accounts, sign-in, MFA, roles, sessions | SGN |
| Privacy | Consent, data subject requests, retention, PII keys | PRV, GEN-03, GEN-12 |
| Audit | Append-only audit and access log | GEN-04 |
| Documents | Upload, scan, encryption, download | GEN-06 |
| Vendors | Registration, profile, contacts, bank details, capacity | REG, ONB |
| Onboarding | Application per service, reviews, assessments, contracts | REG, ASM, ONB |
| Catalog | Services, platforms, customers, titles, rules, calendars | GEN-08, GEN-11, ALC-01 |
| Work | Jobs, allocation, return, QC, withdrawal | ALC, RET |
| Feedback | Conversations and staff notes | FBK |
| Performance | KPI calculation and stakeholder KPIs | KPI |
| Billing | Invoice lines, approval, payment status | INV |
| Assistant | AI connection, suggestions, human review | AIR, AI |
| Integration | External endpoints, signed events, call log | INT |
| Notifications | Templates, email queue, chasers | N-01 to N-35, GEN-07 |
| Support | Help requests, dashboards, reports | HLP |

## 4. Solution structure (created in Stage 5)

```text
D:\projects\VMS
  docs\
  src\
    Vms.Api\                 web host, endpoints, middleware
    Vms.Shared\              base types, outbox, clock, result types
    Vms.Security\            encryption, keys, permissions, masking
    Modules\
      Vms.Identity\          Domain, Application, Data, Endpoints
      Vms.Privacy\
      ... one project per module
    Vms.Contracts\           public interfaces and events between modules
  web\                       Angular application
  tools\
    Vms.IntegrationStub\     stands in for external systems
    Vms.SeedData\            synthetic data only
  tests\
    unit, integration, architecture, end-to-end
```

## 5. How a request works

1. The endpoint authenticates the cookie and checks the anti-forgery token.
2. Input is validated.
3. The permission check covers role, record and action (GEN-05).
4. The module runs the use case in one database transaction. Events go to the outbox in that transaction.
5. PII is encrypted on the way in. On the way out only the fields the role may see are decrypted; the rest are masked or left out.
6. The audit entry is saved in the same transaction as the change. Views of Confidential data are logged before the data is returned.

## 6. Onboarding workflow

A state machine in the Onboarding module holds one application per vendor per service (REG-14). It is the single source for the flow diagram, the status labels and the allowed actions. There is no workflow engine.

| Step in the diagram | State | Label in the document | Who acts | Leaves by |
|---|---|---|---|---|
| 1 Sign-up | Draft | New | Vendor | Email verified |
| 2 Registration | Draft | New | Vendor | Form submitted; a security "No" goes to Held for HR (D-11) |
| 3 NDA signed | NdaPending | New | Vendor | NDA signed |
| 4 HR review | HrReview | New | HR Team | Pass, or Not accepted |
| 5 BU review | BuReview | BU Review | BU Head | Pass, or Not accepted |
| 6 Assessment | AssessmentAssigned | Test Queue | Vendor | Submitted |
| 7 Assessment review | AssessmentReview | Evaluation Queue, Test Follow-up | BU Head | Pass, or Not passed |
| 8 Contract and rates | Contracting | Certified Pool | HR Team | Agreed |
| 9 Bank and capacity | Onboarding | Onboarding | Vendor | Complete |
| 10 Active roster | Active | Active Roster | System | - |

Other states: Invited, HeldForHr, NotAccepted, NotPassed, Withdrawn, Suspended, Exited.

Route differences:

- **Invited:** starts at Invited; the BU Head may skip steps 6 and 7 (REG-16).
- **Direct:** the BU Head chooses registration or direct onboarding; a BU rejection is not available (REG-17, ONB-04). Contract and bank steps may be skipped, and capacity is still required. A security "No" is still possible where the vendor fills in the form.

Each transition records who, when, reason and the previous state. Only Technology Admin can reopen, with the authorization recorded (REG-19).

## 7. Allocation

Automatic allocation uses configured rules only (ALC-05). AI is never called in this path.

1. A new job arrives and the title's rule set is loaded.
2. Candidates are filtered by service, level, availability and free capacity.
3. The rule picks one: primary/secondary, round robin, or highest score within the level.
4. Capacity is reserved and the job assigned in one transaction with a row lock, so two jobs cannot take the same slot.
5. With no candidate, the job becomes "Needs a person" and the PM is notified (ALC-06).
6. The rule, the candidates and the choice are stored so the result can be explained or contested.

A PM can reassign with a reason. Ties break by the longest time since the last assignment, then by internal ID.

## 8. Background services

Built-in .NET hosted services read work from database tables (A-06).

| Service | Work |
|---|---|
| Outbox dispatcher | Events between modules and to external systems |
| Email sender | Queued, encrypted emails; retry with growing delay |
| Chaser scheduler | Working-day reminders and escalations (GEN-08) |
| Assistant runner | AI calls, time limit, retry, human review item |
| File scanner | Malware scan before a file becomes available |
| Retention runner | Deletion and key destruction after approval |
| KPI calculator | Scores and stakeholder measures |

Every item has an idempotency key, an attempt count, and a failed list that staff can see.

## 9. Environments

| | Development (now) | Test | Production |
|---|---|---|---|
| Location | This Windows computer | To decide (O-08) | To decide (O-08) |
| Database | SQL Server 2022 Express | Separate server | Edition to decide (O-12) |
| Data | Synthetic only | Synthetic only | Real, after legal approval (O-02) |
| Email | Files in a local folder | Test mailbox | Provider to decide |
| AI | Fake agent | Fake or provider with synthetic data | Provider to decide (O-01) |
| Master key | Windows protected store | Separate key | Key vault |

Development runs two databases, `VMS_Dev` and `VMS_Keys_Dev`, so keys can be backed up and expired separately. Nothing listens outside this computer.

## 10. Quality targets (proposed)

| Target | Value |
|---|---|
| Load assumed | 200 signed-in users, 5,000 vendors, 20,000 jobs a month |
| Queue page | 95% under 1 second on the assumed load |
| Partial name search | 95% under 2 seconds over 5,000 vendors, measured in Stage 6 |
| Recovery point and time | 24 hours and 8 hours, to confirm with hosting |

The numbers are assumptions because you chose "small to medium" (O-15).

## 11. Versions checked on 30 November 2026

Angular and Angular CDK 22.3.0; .NET SDK 10.0.404; EF Core SQL Server and ASP.NET Core Identity 10.0.15; Playwright 1.65.1; axe for Playwright 4.14.1; Vitest 5.1.2. Exact versions are locked in Stage 5.
