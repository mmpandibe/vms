# Architecture decisions

Status: approved by Muthu on 30 November 2026 (Stage 2). "Muthu" in the source column means Muthu said it; "Proposed" means it was listed on 30 November 2026 before this stage started; "New" means it was added while writing.

| ID | Decision | Reason | Alternatives not chosen | Source |
|---|---|---|---|---|
| A-01 | One .NET 10 application in modules | Small to medium load, simpler to run and secure | Microservices: more parts to secure now | Proposed |
| A-02 | Application encrypts all PII; keys outside the data database | Muthu asked for all PII to be encrypted; supports deletion; works in every SQL edition | Always Encrypted: limited search, no per-person deletion. TDE alone: readable by administrators | Muthu and Proposed |
| A-03 | One key per person and retention group | Legal retention differs by group | One key per person: deletion would be all or nothing | New |
| A-04 | Keys in a separate database | Their backups can expire on their own schedule | Same database: deleted keys stay in long-lived backups | New |
| A-05 | ASP.NET Core Identity, server sessions, secure cookie | No tokens in the browser; sessions can be ended at once | Tokens in browser storage; external sign-in (can be added, O-10) | Proposed |
| A-06 | Built-in background services and database queue | Fewer dependencies | Message broker, job library | Proposed |
| A-07 | State machine in our code for onboarding | Testable, drives the diagram | Workflow engine | Proposed; Muthu meant a flow diagram |
| A-08 | EF Core, parameterized queries only | Safe and maintainable | Direct SQL, stored procedures for everything | Proposed |
| A-09 | Encrypted file folder, permission-checked downloads | Works locally; can move to cloud storage | Files in the database | Proposed |
| A-10 | Local folder for development email | Nothing reaches real people | Real mail server | Proposed |
| A-11 | Own Angular components with CDK | Keeps the approved design and accessibility control | Component library | Proposed |
| A-12 | Signed external calls | Simple for partners, protects against change and replay | OAuth or certificates, available if needed | New |
| A-13 | Hash-chained audit log | Shows tampering in every SQL edition | SQL Server ledger: review in Stage 3 as an addition | New |
| A-14 | Automatic allocation by rules, no AI in that path | D-03 and D-04 | AI allocation | Muthu |
| A-15 | Partial name search in memory | Encrypted names cannot be searched by SQL | Name-part fingerprints: reveal more pattern information | Proposed |

## Assumptions to confirm

| ID | Assumption | Effect if wrong |
|---|---|---|
| S-01 | 200 users, 5,000 vendors, 20,000 jobs a month | Name search and hosting size |
| S-02 | Status, dates, service, experience, scores, units and country may stay readable | Sorting and filtering change |
| S-03 | 30-day expiry for key backups, 30-minute idle limit, 90-day call log | Settings only |
| S-04 | Windows hosting is acceptable in production | Defender scan and Windows key store |

## Open items still affecting architecture

O-01 AI provider, O-02 legal review, O-04 partner specifications, O-05 retention, O-06 contract access, O-08 hosting and key vault, O-09 ID checks, O-11 signatures, O-12 SQL edition. Defaults in `../01-requirements/decisions-and-open-items.md` apply.

## Known limits

- A compromised running server can decrypt what it can reach.
- Equal fingerprints show that two exact values are the same.
- Readable fields still relate to a person through an internal ID.
- Destroying a key makes data unreadable only after every copy of that key has expired.
- ISO 27001 certification, the DPIA and legal approval are outside the software.
