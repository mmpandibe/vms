# Operations runbook

Status: Stage 15, 2 December 2026. ISO 27001 controls 5.30, 5.37, 8.13, 8.15 and 8.16.

## 1. Every day

| What | How |
|---|---|
| Backup | `backup.ps1`, planned daily as SYSTEM. Data kept 90 days, keys 30 days, the deletion list in its own folder |
| Health | `https://<host>/health` answers `Healthy` |
| Emails | Until an email service is chosen (O-08), the mail folder holds the emails as files |

## 2. Master key

- The master key file is in `%ProgramData%\VMS\keys`, encrypted with a key that Windows keeps for the machine.
- **Losing it loses all personal data.** Back it up once after installation and after any key change:
  1. Two people are present.
  2. Copy the key folder to two encrypted USB drives kept in two separate safes.
  3. Note the date in the access log.
- A copy is useless on another machine without the Windows machine key. For a move to new hardware, plan a key export with a key vault first (O-08).

## 3. Restore

1. Stop VMS: `Stop-ScheduledTask -TaskName VMS`.
2. Run `restore.ps1 -DataBackup <file> -KeysBackup <file>`. It restores both databases and **applies the deletion list again**, so people deleted after the backup stay deleted.
3. Start VMS and sign in to check.
4. Test a restore every three months on a test computer, with both backups and the master key. Write down the date and result.

## 4. Updates

1. Run `backup.ps1`.
2. Install the new package with `install.ps1`. It keeps the master key, the settings it writes again, and the data.
3. Check `/health` and sign in.

## 5. Security events

| Event | Where it shows | What to do |
|---|---|---|
| Many failed sign-ins | Audit log, action `identity.sign-in-failed` | Accounts lock by themselves; suspend the account if it goes on |
| A broken audit chain | Audit log page, Check | Treat as an incident: keep the database, tell the security lead |
| A value that fails its integrity check | Server log, `PiiUnavailableException` | Treat as an incident |
| Malware found in an upload | The upload is refused and logged | Tell the person, check the source |

For an incident: suspend the affected accounts (Users and roles), export the audit log, and follow the organization's incident plan (control 5.24). A personal data breach must be reported within 72 hours (GDPR Art. 33).

## 6. Access review

Every three months the Technology Admin and HR look at Users and roles together and end roles that are no longer needed. Role changes need two people.
