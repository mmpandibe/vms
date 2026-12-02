# Integration and API

Status: approved by Muthu on 30 November 2026 (Stage 2).

## 1. Two separate APIs

| | Application API | External API |
|---|---|---|
| Used by | The Angular app | SMART, nCollab, WMS and others |
| Address | `/api/...` | `/ext/v1/...` |
| Authentication | Session cookie and anti-forgery token | Client key and request signature |
| Described by | OpenAPI, also used to generate the Angular client | OpenAPI, shared with partners |

## 2. Common rules

- JSON, UTC times in ISO 8601, stable codes instead of text.
- Errors use the problem details format (RFC 9457) with a correlation ID and no internal detail. Field errors name the field, so the screen can show them beside it.
- Lists are paged, with filters and sorting limited to readable fields. Name search is a separate operation.
- Edits carry a row version. A conflict returns 409 so the user can review.
- Answers contain only the fields the caller may see. A masked field says it is masked.
- No PII in addresses, query strings or logs. Searches with PII use POST bodies.
- Breaking changes get a new version; the old one stays for an agreed period.

## 3. External calls into VMS

| Call | Purpose | Requirement |
|---|---|---|
| `POST /ext/v1/jobs` | Create a job from external metadata | INT-01, INT-02 |
| `POST /ext/v1/jobs/{externalId}/files` | Add files, in parts if large | INT-02 |
| `PUT /ext/v1/jobs/{externalId}/allocation` | Record an allocation made in the other system (pre-editing) | INT-05, INT-06 |
| `POST /ext/v1/jobs/{externalId}/completion` | Record completion in the other system | INT-05 |
| `POST /ext/v1/jobs/{externalId}/withdrawal` | Withdraw, with reason | RET-05 |
| `GET /ext/v1/jobs/{externalId}` | Read status | INT-01 |

Job metadata: journal or book ID, article or chapter ID, service, complexity, page or word count, due date, style sheet and files. A missing service returns a clear error or sends the job to manual allocation, by configuration.

### Fields and answers (proposal, Stage 10C)

| Call | Body | Answer |
|---|---|---|
| Create | `externalId`, `customerCode`, `titleCode`, `articleId`, `service`, `complexity` (optional), `amount`, `unit`, `dueDate`, `priority` (optional), `allocation`: `vms` or `partner` | 201 with `key` and `state` |
| Files | The file itself, its name in `X-File-Name`, up to 100 MB. `?last=false` while more files follow | 200. After the last one VMS allocates |
| Allocation | `vendorCode`. Only for jobs created with `partner` | 200 |
| Completion | Empty object. Only for jobs created with `partner` | 200 |
| Withdrawal | `reason` | 200 |
| Read | None | `state`, `vendorCode`, `dueDate`, `changedAt` |

Headers: `X-Vms-Key`, `X-Vms-Time` (seconds since 1970, UTC), `Idempotency-Key` (16 to 80 letters, digits, hyphens or underscores, for every change), `X-Vms-Signature`. The signature is HMAC-SHA-256 in small hex letters over these lines, joined by line feeds: method in capitals, path with query, time, SHA-256 of the body in small hex letters, idempotency key (empty for reading). The same signature is refused the second time, so a repeat is signed anew with another second. Problems have `status` and `code`.

Files in parts are not built. One call takes a whole file.

Vendors are identified to partners by a partner-specific ID, never by name or email.

## 4. Events out of VMS

`job.assigned`, `job.reassigned`, `job.submitted`, `job.qc-passed`, `job.completed`, `job.withdrawn`. Delivered from the outbox, at least once, with an event ID for duplicate detection, growing retry delay, and a failed list for staff.

## 5. Protecting external calls

1. HTTPS with the client's key ID.
2. HMAC-SHA-256 signature over method, path, time, body hash and idempotency key.
3. Time must be within 5 minutes; used signatures are refused.
4. `Idempotency-Key` is required for changes; a repeat returns the first answer (INT-04).
5. Each client has its own allowed operations, customers, rate limit and, where possible, network addresses.
6. Secrets are encrypted, shown once and rotated with an overlap.

OAuth client credentials or client certificates can replace signatures if a partner requires them.

## 6. Call log (INT-03)

Time, client, operation, external ID, result (success, failure, error), duration, correlation ID, and encrypted, masked bodies kept for 90 days (proposed). Staff see metadata; only Technology Admin sees masked bodies.

## 7. Test stub (INT-07)

Start it with `dotnet run --project tools/Vms.IntegrationStub -- run https://localhost:5443 <customer> <title> <service> <unit> [vendor code]` or `-- listen 5600 [slow|refuse]`, with the key and the secret in `VMS_STUB_KEY` and `VMS_STUB_SECRET`. `Vms.IntegrationStub` is a small program that sends signed sample jobs and receives events, including duplicates, late calls, bad signatures and slow answers. It stands in until partner specifications arrive (O-04). Field names here are proposals until then.

## 8. Other connections

| Connection | Now | Later |
|---|---|---|
| Email | Files in a local folder | Provider to decide; links only, no PII beyond name and address |
| PAN check | Format check only | Service to decide (O-09) |
| Aadhaar check | None | Only after legal advice (O-09) |
| Payment | None; Finance marks "Paid" | Out of scope |
| Malware scan | Microsoft Defender | Provider to decide |
