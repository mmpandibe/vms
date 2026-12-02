# Table catalog

Status: approved by Muthu on 30 November 2026 (Stage 3). Updated on 1 December 2026 for Stages 6 to 14. The schemas privacy, identity, assistant, audit and shared, and the registration and review tables of documents, vendors, onboarding and notifications exist in VMS_Dev; the others are created in their stages.

97 tables in 16 schemas in the data database, and 5 tables in the separate keys database. 83 columns are encrypted.

Reading the tables:

- **Foreign key:** inside one schema, enforced by SQL Server.
- **Link:** to another module's table, checked by the application and a nightly check, because modules don't share tables (A-01).
- **SubjectId:** the person or organization whose key protects the row.
- **Encrypted** columns end in `Enc`; **fingerprints** end in `Fp`. VM numbers are from Appendix A of the requirements.
- Dates and times are UTC. `RowVersion` detects two people editing at once.

## privacy

Consent, requests, retention. Owns the Subject that every PII row points to.


### privacy.Subject

One row per person or organization whose PII is encrypted.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectType | varchar(60) | No |  | Vendor, staff, contact, invitee, customer contact or the organization itself |
| CreatedAt | datetime2(3) | No |  |  |
| ErasedAt | datetime2(3) | Yes |  | Set when all keys are destroyed |

### privacy.PolicyVersion

Versions of notices and policies.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| Kind | varchar(60) | No |  |  |
| VersionNo | varchar(60) | No |  |  |
| Title | nvarchar(200) | No |  |  |
| BodyDocumentId | uniqueidentifier | Yes | Link | documents.Document |
| Summary | nvarchar(max) | No |  | Short version in plain words |
| BodyText | nvarchar(max) | No |  |  |
| PublishedAt | datetime2(3) | No |  |  |

### privacy.Consent

Acceptance and withdrawal (GEN-12).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| PolicyVersionId | uniqueidentifier | No | Foreign key to privacy.PolicyVersion |  |
| Purpose | varchar(60) | No |  |  |
| IsGiven | bit | No |  |  |
| GivenAt | datetime2(3) | No |  |  |
| WithdrawnAt | datetime2(3) | Yes |  |  |
| IpEnc | varbinary(1000) | Yes | Encrypted, Communication key | VM-029 |

### privacy.DataRequest

Access, correction, deletion and other requests (PRV-01).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RecordKey | varchar(20) | No | Unique |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| UserId | uniqueidentifier | No | Link | identity.User |
| RequestType | varchar(60) | No |  |  |
| State | varchar(60) | No |  |  |
| ReceivedAt | datetime2(3) | No |  |  |
| DueAt | datetime2(3) | No |  |  |
| IdentityVerifiedAt | datetime2(3) | Yes |  |  |
| DetailsEnc | varbinary(max) | Yes | Encrypted, Communication key |  |
| AnswerEnc | varbinary(max) | Yes | Encrypted, Communication key |  |
| TrackingTokenHash | binary(32) | No | Hash |  |
| ApprovedByUserId | uniqueidentifier | Yes | Link | identity.User |
| VerifiedByUserId | uniqueidentifier | Yes | Link | identity.User, must differ from the approver (PRV-06) |
| ClosedAt | datetime2(3) | Yes |  |  |
| RowVersion | rowversion | No |  |  |

### privacy.DataRequestStep

Steps of a request (PRV-02).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| DataRequestId | uniqueidentifier | No | Foreign key to privacy.DataRequest |  |
| StepCode | varchar(60) | No |  |  |
| State | varchar(60) | No |  |  |
| DoneAt | datetime2(3) | Yes |  |  |
| ByUserId | uniqueidentifier | Yes | Link | identity.User |
| ResultCode | varchar(60) | Yes |  |  |

### privacy.RetentionRule

How long each kind of record is kept (PRV-04).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| GroupCode | varchar(60) | No |  |  |
| RecordType | varchar(60) | No |  | The rule, such as R-01 |
| TriggerCode | varchar(60) | No |  |  |
| Months | int | No |  |  |
| LegalBasis | nvarchar(200) | No |  |  |
| ApprovedAt | datetime2(3) | Yes |  |  |
| ApprovedByUserId | uniqueidentifier | Yes | Link | identity.User |
| ChangedByUserId | uniqueidentifier | Yes | Link | identity.User, must differ from the approver |
| EffectiveFrom | datetime2(3) | No |  |  |

### privacy.LegalHold

Stops deletion until a date.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| GroupCode | varchar(60) | No |  |  |
| ReasonCode | varchar(60) | No |  |  |
| HoldUntil | date | No |  |  |
| SetByUserId | uniqueidentifier | No | Link | identity.User |
| CreatedAt | datetime2(3) | No |  |  |

### privacy.BreachRecord

Breach register, 72-hour clock.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RecordKey | varchar(20) | No | Unique |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject | The organization subject |
| DetectedAt | datetime2(3) | No |  |  |
| Severity | varchar(60) | No |  |  |
| State | varchar(60) | No |  |  |
| SummaryEnc | varbinary(max) | No | Encrypted, Communication key |  |
| AuthorityNotifiedAt | datetime2(3) | Yes |  |  |
| ClosedAt | datetime2(3) | Yes |  |  |

## identity

Accounts, sign-in, roles and permissions.


### identity.BusinessUnit

Business units.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| Code | varchar(60) | No |  |  |
| Name | nvarchar(200) | No |  |  |
| HeadUserId | uniqueidentifier | Yes | Link | identity.User |
| IsActive | bit | No |  |  |

### identity.User

One sign-in account.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| UserType | varchar(60) | No |  | Vendor or staff |
| State | varchar(60) | No |  |  |
| EmailEnc | varbinary(1000) | No | Encrypted, Profile key | VM-002, VM-037 |
| EmailFp | binary(32) | No | Unique fingerprint |  |
| SignUpDetailsEnc | varbinary(1000) | Yes | Encrypted, Profile key | Kind, company name and country from sign-up |
| PasswordHash | varchar(500) | No |  | hashed, never encrypted or shown, VM-038 |
| SecurityStamp | varchar(60) | No |  |  |
| IsMfaRequired | bit | No |  |  |
| FailedCount | int | No |  | VM-043 |
| LockedUntil | datetime2(3) | Yes |  | VM-043 |
| LastSignInAt | datetime2(3) | Yes |  | VM-043 |
| CreatedAt | datetime2(3) | No |  |  |
| RowVersion | rowversion | No |  |  |

### identity.StaffProfile

Staff name and work contact.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| UserId | uniqueidentifier | No | Primary key, foreign key to identity.User |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| NameEnc | varbinary(1000) | No | Encrypted, Profile key | VM-037 |
| WorkPhoneEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-041 |
| PhotoDocumentId | uniqueidentifier | Yes | Link | documents.Document, VM-041 |
| DepartmentCode | varchar(60) | Yes |  |  |
| BusinessUnitId | uniqueidentifier | Yes | Foreign key to identity.BusinessUnit |  |

### identity.Role

The ten roles.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| RoleCode | varchar(60) | No | Primary key |  |
| Name | nvarchar(200) | No |  |  |
| IsMfaRequired | bit | No |  |  |
| IsActive | bit | No |  |  |

### identity.UserRole

Who has which role, with approval.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| UserId | uniqueidentifier | No | Foreign key to identity.User |  |
| RoleCode | varchar(60) | No | Foreign key to identity.Role |  |
| BusinessUnitId | uniqueidentifier | Yes | Foreign key to identity.BusinessUnit |  |
| GrantedByUserId | uniqueidentifier | No | Link | identity.User |
| ApprovedByUserId | uniqueidentifier | No | Link | identity.User, must differ from the granter |
| GrantedAt | datetime2(3) | No |  |  |
| EndedAt | datetime2(3) | Yes |  |  |

### identity.RoleRequest

A role one person asks for and another decides.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| UserId | uniqueidentifier | No | Foreign key to identity.User |  |
| RoleCode | varchar(60) | No | Foreign key to identity.Role |  |
| BusinessUnitId | uniqueidentifier | Yes | Foreign key to identity.BusinessUnit |  |
| RequestedByUserId | uniqueidentifier | No | Link | identity.User |
| RequestedAt | datetime2(3) | No |  |  |
| State | varchar(60) | No |  | Open, Approved or Refused |
| DecidedByUserId | uniqueidentifier | Yes | Link | identity.User, must differ from the requester and the person |
| DecidedAt | datetime2(3) | Yes |  |  |

### identity.PermissionRule

Field, screen and action rules from Appendices A and B (GEN-05).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RuleKind | varchar(60) | No |  |  |
| ItemCode | varchar(60) | No |  | VM-, UI- or action code |
| RoleCode | varchar(60) | No | Foreign key to identity.Role |  |
| AccessCode | varchar(60) | No |  | F, E, V, M, A, R or N |
| ScopeCode | varchar(60) | Yes |  |  |
| VersionNo | int | No |  |  |
| ApprovedByUserId | uniqueidentifier | Yes | Link | identity.User |
| EffectiveFrom | datetime2(3) | No |  |  |
| EffectiveTo | datetime2(3) | Yes |  |  |

### identity.MfaMethod

Passkeys and authenticator apps.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| UserId | uniqueidentifier | No | Foreign key to identity.User |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| Kind | varchar(60) | No |  |  |
| SecretEnc | varbinary(1000) | Yes | Encrypted, Communication key |  |
| CredentialIdHash | binary(32) | Yes | Hash |  |
| PublicKey | varbinary(1024) | Yes |  | Public by design |
| LastStep | bigint | Yes |  | Last code used, so that no code works twice |
| CreatedAt | datetime2(3) | No |  |  |
| LastUsedAt | datetime2(3) | Yes |  |  |

### identity.RecoveryCode

One-time codes.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| UserId | uniqueidentifier | No | Foreign key to identity.User |  |
| CodeHash | binary(32) | No | Hash |  |
| UsedAt | datetime2(3) | Yes |  |  |

### identity.Session

Server-side sessions.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| UserId | uniqueidentifier | No | Foreign key to identity.User |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| TokenHash | binary(32) | No | Hash |  |
| StageCode | varchar(60) | No |  | mfa, setup, policy or full |
| StrongAt | datetime2(3) | No |  | Last proof of who it is |
| CreatedAt | datetime2(3) | No |  |  |
| LastSeenAt | datetime2(3) | No |  |  |
| EndsAt | datetime2(3) | No |  |  |
| EndReason | varchar(60) | Yes |  |  |
| IpEnc | varbinary(1000) | Yes | Encrypted, Communication key | VM-043 |

### identity.SignInAttempt

Security log of sign-ins.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject | The organization subject when the account is unknown |
| UserId | uniqueidentifier | Yes | Foreign key to identity.User |  |
| EmailFp | binary(32) | Yes | Fingerprint, indexed |  |
| AttemptAt | datetime2(3) | No |  |  |
| ResultCode | varchar(60) | No |  |  |
| IpEnc | varbinary(1000) | Yes | Encrypted, Communication key | VM-043 |

### identity.EmailCode

Reset and invitation codes.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| EmailFp | binary(32) | No | Fingerprint, indexed |  |
| UserId | uniqueidentifier | Yes | Foreign key to identity.User |  |
| CodeHash | binary(32) | No | Hash |  |
| Purpose | varchar(60) | No |  |  |
| ExpiresAt | datetime2(3) | No |  |  |
| Attempts | int | No |  |  |
| UsedAt | datetime2(3) | Yes |  |  |

### identity.PendingSignUp

Sign-ups that are not confirmed; removed after 15 minutes.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| EmailEnc | varbinary(1000) | No | Encrypted, Profile key | VM-002 |
| EmailFp | binary(32) | No | Fingerprint, indexed |  |
| PasswordHash | varchar(500) | No |  | hashed |
| DetailsEnc | varbinary(1000) | No | Encrypted, Profile key |  |
| IpEnc | varbinary(1000) | Yes | Encrypted, Communication key | VM-029 |
| CodeHash | binary(32) | No | Hash |  |
| Attempts | int | No |  |  |
| CreatedAt | datetime2(3) | No |  |  |
| ExpiresAt | datetime2(3) | No |  |  |

## documents

Every uploaded file, encrypted outside the database.


### documents.Document

One file.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| OwnerRecordType | varchar(60) | No |  |  |
| OwnerRecordId | uniqueidentifier | No | Link | Owning record |
| Kind | varchar(60) | No |  | VM-007, VM-011, VM-016, VM-017, VM-024, VM-025, VM-035 |
| GroupCode | varchar(60) | No |  |  |
| StorageName | uniqueidentifier | No | Link | Random name, never the person's name |
| FileNameEnc | varbinary(1000) | No | Encrypted, The file's own group key |  |
| ContentType | varchar(60) | No |  | varchar(100) in the database |
| SizeBytes | bigint | No |  |  |
| ContentMac | binary(32) | No | Hash |  |
| ScanState | varchar(60) | No |  |  |
| ScannedAt | datetime2(3) | Yes |  |  |
| FileKeyId | uniqueidentifier | No | Link | keys.FileKey |
| UploadedByUserId | uniqueidentifier | No | Link | identity.User |
| CreatedAt | datetime2(3) | No |  |  |

### documents.UploadSession

Uploads in progress, for large job files (Stage 11).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| UserId | uniqueidentifier | No | Link | identity.User |
| Kind | varchar(60) | No |  |  |
| ReceivedBytes | bigint | No |  |  |
| ExpiresAt | datetime2(3) | No |  |  |
| State | varchar(60) | No |  |  |

## vendors

Registration, profile, tax, bank and capacity.


### vendors.Vendor

Freelancer or company.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RecordKey | varchar(20) | No | Unique |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| UserId | uniqueidentifier | Yes | Link | identity.User |
| VendorKind | varchar(60) | No |  |  |
| CountryCode | char(2) | No |  |  |
| Route | varchar(60) | No |  | VM-029 |
| State | varchar(60) | No |  |  |
| WorkTypeCode | varchar(60) | Yes |  |  |
| ExperienceYears | decimal(18,4) | Yes |  | VM-018 |
| IsAdultConfirmed | bit | No |  |  |
| RegisteredAt | datetime2(3) | Yes |  | VM-029 |
| CreatedAt | datetime2(3) | No |  |  |
| RowVersion | rowversion | No |  |  |

### vendors.Profile

Personal or company details.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| VendorId | uniqueidentifier | No | Primary key, foreign key to vendors.Vendor |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| FirstNameEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-001 |
| MiddleNameEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-001 |
| LastNameEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-001 |
| CompanyNameEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-013 |
| WebsiteEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-013 |
| AlternateEmailEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-002 |
| MobileEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-003 |
| MobileFp | binary(32) | Yes | Fingerprint, indexed |  |
| AddressEnc | varbinary(max) | Yes | Encrypted, Profile key | VM-004 |
| StateEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-004 |
| CityEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-004 |
| PinCodeEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-004 |
| BirthDateEnc | varbinary(1000) | Yes | Encrypted, Profile key | optional, VM-005 |
| GenderEnc | varbinary(1000) | Yes | Encrypted, Profile key | optional, VM-006 |
| GenderSelfEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-006 |
| PhotoDocumentId | uniqueidentifier | Yes | Link | documents.Document, VM-007 |
| TeamsIdEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-015 |
| EducationEnc | varbinary(max) | Yes | Encrypted, Profile key | VM-018 |
| SummaryEnc | varbinary(max) | Yes | Encrypted, Profile key | VM-018 |
| AdditionalInfoEnc | varbinary(max) | Yes | Encrypted, Profile key | VM-021 |
| UpdatedAt | datetime2(3) | No |  |  |
| RowVersion | rowversion | No |  |  |

### vendors.Contact

Company contact person, each with an own subject.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorId | uniqueidentifier | No | Foreign key to vendors.Vendor |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| PositionCode | varchar(60) | No |  |  |
| NameEnc | varbinary(1000) | No | Encrypted, Profile key | VM-014 |
| EmailEnc | varbinary(1000) | No | Encrypted, Profile key | VM-014 |
| EmailFp | binary(32) | No | Fingerprint, indexed |  |
| MobileEnc | varbinary(1000) | No | Encrypted, Profile key | VM-014 |

### vendors.TaxIdentity

Tax and ID details.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| VendorId | uniqueidentifier | No | Primary key, foreign key to vendors.Vendor |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| PanEnc | varbinary(1000) | Yes | Encrypted, Identity documents key | VM-010 |
| PanFp | binary(32) | Yes | Unique fingerprint |  |
| PanTypeCode | varchar(60) | Yes |  | Fourth character, checked against the vendor kind |
| PanDocumentId | uniqueidentifier | Yes | Link | documents.Document, VM-011 |
| AadhaarMaskedEnc | varbinary(1000) | Yes | Encrypted, Identity documents key | masked form only, VM-008 |
| GstinEnc | varbinary(1000) | Yes | Encrypted, Identity documents key | VM-012 |
| VerifiedByUserId | uniqueidentifier | Yes | Link | identity.User |
| VerifiedAt | datetime2(3) | Yes |  |  |

### vendors.BankAccount

Bank details with a checked change (ONB-06).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorId | uniqueidentifier | No | Foreign key to vendors.Vendor |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| HolderNameEnc | varbinary(1000) | No | Encrypted, Finance key | VM-023 |
| BankNameEnc | varbinary(1000) | Yes | Encrypted, Finance key | VM-023 |
| AccountNoEnc | varbinary(1000) | Yes | Encrypted, Finance key | VM-023 |
| IfscEnc | varbinary(1000) | Yes | Encrypted, Finance key | VM-023 |
| IbanEnc | varbinary(1000) | Yes | Encrypted, Finance key | VM-023 |
| SwiftBicEnc | varbinary(1000) | Yes | Encrypted, Finance key | VM-023 |
| RoutingNoEnc | varbinary(1000) | Yes | Encrypted, Finance key | VM-023 |
| AbaNoEnc | varbinary(1000) | Yes | Encrypted, Finance key | VM-023 |
| SortCodeEnc | varbinary(1000) | Yes | Encrypted, Finance key | VM-023 |
| CurrencyCode | varchar(60) | No |  |  |
| State | varchar(60) | No |  |  |
| RequestedByUserId | uniqueidentifier | No | Link | identity.User |
| RequestedAt | datetime2(3) | No |  |  |
| DecidedAt | datetime2(3) | Yes |  |  |
| ReasonEnc | varbinary(max) | Yes | Encrypted, Finance key |  |
| ApprovedByUserId | uniqueidentifier | Yes | Link | identity.User |
| EffectiveFrom | datetime2(3) | Yes |  |  |
| EffectiveTo | datetime2(3) | Yes |  |  |

### vendors.VendorService

Services a vendor offers.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorId | uniqueidentifier | No | Foreign key to vendors.Vendor |  |
| ServiceCode | varchar(60) | No |  | VM-018 |
| State | varchar(60) | No |  |  |

### vendors.VendorSkill

Platforms, languages, specializations, style manuals.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorId | uniqueidentifier | No | Foreign key to vendors.Vendor |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| ListCode | varchar(60) | No |  |  |
| ItemCode | varchar(60) | No |  | VM-018 |
| OtherTextEnc | varbinary(1000) | Yes | Encrypted, Profile key | VM-018 |

### vendors.Capacity

Capacity per service.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorServiceId | uniqueidentifier | No | Foreign key to vendors.VendorService |  |
| UnitCode | varchar(60) | No |  |  |
| UnitsPerDay | decimal(18,4) | No |  |  |
| EffectiveFrom | date | No |  |  |
| EffectiveTo | date | Yes |  |  |

### vendors.Availability

Leave and unavailability.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorId | uniqueidentifier | No | Foreign key to vendors.Vendor |  |
| FromDate | date | No |  | VM-019 |
| ToDate | date | No |  | VM-019 |
| ReasonCode | varchar(60) | Yes |  | fixed list, no free text, VM-020 |

### vendors.QuestionnaireAnswer

Security and ESG answers.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorId | uniqueidentifier | No | Foreign key to vendors.Vendor |  |
| QuestionCode | varchar(60) | No |  |  |
| AnswerCode | varchar(60) | No |  |  |
| AnsweredAt | datetime2(3) | No |  |  |

### vendors.StaffNote

Internal notes (FBK-03).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorId | uniqueidentifier | No | Foreign key to vendors.Vendor |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| NoteEnc | varbinary(max) | No | Encrypted, Communication key | VM-022 |
| AuthorUserId | uniqueidentifier | No | Link | identity.User |
| CreatedAt | datetime2(3) | No |  |  |

### vendors.RegistrationDraft

Saved, unsubmitted form.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| UserId | uniqueidentifier | No | Link | identity.User |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| StepCode | varchar(60) | No |  |  |
| DraftEnc | varbinary(max) | No | Encrypted, Profile key |  |
| TaxEnc | varbinary(1000) | Yes | Encrypted, Identity documents key | PAN, masked Aadhaar and GSTIN |
| UpdatedAt | datetime2(3) | No |  |  |
| ExpiresAt | datetime2(3) | No |  |  |
| RowVersion | rowversion | No |  |  |

### vendors.Invitation

Invited and direct routes (REG-16, REG-17).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| Route | varchar(60) | No |  | VM-030, VM-033 |
| VendorKind | varchar(60) | No |  |  |
| NameEnc | varbinary(1000) | No | Encrypted, Profile key | VM-030, VM-033 |
| EmailEnc | varbinary(1000) | No | Encrypted, Profile key | VM-030, VM-033 |
| EmailFp | binary(32) | No | Fingerprint, indexed |  |
| InviterUserId | uniqueidentifier | No | Link | identity.User, VM-031 |
| TokenHash | binary(32) | No | Hash | single use, VM-032 |
| ServiceCode | varchar(60) | No |  |  |
| BusinessUnitId | uniqueidentifier | No | Link | identity.BusinessUnit |
| IsShortForm | bit | No |  |  |
| NeedsContract | bit | No |  |  |
| NeedsBank | bit | No |  |  |
| State | varchar(60) | No |  |  |
| SentAt | datetime2(3) | No |  |  |
| ExpiresAt | datetime2(3) | No |  |  |
| RespondedAt | datetime2(3) | Yes |  |  |

## onboarding

One application per vendor and service.


### onboarding.Application

The ticket and its state.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RecordKey | varchar(20) | No | Unique |  |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| UserId | uniqueidentifier | No | Link | identity.User |
| ServiceCode | varchar(60) | No |  |  |
| BusinessUnitId | uniqueidentifier | Yes | Link | identity.BusinessUnit, set when HR passes it on |
| Route | varchar(60) | No |  |  |
| State | varchar(60) | No |  | VM-034 |
| StateSince | datetime2(3) | No |  |  |
| PriorityCode | varchar(60) | No |  |  |
| AssigneeUserId | uniqueidentifier | Yes | Link | identity.User |
| DueAt | datetime2(3) | Yes |  |  |
| IsShortForm | bit | No |  | Direct route without the questions |
| NeedsContract | bit | No |  |  |
| NeedsBank | bit | No |  |  |
| ReopenAllowedByUserId | uniqueidentifier | Yes | Link | identity.User, must differ from who reopens |
| ReopenAllowedAt | datetime2(3) | Yes |  |  |
| RowVersion | rowversion | No |  |  |
| WaitsFor | varchar(60) | Yes |  | who acts inside a shared step |

### onboarding.ServiceUnit

The unit that normally reviews a service.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| ServiceCode | varchar(60) | No | Primary key |  |
| BusinessUnitId | uniqueidentifier | No | Link | identity.BusinessUnit |

### onboarding.StateChange

Every step, never overwritten.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ApplicationId | uniqueidentifier | No | Foreign key to onboarding.Application |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| FromState | varchar(60) | No |  |  |
| ToState | varchar(60) | No |  |  |
| ByUserId | uniqueidentifier | No | Link | identity.User, VM-028 |
| ChangedAt | datetime2(3) | No |  | VM-028 |
| ReasonCode | varchar(60) | Yes |  |  |
| ReasonEnc | varbinary(max) | Yes | Encrypted, Communication key | VM-027, VM-034 |
| AuthorizationDocumentId | uniqueidentifier | Yes | Link | documents.Document |

### onboarding.TestFile

Assessment files per service.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ServiceCode | varchar(60) | No |  |  |
| BusinessUnitId | uniqueidentifier | No | Link | identity.BusinessUnit |
| Name | nvarchar(200) | No |  |  |
| DocumentId | uniqueidentifier | No | Link | documents.Document |
| VersionNo | int | No |  |  |
| AttemptCount | int | No |  |  |
| ActiveFrom | datetime2(3) | No |  |  |
| RetiredAt | datetime2(3) | Yes |  |  |

### onboarding.Assessment

A test given to an applicant.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ApplicationId | uniqueidentifier | No | Foreign key to onboarding.Application |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| TestFileId | uniqueidentifier | No | Foreign key to onboarding.TestFile |  |
| AssignedByUserId | uniqueidentifier | No | Link | identity.User |
| AssignedAt | datetime2(3) | No |  |  |
| DueAt | datetime2(3) | No |  |  |
| SubmittedAt | datetime2(3) | Yes |  |  |
| SubmissionDocumentId | uniqueidentifier | Yes | Link | documents.Document, VM-035 |
| ResultCode | varchar(60) | Yes |  | VM-036 |
| DecidedByUserId | uniqueidentifier | Yes | Link | identity.User |
| DecidedAt | datetime2(3) | Yes |  |  |
| RemarksEnc | varbinary(max) | Yes | Encrypted, Communication key | VM-036 |
| CorrectionsDocumentId | uniqueidentifier | Yes | Link | documents.Document |

### onboarding.AssessmentRating

Micro ratings 1 to 5 (ASM-04).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| AssessmentId | uniqueidentifier | No | Foreign key to onboarding.Assessment |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| ParameterCode | varchar(60) | No |  |  |
| Rating | tinyint | No |  | VM-036 |

### onboarding.Contract

NDA, MSA and SOW.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| Kind | varchar(60) | No |  | VM-024 |
| TemplateVersion | varchar(60) | No |  |  |
| ApplicationId | uniqueidentifier | Yes | Foreign key to onboarding.Application |  |
| ProposedByUserId | uniqueidentifier | Yes | Link | identity.User |
| SentByUserId | uniqueidentifier | Yes | Link | identity.User |
| SentAt | datetime2(3) | Yes |  |  |
| DocumentId | uniqueidentifier | Yes | Link | documents.Document, VM-024 |
| State | varchar(60) | No |  |  |
| SignedAt | datetime2(3) | Yes |  |  |
| SignerIpEnc | varbinary(1000) | Yes | Encrypted, Contracts key |  |
| SignatureDocumentId | uniqueidentifier | Yes | Link | documents.Document, VM-025 |
| ValidFrom | date | Yes |  |  |
| ValidTo | date | Yes |  |  |

### onboarding.CommercialTerm

Agreed rates.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ContractId | uniqueidentifier | No | Foreign key to onboarding.Contract |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| UnitCode | varchar(60) | No |  |  |
| RateEnc | varbinary(1000) | No | Encrypted, Contracts key | VM-026 |
| CurrencyCode | varchar(60) | No |  |  |
| BudgetHoursEnc | varbinary(1000) | Yes | Encrypted, Contracts key | VM-026 |
| PaymentTermEnc | varbinary(1000) | No | Encrypted, Contracts key | VM-026 |
| ProposedByUserId | uniqueidentifier | No | Link | identity.User |
| ProposedAt | datetime2(3) | No |  |  |
| ApprovedByUserId | uniqueidentifier | Yes | Link | identity.User |
| EffectiveFrom | date | Yes |  |  |
| EffectiveTo | date | Yes |  |  |
| IsReplaced | bit | No |  |  |

## catalog

Lists, customers, titles and rules.


### catalog.CodeItem

Items of lists that were added or changed (GEN-11); the others come from code.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ListCode | varchar(60) | No |  |  |
| ItemCode | varchar(60) | No |  |  |
| Name | nvarchar(200) | No |  |  |
| SortOrder | int | No |  |  |
| IsActive | bit | No |  |  |

### catalog.Question

Security and ESG questions; in code until they are managed as lists (Stage 10).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| QuestionnaireCode | varchar(60) | No |  |  |
| AudienceCode | varchar(60) | No |  |  |
| QuestionNo | int | No |  |  |
| QuestionText | nvarchar(max) | No |  |  |
| AnswerListCode | varchar(60) | No |  |  |
| HoldsOnNo | bit | No |  |  |
| VersionNo | int | No |  |  |

### catalog.MicroParameter

Rating parameters by process and platform.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ProcessCode | varchar(60) | No |  |  |
| PlatformCode | varchar(60) | Yes |  |  |
| Name | nvarchar(200) | No |  |  |
| SortOrder | int | No |  |  |
| IsActive | bit | No |  |  |

### catalog.WorkCalendar

Working days (GEN-08); Monday to Friday in code until another calendar is needed.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| Code | varchar(60) | No |  |  |
| TimeZone | varchar(60) | No |  |  |
| WorkingDays | varchar(60) | No |  |  |

### catalog.Holiday

Holidays.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| HolidayDate | date | No |  |  |
| Name | nvarchar(200) | No |  |  |

### catalog.Customer

Customer organizations.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| BusinessUnitId | uniqueidentifier | No | Link | identity.BusinessUnit |
| Code | varchar(60) | No |  |  |
| Name | nvarchar(200) | No |  |  |
| IsActive | bit | No |  |  |
| RowVersion | rowversion | No |  |  |

### catalog.CustomerContact

Customer contact people; created when a later stage needs them.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| CustomerId | uniqueidentifier | No | Foreign key to catalog.Customer |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| NameEnc | varbinary(1000) | No | Encrypted, Profile key |  |
| EmailEnc | varbinary(1000) | No | Encrypted, Profile key |  |

### catalog.Title

Journal, book or other title.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| CustomerId | uniqueidentifier | No | Foreign key to catalog.Customer |  |
| ActivityCode | varchar(60) | No |  |  |
| Code | varchar(60) | No |  |  |
| Name | nvarchar(200) | No |  |  |
| ComplexityLevel | tinyint | No |  |  |
| PmUserId | uniqueidentifier | No | Link | identity.User |
| AccountManagerUserId | uniqueidentifier | Yes | Link | identity.User |
| ThresholdUnitCode | varchar(60) | Yes |  |  |
| ThresholdValue | decimal(18,4) | Yes |  |  |
| IsActive | bit | No |  |  |
| RowVersion | rowversion | No |  |  |

### catalog.AllocationRule

How files of a title are allocated (ALC-02 to ALC-08).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| TitleId | uniqueidentifier | No | Foreign key to catalog.Title |  |
| ServiceCode | varchar(60) | No |  |  |
| ModeCode | varchar(60) | No |  |  |
| PoolCode | varchar(60) | No |  |  |
| MethodCode | varchar(60) | No |  |  |
| QcModeCode | varchar(60) | No |  |  |
| QcEvery | int | Yes |  |  |
| VersionNo | int | No |  |  |
| EffectiveFrom | datetime2(3) | No |  |  |
| EffectiveTo | datetime2(3) | Yes |  |  |
| SetByUserId | uniqueidentifier | No | Link | identity.User |

### catalog.RuleVendor

Vendors of a rule, in order.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| AllocationRuleId | uniqueidentifier | No | Foreign key to catalog.AllocationRule |  |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| Position | int | No |  |  |

### catalog.VendorCustomerScope

Where a vendor may be used (ALC-09).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| CustomerId | uniqueidentifier | No | Foreign key to catalog.Customer |  |
| ServiceCode | varchar(60) | No |  |  |
| AddedByUserId | uniqueidentifier | No | Link | identity.User |
| AddedAt | datetime2(3) | No |  |  |

### catalog.UploadRule

File naming and package rules (ALC-11).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ServiceCode | varchar(60) | No |  |  |
| CustomerId | uniqueidentifier | Yes | Foreign key to catalog.Customer |  |
| NamePattern | nvarchar(200) | No |  |  |
| AllowedTypes | nvarchar(200) | No |  |  |
| MaxBytes | bigint | No |  |  |

### catalog.InvoiceSetup

Billing cycle of a title.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| TitleId | uniqueidentifier | No | Foreign key to catalog.Title |  |
| CycleCode | varchar(60) | No |  |  |
| AlertDaysBefore | int | No |  |  |

## work

Jobs from arrival to return.


### work.Job

The job ticket.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RecordKey | varchar(20) | No | Unique |  |
| TitleId | uniqueidentifier | No | Link | catalog.Title |
| ServiceCode | varchar(60) | No |  |  |
| ClientId | uniqueidentifier | Yes | Link | integration.Client |
| ExternalId | varchar(60) | Yes |  |  |
| IsPartnerAllocated | bit | No |  | The other system allocates (INT-06) |
| ArticleCode | varchar(60) | No |  |  |
| ComplexityLevel | tinyint | No |  |  |
| Units | decimal(18,4) | No |  |  |
| UnitCode | varchar(60) | No |  |  |
| State | varchar(60) | No |  |  |
| NeedCode | varchar(60) | Yes |  | why a person is needed |
| PriorityCode | varchar(60) | No |  |  |
| VendorId | uniqueidentifier | Yes | Link | vendors.Vendor |
| AllocationRuleId | uniqueidentifier | Yes | Link | catalog.AllocationRule |
| RoundNo | int | No |  |  |
| IsQcNeeded | bit | No |  |  |
| ThresholdState | varchar(60) | No |  | None, Waiting, Approved or Declined |
| UnitsFinal | decimal(18,4) | Yes |  | What counts for the invoice |
| DueOn | date | No |  |  |
| DueAt | datetime2(3) | No |  |  |
| CreatedAt | datetime2(3) | No |  |  |
| CreatedByUserId | uniqueidentifier | No | Link | identity.User |
| RowVersion | rowversion | No |  |  |

### work.JobStateChange

History of a job.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| JobId | uniqueidentifier | No | Foreign key to work.Job |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| FromState | varchar(60) | No |  |  |
| ToState | varchar(60) | No |  |  |
| ByUserId | uniqueidentifier | No | Link | identity.User |
| ChangedAt | datetime2(3) | No |  |  |
| ReasonCode | varchar(60) | Yes |  |  |
| ReasonEnc | varbinary(max) | Yes | Encrypted, Communication key |  |

### work.JobAssignment

Who had the job and when.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| JobId | uniqueidentifier | No | Foreign key to work.Job |  |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| ModeCode | varchar(60) | No |  | Rule, person or external system |
| AllocationRuleId | uniqueidentifier | Yes | Link | catalog.AllocationRule |
| ByUserId | uniqueidentifier | Yes | Link | identity.User |
| AssignedAt | datetime2(3) | No |  |  |
| EndedAt | datetime2(3) | Yes |  |  |
| EndReasonCode | varchar(60) | Yes |  |  |

### work.AllocationLog

Why a vendor was chosen; no AI.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| JobId | uniqueidentifier | No | Foreign key to work.Job |  |
| RuleVersion | int | No |  |  |
| CandidatesJson | nvarchar(max) | No |  | Internal vendor IDs, scores and capacity only |
| ChosenVendorId | uniqueidentifier | Yes | Link | vendors.Vendor |
| DecidedAt | datetime2(3) | No |  |  |

### work.CapacityReservation

Units booked per day, locked while assigning.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| JobAssignmentId | uniqueidentifier | No | Foreign key to work.JobAssignment |  |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| ServiceCode | varchar(60) | No |  |  |
| WorkDate | date | No |  |  |
| UnitsReserved | decimal(18,4) | No |  |  |

### work.JobFile

Files in and out.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| JobId | uniqueidentifier | No | Foreign key to work.Job |  |
| DocumentId | uniqueidentifier | No | Link | documents.Document |
| DirectionCode | varchar(60) | No |  |  |
| RoundNo | int | No |  |  |

### work.Submission

A returned job.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| JobId | uniqueidentifier | No | Foreign key to work.Job |  |
| JobAssignmentId | uniqueidentifier | No | Foreign key to work.JobAssignment |  |
| RoundNo | int | No |  |  |
| SubmittedAt | datetime2(3) | No |  |  |
| UnitsActual | decimal(18,4) | No |  |  |
| IsLate | bit | No |  |  |

### work.QcCheck

Quality check.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubmissionId | uniqueidentifier | No | Foreign key to work.Submission |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| ResultCode | varchar(60) | No |  |  |
| ByUserId | uniqueidentifier | No | Link | identity.User |
| CheckedAt | datetime2(3) | No |  |  |
| RemarkEnc | varbinary(max) | Yes | Encrypted, Communication key |  |

### work.ThresholdRequest

Threshold exceeded (RET-04).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| JobId | uniqueidentifier | No | Foreign key to work.Job |  |
| SubmissionId | uniqueidentifier | No | Foreign key to work.Submission |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| UnitCode | varchar(60) | No |  |  |
| LimitValue | decimal(18,4) | No |  |  |
| RequestedValue | decimal(18,4) | No |  |  |
| ReasonEnc | varbinary(max) | No | Encrypted, Communication key |  |
| DecisionCode | varchar(60) | Yes |  |  |
| DecidedByUserId | uniqueidentifier | Yes | Link | identity.User |
| DecidedAt | datetime2(3) | Yes |  |  |
| RemarkEnc | varbinary(max) | Yes | Encrypted, Communication key |  |

## feedback

Conversations about a job.


### feedback.Thread

The feedback ticket.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RecordKey | varchar(20) | No | Unique |  |
| JobId | uniqueidentifier | No | Link | work.Job |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| TypeCode | varchar(60) | No |  |  |
| State | varchar(60) | No |  |  |
| OpenedByUserId | uniqueidentifier | No | Link | identity.User |
| OpenedAt | datetime2(3) | No |  |  |
| ClosedByUserId | uniqueidentifier | Yes | Link | identity.User |
| ClosedAt | datetime2(3) | Yes |  |  |
| DueAt | datetime2(3) | Yes |  |  |

### feedback.Message

One message.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ThreadId | uniqueidentifier | No | Foreign key to feedback.Thread |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| ByUserId | uniqueidentifier | No | Link | identity.User |
| IsVendor | bit | No |  |  |
| SentAt | datetime2(3) | No |  |  |
| BodyEnc | varbinary(max) | No | Encrypted, Communication key |  |

## performance

Scores and ratings. Scores and measures are calculated when needed.


### performance.ScoreRule

The rule of a customer (KPI-03); without one the standard rule counts.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| CustomerId | uniqueidentifier | No | Link | catalog.Customer |
| VersionNo | int | No |  |  |
| PeriodDays | int | No |  |  |
| MinFiles | int | No |  |  |
| OwnFilesOnly | bit | No |  |  |
| WeightTat | decimal(18,4) | No |  |  |
| WeightPositive | decimal(18,4) | No |  |  |
| WeightNegative | decimal(18,4) | No |  |  |
| WeightCustomerNegative | decimal(18,4) | No |  |  |
| EffectiveFrom | datetime2(3) | No |  |  |
| ByUserId | uniqueidentifier | No | Link | identity.User |

### performance.VendorScore

A copy of a score when a vendor contests it.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| ServiceCode | varchar(60) | No |  |  |
| ComplexityLevel | tinyint | No |  |  |
| PeriodFrom | date | No |  |  |
| PeriodTo | date | No |  |  |
| Files | int | No |  |  |
| FilesSampled | int | No |  |  |
| AvailabilityPct | decimal(18,4) | No |  |  |
| TatPct | decimal(18,4) | No |  |  |
| PositivePct | decimal(18,4) | No |  |  |
| NegativePct | decimal(18,4) | No |  |  |
| CustomerNegativePct | decimal(18,4) | No |  |  |
| TotalScore | decimal(18,4) | Yes |  |  |
| ScoreRuleId | uniqueidentifier | Yes | Foreign key to performance.ScoreRule |  |
| CalculatedAt | datetime2(3) | No |  |  |

### performance.RatingSet

Micro ratings that a person confirmed together (KPI-05).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| ServiceCode | varchar(60) | No |  |  |
| ProcessCode | varchar(60) | No |  |  |
| SuggestionId | uniqueidentifier | Yes | Link | assistant.Suggestion |
| ConfirmedByUserId | uniqueidentifier | No | Link | identity.User |
| ConfirmedAt | datetime2(3) | No |  |  |
| RemarkEnc | varbinary(max) | Yes | Encrypted, Communication key |  |
| RemovedAt | datetime2(3) | Yes |  |  |
| RemovedByUserId | uniqueidentifier | Yes | Link | identity.User |

### performance.MicroRating

One rating from 1 to 5 (Appendix 7).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RatingSetId | uniqueidentifier | No | Foreign key to performance.RatingSet |  |
| ParameterCode | varchar(60) | No |  |  |
| Rating | tinyint | No |  |  |

### performance.Contest

A vendor contests a score or ratings (KPI-06).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RecordKey | varchar(20) | No | Unique |  |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| ServiceCode | varchar(60) | No |  |  |
| KindCode | varchar(60) | No |  |  |
| ComplexityLevel | tinyint | No |  |  |
| CustomerId | uniqueidentifier | Yes | Link | catalog.Customer |
| VendorScoreId | uniqueidentifier | Yes | Foreign key to performance.VendorScore |  |
| RatingSetId | uniqueidentifier | Yes | Foreign key to performance.RatingSet |  |
| State | varchar(60) | No |  |  |
| CreatedAt | datetime2(3) | No |  |  |
| ReasonEnc | varbinary(max) | No | Encrypted, Communication key |  |
| DecidedByUserId | uniqueidentifier | Yes | Link | identity.User |
| DecidedAt | datetime2(3) | Yes |  |  |
| AnswerEnc | varbinary(max) | Yes | Encrypted, Communication key |  |
| RowVersion | rowversion | No |  |  |

### performance.LeftOutFile

A file that no longer counts after an accepted contest.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| JobId | uniqueidentifier | No | Link | work.Job |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| ContestId | uniqueidentifier | No | Foreign key to performance.Contest |  |
| ByUserId | uniqueidentifier | No | Link | identity.User |
| LeftOutAt | datetime2(3) | No |  |  |

## billing

Invoices and payment status.


### billing.Invoice

One vendor, customer, service, Project Manager and period (INV-01).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RecordKey | varchar(20) | No | Unique |  |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| CustomerId | uniqueidentifier | No | Link | catalog.Customer |
| BusinessUnitId | uniqueidentifier | No | Link | identity.BusinessUnit |
| PmUserId | uniqueidentifier | No | Link | identity.User |
| ServiceCode | varchar(60) | No |  |  |
| UnitCode | varchar(60) | No |  |  |
| PeriodFrom | date | No |  |  |
| PeriodTo | date | No |  |  |
| AlertDays | int | No |  |  |
| RateSource | varchar(60) | Yes |  |  |
| CurrencyCode | varchar(60) | Yes |  |  |
| PaymentTermCode | varchar(60) | Yes |  |  |
| RateEnc | varbinary(1000) | Yes | Encrypted, Finance key | VM-026 |
| State | varchar(60) | No |  |  |
| StateSince | datetime2(3) | No |  |  |
| CreatedAt | datetime2(3) | No |  |  |
| DueAt | datetime2(3) | Yes |  |  |
| ApprovedByUserId | uniqueidentifier | Yes | Link | identity.User |
| ApprovedAt | datetime2(3) | Yes |  |  |
| PayBy | date | Yes |  |  |
| RowVersion | rowversion | No |  |  |

### billing.InvoiceLine

One completed job; a job is on one invoice only.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| InvoiceId | uniqueidentifier | No | Foreign key to billing.Invoice |  |
| JobId | uniqueidentifier | No | Link | work.Job |
| AgreedUnits | decimal(18,4) | No |  |  |
| SentUnits | decimal(18,4) | No |  |  |
| Units | decimal(18,4) | No |  |  |

### billing.InvoiceStateChange

Steps, corrections and reasons (INV-03).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| InvoiceId | uniqueidentifier | No | Foreign key to billing.Invoice |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| FromState | varchar(60) | No |  |  |
| ToState | varchar(60) | No |  |  |
| ActionCode | varchar(60) | No |  |  |
| ByUserId | uniqueidentifier | No | Link | identity.User |
| ChangedAt | datetime2(3) | No |  |  |
| ReasonEnc | varbinary(max) | Yes | Encrypted, Finance key |  |

### billing.Payment

Marked by Finance after paying outside VMS (INV-04).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| InvoiceId | uniqueidentifier | No | Foreign key to billing.Invoice |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| PaidOn | date | No |  |  |
| MarkedByUserId | uniqueidentifier | No | Link | identity.User, must differ from the approver |
| MarkedAt | datetime2(3) | No |  |  |
| ReferenceEnc | varbinary(1000) | Yes | Encrypted, Finance key |  |

## assistant

AI calls and suggestions.


### assistant.ProviderGate

Approval before real data (AIR-12).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| PurposeCode | varchar(60) | No |  |  |
| ProviderCode | varchar(60) | No |  |  |
| ChecklistJson | nvarchar(max) | No |  |  |
| ApprovedByUserId | uniqueidentifier | Yes | Link | identity.User |
| ApprovedAt | datetime2(3) | Yes |  |  |
| IsEnabled | bit | No |  |  |

### assistant.AgentRun

One AI call, without content (AIR-09).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| PurposeCode | varchar(60) | No |  |  |
| ProviderCode | varchar(60) | No |  |  |
| ModelVersion | varchar(60) | No |  |  |
| PromptVersion | varchar(60) | No |  |  |
| RecordType | varchar(60) | No |  |  |
| RecordId | uniqueidentifier | No | Link | The record it is about |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| FieldsSent | nvarchar(200) | No |  | Field names only |
| Removed | nvarchar(200) | No |  | Counts of restricted values removed before sending |
| StartedAt | datetime2(3) | No |  |  |
| EndedAt | datetime2(3) | Yes |  |  |
| State | varchar(60) | No |  |  |
| ProblemCode | varchar(60) | Yes |  |  |
| Attempts | int | No |  |  |
| Cost | decimal(18,4) | Yes |  |  |

### assistant.Suggestion

What AI suggested and what a person decided.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| AgentRunId | uniqueidentifier | No | Foreign key to assistant.AgentRun |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| ContentEnc | varbinary(max) | Yes | Encrypted, Communication key | Empty until ready and after 30 days |
| State | varchar(60) | No |  |  |
| ReviewerUserId | uniqueidentifier | Yes | Link | identity.User |
| DecidedAt | datetime2(3) | Yes |  |  |
| ChangedFields | nvarchar(200) | Yes |  |  |
| ExpiresAt | datetime2(3) | No |  |  |

## integration

External systems.


### integration.Client

A connected system.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| Name | nvarchar(200) | No |  |  |
| KeyId | varchar(60) | No |  |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject | The organization subject |
| SecretEnc | varbinary(1000) | No | Encrypted, Communication key |  |
| OldSecretEnc | varbinary(1000) | Yes | Encrypted, Communication key |  |
| OldSecretUntil | datetime2(3) | Yes |  |  |
| AllowedOperations | nvarchar(200) | No |  |  |
| UnknownServiceCode | varchar(60) | No |  |  |
| RatePerMinute | int | No |  |  |
| EventUrl | nvarchar(200) | Yes |  |  |
| State | varchar(60) | No |  |  |
| CreatedAt | datetime2(3) | No |  |  |
| RowVersion | rowversion | No |  |  |

### integration.ClientCustomer

Customers of a connected system.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ClientId | uniqueidentifier | No | Foreign key to integration.Client |  |
| CustomerId | uniqueidentifier | No | Link | catalog.Customer |

### integration.PartnerVendor

Partner-specific vendor ID.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ClientId | uniqueidentifier | No | Foreign key to integration.Client |  |
| VendorId | uniqueidentifier | No | Link | vendors.Vendor |
| PartnerCode | varchar(60) | No |  |  |

### integration.IdempotencyKey

Repeated calls return the first answer.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ClientId | uniqueidentifier | No | Foreign key to integration.Client |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject | The organization subject |
| KeyValue | varchar(60) | No |  |  |
| RequestHash | binary(32) | No | Hash |  |
| HttpStatus | int | Yes |  |  |
| ResponseEnc | varbinary(max) | Yes | Encrypted, Communication key |  |
| CreatedAt | datetime2(3) | No |  |  |
| ExpiresAt | datetime2(3) | No |  |  |

### integration.UsedSignature

A signature works once.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ClientId | uniqueidentifier | No | Foreign key to integration.Client |  |
| SignatureHash | binary(32) | No | Hash |  |
| ExpiresAt | datetime2(3) | No |  |  |

### integration.CallLog

Requests and responses (INT-03).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| ClientId | uniqueidentifier | Yes | Foreign key to integration.Client |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject | The organization subject |
| DirectionCode | varchar(60) | No |  |  |
| OperationCode | varchar(60) | No |  |  |
| ExternalId | varchar(60) | Yes |  |  |
| ResultCode | varchar(60) | No |  |  |
| HttpStatus | int | No |  |  |
| DurationMs | int | No |  |  |
| CorrelationId | uniqueidentifier | No | Link | Correlation |
| MaskedBodyEnc | varbinary(max) | Yes | Encrypted, Communication key |  |
| CalledAt | datetime2(3) | No |  |  |

## notifications

Templates, email queue and chasers.


### notifications.Template

N-01 to N-35.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| TemplateCode | varchar(60) | No |  |  |
| VersionNo | int | No |  |  |
| SubjectText | nvarchar(200) | No |  |  |
| BodyText | nvarchar(max) | No |  |  |
| IsActive | bit | No |  |  |

### notifications.Email

Queued email.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| TemplateId | uniqueidentifier | No | Foreign key to notifications.Template |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| ToEnc | varbinary(1000) | No | Encrypted, Communication key |  |
| CcEnc | varbinary(1000) | Yes | Encrypted, Communication key | VM-030 |
| BodyEnc | varbinary(max) | No | Encrypted, Communication key |  |
| State | varchar(60) | No |  |  |
| Attempts | int | No |  |  |
| NextAttemptAt | datetime2(3) | Yes |  |  |
| SentAt | datetime2(3) | Yes |  |  |

### notifications.Chaser

Reminders and escalations.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RuleCode | varchar(60) | No |  |  |
| RecordType | varchar(60) | No |  |  |
| RecordId | uniqueidentifier | No | Link | The record it is about |
| DueAt | datetime2(3) | No |  |  |
| LevelNo | int | No |  |  |
| Attempts | int | No |  |  |
| SentAt | datetime2(3) | Yes |  |  |
| CancelledAt | datetime2(3) | Yes |  |  |

## support

Help requests.


### support.Ticket

A help request of a vendor (HLP-01).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| RecordKey | varchar(20) | No | Unique |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| UserId | uniqueidentifier | No | Link | identity.User |
| CategoryCode | varchar(60) | No |  |  |
| State | varchar(60) | No |  |  |
| CreatedAt | datetime2(3) | No |  |  |
| ClosedAt | datetime2(3) | Yes |  |  |
| RowVersion | rowversion | No |  |  |

### support.TicketMessage

One message.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| TicketId | uniqueidentifier | No | Foreign key to support.Ticket |  |
| SubjectId | uniqueidentifier | No | Link to privacy.Subject |  |
| ByUserId | uniqueidentifier | No | Link | identity.User |
| IsStaff | bit | No |  |  |
| SentAt | datetime2(3) | No |  |  |
| BodyEnc | varbinary(max) | No | Encrypted, Communication key |  |

### support.ReportRun

An email report that was sent, so that it is sent once (HLP-04, INV-05).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Code | varchar(60) | No | Primary key |  |
| Day | date | No |  |  |
| RanAt | datetime2(3) | No |  |  |

## audit

Append-only log.


### audit.Entry

Who did what; no values (GEN-04).

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| EntryNo | bigint | No | Primary key |  |
| EntryAt | datetime2(3) | No |  |  |
| ActorUserId | uniqueidentifier | Yes | Link | identity.User, VM-028 |
| ActionCode | varchar(60) | No |  |  |
| RecordType | varchar(60) | No |  |  |
| RecordId | uniqueidentifier | Yes | Link | The record |
| FieldGroups | varchar(60) | Yes |  |  |
| PurposeCode | varchar(60) | Yes |  |  |
| ResultCode | varchar(60) | No |  |  |
| CorrelationId | uniqueidentifier | No | Link | Correlation |
| PreviousHash | binary(32) | No | Hash |  |
| EntryHash | binary(32) | No | Hash |  |

### audit.ChainCheck

Daily check of the chain.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| FromEntryNo | bigint | No |  |  |
| ToEntryNo | bigint | No |  |  |
| IsIntact | bit | No |  |  |
| CheckedAt | datetime2(3) | No |  |  |

## shared

Plumbing between modules.


### shared.Outbox

Events waiting to be sent.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| EventType | varchar(60) | No |  |  |
| PayloadJson | nvarchar(max) | No |  | Internal IDs only |
| CreatedAt | datetime2(3) | No |  |  |
| SentAt | datetime2(3) | Yes |  |  |
| Attempts | int | No |  |  |
| NextAttemptAt | datetime2(3) | Yes |  |  |

### shared.KeyCounter

Next number for APP-, JOB-, FBK-, INV- and other keys.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Prefix | varchar(60) | No | Primary key |  |
| NextNumber | int | No |  |  |

# Keys database

## keys

Separate database VMS_Keys.


### keys.MasterKeyVersion

Versions of the master key; the key itself is outside.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| VersionNo | int | No |  |  |
| StoreCode | varchar(60) | No |  |  |
| StoreReference | nvarchar(200) | No |  |  |
| CreatedAt | datetime2(3) | No |  |  |
| RetiredAt | datetime2(3) | Yes |  |  |

### keys.SubjectKey

One locked key per person and group.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectId | uniqueidentifier | No | Link | privacy.Subject in VMS |
| GroupCode | varchar(60) | No |  |  |
| WrappedKey | varbinary(1024) | No |  |  |
| MasterKeyVersionId | uniqueidentifier | No | Foreign key to keys.MasterKeyVersion |  |
| CreatedAt | datetime2(3) | No |  |  |

### keys.FileKey

One locked key per file.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectId | uniqueidentifier | No | Link | privacy.Subject in VMS |
| GroupCode | varchar(60) | No |  |  |
| WrappedKey | varbinary(1024) | No |  |  |
| MasterKeyVersionId | uniqueidentifier | No | Foreign key to keys.MasterKeyVersion |  |
| CreatedAt | datetime2(3) | No |  |  |

### keys.FingerprintKey

Locked keys for exact search.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| FieldType | varchar(60) | No |  |  |
| VersionNo | int | No |  |  |
| WrappedKey | varbinary(1024) | No |  |  |
| MasterKeyVersionId | uniqueidentifier | No | Foreign key to keys.MasterKeyVersion |  |
| CreatedAt | datetime2(3) | No |  |  |

### keys.DestroyLog

Proof that keys were destroyed.

| Column | Type | Empty allowed | Rule | Note |
|---|---|---|---|---|
| Id | uniqueidentifier | No | Primary key |  |
| SubjectId | uniqueidentifier | No | Link | privacy.Subject in VMS |
| GroupCode | varchar(60) | No |  |  |
| DataRequestId | uniqueidentifier | Yes | Link | privacy.DataRequest in VMS |
| DestroyedAt | datetime2(3) | No |  |  |
| ApprovedByUserId | uniqueidentifier | No | Link | identity.User in VMS |
| KeyBackupExpiresAt | datetime2(3) | No |  |  |
