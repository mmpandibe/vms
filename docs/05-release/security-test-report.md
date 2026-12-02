# Security test report

Status: Stage 15, 2 December 2026. Tested by the automated tests of this repository on the development computer, with synthetic data only. **This is not a penetration test.** ISO 27001 control 8.29 asks for one by an independent tester before real data is used.

## 1. Summary

| Area | Result |
|---|---|
| Known vulnerable packages, .NET (all 25 projects, with transitive packages) | None found (`dotnet list package --vulnerable --include-transitive`) |
| Known vulnerable packages, npm (web app and browser tests) | None found (`npm audit`) |
| Secrets in the code and shipped settings | None found (`SecretsTests`, runs with every build) |
| Static analysis | .NET analyzers with warnings as errors on every build |
| Automated security tests | All pass (see section 2) |

## 2. OWASP Top 10 (2021)

| Risk | What is tested | Where |
|---|---|---|
| A01 Broken access control | Every address without a sign-in is refused; every role reaches only its own actions; a freelancer reaches no administration; other people's records are not found by their keys; lists show only what the role may see; two-person rules for roles, deletion and payment | `SecurityTests`, `RoleTests`, all feature tests |
| A02 Cryptographic failures | Every PII column is encrypted with AES-256-GCM and bound to its row; nothing readable in the database; keys per person and group; destroyed keys stay destroyed after a restore | `PiiTests`, `SignInTests`, feature tests, release check |
| A03 Injection | Odd input (SQL, script, template, path, very long) in every search is treated as text; stored script text comes back as JSON data | `SecurityTests` |
| A04 Insecure design | Fresh sign-in for sensitive steps; rate limits; versions against lost updates; AI only suggests | `SignInTests`, feature tests |
| A05 Security misconfiguration | Security headers on every answer; strict content security policy for pages and the API; unknown host names refused; broken requests reveal nothing inside; no API description outside development | `HostTests`, `SecurityTests`, release check |
| A06 Vulnerable components | Package audits above; versions locked | `packages.lock.json`, `package-lock.json` |
| A07 Identification and authentication failures | Same answer for wrong email or password; growing lock-outs; second step; recovery codes once; sessions end at sign-out, suspension and after idle time | `SignInTests` |
| A08 Software and data integrity | Audit log as a hash chain with a check; signed calls of other systems with replay protection; uploads scanned and checked by content | `AuditTests`, `ExternalTests`, `SubmitTests` |
| A09 Logging and monitoring failures | Every read of personal data and every change is in the audit log, without values | Feature tests check audit entries |
| A10 Server-side request forgery | The program calls only configured partner addresses, https only, no user-given addresses | `ExternalTests` |

## 3. Release check

The release package was installed on this computer as a separate copy in Production, with new test databases, and checked with `tests/e2e/release.spec.ts`: the page content security policy (scripts only from the app, inline scripts by hash), no policy violations in the browser, sign-in, pages, health, caching of the app files, and the API policy. Backup, verification, restore and the deletion list after a restore were tried against the same test databases.

## 4. Open items before real data

| Item | Who |
|---|---|
| Penetration test by an independent tester (8.29) | Organization |
| Hosting, TLS certificate, email service and key vault (O-08) | Organization |
| Legal review: DPIA, GDPR Art. 22 for allocation by score, EU AI Act (O-02) | Organization |
| A real malware scanner in production; development uses Windows Defender through AMSI | Organization |
| Monitoring and alerts on the audit log and the server log (8.16) | Organization |
