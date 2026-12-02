# Database decisions

Status: approved by Muthu on 30 November 2026 (Stage 3).

| ID | Decision | Reason |
|---|---|---|
| B-01 | Two databases: data and keys | Key backups can expire on their own schedule (A-04) |
| B-02 | One schema per module | Clear ownership (A-01) |
| B-03 | Foreign keys inside a schema; checked links between schemas | Modules stay separable. The application checks links when saving and a nightly job reports broken ones |
| B-04 | Time-ordered unique IDs in SQL Server's own sort order | Standard version 7 IDs do not sort in time order in SQL Server and would fragment the tables |
| B-05 | Readable keys (APP-131) from a counter | For people; never used for permissions |
| B-06 | Encrypted columns are binary and end in Enc; fingerprints end in Fp | Easy to check in a build test |
| B-07 | Every row with PII has SubjectId | Finds the key and everything about a person |
| B-08 | A company contact, invitee, staff member and customer contact each has a subject | Each can use their own privacy rights |
| B-09 | History tables for state changes; nothing is overwritten | Audit and explanations |
| B-10 | Real deletion, no hidden "deleted" flag | F-07 |
| B-11 | The application's database role cannot update or delete audit entries | GEN-04 |
| B-12 | Two-person checks in the database for deletion verification, role grants and bank changes | Segregation of duties, as well as the application check |
| B-13 | Invoice totals, rates and line amounts encrypted | Total and units together can reveal a rate (P-04). Default chosen by Claude because Muthu did not answer; can be changed |
| B-14 | MSA and SOW: HR and Finance. NDA: HR only. Vendor sees own copies | O-06 default |
| B-15 | Money as decimal(18,4) with a currency code | Exact amounts |
| B-16 | Schema changes by reviewed migrations with a separate account | Change control |

## Points found while designing

| ID | Point | Proposal |
|---|---|---|
| P-01 | Ledger tables in SQL Server 2022 could strengthen the audit log (A-13) | Keep the hash chain now; test ledger in Stage 6 on your edition |
| P-02 | Audit entries with retention must be removed although the application cannot delete them | A separate retention account removes whole old blocks and records the new chain start |
| P-03 | A hash chain makes audit writes run one after another | One chain per day and writer; measured in Stage 6 |
| P-04 | Invoice total and units can reveal a rate | Total encrypted (B-13); sorting by amount in the application |
| P-05 | An application is unique per vendor and service, so a rejected vendor is reopened, not registered twice | Follows REG-19 |
| P-06 | A job may hold customer manuscripts, which can contain other people's data | Files are encrypted; retention R-15; customer agreement needed |
| P-07 | ESG ownership answers are readable codes | Limit to HR; encrypt if your lawyer asks |
| P-08 | The database owner of a SQL Server can bypass any database role | Separate accounts, audit copy outside, hosting controls |
| P-09 | Restoring an old backup can bring back deleted rows | Deletion list kept outside and applied again after a restore |

## Not in this stage

No database, login or data has been created. `schema-draft.sql` is for review and becomes EF Core migrations from Stage 5.
