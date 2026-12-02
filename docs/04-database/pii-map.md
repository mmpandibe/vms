# PII map

Status: approved by Muthu on 30 November 2026 (Stage 3). Generated from the same model as the tables.

Who may see each VM item is in Appendix A of `../01-requirements/requirements.md`. Retention codes are in `retention-and-deletion.md`.

## 1. Encrypted columns (83)

| Table | Column | VM items | Key group | Search | Retention |
|---|---|---|---|---|---|
| privacy.Consent | IpEnc | VM-029 | Communication | No | R-06 |
| privacy.DataRequest | DetailsEnc |  | Communication | No | R-06 |
| privacy.DataRequest | AnswerEnc |  | Communication | No | R-06 |
| privacy.BreachRecord | SummaryEnc |  | Communication | No | R-06 |
| identity.User | EmailEnc | VM-002, VM-037 | Profile | Exact, by fingerprint | R-01 |
| identity.User | SignUpDetailsEnc |  | Profile | No | R-01 |
| identity.StaffProfile | NameEnc | VM-037 | Profile | No | R-01 |
| identity.StaffProfile | WorkPhoneEnc | VM-041 | Profile | No | R-01 |
| identity.MfaMethod | SecretEnc |  | Communication | No | R-06 |
| identity.Session | IpEnc | VM-043 | Communication | No | R-06 |
| identity.SignInAttempt | IpEnc | VM-043 | Communication | No | R-06 |
| identity.PendingSignUp | EmailEnc | VM-002 | Profile | Exact, by fingerprint | R-01 |
| identity.PendingSignUp | DetailsEnc |  | Profile | No | R-01 |
| identity.PendingSignUp | IpEnc | VM-029 | Communication | No | R-06 |
| documents.Document | FileNameEnc |  | The file's own group | No | As the file's group |
| vendors.Profile | FirstNameEnc | VM-001 | Profile | No | R-01 |
| vendors.Profile | MiddleNameEnc | VM-001 | Profile | No | R-01 |
| vendors.Profile | LastNameEnc | VM-001 | Profile | No | R-01 |
| vendors.Profile | CompanyNameEnc | VM-013 | Profile | No | R-01 |
| vendors.Profile | WebsiteEnc | VM-013 | Profile | No | R-01 |
| vendors.Profile | AlternateEmailEnc | VM-002 | Profile | No | R-01 |
| vendors.Profile | MobileEnc | VM-003 | Profile | Exact, by fingerprint | R-01 |
| vendors.Profile | AddressEnc | VM-004 | Profile | No | R-01 |
| vendors.Profile | StateEnc | VM-004 | Profile | No | R-01 |
| vendors.Profile | CityEnc | VM-004 | Profile | No | R-01 |
| vendors.Profile | PinCodeEnc | VM-004 | Profile | No | R-01 |
| vendors.Profile | BirthDateEnc | VM-005 | Profile | No | R-01 |
| vendors.Profile | GenderEnc | VM-006 | Profile | No | R-01 |
| vendors.Profile | GenderSelfEnc | VM-006 | Profile | No | R-01 |
| vendors.Profile | TeamsIdEnc | VM-015 | Profile | No | R-01 |
| vendors.Profile | EducationEnc | VM-018 | Profile | No | R-01 |
| vendors.Profile | SummaryEnc | VM-018 | Profile | No | R-01 |
| vendors.Profile | AdditionalInfoEnc | VM-021 | Profile | No | R-01 |
| vendors.Contact | NameEnc | VM-014 | Profile | No | R-01 |
| vendors.Contact | EmailEnc | VM-014 | Profile | Exact, by fingerprint | R-01 |
| vendors.Contact | MobileEnc | VM-014 | Profile | No | R-01 |
| vendors.TaxIdentity | PanEnc | VM-010 | Identity documents | Exact, by fingerprint | R-03 |
| vendors.TaxIdentity | AadhaarMaskedEnc | VM-008 | Identity documents | No | R-03 |
| vendors.TaxIdentity | GstinEnc | VM-012 | Identity documents | No | R-03 |
| vendors.BankAccount | HolderNameEnc | VM-023 | Finance | No | R-04 |
| vendors.BankAccount | BankNameEnc | VM-023 | Finance | No | R-04 |
| vendors.BankAccount | AccountNoEnc | VM-023 | Finance | No | R-04 |
| vendors.BankAccount | IfscEnc | VM-023 | Finance | No | R-04 |
| vendors.BankAccount | IbanEnc | VM-023 | Finance | No | R-04 |
| vendors.BankAccount | SwiftBicEnc | VM-023 | Finance | No | R-04 |
| vendors.BankAccount | RoutingNoEnc | VM-023 | Finance | No | R-04 |
| vendors.BankAccount | AbaNoEnc | VM-023 | Finance | No | R-04 |
| vendors.BankAccount | SortCodeEnc | VM-023 | Finance | No | R-04 |
| vendors.BankAccount | ReasonEnc |  | Finance | No | R-04 |
| vendors.VendorSkill | OtherTextEnc | VM-018 | Profile | No | R-01 |
| vendors.StaffNote | NoteEnc | VM-022 | Communication | No | R-06 |
| vendors.RegistrationDraft | DraftEnc |  | Profile | No | R-01 |
| vendors.RegistrationDraft | TaxEnc |  | Identity documents | No | R-03 |
| vendors.Invitation | NameEnc | VM-030, VM-033 | Profile | No | R-01 |
| vendors.Invitation | EmailEnc | VM-030, VM-033 | Profile | Exact, by fingerprint | R-01 |
| onboarding.StateChange | ReasonEnc | VM-027, VM-034 | Communication | No | R-06 |
| onboarding.Assessment | RemarksEnc | VM-036 | Communication | No | R-06 |
| onboarding.Contract | SignerIpEnc |  | Contracts | No | R-05 |
| onboarding.CommercialTerm | RateEnc | VM-026 | Contracts | No | R-05 |
| onboarding.CommercialTerm | BudgetHoursEnc | VM-026 | Contracts | No | R-05 |
| onboarding.CommercialTerm | PaymentTermEnc | VM-026 | Contracts | No | R-05 |
| catalog.CustomerContact | NameEnc |  | Profile | No | R-01 |
| catalog.CustomerContact | EmailEnc |  | Profile | No | R-01 |
| work.JobStateChange | ReasonEnc |  | Communication | No | R-06 |
| work.QcCheck | RemarkEnc |  | Communication | No | R-06 |
| work.ThresholdRequest | ReasonEnc |  | Communication | No | R-06 |
| work.ThresholdRequest | RemarkEnc |  | Communication | No | R-06 |
| feedback.Message | BodyEnc |  | Communication | No | R-06 |
| performance.RatingSet | RemarkEnc |  | Communication | No | R-06 |
| performance.Contest | ReasonEnc |  | Communication | No | R-06 |
| performance.Contest | AnswerEnc |  | Communication | No | R-06 |
| billing.Invoice | RateEnc | VM-026 | Finance | No | R-04 |
| billing.InvoiceStateChange | ReasonEnc |  | Finance | No | R-04 |
| billing.Payment | ReferenceEnc |  | Finance | No | R-04 |
| assistant.Suggestion | ContentEnc |  | Communication | No | R-06 |
| integration.Client | SecretEnc |  | Communication | No | R-06 |
| integration.Client | OldSecretEnc |  | Communication | No | R-06 |
| integration.IdempotencyKey | ResponseEnc |  | Communication | No | R-06 |
| integration.CallLog | MaskedBodyEnc |  | Communication | No | R-06 |
| notifications.Email | ToEnc |  | Communication | No | R-06 |
| notifications.Email | CcEnc | VM-030 | Communication | No | R-06 |
| notifications.Email | BodyEnc |  | Communication | No | R-06 |
| support.TicketMessage | BodyEnc |  | Communication | No | R-06 |

Files are encrypted too, outside the database, each with its own key.

## 2. Every VM item and where it is kept

| VM item | Where it is kept |
|---|---|
| VM-001 | vendors.Profile.FirstNameEnc, vendors.Profile.MiddleNameEnc, vendors.Profile.LastNameEnc |
| VM-002 | identity.User.EmailEnc, identity.PendingSignUp.EmailEnc, vendors.Profile.AlternateEmailEnc |
| VM-003 | vendors.Profile.MobileEnc |
| VM-004 | vendors.Profile.AddressEnc, vendors.Profile.StateEnc, vendors.Profile.CityEnc, vendors.Profile.PinCodeEnc |
| VM-005 | vendors.Profile.BirthDateEnc |
| VM-006 | vendors.Profile.GenderEnc, vendors.Profile.GenderSelfEnc |
| VM-007 | documents.Document.Kind, vendors.Profile.PhotoDocumentId |
| VM-008 | vendors.TaxIdentity.AadhaarMaskedEnc |
| VM-009 | Aadhaar photos are not collected, because they show the full number (Stage 8A) |
| VM-010 | vendors.TaxIdentity.PanEnc |
| VM-011 | documents.Document.Kind, vendors.TaxIdentity.PanDocumentId |
| VM-012 | vendors.TaxIdentity.GstinEnc |
| VM-013 | vendors.Profile.CompanyNameEnc, vendors.Profile.WebsiteEnc |
| VM-014 | vendors.Contact.NameEnc, vendors.Contact.EmailEnc, vendors.Contact.MobileEnc |
| VM-015 | vendors.Profile.TeamsIdEnc |
| VM-016 | documents.Document.Kind |
| VM-017 | documents.Document.Kind |
| VM-018 | vendors.Vendor.ExperienceYears, vendors.Profile.EducationEnc, vendors.Profile.SummaryEnc, vendors.VendorService.ServiceCode, vendors.VendorSkill.ItemCode, vendors.VendorSkill.OtherTextEnc |
| VM-019 | vendors.Availability.FromDate, vendors.Availability.ToDate |
| VM-020 | vendors.Availability.ReasonCode |
| VM-021 | vendors.Profile.AdditionalInfoEnc |
| VM-022 | vendors.StaffNote.NoteEnc |
| VM-023 | vendors.BankAccount.HolderNameEnc, vendors.BankAccount.BankNameEnc, vendors.BankAccount.AccountNoEnc, vendors.BankAccount.IfscEnc, vendors.BankAccount.IbanEnc, vendors.BankAccount.SwiftBicEnc, vendors.BankAccount.RoutingNoEnc, vendors.BankAccount.AbaNoEnc, vendors.BankAccount.SortCodeEnc |
| VM-024 | documents.Document.Kind, onboarding.Contract.Kind, onboarding.Contract.DocumentId |
| VM-025 | documents.Document.Kind, onboarding.Contract.SignatureDocumentId |
| VM-026 | onboarding.CommercialTerm.RateEnc, onboarding.CommercialTerm.BudgetHoursEnc, onboarding.CommercialTerm.PaymentTermEnc, billing.Invoice.RateEnc |
| VM-027 | onboarding.StateChange.ReasonEnc |
| VM-028 | onboarding.StateChange.ByUserId, onboarding.StateChange.ChangedAt, audit.Entry.ActorUserId |
| VM-029 | privacy.Consent.IpEnc, identity.PendingSignUp.IpEnc, vendors.Vendor.Route, vendors.Vendor.RegisteredAt |
| VM-030 | vendors.Invitation.Route, vendors.Invitation.NameEnc, vendors.Invitation.EmailEnc, notifications.Email.CcEnc |
| VM-031 | vendors.Invitation.InviterUserId |
| VM-032 | vendors.Invitation.TokenHash |
| VM-033 | vendors.Invitation.Route, vendors.Invitation.NameEnc, vendors.Invitation.EmailEnc |
| VM-034 | onboarding.Application.State, onboarding.StateChange.ReasonEnc |
| VM-035 | documents.Document.Kind, onboarding.Assessment.SubmissionDocumentId |
| VM-036 | onboarding.Assessment.ResultCode, onboarding.Assessment.RemarksEnc, onboarding.AssessmentRating.Rating |
| VM-037 | identity.User.EmailEnc, identity.StaffProfile.NameEnc |
| VM-038 | identity.User.PasswordHash |
| VM-039 | Staff gender and birth date are not collected |
| VM-040 | Staff blood group is not collected (F-02) |
| VM-041 | identity.StaffProfile.WorkPhoneEnc, identity.StaffProfile.PhotoDocumentId |
| VM-042 | Staff address is not collected |
| VM-043 | identity.User.FailedCount, identity.User.LockedUntil, identity.User.LastSignInAt, identity.Session.IpEnc, identity.SignInAttempt.IpEnc |

Documents (photo, ID images, resume, company profile, contracts, signatures, test files) are rows in documents.Document with a Kind, and the content is in the encrypted file store.

## 3. Readable, but still about a person

These stay readable for sorting and filtering. They reach a person only through an internal ID, but GDPR still applies: status and stage, dates of events, service and skill codes, country, work type, experience years, ratings and scores, capacity and availability dates with a reason code, questionnaire answers, invoice currency and units, assignment history, and consent facts.

Availability reason is a fixed list without free text, so that health details are not recorded (F-08). Invoice totals, line rates and line amounts are encrypted. Units are readable. Lists sort by amount in the application (P-04).

## 4. Hashed, not encrypted

Passwords, recovery codes, email codes, session tokens, invitation tokens and tracking tokens. Fingerprints are keyed hashes and count as personal data; they are deleted with the person.

## 5. Not kept

Full Aadhaar number, staff blood group, staff gender, birth date and home address, security questions, raw identity images after 30 days from KYC.
