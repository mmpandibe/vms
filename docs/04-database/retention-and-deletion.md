# Retention and deletion

Status: approved by Muthu on 30 November 2026 (Stage 3). The periods come from the proposals in `vms.docx` unless marked "Claude". A DPO or lawyer must approve them before real data is used (O-05). They are settings in privacy.RetentionRule. Muthu did not answer whether the "Claude" periods are fine, so they stand as adjustable defaults.

## 1. Periods

| Code | Data | Kept until | Source |
|---|---|---|---|
| R-01 | Profile, contact, professional details, photo, resume | End of engagement + 3 years; rejected applicants 12 months after the decision | Document |
| R-02 | Aadhaar images; masked Aadhaar | Images 30 days after KYC; masked number as R-01 | Document; second part Claude |
| R-03 | PAN, PAN image, GSTIN | End of engagement + 8 years | Document |
| R-04 | Bank details, invoices, payments | End of engagement + 8 years | Document; invoices and payments Claude |
| R-05 | NDA, MSA, SOW, signatures, commercial terms | End of contract + 8 years | Document; MSA and SOW Claude |
| R-06 | Decisions, assessments, feedback, comments, notes | End of engagement + 3 years; rejected 12 months | Document; feedback and comments Claude |
| R-07 | Unaccepted invitations | 6 months | Document |
| R-08 | Staff accounts | While active + 1 year | Document |
| R-09 | Sign-in and security records, IP addresses | 1 year | Document |
| R-10 | Audit entries | As long as the record they describe; security entries 1 year | Document |
| R-11 | Registration drafts | 90 days without activity | Claude |
| R-12 | Raw AI answers; AI suggestions | 30 days or submission; suggestions as R-06 | Claude |
| R-13 | Sent emails | 90 days for the body; delivery facts 1 year | Claude |
| R-14 | External call bodies | 90 days | Claude |
| R-15 | Job files of customers | Customer agreement; default 12 months after closing | Claude |
| R-16 | Scores without identity | Kept as anonymous totals | Claude |

When two periods apply to one row, the row is deleted at its own date. A person's key for a group is destroyed when the last row of that group may go, or earlier after an approved deletion request without legal retention.

## 2. Deletion request

```mermaid
flowchart TD
  A["Request received, tracking link sent"] --> B["Identity verified"]
  B --> C["Data listed by group"]
  C --> D["Open invoices and jobs settled"]
  D --> E{"Legal retention?"}
  E -- "Yes" --> F["Hold that group until its date"]
  E -- "No" --> G["Approved by one person"]
  G --> H["Keys of the group destroyed"]
  H --> I["Rows, files and fingerprints deleted"]
  I --> J["Partners told to delete"]
  J --> K["Verified by a second person"]
  F --> K
  K --> L["Confirmation sent"]
```

## 3. Order of deletion

1. Sessions ended, account closed, jobs and invitations stopped.
2. Keys of the approved groups removed from keys.SubjectKey and keys.FileKey; keys.DestroyLog written.
3. Files removed from the file store.
4. Detail rows first, then main rows, inside each module. Links from other modules are cleared or replaced with a neutral "deleted vendor".
5. Fingerprints removed.
6. privacy.Subject marked erased. It keeps only the internal ID, so that retained and anonymous records stay consistent.
7. Verification looks for the subject ID in every table and the file store.

Step 2 comes before the rest so that an interrupted deletion leaves nothing readable. A failure is retried and shown to staff.

## 4. Backups

| Backup | Kept (proposed) |
|---|---|
| Data database | 90 days |
| Keys database | 30 days |
| Master key | Current and previous version, protected, two people |

Deleted PII in an old data backup is unreadable once the key backups from before the deletion have expired, which takes up to 30 days. After any restore, the deletion list in keys.DestroyLog and privacy.DataRequest is applied again before the system opens. **The deletion list must therefore be copied outside the restored databases.**

## 5. As built in Stage 14

- A copy of all personal data is a file for the signed-in person at once. It reads every table with a SubjectId.
- A deletion request removes the groups Profile and Communication at once: keys first, then every encrypted value of those groups and its fingerprint in every table, then files, then the account. Rows that other records need stay without any personal content.
- Identity documents, Finance and Contracts get a legal hold for the months of R-03, R-04 and R-05.
- HR Team approves. A Technology Admin checks, and VMS refuses the check while readable data or keys are left.
- The daily run deletes ended holds and applicants not accepted for the months of R-01R, but only after the CEO approved the rule. The other rules are settings for now; drafts, AI answers and sign-up data have their own cleaners.

## 6. What deletion cannot do

- Copies already held by a customer, bank or other controller are outside VMS; they are told to delete.
- A printed or downloaded file cannot be recalled. Downloads are logged.
- Audit entries keep internal IDs until their own period ends.
