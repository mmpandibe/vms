# VMS - Vendor Management System

Angular 22, .NET 10 and SQL Server. The plan and decisions are in `docs/`.

## Status

Stage 15 (all stages built): accounts, roles, consent and audit (Stage 6), resume and AI layer (Stage 7), registration and NDA (8A), and invitations,
HR and BU review, internal notes, reminders and reopening (8B), assessments with ratings, and AI help for reviewers (8C),
rates, MSA and SOW, bank details, capacity and the active roster (9),
customers, titles, vendor scope, allocation rules and upload rules (10A), jobs, files and allocation (10B),
endpoints for external systems with a test stub, and editable lists (10C),
results, quality check, threshold, rejection and withdrawal (11), feedback (12A), scores, ratings, contests and measures (12B),
invoices, help requests, the help assistant, start pages, reports and daily emails (13),
copies of personal data, privacy requests, deletion with two people and retention rules (14),
security and accessibility tests, the release package, installation, backup and restore (15).

Release: `deploy/publish.ps1` makes the package; see `docs/05-release/deployment-guide.md`, the operations runbook,
the security test report and the accessibility report in the same folder.

## Needed on this computer

- .NET SDK 10.0.4xx (pinned in `global.json`)
- Node 24 and npm
- Microsoft Edge, for the end-to-end tests
- SQL Server 2022 Express at `.\SQLEXPRESS`, with your Windows sign-in

## Run

API, at https://localhost:5443 :

    dotnet run --project src/Vms.Api

Angular, at http://localhost:4200 :

    cd web
    npm ci
    npm start

Start the API first. Both listen on this computer only.

Emails are not sent. They are written to `%USERPROFILE%\.vms\mail`; open the newest file there for a code or link.

Uploaded files are encrypted in `%USERPROFILE%\.vms\files`. The first upload after a start checks that the antivirus program
works, by showing it the standard harmless test text; it may report that.

The fake AI agent reads simple lines such as `City: Chennai`. A line `VMS-TEST: slow` (or `failed`, `empty`, `unsure`,
`bad-format`) in the resume shows the other screen states. `Assistant:Agents` in the settings switches each AI use on or off.

## Databases

Create or update `VMS_Dev` and `VMS_Keys_Dev`:

    dotnet run --project tools/Vms.Database -- update-dev

Make your own first accounts (asks for name and email, shows a one-time link):

    dotnet run --project tools/Vms.Database -- first-account admin
    dotnet run --project tools/Vms.Database -- first-account approver

Add one invented account for each role. Emails and passwords are written to `%USERPROFILE%\.vms\test-accounts.txt`:

    dotnet run --project tools/Vms.SeedData -- test-accounts

The development master key is in `%USERPROFILE%\.vms`, protected by Windows for your account. Losing it makes the
encrypted test data unreadable, so use synthetic data only. Integration tests create `VMS_Test_*` databases and remove them.

## Check everything

    powershell -ExecutionPolicy Bypass -File build.ps1

## Rules

- Synthetic data only. Never put real personal data in code, tests or local files.
- PII columns end in `Enc`, fingerprints in `Fp`. A test checks this.
- Modules use each other only through `Vms.Contracts`. A test checks this.
- Every address names the right it needs, or only works on the person's own account. A test checks this.
- Roles and field rules are in `src/Modules/Vms.Identity/Data/permissions.json`. A test compares them with the approved tables.
- Secrets stay out of the repository.
