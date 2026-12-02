# Security architecture

Status: approved by Muthu on 30 November 2026 (Stage 2).

## 1. Encrypting all PII (A-02)

The application encrypts PII before saving it. SQL Server never holds readable PII or a usable key.

### Keys

```mermaid
flowchart TD
  MK["Master key: outside the databases"] --> K1["Person key: profile"]
  MK --> K2["Person key: identity documents"]
  MK --> K3["Person key: finance"]
  MK --> K4["Person key: contracts"]
  MK --> K5["Person key: communication"]
  MK --> FK["File keys"]
  MK --> IK["Fingerprint keys, one per field type"]
```

- Values use AES-256-GCM with a new random nonce each time.
- The encrypted value is bound to its table, column, row and key, so it cannot be moved to another row unnoticed.
- **Each person has one key per retention group, not one key in total.** Finance records may have to be kept for years after a profile is deleted, so one key per person would force all or nothing.
- Person keys are stored wrapped by the master key, in the separate keys database.
- The master key is versioned. Rotation rewraps person keys and does not re-encrypt the data.
- Development keeps the master key with Windows data protection. Production uses a key vault (O-08).
- The master key needs a protected backup held by two people. **Losing it loses all PII.**

### What is encrypted

| Group | Fields |
|---|---|
| Profile | Names, emails, phones, address, state, city and PIN code, birth date, gender, photo, Teams ID, company contacts, staff contact details, invitees, resume, company profile, professional summary, free-text additional information |
| Identity documents | PAN and image, masked Aadhaar, GSTIN |
| Finance | Bank details, payee details, invoice free text |
| Contracts | NDA, MSA, SOW, signatures, commercial terms |
| Communication | Comments, feedback, staff notes, reasons, support requests, queued emails, AI suggestions, IP addresses, MFA secrets |
| Files | Every uploaded file, with its own key |

Company name is encrypted too, because a sole trader's company name can identify a person.

Passwords and recovery codes are hashed, not encrypted. The full Aadhaar number is never saved: only the masked form is kept (D-09).

### What stays readable

Internal IDs, record keys, status, priority, dates of events, service, level, experience years, scores, counts, units and country. They link to a person only through an internal ID. GDPR still treats them as personal data, so permissions, retention and data subject rights apply. Muthu was told this on 30 November 2026 and has not asked for more fields to be encrypted.

### Searching

| Need | How |
|---|---|
| Exact email, phone, PAN | Keyed fingerprint (HMAC-SHA-256 of the normalized value). Equal values have equal fingerprints |
| Duplicate check | Same fingerprint, unique index |
| Part of a name, sort by name | Decrypt in memory, only for records the user may see; short-lived cache in server memory |
| Reports with names | Through the application, with export permission and logging |

Fingerprints are deleted with the person's data.

### Deletion

1. The approved request destroys the keys of the groups with no legal retention.
2. Encrypted rows, files and fingerprints are deleted by the retention runner.
3. Copies in database backups stay unreadable once the keys' own backups have expired. The proposed expiry is 30 days (O-05).
4. Groups under legal retention keep their key until the end date, then follow the same steps.

### Failure rules

- A value that fails its integrity check is never shown; a security event is raised.
- If the key store is unavailable, PII screens fail closed and other screens keep working where they can.
- A restore test includes both databases and the master key.

## 2. Sign-in and sessions

- ASP.NET Core Identity with a salted adaptive password hash, 12 characters minimum, and a check against a list of common passwords.
- Session cookie: Secure, HttpOnly, SameSite=Strict, `__Host-` prefix. No tokens in browser storage.
- Sessions are stored on the server, so they can be ended immediately after suspension or a role change.
- MFA: passkey or authenticator app, with one-time recovery codes. Required for CEO, Technology Admin, BU Head, Manager, HR and Finance; offered to others; Client only if portal access is given.
- Codes accept paste and autofill; no CAPTCHA puzzle. Bot protection uses rate limits (SGN-06).
- Sensitive actions need recent sign-in: bank changes, exports, role changes, key and deletion actions.
- Neutral responses for sign-up, sign-in and reset (D-13). Lockout grows with repeated failures.
- Idle time limit 30 minutes with a warning. Drafts are saved on the server, encrypted, so signing in again continues the work (SGN-07).

## 3. Permissions

Three checks, all on the server:

1. **Action:** may this role do this?
2. **Record:** is this record in scope? Team Leader and PM see only allocated vendors; BU roles see their own BU; vendors see themselves.
3. **Field:** Appendix A's code (F, E, V, M, A, R, N) decides full, masked or absent.

The field matrix is stored as data, versioned and covered by a test for each role and field. A field without a rule is denied. Screens, API answers, exports and downloads use the same check.

Segregation of duties: the person who asks for a deletion, access change or invoice payment cannot be the one who approves it. Technology Admin has no access to ID or bank data.

## 4. Audit log

- Append-only: the application's database account can insert and read, not update or delete.
- Each entry carries a hash of the previous one; a daily check detects changes or gaps. A copy goes to separate storage in production.
- Records time (UTC), actor's internal ID, action, record, field groups seen, purpose, result and correlation ID. Values are not recorded.
- Logged: sign-ins, views, downloads and exports of Confidential and Highly Restricted data, every change and approval, AI calls, key use in bulk, permission changes, deletions.
- Application logs use internal IDs. Automated tests look for PII in them.

## 5. Files

1. Upload stays in memory for a size and type check, by content as well as by extension. Nothing is written to disk before step 3 (changed in Stage 7; the quarantine folder is not needed).
2. Malware scan by the antivirus program of the computer, through the Windows Antimalware Scan Interface (changed in Stage 7, because Defender is off where another program is active; provider to decide for production). If the scanner does not find the standard test text, files are refused.
3. Encrypt with a file key and save under a random name, outside the website.
4. Download through a permission check, with a safe content type and forced download.

Archives are checked for size and depth when opened. Default limits: resume 10 MB, photo 2 MB, job files configurable.

## 6. Web protections

TLS everywhere; HSTS outside development; a strict content security policy; anti-forgery tokens; parameterized queries only; output encoding by Angular; rate limits by account and address; uniform error answers without internal details; no PII in URLs.

## 7. Threats and answers

| Threat | Main answer |
|---|---|
| Stolen database or backup | PII encrypted; keys stored apart |
| Curious administrator | Masked views, no keys in the database, access logged |
| Stolen session | Server sessions, recent sign-in for sensitive actions, MFA |
| Seeing another vendor's record | Record check on every request, tests for each endpoint |
| Malicious upload | Quarantine, scan, forced download |
| Instructions hidden in a resume | Text treated as data, fixed output format, human review |
| Bulk export | Export only for permitted roles, masked emails, every export logged (GEN-10), alert on unusual volume |
| Changed audit log | Append-only, hash chain, separate copy |
| Forged external call | Signature, time window, idempotency key |
| Invitation token theft | Hashed, single use, 7 days |
| Master key lost | Protected backup by two people, restore test |
| Vulnerable package | Locked versions, scans in the build |
| Compromised application server | Can decrypt while running; limited by least privilege, monitoring and key use alerts. Encryption alone does not prevent this |

## 8. ISO 27001 evidence

The control list is in `../01-requirements/compliance-checklist.md`. Stages 5 to 15 add evidence: test results, scan reports, access review reports, restore tests and change history. This design supports the controls; it does not certify the organization.
