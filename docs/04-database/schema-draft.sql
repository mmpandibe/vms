-- DRAFT FOR REVIEW ONLY. NOT RUN. Generated from the same model as table-catalog.md.
-- Part 1 is for the data database, part 2 for the keys database. It selects no database on purpose.

-- PART 1: DATA DATABASE
CREATE SCHEMA [privacy];
GO
CREATE SCHEMA [identity];
GO
CREATE SCHEMA [documents];
GO
CREATE SCHEMA [vendors];
GO
CREATE SCHEMA [onboarding];
GO
CREATE SCHEMA [catalog];
GO
CREATE SCHEMA [work];
GO
CREATE SCHEMA [feedback];
GO
CREATE SCHEMA [performance];
GO
CREATE SCHEMA [billing];
GO
CREATE SCHEMA [assistant];
GO
CREATE SCHEMA [integration];
GO
CREATE SCHEMA [notifications];
GO
CREATE SCHEMA [support];
GO
CREATE SCHEMA [audit];
GO
CREATE SCHEMA [shared];
GO
CREATE TABLE [privacy].[Subject] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectType] varchar(60) NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [ErasedAt] datetime2(3) NULL,
    CONSTRAINT [PK_privacy_Subject] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [privacy].[PolicyVersion] (
    [Id] uniqueidentifier NOT NULL,
    [Kind] varchar(60) NOT NULL,
    [VersionNo] varchar(60) NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [BodyDocumentId] uniqueidentifier NULL,
    [Summary] nvarchar(max) NOT NULL,
    [BodyText] nvarchar(max) NOT NULL,
    [PublishedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_privacy_PolicyVersion] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [privacy].[Consent] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [PolicyVersionId] uniqueidentifier NOT NULL,
    [Purpose] varchar(60) NOT NULL,
    [IsGiven] bit NOT NULL,
    [GivenAt] datetime2(3) NOT NULL,
    [WithdrawnAt] datetime2(3) NULL,
    [IpEnc] varbinary(1000) NULL,
    CONSTRAINT [PK_privacy_Consent] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_privacy_Consent_PolicyVersionId] FOREIGN KEY ([PolicyVersionId]) REFERENCES [privacy].[PolicyVersion] ([Id])
);
GO
CREATE INDEX [IX_privacy_Consent_SubjectId] ON [privacy].[Consent] ([SubjectId]);
CREATE INDEX [IX_privacy_Consent_PolicyVersionId] ON [privacy].[Consent] ([PolicyVersionId]);
CREATE TABLE [privacy].[DataRequest] (
    [Id] uniqueidentifier NOT NULL,
    [RecordKey] varchar(20) NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [RequestType] varchar(60) NOT NULL,
    [State] varchar(60) NOT NULL,
    [ReceivedAt] datetime2(3) NOT NULL,
    [DueAt] datetime2(3) NOT NULL,
    [IdentityVerifiedAt] datetime2(3) NULL,
    [DetailsEnc] varbinary(max) NULL,
    [AnswerEnc] varbinary(max) NULL,
    [TrackingTokenHash] binary(32) NOT NULL,
    [ApprovedByUserId] uniqueidentifier NULL,
    [VerifiedByUserId] uniqueidentifier NULL,
    [ClosedAt] datetime2(3) NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_privacy_DataRequest] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE UNIQUE INDEX [UX_privacy_DataRequest_RecordKey] ON [privacy].[DataRequest] ([RecordKey]);
CREATE INDEX [IX_privacy_DataRequest_SubjectId] ON [privacy].[DataRequest] ([SubjectId]);
CREATE INDEX [IX_privacy_DataRequest_UserId] ON [privacy].[DataRequest] ([UserId]);
CREATE INDEX [IX_privacy_DataRequest_State] ON [privacy].[DataRequest] ([State]);
CREATE TABLE [privacy].[DataRequestStep] (
    [Id] uniqueidentifier NOT NULL,
    [DataRequestId] uniqueidentifier NOT NULL,
    [StepCode] varchar(60) NOT NULL,
    [State] varchar(60) NOT NULL,
    [DoneAt] datetime2(3) NULL,
    [ByUserId] uniqueidentifier NULL,
    [ResultCode] varchar(60) NULL,
    CONSTRAINT [PK_privacy_DataRequestStep] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_privacy_DataRequestStep_DataRequestId] FOREIGN KEY ([DataRequestId]) REFERENCES [privacy].[DataRequest] ([Id])
);
GO
CREATE INDEX [IX_privacy_DataRequestStep_DataRequestId] ON [privacy].[DataRequestStep] ([DataRequestId]);
CREATE INDEX [IX_privacy_DataRequestStep_State] ON [privacy].[DataRequestStep] ([State]);
CREATE TABLE [privacy].[RetentionRule] (
    [Id] uniqueidentifier NOT NULL,
    [GroupCode] varchar(60) NOT NULL,
    [RecordType] varchar(60) NOT NULL,
    [TriggerCode] varchar(60) NOT NULL,
    [Months] int NOT NULL,
    [LegalBasis] nvarchar(200) NOT NULL,
    [ApprovedAt] datetime2(3) NULL,
    [ApprovedByUserId] uniqueidentifier NULL,
    [ChangedByUserId] uniqueidentifier NULL,
    [EffectiveFrom] datetime2(3) NOT NULL,
    CONSTRAINT [PK_privacy_RetentionRule] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [privacy].[LegalHold] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [GroupCode] varchar(60) NOT NULL,
    [ReasonCode] varchar(60) NOT NULL,
    [HoldUntil] date NOT NULL,
    [SetByUserId] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_privacy_LegalHold] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE INDEX [IX_privacy_LegalHold_SubjectId] ON [privacy].[LegalHold] ([SubjectId]);
CREATE TABLE [privacy].[BreachRecord] (
    [Id] uniqueidentifier NOT NULL,
    [RecordKey] varchar(20) NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [DetectedAt] datetime2(3) NOT NULL,
    [Severity] varchar(60) NOT NULL,
    [State] varchar(60) NOT NULL,
    [SummaryEnc] varbinary(max) NOT NULL,
    [AuthorityNotifiedAt] datetime2(3) NULL,
    [ClosedAt] datetime2(3) NULL,
    CONSTRAINT [PK_privacy_BreachRecord] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE UNIQUE INDEX [UX_privacy_BreachRecord_RecordKey] ON [privacy].[BreachRecord] ([RecordKey]);
CREATE INDEX [IX_privacy_BreachRecord_SubjectId] ON [privacy].[BreachRecord] ([SubjectId]);
CREATE INDEX [IX_privacy_BreachRecord_State] ON [privacy].[BreachRecord] ([State]);
CREATE TABLE [identity].[BusinessUnit] (
    [Id] uniqueidentifier NOT NULL,
    [Code] varchar(60) NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [HeadUserId] uniqueidentifier NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_identity_BusinessUnit] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [identity].[User] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [UserType] varchar(60) NOT NULL,
    [State] varchar(60) NOT NULL,
    [EmailEnc] varbinary(1000) NOT NULL,
    [EmailFp] binary(32) NOT NULL,
    [SignUpDetailsEnc] varbinary(1000) NULL,
    [PasswordHash] varchar(500) NOT NULL,
    [SecurityStamp] varchar(60) NOT NULL,
    [IsMfaRequired] bit NOT NULL,
    [FailedCount] int NOT NULL,
    [LockedUntil] datetime2(3) NULL,
    [LastSignInAt] datetime2(3) NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_identity_User] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE INDEX [IX_identity_User_SubjectId] ON [identity].[User] ([SubjectId]);
CREATE UNIQUE INDEX [UX_identity_User_EmailFp] ON [identity].[User] ([EmailFp]);
CREATE INDEX [IX_identity_User_State] ON [identity].[User] ([State]);
CREATE TABLE [identity].[StaffProfile] (
    [UserId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [NameEnc] varbinary(1000) NOT NULL,
    [WorkPhoneEnc] varbinary(1000) NULL,
    [PhotoDocumentId] uniqueidentifier NULL,
    [DepartmentCode] varchar(60) NULL,
    [BusinessUnitId] uniqueidentifier NULL,
    CONSTRAINT [PK_identity_StaffProfile] PRIMARY KEY CLUSTERED ([UserId]),
    CONSTRAINT [FK_identity_StaffProfile_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[User] ([Id]),
    CONSTRAINT [FK_identity_StaffProfile_BusinessUnitId] FOREIGN KEY ([BusinessUnitId]) REFERENCES [identity].[BusinessUnit] ([Id])
);
GO
CREATE INDEX [IX_identity_StaffProfile_SubjectId] ON [identity].[StaffProfile] ([SubjectId]);
CREATE INDEX [IX_identity_StaffProfile_BusinessUnitId] ON [identity].[StaffProfile] ([BusinessUnitId]);
CREATE TABLE [identity].[Role] (
    [RoleCode] varchar(60) NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [IsMfaRequired] bit NOT NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_identity_Role] PRIMARY KEY CLUSTERED ([RoleCode])
);
GO
CREATE TABLE [identity].[UserRole] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [RoleCode] varchar(60) NOT NULL,
    [BusinessUnitId] uniqueidentifier NULL,
    [GrantedByUserId] uniqueidentifier NOT NULL,
    [ApprovedByUserId] uniqueidentifier NOT NULL,
    [GrantedAt] datetime2(3) NOT NULL,
    [EndedAt] datetime2(3) NULL,
    CONSTRAINT [PK_identity_UserRole] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_identity_UserRole_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[User] ([Id]),
    CONSTRAINT [FK_identity_UserRole_RoleCode] FOREIGN KEY ([RoleCode]) REFERENCES [identity].[Role] ([RoleCode]),
    CONSTRAINT [FK_identity_UserRole_BusinessUnitId] FOREIGN KEY ([BusinessUnitId]) REFERENCES [identity].[BusinessUnit] ([Id])
);
GO
CREATE INDEX [IX_identity_UserRole_UserId] ON [identity].[UserRole] ([UserId]);
CREATE INDEX [IX_identity_UserRole_RoleCode] ON [identity].[UserRole] ([RoleCode]);
CREATE INDEX [IX_identity_UserRole_BusinessUnitId] ON [identity].[UserRole] ([BusinessUnitId]);
CREATE TABLE [identity].[RoleRequest] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [RoleCode] varchar(60) NOT NULL,
    [BusinessUnitId] uniqueidentifier NULL,
    [RequestedByUserId] uniqueidentifier NOT NULL,
    [RequestedAt] datetime2(3) NOT NULL,
    [State] varchar(60) NOT NULL,
    [DecidedByUserId] uniqueidentifier NULL,
    [DecidedAt] datetime2(3) NULL,
    CONSTRAINT [PK_identity_RoleRequest] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_identity_RoleRequest_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[User] ([Id]),
    CONSTRAINT [FK_identity_RoleRequest_RoleCode] FOREIGN KEY ([RoleCode]) REFERENCES [identity].[Role] ([RoleCode]),
    CONSTRAINT [FK_identity_RoleRequest_BusinessUnitId] FOREIGN KEY ([BusinessUnitId]) REFERENCES [identity].[BusinessUnit] ([Id])
);
GO
CREATE INDEX [IX_identity_RoleRequest_UserId] ON [identity].[RoleRequest] ([UserId]);
CREATE INDEX [IX_identity_RoleRequest_RoleCode] ON [identity].[RoleRequest] ([RoleCode]);
CREATE INDEX [IX_identity_RoleRequest_BusinessUnitId] ON [identity].[RoleRequest] ([BusinessUnitId]);
CREATE INDEX [IX_identity_RoleRequest_State] ON [identity].[RoleRequest] ([State]);
CREATE TABLE [identity].[PermissionRule] (
    [Id] uniqueidentifier NOT NULL,
    [RuleKind] varchar(60) NOT NULL,
    [ItemCode] varchar(60) NOT NULL,
    [RoleCode] varchar(60) NOT NULL,
    [AccessCode] varchar(60) NOT NULL,
    [ScopeCode] varchar(60) NULL,
    [VersionNo] int NOT NULL,
    [ApprovedByUserId] uniqueidentifier NULL,
    [EffectiveFrom] datetime2(3) NOT NULL,
    [EffectiveTo] datetime2(3) NULL,
    CONSTRAINT [PK_identity_PermissionRule] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_identity_PermissionRule_RoleCode] FOREIGN KEY ([RoleCode]) REFERENCES [identity].[Role] ([RoleCode])
);
GO
CREATE INDEX [IX_identity_PermissionRule_RoleCode] ON [identity].[PermissionRule] ([RoleCode]);
CREATE TABLE [identity].[MfaMethod] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [Kind] varchar(60) NOT NULL,
    [SecretEnc] varbinary(1000) NULL,
    [CredentialIdHash] binary(32) NULL,
    [PublicKey] varbinary(1024) NULL,
    [LastStep] bigint NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [LastUsedAt] datetime2(3) NULL,
    CONSTRAINT [PK_identity_MfaMethod] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_identity_MfaMethod_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[User] ([Id])
);
GO
CREATE INDEX [IX_identity_MfaMethod_UserId] ON [identity].[MfaMethod] ([UserId]);
CREATE INDEX [IX_identity_MfaMethod_SubjectId] ON [identity].[MfaMethod] ([SubjectId]);
CREATE TABLE [identity].[RecoveryCode] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [CodeHash] binary(32) NOT NULL,
    [UsedAt] datetime2(3) NULL,
    CONSTRAINT [PK_identity_RecoveryCode] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_identity_RecoveryCode_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[User] ([Id])
);
GO
CREATE INDEX [IX_identity_RecoveryCode_UserId] ON [identity].[RecoveryCode] ([UserId]);
CREATE TABLE [identity].[Session] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [TokenHash] binary(32) NOT NULL,
    [StageCode] varchar(60) NOT NULL,
    [StrongAt] datetime2(3) NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [LastSeenAt] datetime2(3) NOT NULL,
    [EndsAt] datetime2(3) NOT NULL,
    [EndReason] varchar(60) NULL,
    [IpEnc] varbinary(1000) NULL,
    CONSTRAINT [PK_identity_Session] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_identity_Session_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[User] ([Id])
);
GO
CREATE INDEX [IX_identity_Session_UserId] ON [identity].[Session] ([UserId]);
CREATE INDEX [IX_identity_Session_SubjectId] ON [identity].[Session] ([SubjectId]);
CREATE TABLE [identity].[SignInAttempt] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NULL,
    [EmailFp] binary(32) NULL,
    [AttemptAt] datetime2(3) NOT NULL,
    [ResultCode] varchar(60) NOT NULL,
    [IpEnc] varbinary(1000) NULL,
    CONSTRAINT [PK_identity_SignInAttempt] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_identity_SignInAttempt_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[User] ([Id])
);
GO
CREATE INDEX [IX_identity_SignInAttempt_SubjectId] ON [identity].[SignInAttempt] ([SubjectId]);
CREATE INDEX [IX_identity_SignInAttempt_UserId] ON [identity].[SignInAttempt] ([UserId]);
CREATE INDEX [IX_identity_SignInAttempt_EmailFp] ON [identity].[SignInAttempt] ([EmailFp]);
CREATE TABLE [identity].[EmailCode] (
    [Id] uniqueidentifier NOT NULL,
    [EmailFp] binary(32) NOT NULL,
    [UserId] uniqueidentifier NULL,
    [CodeHash] binary(32) NOT NULL,
    [Purpose] varchar(60) NOT NULL,
    [ExpiresAt] datetime2(3) NOT NULL,
    [Attempts] int NOT NULL,
    [UsedAt] datetime2(3) NULL,
    CONSTRAINT [PK_identity_EmailCode] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_identity_EmailCode_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[User] ([Id])
);
GO
CREATE INDEX [IX_identity_EmailCode_EmailFp] ON [identity].[EmailCode] ([EmailFp]);
CREATE INDEX [IX_identity_EmailCode_UserId] ON [identity].[EmailCode] ([UserId]);
CREATE TABLE [identity].[PendingSignUp] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [EmailEnc] varbinary(1000) NOT NULL,
    [EmailFp] binary(32) NOT NULL,
    [PasswordHash] varchar(500) NOT NULL,
    [DetailsEnc] varbinary(1000) NOT NULL,
    [IpEnc] varbinary(1000) NULL,
    [CodeHash] binary(32) NOT NULL,
    [Attempts] int NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [ExpiresAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_identity_PendingSignUp] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE INDEX [IX_identity_PendingSignUp_SubjectId] ON [identity].[PendingSignUp] ([SubjectId]);
CREATE INDEX [IX_identity_PendingSignUp_EmailFp] ON [identity].[PendingSignUp] ([EmailFp]);
CREATE TABLE [documents].[Document] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [OwnerRecordType] varchar(60) NOT NULL,
    [OwnerRecordId] uniqueidentifier NOT NULL,
    [Kind] varchar(60) NOT NULL,
    [GroupCode] varchar(60) NOT NULL,
    [StorageName] uniqueidentifier NOT NULL,
    [FileNameEnc] varbinary(1000) NOT NULL,
    [ContentType] varchar(60) NOT NULL,
    [SizeBytes] bigint NOT NULL,
    [ContentMac] binary(32) NOT NULL,
    [ScanState] varchar(60) NOT NULL,
    [ScannedAt] datetime2(3) NULL,
    [FileKeyId] uniqueidentifier NOT NULL,
    [UploadedByUserId] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_documents_Document] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE INDEX [IX_documents_Document_SubjectId] ON [documents].[Document] ([SubjectId]);
CREATE INDEX [IX_documents_Document_OwnerRecordId] ON [documents].[Document] ([OwnerRecordId]);
CREATE TABLE [documents].[UploadSession] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [Kind] varchar(60) NOT NULL,
    [ReceivedBytes] bigint NOT NULL,
    [ExpiresAt] datetime2(3) NOT NULL,
    [State] varchar(60) NOT NULL,
    CONSTRAINT [PK_documents_UploadSession] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE INDEX [IX_documents_UploadSession_SubjectId] ON [documents].[UploadSession] ([SubjectId]);
CREATE INDEX [IX_documents_UploadSession_UserId] ON [documents].[UploadSession] ([UserId]);
CREATE INDEX [IX_documents_UploadSession_State] ON [documents].[UploadSession] ([State]);
CREATE TABLE [vendors].[Vendor] (
    [Id] uniqueidentifier NOT NULL,
    [RecordKey] varchar(20) NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NULL,
    [VendorKind] varchar(60) NOT NULL,
    [CountryCode] char(2) NOT NULL,
    [Route] varchar(60) NOT NULL,
    [State] varchar(60) NOT NULL,
    [WorkTypeCode] varchar(60) NULL,
    [ExperienceYears] decimal(18,4) NULL,
    [IsAdultConfirmed] bit NOT NULL,
    [RegisteredAt] datetime2(3) NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_vendors_Vendor] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE UNIQUE INDEX [UX_vendors_Vendor_RecordKey] ON [vendors].[Vendor] ([RecordKey]);
CREATE INDEX [IX_vendors_Vendor_SubjectId] ON [vendors].[Vendor] ([SubjectId]);
CREATE INDEX [IX_vendors_Vendor_UserId] ON [vendors].[Vendor] ([UserId]);
CREATE INDEX [IX_vendors_Vendor_State] ON [vendors].[Vendor] ([State]);
CREATE TABLE [vendors].[Profile] (
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [FirstNameEnc] varbinary(1000) NULL,
    [MiddleNameEnc] varbinary(1000) NULL,
    [LastNameEnc] varbinary(1000) NULL,
    [CompanyNameEnc] varbinary(1000) NULL,
    [WebsiteEnc] varbinary(1000) NULL,
    [AlternateEmailEnc] varbinary(1000) NULL,
    [MobileEnc] varbinary(1000) NULL,
    [MobileFp] binary(32) NULL,
    [AddressEnc] varbinary(max) NULL,
    [StateEnc] varbinary(1000) NULL,
    [CityEnc] varbinary(1000) NULL,
    [PinCodeEnc] varbinary(1000) NULL,
    [BirthDateEnc] varbinary(1000) NULL,
    [GenderEnc] varbinary(1000) NULL,
    [GenderSelfEnc] varbinary(1000) NULL,
    [PhotoDocumentId] uniqueidentifier NULL,
    [TeamsIdEnc] varbinary(1000) NULL,
    [EducationEnc] varbinary(max) NULL,
    [SummaryEnc] varbinary(max) NULL,
    [AdditionalInfoEnc] varbinary(max) NULL,
    [UpdatedAt] datetime2(3) NOT NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_vendors_Profile] PRIMARY KEY CLUSTERED ([VendorId]),
    CONSTRAINT [FK_vendors_Profile_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [vendors].[Vendor] ([Id])
);
GO
CREATE INDEX [IX_vendors_Profile_SubjectId] ON [vendors].[Profile] ([SubjectId]);
CREATE INDEX [IX_vendors_Profile_MobileFp] ON [vendors].[Profile] ([MobileFp]);
CREATE TABLE [vendors].[Contact] (
    [Id] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [PositionCode] varchar(60) NOT NULL,
    [NameEnc] varbinary(1000) NOT NULL,
    [EmailEnc] varbinary(1000) NOT NULL,
    [EmailFp] binary(32) NOT NULL,
    [MobileEnc] varbinary(1000) NOT NULL,
    CONSTRAINT [PK_vendors_Contact] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_vendors_Contact_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [vendors].[Vendor] ([Id])
);
GO
CREATE INDEX [IX_vendors_Contact_VendorId] ON [vendors].[Contact] ([VendorId]);
CREATE INDEX [IX_vendors_Contact_SubjectId] ON [vendors].[Contact] ([SubjectId]);
CREATE INDEX [IX_vendors_Contact_EmailFp] ON [vendors].[Contact] ([EmailFp]);
CREATE TABLE [vendors].[TaxIdentity] (
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [PanEnc] varbinary(1000) NULL,
    [PanFp] binary(32) NULL,
    [PanTypeCode] varchar(60) NULL,
    [PanDocumentId] uniqueidentifier NULL,
    [AadhaarMaskedEnc] varbinary(1000) NULL,
    [GstinEnc] varbinary(1000) NULL,
    [VerifiedByUserId] uniqueidentifier NULL,
    [VerifiedAt] datetime2(3) NULL,
    CONSTRAINT [PK_vendors_TaxIdentity] PRIMARY KEY CLUSTERED ([VendorId]),
    CONSTRAINT [FK_vendors_TaxIdentity_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [vendors].[Vendor] ([Id])
);
GO
CREATE INDEX [IX_vendors_TaxIdentity_SubjectId] ON [vendors].[TaxIdentity] ([SubjectId]);
CREATE UNIQUE INDEX [UX_vendors_TaxIdentity_PanFp] ON [vendors].[TaxIdentity] ([PanFp]) WHERE [PanFp] IS NOT NULL;
CREATE TABLE [vendors].[BankAccount] (
    [Id] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [HolderNameEnc] varbinary(1000) NOT NULL,
    [BankNameEnc] varbinary(1000) NULL,
    [AccountNoEnc] varbinary(1000) NULL,
    [IfscEnc] varbinary(1000) NULL,
    [IbanEnc] varbinary(1000) NULL,
    [SwiftBicEnc] varbinary(1000) NULL,
    [RoutingNoEnc] varbinary(1000) NULL,
    [AbaNoEnc] varbinary(1000) NULL,
    [SortCodeEnc] varbinary(1000) NULL,
    [CurrencyCode] varchar(60) NOT NULL,
    [State] varchar(60) NOT NULL,
    [RequestedByUserId] uniqueidentifier NOT NULL,
    [RequestedAt] datetime2(3) NOT NULL,
    [DecidedAt] datetime2(3) NULL,
    [ReasonEnc] varbinary(max) NULL,
    [ApprovedByUserId] uniqueidentifier NULL,
    [EffectiveFrom] datetime2(3) NULL,
    [EffectiveTo] datetime2(3) NULL,
    CONSTRAINT [PK_vendors_BankAccount] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_vendors_BankAccount_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [vendors].[Vendor] ([Id])
);
GO
CREATE INDEX [IX_vendors_BankAccount_VendorId] ON [vendors].[BankAccount] ([VendorId]);
CREATE INDEX [IX_vendors_BankAccount_SubjectId] ON [vendors].[BankAccount] ([SubjectId]);
CREATE INDEX [IX_vendors_BankAccount_State] ON [vendors].[BankAccount] ([State]);
CREATE TABLE [vendors].[VendorService] (
    [Id] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [State] varchar(60) NOT NULL,
    CONSTRAINT [PK_vendors_VendorService] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_vendors_VendorService_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [vendors].[Vendor] ([Id])
);
GO
CREATE INDEX [IX_vendors_VendorService_VendorId] ON [vendors].[VendorService] ([VendorId]);
CREATE INDEX [IX_vendors_VendorService_State] ON [vendors].[VendorService] ([State]);
CREATE TABLE [vendors].[VendorSkill] (
    [Id] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [ListCode] varchar(60) NOT NULL,
    [ItemCode] varchar(60) NOT NULL,
    [OtherTextEnc] varbinary(1000) NULL,
    CONSTRAINT [PK_vendors_VendorSkill] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_vendors_VendorSkill_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [vendors].[Vendor] ([Id])
);
GO
CREATE INDEX [IX_vendors_VendorSkill_VendorId] ON [vendors].[VendorSkill] ([VendorId]);
CREATE INDEX [IX_vendors_VendorSkill_SubjectId] ON [vendors].[VendorSkill] ([SubjectId]);
CREATE TABLE [vendors].[Capacity] (
    [Id] uniqueidentifier NOT NULL,
    [VendorServiceId] uniqueidentifier NOT NULL,
    [UnitCode] varchar(60) NOT NULL,
    [UnitsPerDay] decimal(18,4) NOT NULL,
    [EffectiveFrom] date NOT NULL,
    [EffectiveTo] date NULL,
    CONSTRAINT [PK_vendors_Capacity] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_vendors_Capacity_VendorServiceId] FOREIGN KEY ([VendorServiceId]) REFERENCES [vendors].[VendorService] ([Id])
);
GO
CREATE INDEX [IX_vendors_Capacity_VendorServiceId] ON [vendors].[Capacity] ([VendorServiceId]);
CREATE TABLE [vendors].[Availability] (
    [Id] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [FromDate] date NOT NULL,
    [ToDate] date NOT NULL,
    [ReasonCode] varchar(60) NULL,
    CONSTRAINT [PK_vendors_Availability] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_vendors_Availability_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [vendors].[Vendor] ([Id])
);
GO
CREATE INDEX [IX_vendors_Availability_VendorId] ON [vendors].[Availability] ([VendorId]);
CREATE TABLE [vendors].[QuestionnaireAnswer] (
    [Id] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [QuestionCode] varchar(60) NOT NULL,
    [AnswerCode] varchar(60) NOT NULL,
    [AnsweredAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_vendors_QuestionnaireAnswer] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_vendors_QuestionnaireAnswer_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [vendors].[Vendor] ([Id])
);
GO
CREATE INDEX [IX_vendors_QuestionnaireAnswer_VendorId] ON [vendors].[QuestionnaireAnswer] ([VendorId]);
CREATE TABLE [vendors].[StaffNote] (
    [Id] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [NoteEnc] varbinary(max) NOT NULL,
    [AuthorUserId] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_vendors_StaffNote] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_vendors_StaffNote_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [vendors].[Vendor] ([Id])
);
GO
CREATE INDEX [IX_vendors_StaffNote_VendorId] ON [vendors].[StaffNote] ([VendorId]);
CREATE INDEX [IX_vendors_StaffNote_SubjectId] ON [vendors].[StaffNote] ([SubjectId]);
CREATE TABLE [vendors].[RegistrationDraft] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [StepCode] varchar(60) NOT NULL,
    [DraftEnc] varbinary(max) NOT NULL,
    [TaxEnc] varbinary(1000) NULL,
    [UpdatedAt] datetime2(3) NOT NULL,
    [ExpiresAt] datetime2(3) NOT NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_vendors_RegistrationDraft] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE INDEX [IX_vendors_RegistrationDraft_UserId] ON [vendors].[RegistrationDraft] ([UserId]);
CREATE INDEX [IX_vendors_RegistrationDraft_SubjectId] ON [vendors].[RegistrationDraft] ([SubjectId]);
CREATE TABLE [vendors].[Invitation] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [Route] varchar(60) NOT NULL,
    [VendorKind] varchar(60) NOT NULL,
    [NameEnc] varbinary(1000) NOT NULL,
    [EmailEnc] varbinary(1000) NOT NULL,
    [EmailFp] binary(32) NOT NULL,
    [InviterUserId] uniqueidentifier NOT NULL,
    [TokenHash] binary(32) NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [BusinessUnitId] uniqueidentifier NOT NULL,
    [IsShortForm] bit NOT NULL,
    [NeedsContract] bit NOT NULL,
    [NeedsBank] bit NOT NULL,
    [State] varchar(60) NOT NULL,
    [SentAt] datetime2(3) NOT NULL,
    [ExpiresAt] datetime2(3) NOT NULL,
    [RespondedAt] datetime2(3) NULL,
    CONSTRAINT [PK_vendors_Invitation] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE INDEX [IX_vendors_Invitation_SubjectId] ON [vendors].[Invitation] ([SubjectId]);
CREATE INDEX [IX_vendors_Invitation_EmailFp] ON [vendors].[Invitation] ([EmailFp]);
CREATE INDEX [IX_vendors_Invitation_State] ON [vendors].[Invitation] ([State]);
CREATE TABLE [onboarding].[Application] (
    [Id] uniqueidentifier NOT NULL,
    [RecordKey] varchar(20) NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [BusinessUnitId] uniqueidentifier NULL,
    [Route] varchar(60) NOT NULL,
    [State] varchar(60) NOT NULL,
    [StateSince] datetime2(3) NOT NULL,
    [PriorityCode] varchar(60) NOT NULL,
    [AssigneeUserId] uniqueidentifier NULL,
    [DueAt] datetime2(3) NULL,
    [IsShortForm] bit NOT NULL,
    [NeedsContract] bit NOT NULL,
    [NeedsBank] bit NOT NULL,
    [ReopenAllowedByUserId] uniqueidentifier NULL,
    [ReopenAllowedAt] datetime2(3) NULL,
    [RowVersion] rowversion,
    [WaitsFor] varchar(60) NULL,
    CONSTRAINT [PK_onboarding_Application] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE UNIQUE INDEX [UX_onboarding_Application_RecordKey] ON [onboarding].[Application] ([RecordKey]);
CREATE INDEX [IX_onboarding_Application_VendorId] ON [onboarding].[Application] ([VendorId]);
CREATE INDEX [IX_onboarding_Application_SubjectId] ON [onboarding].[Application] ([SubjectId]);
CREATE INDEX [IX_onboarding_Application_UserId] ON [onboarding].[Application] ([UserId]);
CREATE INDEX [IX_onboarding_Application_AssigneeUserId] ON [onboarding].[Application] ([AssigneeUserId]);
CREATE INDEX [IX_onboarding_Application_State] ON [onboarding].[Application] ([State]);
CREATE TABLE [onboarding].[ServiceUnit] (
    [ServiceCode] varchar(60) NOT NULL,
    [BusinessUnitId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_onboarding_ServiceUnit] PRIMARY KEY CLUSTERED ([ServiceCode])
);
GO
CREATE TABLE [onboarding].[StateChange] (
    [Id] uniqueidentifier NOT NULL,
    [ApplicationId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [FromState] varchar(60) NOT NULL,
    [ToState] varchar(60) NOT NULL,
    [ByUserId] uniqueidentifier NOT NULL,
    [ChangedAt] datetime2(3) NOT NULL,
    [ReasonCode] varchar(60) NULL,
    [ReasonEnc] varbinary(max) NULL,
    [AuthorizationDocumentId] uniqueidentifier NULL,
    CONSTRAINT [PK_onboarding_StateChange] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_onboarding_StateChange_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [onboarding].[Application] ([Id])
);
GO
CREATE INDEX [IX_onboarding_StateChange_ApplicationId] ON [onboarding].[StateChange] ([ApplicationId]);
CREATE INDEX [IX_onboarding_StateChange_SubjectId] ON [onboarding].[StateChange] ([SubjectId]);
CREATE TABLE [onboarding].[TestFile] (
    [Id] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [BusinessUnitId] uniqueidentifier NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [DocumentId] uniqueidentifier NOT NULL,
    [VersionNo] int NOT NULL,
    [AttemptCount] int NOT NULL,
    [ActiveFrom] datetime2(3) NOT NULL,
    [RetiredAt] datetime2(3) NULL,
    CONSTRAINT [PK_onboarding_TestFile] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [onboarding].[Assessment] (
    [Id] uniqueidentifier NOT NULL,
    [ApplicationId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [TestFileId] uniqueidentifier NOT NULL,
    [AssignedByUserId] uniqueidentifier NOT NULL,
    [AssignedAt] datetime2(3) NOT NULL,
    [DueAt] datetime2(3) NOT NULL,
    [SubmittedAt] datetime2(3) NULL,
    [SubmissionDocumentId] uniqueidentifier NULL,
    [ResultCode] varchar(60) NULL,
    [DecidedByUserId] uniqueidentifier NULL,
    [DecidedAt] datetime2(3) NULL,
    [RemarksEnc] varbinary(max) NULL,
    [CorrectionsDocumentId] uniqueidentifier NULL,
    CONSTRAINT [PK_onboarding_Assessment] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_onboarding_Assessment_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [onboarding].[Application] ([Id]),
    CONSTRAINT [FK_onboarding_Assessment_TestFileId] FOREIGN KEY ([TestFileId]) REFERENCES [onboarding].[TestFile] ([Id])
);
GO
CREATE INDEX [IX_onboarding_Assessment_ApplicationId] ON [onboarding].[Assessment] ([ApplicationId]);
CREATE INDEX [IX_onboarding_Assessment_SubjectId] ON [onboarding].[Assessment] ([SubjectId]);
CREATE INDEX [IX_onboarding_Assessment_TestFileId] ON [onboarding].[Assessment] ([TestFileId]);
CREATE TABLE [onboarding].[AssessmentRating] (
    [Id] uniqueidentifier NOT NULL,
    [AssessmentId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [ParameterCode] varchar(60) NOT NULL,
    [Rating] tinyint NOT NULL,
    CONSTRAINT [PK_onboarding_AssessmentRating] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_onboarding_AssessmentRating_AssessmentId] FOREIGN KEY ([AssessmentId]) REFERENCES [onboarding].[Assessment] ([Id]),
    CONSTRAINT [CK_onboarding_AssessmentRating_Rating] CHECK ([Rating] BETWEEN 1 AND 5)
);
GO
CREATE INDEX [IX_onboarding_AssessmentRating_AssessmentId] ON [onboarding].[AssessmentRating] ([AssessmentId]);
CREATE INDEX [IX_onboarding_AssessmentRating_SubjectId] ON [onboarding].[AssessmentRating] ([SubjectId]);
CREATE TABLE [onboarding].[Contract] (
    [Id] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [Kind] varchar(60) NOT NULL,
    [TemplateVersion] varchar(60) NOT NULL,
    [ApplicationId] uniqueidentifier NULL,
    [ProposedByUserId] uniqueidentifier NULL,
    [SentByUserId] uniqueidentifier NULL,
    [SentAt] datetime2(3) NULL,
    [DocumentId] uniqueidentifier NULL,
    [State] varchar(60) NOT NULL,
    [SignedAt] datetime2(3) NULL,
    [SignerIpEnc] varbinary(1000) NULL,
    [SignatureDocumentId] uniqueidentifier NULL,
    [ValidFrom] date NULL,
    [ValidTo] date NULL,
    CONSTRAINT [PK_onboarding_Contract] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_onboarding_Contract_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [onboarding].[Application] ([Id])
);
GO
CREATE INDEX [IX_onboarding_Contract_VendorId] ON [onboarding].[Contract] ([VendorId]);
CREATE INDEX [IX_onboarding_Contract_SubjectId] ON [onboarding].[Contract] ([SubjectId]);
CREATE INDEX [IX_onboarding_Contract_ApplicationId] ON [onboarding].[Contract] ([ApplicationId]);
CREATE INDEX [IX_onboarding_Contract_State] ON [onboarding].[Contract] ([State]);
CREATE TABLE [onboarding].[CommercialTerm] (
    [Id] uniqueidentifier NOT NULL,
    [ContractId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [UnitCode] varchar(60) NOT NULL,
    [RateEnc] varbinary(1000) NOT NULL,
    [CurrencyCode] varchar(60) NOT NULL,
    [BudgetHoursEnc] varbinary(1000) NULL,
    [PaymentTermEnc] varbinary(1000) NOT NULL,
    [ProposedByUserId] uniqueidentifier NOT NULL,
    [ProposedAt] datetime2(3) NOT NULL,
    [ApprovedByUserId] uniqueidentifier NULL,
    [EffectiveFrom] date NULL,
    [EffectiveTo] date NULL,
    [IsReplaced] bit NOT NULL,
    CONSTRAINT [PK_onboarding_CommercialTerm] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_onboarding_CommercialTerm_ContractId] FOREIGN KEY ([ContractId]) REFERENCES [onboarding].[Contract] ([Id])
);
GO
CREATE INDEX [IX_onboarding_CommercialTerm_ContractId] ON [onboarding].[CommercialTerm] ([ContractId]);
CREATE INDEX [IX_onboarding_CommercialTerm_SubjectId] ON [onboarding].[CommercialTerm] ([SubjectId]);
CREATE TABLE [catalog].[CodeItem] (
    [Id] uniqueidentifier NOT NULL,
    [ListCode] varchar(60) NOT NULL,
    [ItemCode] varchar(60) NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [SortOrder] int NOT NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_catalog_CodeItem] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [catalog].[Question] (
    [Id] uniqueidentifier NOT NULL,
    [QuestionnaireCode] varchar(60) NOT NULL,
    [AudienceCode] varchar(60) NOT NULL,
    [QuestionNo] int NOT NULL,
    [QuestionText] nvarchar(max) NOT NULL,
    [AnswerListCode] varchar(60) NOT NULL,
    [HoldsOnNo] bit NOT NULL,
    [VersionNo] int NOT NULL,
    CONSTRAINT [PK_catalog_Question] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [catalog].[MicroParameter] (
    [Id] uniqueidentifier NOT NULL,
    [ProcessCode] varchar(60) NOT NULL,
    [PlatformCode] varchar(60) NULL,
    [Name] nvarchar(200) NOT NULL,
    [SortOrder] int NOT NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_catalog_MicroParameter] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [catalog].[WorkCalendar] (
    [Id] uniqueidentifier NOT NULL,
    [Code] varchar(60) NOT NULL,
    [TimeZone] varchar(60) NOT NULL,
    [WorkingDays] varchar(60) NOT NULL,
    CONSTRAINT [PK_catalog_WorkCalendar] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [catalog].[Holiday] (
    [Id] uniqueidentifier NOT NULL,
    [HolidayDate] date NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    CONSTRAINT [PK_catalog_Holiday] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [catalog].[Customer] (
    [Id] uniqueidentifier NOT NULL,
    [BusinessUnitId] uniqueidentifier NOT NULL,
    [Code] varchar(60) NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [IsActive] bit NOT NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_catalog_Customer] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [catalog].[CustomerContact] (
    [Id] uniqueidentifier NOT NULL,
    [CustomerId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [NameEnc] varbinary(1000) NOT NULL,
    [EmailEnc] varbinary(1000) NOT NULL,
    CONSTRAINT [PK_catalog_CustomerContact] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_catalog_CustomerContact_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [catalog].[Customer] ([Id])
);
GO
CREATE INDEX [IX_catalog_CustomerContact_CustomerId] ON [catalog].[CustomerContact] ([CustomerId]);
CREATE INDEX [IX_catalog_CustomerContact_SubjectId] ON [catalog].[CustomerContact] ([SubjectId]);
CREATE TABLE [catalog].[Title] (
    [Id] uniqueidentifier NOT NULL,
    [CustomerId] uniqueidentifier NOT NULL,
    [ActivityCode] varchar(60) NOT NULL,
    [Code] varchar(60) NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [ComplexityLevel] tinyint NOT NULL,
    [PmUserId] uniqueidentifier NOT NULL,
    [AccountManagerUserId] uniqueidentifier NULL,
    [ThresholdUnitCode] varchar(60) NULL,
    [ThresholdValue] decimal(18,4) NULL,
    [IsActive] bit NOT NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_catalog_Title] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_catalog_Title_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [catalog].[Customer] ([Id]),
    CONSTRAINT [CK_catalog_Title_ComplexityLevel] CHECK ([ComplexityLevel] BETWEEN 1 AND 3)
);
GO
CREATE INDEX [IX_catalog_Title_CustomerId] ON [catalog].[Title] ([CustomerId]);
CREATE TABLE [catalog].[AllocationRule] (
    [Id] uniqueidentifier NOT NULL,
    [TitleId] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [ModeCode] varchar(60) NOT NULL,
    [PoolCode] varchar(60) NOT NULL,
    [MethodCode] varchar(60) NOT NULL,
    [QcModeCode] varchar(60) NOT NULL,
    [QcEvery] int NULL,
    [VersionNo] int NOT NULL,
    [EffectiveFrom] datetime2(3) NOT NULL,
    [EffectiveTo] datetime2(3) NULL,
    [SetByUserId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_catalog_AllocationRule] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_catalog_AllocationRule_TitleId] FOREIGN KEY ([TitleId]) REFERENCES [catalog].[Title] ([Id])
);
GO
CREATE INDEX [IX_catalog_AllocationRule_TitleId] ON [catalog].[AllocationRule] ([TitleId]);
CREATE TABLE [catalog].[RuleVendor] (
    [Id] uniqueidentifier NOT NULL,
    [AllocationRuleId] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    CONSTRAINT [PK_catalog_RuleVendor] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_catalog_RuleVendor_AllocationRuleId] FOREIGN KEY ([AllocationRuleId]) REFERENCES [catalog].[AllocationRule] ([Id])
);
GO
CREATE INDEX [IX_catalog_RuleVendor_AllocationRuleId] ON [catalog].[RuleVendor] ([AllocationRuleId]);
CREATE INDEX [IX_catalog_RuleVendor_VendorId] ON [catalog].[RuleVendor] ([VendorId]);
CREATE TABLE [catalog].[VendorCustomerScope] (
    [Id] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [CustomerId] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [AddedByUserId] uniqueidentifier NOT NULL,
    [AddedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_catalog_VendorCustomerScope] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_catalog_VendorCustomerScope_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [catalog].[Customer] ([Id])
);
GO
CREATE INDEX [IX_catalog_VendorCustomerScope_VendorId] ON [catalog].[VendorCustomerScope] ([VendorId]);
CREATE INDEX [IX_catalog_VendorCustomerScope_CustomerId] ON [catalog].[VendorCustomerScope] ([CustomerId]);
CREATE TABLE [catalog].[UploadRule] (
    [Id] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [CustomerId] uniqueidentifier NULL,
    [NamePattern] nvarchar(200) NOT NULL,
    [AllowedTypes] nvarchar(200) NOT NULL,
    [MaxBytes] bigint NOT NULL,
    CONSTRAINT [PK_catalog_UploadRule] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_catalog_UploadRule_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [catalog].[Customer] ([Id])
);
GO
CREATE INDEX [IX_catalog_UploadRule_CustomerId] ON [catalog].[UploadRule] ([CustomerId]);
CREATE TABLE [catalog].[InvoiceSetup] (
    [Id] uniqueidentifier NOT NULL,
    [TitleId] uniqueidentifier NOT NULL,
    [CycleCode] varchar(60) NOT NULL,
    [AlertDaysBefore] int NOT NULL,
    CONSTRAINT [PK_catalog_InvoiceSetup] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_catalog_InvoiceSetup_TitleId] FOREIGN KEY ([TitleId]) REFERENCES [catalog].[Title] ([Id])
);
GO
CREATE INDEX [IX_catalog_InvoiceSetup_TitleId] ON [catalog].[InvoiceSetup] ([TitleId]);
CREATE TABLE [work].[Job] (
    [Id] uniqueidentifier NOT NULL,
    [RecordKey] varchar(20) NOT NULL,
    [TitleId] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [ClientId] uniqueidentifier NULL,
    [ExternalId] varchar(60) NULL,
    [IsPartnerAllocated] bit NOT NULL,
    [ArticleCode] varchar(60) NOT NULL,
    [ComplexityLevel] tinyint NOT NULL,
    [Units] decimal(18,4) NOT NULL,
    [UnitCode] varchar(60) NOT NULL,
    [State] varchar(60) NOT NULL,
    [NeedCode] varchar(60) NULL,
    [PriorityCode] varchar(60) NOT NULL,
    [VendorId] uniqueidentifier NULL,
    [AllocationRuleId] uniqueidentifier NULL,
    [RoundNo] int NOT NULL,
    [IsQcNeeded] bit NOT NULL,
    [ThresholdState] varchar(60) NOT NULL,
    [UnitsFinal] decimal(18,4) NULL,
    [DueOn] date NOT NULL,
    [DueAt] datetime2(3) NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [CreatedByUserId] uniqueidentifier NOT NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_work_Job] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [CK_work_Job_ComplexityLevel] CHECK ([ComplexityLevel] BETWEEN 1 AND 3)
);
GO
CREATE UNIQUE INDEX [UX_work_Job_RecordKey] ON [work].[Job] ([RecordKey]);
CREATE INDEX [IX_work_Job_TitleId] ON [work].[Job] ([TitleId]);
CREATE INDEX [IX_work_Job_VendorId] ON [work].[Job] ([VendorId]);
CREATE INDEX [IX_work_Job_State] ON [work].[Job] ([State]);
CREATE TABLE [work].[JobStateChange] (
    [Id] uniqueidentifier NOT NULL,
    [JobId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [FromState] varchar(60) NOT NULL,
    [ToState] varchar(60) NOT NULL,
    [ByUserId] uniqueidentifier NOT NULL,
    [ChangedAt] datetime2(3) NOT NULL,
    [ReasonCode] varchar(60) NULL,
    [ReasonEnc] varbinary(max) NULL,
    CONSTRAINT [PK_work_JobStateChange] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_work_JobStateChange_JobId] FOREIGN KEY ([JobId]) REFERENCES [work].[Job] ([Id])
);
GO
CREATE INDEX [IX_work_JobStateChange_JobId] ON [work].[JobStateChange] ([JobId]);
CREATE INDEX [IX_work_JobStateChange_SubjectId] ON [work].[JobStateChange] ([SubjectId]);
CREATE TABLE [work].[JobAssignment] (
    [Id] uniqueidentifier NOT NULL,
    [JobId] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [ModeCode] varchar(60) NOT NULL,
    [AllocationRuleId] uniqueidentifier NULL,
    [ByUserId] uniqueidentifier NULL,
    [AssignedAt] datetime2(3) NOT NULL,
    [EndedAt] datetime2(3) NULL,
    [EndReasonCode] varchar(60) NULL,
    CONSTRAINT [PK_work_JobAssignment] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_work_JobAssignment_JobId] FOREIGN KEY ([JobId]) REFERENCES [work].[Job] ([Id])
);
GO
CREATE INDEX [IX_work_JobAssignment_JobId] ON [work].[JobAssignment] ([JobId]);
CREATE INDEX [IX_work_JobAssignment_VendorId] ON [work].[JobAssignment] ([VendorId]);
CREATE INDEX [IX_work_JobAssignment_SubjectId] ON [work].[JobAssignment] ([SubjectId]);
CREATE TABLE [work].[AllocationLog] (
    [Id] uniqueidentifier NOT NULL,
    [JobId] uniqueidentifier NOT NULL,
    [RuleVersion] int NOT NULL,
    [CandidatesJson] nvarchar(max) NOT NULL,
    [ChosenVendorId] uniqueidentifier NULL,
    [DecidedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_work_AllocationLog] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_work_AllocationLog_JobId] FOREIGN KEY ([JobId]) REFERENCES [work].[Job] ([Id])
);
GO
CREATE INDEX [IX_work_AllocationLog_JobId] ON [work].[AllocationLog] ([JobId]);
CREATE TABLE [work].[CapacityReservation] (
    [Id] uniqueidentifier NOT NULL,
    [JobAssignmentId] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [WorkDate] date NOT NULL,
    [UnitsReserved] decimal(18,4) NOT NULL,
    CONSTRAINT [PK_work_CapacityReservation] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_work_CapacityReservation_JobAssignmentId] FOREIGN KEY ([JobAssignmentId]) REFERENCES [work].[JobAssignment] ([Id])
);
GO
CREATE INDEX [IX_work_CapacityReservation_JobAssignmentId] ON [work].[CapacityReservation] ([JobAssignmentId]);
CREATE INDEX [IX_work_CapacityReservation_VendorId] ON [work].[CapacityReservation] ([VendorId]);
CREATE TABLE [work].[JobFile] (
    [Id] uniqueidentifier NOT NULL,
    [JobId] uniqueidentifier NOT NULL,
    [DocumentId] uniqueidentifier NOT NULL,
    [DirectionCode] varchar(60) NOT NULL,
    [RoundNo] int NOT NULL,
    CONSTRAINT [PK_work_JobFile] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_work_JobFile_JobId] FOREIGN KEY ([JobId]) REFERENCES [work].[Job] ([Id])
);
GO
CREATE INDEX [IX_work_JobFile_JobId] ON [work].[JobFile] ([JobId]);
CREATE TABLE [work].[Submission] (
    [Id] uniqueidentifier NOT NULL,
    [JobId] uniqueidentifier NOT NULL,
    [JobAssignmentId] uniqueidentifier NOT NULL,
    [RoundNo] int NOT NULL,
    [SubmittedAt] datetime2(3) NOT NULL,
    [UnitsActual] decimal(18,4) NOT NULL,
    [IsLate] bit NOT NULL,
    CONSTRAINT [PK_work_Submission] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_work_Submission_JobId] FOREIGN KEY ([JobId]) REFERENCES [work].[Job] ([Id]),
    CONSTRAINT [FK_work_Submission_JobAssignmentId] FOREIGN KEY ([JobAssignmentId]) REFERENCES [work].[JobAssignment] ([Id])
);
GO
CREATE INDEX [IX_work_Submission_JobId] ON [work].[Submission] ([JobId]);
CREATE INDEX [IX_work_Submission_JobAssignmentId] ON [work].[Submission] ([JobAssignmentId]);
CREATE TABLE [work].[QcCheck] (
    [Id] uniqueidentifier NOT NULL,
    [SubmissionId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [ResultCode] varchar(60) NOT NULL,
    [ByUserId] uniqueidentifier NOT NULL,
    [CheckedAt] datetime2(3) NOT NULL,
    [RemarkEnc] varbinary(max) NULL,
    CONSTRAINT [PK_work_QcCheck] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_work_QcCheck_SubmissionId] FOREIGN KEY ([SubmissionId]) REFERENCES [work].[Submission] ([Id])
);
GO
CREATE INDEX [IX_work_QcCheck_SubmissionId] ON [work].[QcCheck] ([SubmissionId]);
CREATE INDEX [IX_work_QcCheck_SubjectId] ON [work].[QcCheck] ([SubjectId]);
CREATE TABLE [work].[ThresholdRequest] (
    [Id] uniqueidentifier NOT NULL,
    [JobId] uniqueidentifier NOT NULL,
    [SubmissionId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [UnitCode] varchar(60) NOT NULL,
    [LimitValue] decimal(18,4) NOT NULL,
    [RequestedValue] decimal(18,4) NOT NULL,
    [ReasonEnc] varbinary(max) NOT NULL,
    [DecisionCode] varchar(60) NULL,
    [DecidedByUserId] uniqueidentifier NULL,
    [DecidedAt] datetime2(3) NULL,
    [RemarkEnc] varbinary(max) NULL,
    CONSTRAINT [PK_work_ThresholdRequest] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_work_ThresholdRequest_JobId] FOREIGN KEY ([JobId]) REFERENCES [work].[Job] ([Id]),
    CONSTRAINT [FK_work_ThresholdRequest_SubmissionId] FOREIGN KEY ([SubmissionId]) REFERENCES [work].[Submission] ([Id])
);
GO
CREATE INDEX [IX_work_ThresholdRequest_JobId] ON [work].[ThresholdRequest] ([JobId]);
CREATE INDEX [IX_work_ThresholdRequest_SubmissionId] ON [work].[ThresholdRequest] ([SubmissionId]);
CREATE INDEX [IX_work_ThresholdRequest_SubjectId] ON [work].[ThresholdRequest] ([SubjectId]);
CREATE TABLE [feedback].[Thread] (
    [Id] uniqueidentifier NOT NULL,
    [RecordKey] varchar(20) NOT NULL,
    [JobId] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [TypeCode] varchar(60) NOT NULL,
    [State] varchar(60) NOT NULL,
    [OpenedByUserId] uniqueidentifier NOT NULL,
    [OpenedAt] datetime2(3) NOT NULL,
    [ClosedByUserId] uniqueidentifier NULL,
    [ClosedAt] datetime2(3) NULL,
    [DueAt] datetime2(3) NULL,
    CONSTRAINT [PK_feedback_Thread] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE UNIQUE INDEX [UX_feedback_Thread_RecordKey] ON [feedback].[Thread] ([RecordKey]);
CREATE INDEX [IX_feedback_Thread_JobId] ON [feedback].[Thread] ([JobId]);
CREATE INDEX [IX_feedback_Thread_VendorId] ON [feedback].[Thread] ([VendorId]);
CREATE INDEX [IX_feedback_Thread_SubjectId] ON [feedback].[Thread] ([SubjectId]);
CREATE INDEX [IX_feedback_Thread_State] ON [feedback].[Thread] ([State]);
CREATE TABLE [feedback].[Message] (
    [Id] uniqueidentifier NOT NULL,
    [ThreadId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [ByUserId] uniqueidentifier NOT NULL,
    [IsVendor] bit NOT NULL,
    [SentAt] datetime2(3) NOT NULL,
    [BodyEnc] varbinary(max) NOT NULL,
    CONSTRAINT [PK_feedback_Message] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_feedback_Message_ThreadId] FOREIGN KEY ([ThreadId]) REFERENCES [feedback].[Thread] ([Id])
);
GO
CREATE INDEX [IX_feedback_Message_ThreadId] ON [feedback].[Message] ([ThreadId]);
CREATE INDEX [IX_feedback_Message_SubjectId] ON [feedback].[Message] ([SubjectId]);
CREATE TABLE [performance].[ScoreRule] (
    [Id] uniqueidentifier NOT NULL,
    [CustomerId] uniqueidentifier NOT NULL,
    [VersionNo] int NOT NULL,
    [PeriodDays] int NOT NULL,
    [MinFiles] int NOT NULL,
    [OwnFilesOnly] bit NOT NULL,
    [WeightTat] decimal(18,4) NOT NULL,
    [WeightPositive] decimal(18,4) NOT NULL,
    [WeightNegative] decimal(18,4) NOT NULL,
    [WeightCustomerNegative] decimal(18,4) NOT NULL,
    [EffectiveFrom] datetime2(3) NOT NULL,
    [ByUserId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_performance_ScoreRule] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [performance].[VendorScore] (
    [Id] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [ComplexityLevel] tinyint NOT NULL,
    [PeriodFrom] date NOT NULL,
    [PeriodTo] date NOT NULL,
    [Files] int NOT NULL,
    [FilesSampled] int NOT NULL,
    [AvailabilityPct] decimal(18,4) NOT NULL,
    [TatPct] decimal(18,4) NOT NULL,
    [PositivePct] decimal(18,4) NOT NULL,
    [NegativePct] decimal(18,4) NOT NULL,
    [CustomerNegativePct] decimal(18,4) NOT NULL,
    [TotalScore] decimal(18,4) NULL,
    [ScoreRuleId] uniqueidentifier NULL,
    [CalculatedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_performance_VendorScore] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [CK_performance_VendorScore_ComplexityLevel] CHECK ([ComplexityLevel] BETWEEN 1 AND 3),
    CONSTRAINT [FK_performance_VendorScore_ScoreRuleId] FOREIGN KEY ([ScoreRuleId]) REFERENCES [performance].[ScoreRule] ([Id])
);
GO
CREATE INDEX [IX_performance_VendorScore_VendorId] ON [performance].[VendorScore] ([VendorId]);
CREATE INDEX [IX_performance_VendorScore_SubjectId] ON [performance].[VendorScore] ([SubjectId]);
CREATE INDEX [IX_performance_VendorScore_ScoreRuleId] ON [performance].[VendorScore] ([ScoreRuleId]);
CREATE TABLE [performance].[RatingSet] (
    [Id] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [ProcessCode] varchar(60) NOT NULL,
    [SuggestionId] uniqueidentifier NULL,
    [ConfirmedByUserId] uniqueidentifier NOT NULL,
    [ConfirmedAt] datetime2(3) NOT NULL,
    [RemarkEnc] varbinary(max) NULL,
    [RemovedAt] datetime2(3) NULL,
    [RemovedByUserId] uniqueidentifier NULL,
    CONSTRAINT [PK_performance_RatingSet] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE INDEX [IX_performance_RatingSet_VendorId] ON [performance].[RatingSet] ([VendorId]);
CREATE INDEX [IX_performance_RatingSet_SubjectId] ON [performance].[RatingSet] ([SubjectId]);
CREATE TABLE [performance].[MicroRating] (
    [Id] uniqueidentifier NOT NULL,
    [RatingSetId] uniqueidentifier NOT NULL,
    [ParameterCode] varchar(60) NOT NULL,
    [Rating] tinyint NOT NULL,
    CONSTRAINT [PK_performance_MicroRating] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_performance_MicroRating_RatingSetId] FOREIGN KEY ([RatingSetId]) REFERENCES [performance].[RatingSet] ([Id]),
    CONSTRAINT [CK_performance_MicroRating_Rating] CHECK ([Rating] BETWEEN 1 AND 5)
);
GO
CREATE INDEX [IX_performance_MicroRating_RatingSetId] ON [performance].[MicroRating] ([RatingSetId]);
CREATE TABLE [performance].[Contest] (
    [Id] uniqueidentifier NOT NULL,
    [RecordKey] varchar(20) NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [KindCode] varchar(60) NOT NULL,
    [ComplexityLevel] tinyint NOT NULL,
    [CustomerId] uniqueidentifier NULL,
    [VendorScoreId] uniqueidentifier NULL,
    [RatingSetId] uniqueidentifier NULL,
    [State] varchar(60) NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [ReasonEnc] varbinary(max) NOT NULL,
    [DecidedByUserId] uniqueidentifier NULL,
    [DecidedAt] datetime2(3) NULL,
    [AnswerEnc] varbinary(max) NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_performance_Contest] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [CK_performance_Contest_ComplexityLevel] CHECK ([ComplexityLevel] BETWEEN 1 AND 3),
    CONSTRAINT [FK_performance_Contest_VendorScoreId] FOREIGN KEY ([VendorScoreId]) REFERENCES [performance].[VendorScore] ([Id]),
    CONSTRAINT [FK_performance_Contest_RatingSetId] FOREIGN KEY ([RatingSetId]) REFERENCES [performance].[RatingSet] ([Id])
);
GO
CREATE UNIQUE INDEX [UX_performance_Contest_RecordKey] ON [performance].[Contest] ([RecordKey]);
CREATE INDEX [IX_performance_Contest_VendorId] ON [performance].[Contest] ([VendorId]);
CREATE INDEX [IX_performance_Contest_SubjectId] ON [performance].[Contest] ([SubjectId]);
CREATE INDEX [IX_performance_Contest_VendorScoreId] ON [performance].[Contest] ([VendorScoreId]);
CREATE INDEX [IX_performance_Contest_RatingSetId] ON [performance].[Contest] ([RatingSetId]);
CREATE INDEX [IX_performance_Contest_State] ON [performance].[Contest] ([State]);
CREATE TABLE [performance].[LeftOutFile] (
    [Id] uniqueidentifier NOT NULL,
    [JobId] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [ContestId] uniqueidentifier NOT NULL,
    [ByUserId] uniqueidentifier NOT NULL,
    [LeftOutAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_performance_LeftOutFile] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_performance_LeftOutFile_ContestId] FOREIGN KEY ([ContestId]) REFERENCES [performance].[Contest] ([Id])
);
GO
CREATE INDEX [IX_performance_LeftOutFile_JobId] ON [performance].[LeftOutFile] ([JobId]);
CREATE INDEX [IX_performance_LeftOutFile_VendorId] ON [performance].[LeftOutFile] ([VendorId]);
CREATE INDEX [IX_performance_LeftOutFile_ContestId] ON [performance].[LeftOutFile] ([ContestId]);
CREATE TABLE [billing].[Invoice] (
    [Id] uniqueidentifier NOT NULL,
    [RecordKey] varchar(20) NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [CustomerId] uniqueidentifier NOT NULL,
    [BusinessUnitId] uniqueidentifier NOT NULL,
    [PmUserId] uniqueidentifier NOT NULL,
    [ServiceCode] varchar(60) NOT NULL,
    [UnitCode] varchar(60) NOT NULL,
    [PeriodFrom] date NOT NULL,
    [PeriodTo] date NOT NULL,
    [AlertDays] int NOT NULL,
    [RateSource] varchar(60) NULL,
    [CurrencyCode] varchar(60) NULL,
    [PaymentTermCode] varchar(60) NULL,
    [RateEnc] varbinary(1000) NULL,
    [State] varchar(60) NOT NULL,
    [StateSince] datetime2(3) NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [DueAt] datetime2(3) NULL,
    [ApprovedByUserId] uniqueidentifier NULL,
    [ApprovedAt] datetime2(3) NULL,
    [PayBy] date NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_billing_Invoice] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE UNIQUE INDEX [UX_billing_Invoice_RecordKey] ON [billing].[Invoice] ([RecordKey]);
CREATE INDEX [IX_billing_Invoice_VendorId] ON [billing].[Invoice] ([VendorId]);
CREATE INDEX [IX_billing_Invoice_SubjectId] ON [billing].[Invoice] ([SubjectId]);
CREATE INDEX [IX_billing_Invoice_State] ON [billing].[Invoice] ([State]);
CREATE TABLE [billing].[InvoiceLine] (
    [Id] uniqueidentifier NOT NULL,
    [InvoiceId] uniqueidentifier NOT NULL,
    [JobId] uniqueidentifier NOT NULL,
    [AgreedUnits] decimal(18,4) NOT NULL,
    [SentUnits] decimal(18,4) NOT NULL,
    [Units] decimal(18,4) NOT NULL,
    CONSTRAINT [PK_billing_InvoiceLine] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_billing_InvoiceLine_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [billing].[Invoice] ([Id])
);
GO
CREATE INDEX [IX_billing_InvoiceLine_InvoiceId] ON [billing].[InvoiceLine] ([InvoiceId]);
CREATE INDEX [IX_billing_InvoiceLine_JobId] ON [billing].[InvoiceLine] ([JobId]);
CREATE TABLE [billing].[InvoiceStateChange] (
    [Id] uniqueidentifier NOT NULL,
    [InvoiceId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [FromState] varchar(60) NOT NULL,
    [ToState] varchar(60) NOT NULL,
    [ActionCode] varchar(60) NOT NULL,
    [ByUserId] uniqueidentifier NOT NULL,
    [ChangedAt] datetime2(3) NOT NULL,
    [ReasonEnc] varbinary(max) NULL,
    CONSTRAINT [PK_billing_InvoiceStateChange] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_billing_InvoiceStateChange_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [billing].[Invoice] ([Id])
);
GO
CREATE INDEX [IX_billing_InvoiceStateChange_InvoiceId] ON [billing].[InvoiceStateChange] ([InvoiceId]);
CREATE INDEX [IX_billing_InvoiceStateChange_SubjectId] ON [billing].[InvoiceStateChange] ([SubjectId]);
CREATE TABLE [billing].[Payment] (
    [Id] uniqueidentifier NOT NULL,
    [InvoiceId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [PaidOn] date NOT NULL,
    [MarkedByUserId] uniqueidentifier NOT NULL,
    [MarkedAt] datetime2(3) NOT NULL,
    [ReferenceEnc] varbinary(1000) NULL,
    CONSTRAINT [PK_billing_Payment] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_billing_Payment_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [billing].[Invoice] ([Id])
);
GO
CREATE INDEX [IX_billing_Payment_InvoiceId] ON [billing].[Payment] ([InvoiceId]);
CREATE INDEX [IX_billing_Payment_SubjectId] ON [billing].[Payment] ([SubjectId]);
CREATE TABLE [assistant].[ProviderGate] (
    [Id] uniqueidentifier NOT NULL,
    [PurposeCode] varchar(60) NOT NULL,
    [ProviderCode] varchar(60) NOT NULL,
    [ChecklistJson] nvarchar(max) NOT NULL,
    [ApprovedByUserId] uniqueidentifier NULL,
    [ApprovedAt] datetime2(3) NULL,
    [IsEnabled] bit NOT NULL,
    CONSTRAINT [PK_assistant_ProviderGate] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [assistant].[AgentRun] (
    [Id] uniqueidentifier NOT NULL,
    [PurposeCode] varchar(60) NOT NULL,
    [ProviderCode] varchar(60) NOT NULL,
    [ModelVersion] varchar(60) NOT NULL,
    [PromptVersion] varchar(60) NOT NULL,
    [RecordType] varchar(60) NOT NULL,
    [RecordId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [FieldsSent] nvarchar(200) NOT NULL,
    [Removed] nvarchar(200) NOT NULL,
    [StartedAt] datetime2(3) NOT NULL,
    [EndedAt] datetime2(3) NULL,
    [State] varchar(60) NOT NULL,
    [ProblemCode] varchar(60) NULL,
    [Attempts] int NOT NULL,
    [Cost] decimal(18,4) NULL,
    CONSTRAINT [PK_assistant_AgentRun] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE INDEX [IX_assistant_AgentRun_RecordId] ON [assistant].[AgentRun] ([RecordId]);
CREATE INDEX [IX_assistant_AgentRun_SubjectId] ON [assistant].[AgentRun] ([SubjectId]);
CREATE INDEX [IX_assistant_AgentRun_State] ON [assistant].[AgentRun] ([State]);
CREATE TABLE [assistant].[Suggestion] (
    [Id] uniqueidentifier NOT NULL,
    [AgentRunId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [ContentEnc] varbinary(max) NULL,
    [State] varchar(60) NOT NULL,
    [ReviewerUserId] uniqueidentifier NULL,
    [DecidedAt] datetime2(3) NULL,
    [ChangedFields] nvarchar(200) NULL,
    [ExpiresAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_assistant_Suggestion] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_assistant_Suggestion_AgentRunId] FOREIGN KEY ([AgentRunId]) REFERENCES [assistant].[AgentRun] ([Id])
);
GO
CREATE INDEX [IX_assistant_Suggestion_AgentRunId] ON [assistant].[Suggestion] ([AgentRunId]);
CREATE INDEX [IX_assistant_Suggestion_SubjectId] ON [assistant].[Suggestion] ([SubjectId]);
CREATE INDEX [IX_assistant_Suggestion_State] ON [assistant].[Suggestion] ([State]);
CREATE TABLE [integration].[Client] (
    [Id] uniqueidentifier NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [KeyId] varchar(60) NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [SecretEnc] varbinary(1000) NOT NULL,
    [OldSecretEnc] varbinary(1000) NULL,
    [OldSecretUntil] datetime2(3) NULL,
    [AllowedOperations] nvarchar(200) NOT NULL,
    [UnknownServiceCode] varchar(60) NOT NULL,
    [RatePerMinute] int NOT NULL,
    [EventUrl] nvarchar(200) NULL,
    [State] varchar(60) NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_integration_Client] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE INDEX [IX_integration_Client_SubjectId] ON [integration].[Client] ([SubjectId]);
CREATE INDEX [IX_integration_Client_State] ON [integration].[Client] ([State]);
CREATE TABLE [integration].[ClientCustomer] (
    [Id] uniqueidentifier NOT NULL,
    [ClientId] uniqueidentifier NOT NULL,
    [CustomerId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_integration_ClientCustomer] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_integration_ClientCustomer_ClientId] FOREIGN KEY ([ClientId]) REFERENCES [integration].[Client] ([Id])
);
GO
CREATE INDEX [IX_integration_ClientCustomer_ClientId] ON [integration].[ClientCustomer] ([ClientId]);
CREATE TABLE [integration].[PartnerVendor] (
    [Id] uniqueidentifier NOT NULL,
    [ClientId] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [PartnerCode] varchar(60) NOT NULL,
    CONSTRAINT [PK_integration_PartnerVendor] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_integration_PartnerVendor_ClientId] FOREIGN KEY ([ClientId]) REFERENCES [integration].[Client] ([Id])
);
GO
CREATE INDEX [IX_integration_PartnerVendor_ClientId] ON [integration].[PartnerVendor] ([ClientId]);
CREATE INDEX [IX_integration_PartnerVendor_VendorId] ON [integration].[PartnerVendor] ([VendorId]);
CREATE TABLE [integration].[IdempotencyKey] (
    [Id] uniqueidentifier NOT NULL,
    [ClientId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [KeyValue] varchar(60) NOT NULL,
    [RequestHash] binary(32) NOT NULL,
    [HttpStatus] int NULL,
    [ResponseEnc] varbinary(max) NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [ExpiresAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_integration_IdempotencyKey] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_integration_IdempotencyKey_ClientId] FOREIGN KEY ([ClientId]) REFERENCES [integration].[Client] ([Id])
);
GO
CREATE INDEX [IX_integration_IdempotencyKey_ClientId] ON [integration].[IdempotencyKey] ([ClientId]);
CREATE INDEX [IX_integration_IdempotencyKey_SubjectId] ON [integration].[IdempotencyKey] ([SubjectId]);
CREATE TABLE [integration].[UsedSignature] (
    [Id] uniqueidentifier NOT NULL,
    [ClientId] uniqueidentifier NOT NULL,
    [SignatureHash] binary(32) NOT NULL,
    [ExpiresAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_integration_UsedSignature] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_integration_UsedSignature_ClientId] FOREIGN KEY ([ClientId]) REFERENCES [integration].[Client] ([Id])
);
GO
CREATE INDEX [IX_integration_UsedSignature_ClientId] ON [integration].[UsedSignature] ([ClientId]);
CREATE TABLE [integration].[CallLog] (
    [Id] uniqueidentifier NOT NULL,
    [ClientId] uniqueidentifier NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [DirectionCode] varchar(60) NOT NULL,
    [OperationCode] varchar(60) NOT NULL,
    [ExternalId] varchar(60) NULL,
    [ResultCode] varchar(60) NOT NULL,
    [HttpStatus] int NOT NULL,
    [DurationMs] int NOT NULL,
    [CorrelationId] uniqueidentifier NOT NULL,
    [MaskedBodyEnc] varbinary(max) NULL,
    [CalledAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_integration_CallLog] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_integration_CallLog_ClientId] FOREIGN KEY ([ClientId]) REFERENCES [integration].[Client] ([Id])
);
GO
CREATE INDEX [IX_integration_CallLog_ClientId] ON [integration].[CallLog] ([ClientId]);
CREATE INDEX [IX_integration_CallLog_SubjectId] ON [integration].[CallLog] ([SubjectId]);
CREATE TABLE [notifications].[Template] (
    [Id] uniqueidentifier NOT NULL,
    [TemplateCode] varchar(60) NOT NULL,
    [VersionNo] int NOT NULL,
    [SubjectText] nvarchar(200) NOT NULL,
    [BodyText] nvarchar(max) NOT NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_notifications_Template] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [notifications].[Email] (
    [Id] uniqueidentifier NOT NULL,
    [TemplateId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [ToEnc] varbinary(1000) NOT NULL,
    [CcEnc] varbinary(1000) NULL,
    [BodyEnc] varbinary(max) NOT NULL,
    [State] varchar(60) NOT NULL,
    [Attempts] int NOT NULL,
    [NextAttemptAt] datetime2(3) NULL,
    [SentAt] datetime2(3) NULL,
    CONSTRAINT [PK_notifications_Email] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_notifications_Email_TemplateId] FOREIGN KEY ([TemplateId]) REFERENCES [notifications].[Template] ([Id])
);
GO
CREATE INDEX [IX_notifications_Email_TemplateId] ON [notifications].[Email] ([TemplateId]);
CREATE INDEX [IX_notifications_Email_SubjectId] ON [notifications].[Email] ([SubjectId]);
CREATE INDEX [IX_notifications_Email_State] ON [notifications].[Email] ([State]);
CREATE TABLE [notifications].[Chaser] (
    [Id] uniqueidentifier NOT NULL,
    [RuleCode] varchar(60) NOT NULL,
    [RecordType] varchar(60) NOT NULL,
    [RecordId] uniqueidentifier NOT NULL,
    [DueAt] datetime2(3) NOT NULL,
    [LevelNo] int NOT NULL,
    [Attempts] int NOT NULL,
    [SentAt] datetime2(3) NULL,
    [CancelledAt] datetime2(3) NULL,
    CONSTRAINT [PK_notifications_Chaser] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE INDEX [IX_notifications_Chaser_RecordId] ON [notifications].[Chaser] ([RecordId]);
CREATE TABLE [support].[Ticket] (
    [Id] uniqueidentifier NOT NULL,
    [RecordKey] varchar(20) NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [CategoryCode] varchar(60) NOT NULL,
    [State] varchar(60) NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [ClosedAt] datetime2(3) NULL,
    [RowVersion] rowversion,
    CONSTRAINT [PK_support_Ticket] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE UNIQUE INDEX [UX_support_Ticket_RecordKey] ON [support].[Ticket] ([RecordKey]);
CREATE INDEX [IX_support_Ticket_SubjectId] ON [support].[Ticket] ([SubjectId]);
CREATE INDEX [IX_support_Ticket_UserId] ON [support].[Ticket] ([UserId]);
CREATE INDEX [IX_support_Ticket_State] ON [support].[Ticket] ([State]);
CREATE TABLE [support].[TicketMessage] (
    [Id] uniqueidentifier NOT NULL,
    [TicketId] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [ByUserId] uniqueidentifier NOT NULL,
    [IsStaff] bit NOT NULL,
    [SentAt] datetime2(3) NOT NULL,
    [BodyEnc] varbinary(max) NOT NULL,
    CONSTRAINT [PK_support_TicketMessage] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_support_TicketMessage_TicketId] FOREIGN KEY ([TicketId]) REFERENCES [support].[Ticket] ([Id])
);
GO
CREATE INDEX [IX_support_TicketMessage_TicketId] ON [support].[TicketMessage] ([TicketId]);
CREATE INDEX [IX_support_TicketMessage_SubjectId] ON [support].[TicketMessage] ([SubjectId]);
CREATE TABLE [support].[ReportRun] (
    [Code] varchar(60) NOT NULL,
    [Day] date NOT NULL,
    [RanAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_support_ReportRun] PRIMARY KEY CLUSTERED ([Code])
);
GO
CREATE TABLE [audit].[Entry] (
    [EntryNo] bigint IDENTITY(1,1) NOT NULL,
    [EntryAt] datetime2(3) NOT NULL,
    [ActorUserId] uniqueidentifier NULL,
    [ActionCode] varchar(60) NOT NULL,
    [RecordType] varchar(60) NOT NULL,
    [RecordId] uniqueidentifier NULL,
    [FieldGroups] varchar(60) NULL,
    [PurposeCode] varchar(60) NULL,
    [ResultCode] varchar(60) NOT NULL,
    [CorrelationId] uniqueidentifier NOT NULL,
    [PreviousHash] binary(32) NOT NULL,
    [EntryHash] binary(32) NOT NULL,
    CONSTRAINT [PK_audit_Entry] PRIMARY KEY CLUSTERED ([EntryNo])
);
GO
CREATE INDEX [IX_audit_Entry_RecordId] ON [audit].[Entry] ([RecordId]);
CREATE TABLE [audit].[ChainCheck] (
    [Id] uniqueidentifier NOT NULL,
    [FromEntryNo] bigint NOT NULL,
    [ToEntryNo] bigint NOT NULL,
    [IsIntact] bit NOT NULL,
    [CheckedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_audit_ChainCheck] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [shared].[Outbox] (
    [Id] uniqueidentifier NOT NULL,
    [EventType] varchar(60) NOT NULL,
    [PayloadJson] nvarchar(max) NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [SentAt] datetime2(3) NULL,
    [Attempts] int NOT NULL,
    [NextAttemptAt] datetime2(3) NULL,
    CONSTRAINT [PK_shared_Outbox] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [shared].[KeyCounter] (
    [Prefix] varchar(60) NOT NULL,
    [NextNumber] int NOT NULL,
    CONSTRAINT [PK_shared_KeyCounter] PRIMARY KEY CLUSTERED ([Prefix])
);
GO
-- Extra rules
CREATE UNIQUE INDEX [UX_onboarding_Application_VendorService] ON [onboarding].[Application] ([VendorId], [ServiceCode]);
CREATE UNIQUE INDEX [UX_catalog_CodeItem] ON [catalog].[CodeItem] ([ListCode], [ItemCode]);
CREATE UNIQUE INDEX [UX_work_CapacityReservation] ON [work].[CapacityReservation] ([JobAssignmentId], [WorkDate]);
CREATE UNIQUE INDEX [UX_work_Job_External] ON [work].[Job] ([ClientId], [ExternalId]) WHERE [ExternalId] IS NOT NULL;
CREATE UNIQUE INDEX [UX_integration_Idempotency] ON [integration].[IdempotencyKey] ([ClientId], [KeyValue]);
CREATE UNIQUE INDEX [UX_identity_PermissionRule] ON [identity].[PermissionRule] ([RuleKind], [ItemCode], [RoleCode], [VersionNo]);
ALTER TABLE [privacy].[DataRequest] ADD CONSTRAINT [CK_privacy_DataRequest_TwoPeople] CHECK ([VerifiedByUserId] IS NULL OR [VerifiedByUserId] <> [ApprovedByUserId]);
ALTER TABLE [identity].[UserRole] ADD CONSTRAINT [CK_identity_UserRole_TwoPeople] CHECK ([ApprovedByUserId] <> [GrantedByUserId]);
ALTER TABLE [vendors].[BankAccount] ADD CONSTRAINT [CK_vendors_BankAccount_TwoPeople] CHECK ([ApprovedByUserId] IS NULL OR [ApprovedByUserId] <> [RequestedByUserId]);
GO
-- Database roles: least privilege
CREATE ROLE [vms_app];
CREATE ROLE [vms_support_read];
GO
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[privacy] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[identity] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[documents] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[vendors] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[onboarding] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[catalog] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[work] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[feedback] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[performance] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[billing] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[assistant] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[integration] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[notifications] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[support] TO [vms_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[shared] TO [vms_app];
GRANT SELECT, INSERT ON SCHEMA::[audit] TO [vms_app];
DENY UPDATE, DELETE ON SCHEMA::[audit] TO [vms_app];
GRANT SELECT ON SCHEMA::[catalog] TO [vms_support_read];
GRANT SELECT ON SCHEMA::[shared] TO [vms_support_read];
-- Schema changes use a separate deployment account that the application never uses.
GO


-- PART 2: KEYS DATABASE
CREATE SCHEMA [keys];
GO
CREATE TABLE [keys].[MasterKeyVersion] (
    [Id] uniqueidentifier NOT NULL,
    [VersionNo] int NOT NULL,
    [StoreCode] varchar(60) NOT NULL,
    [StoreReference] nvarchar(200) NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [RetiredAt] datetime2(3) NULL,
    CONSTRAINT [PK_keys_MasterKeyVersion] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE TABLE [keys].[SubjectKey] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [GroupCode] varchar(60) NOT NULL,
    [WrappedKey] varbinary(1024) NOT NULL,
    [MasterKeyVersionId] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_keys_SubjectKey] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_keys_SubjectKey_MasterKeyVersionId] FOREIGN KEY ([MasterKeyVersionId]) REFERENCES [keys].[MasterKeyVersion] ([Id])
);
GO
CREATE INDEX [IX_keys_SubjectKey_MasterKeyVersionId] ON [keys].[SubjectKey] ([MasterKeyVersionId]);
CREATE TABLE [keys].[FileKey] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [GroupCode] varchar(60) NOT NULL,
    [WrappedKey] varbinary(1024) NOT NULL,
    [MasterKeyVersionId] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_keys_FileKey] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_keys_FileKey_MasterKeyVersionId] FOREIGN KEY ([MasterKeyVersionId]) REFERENCES [keys].[MasterKeyVersion] ([Id])
);
GO
CREATE INDEX [IX_keys_FileKey_MasterKeyVersionId] ON [keys].[FileKey] ([MasterKeyVersionId]);
CREATE TABLE [keys].[FingerprintKey] (
    [Id] uniqueidentifier NOT NULL,
    [FieldType] varchar(60) NOT NULL,
    [VersionNo] int NOT NULL,
    [WrappedKey] varbinary(1024) NOT NULL,
    [MasterKeyVersionId] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_keys_FingerprintKey] PRIMARY KEY CLUSTERED ([Id]),
    CONSTRAINT [FK_keys_FingerprintKey_MasterKeyVersionId] FOREIGN KEY ([MasterKeyVersionId]) REFERENCES [keys].[MasterKeyVersion] ([Id])
);
GO
CREATE INDEX [IX_keys_FingerprintKey_MasterKeyVersionId] ON [keys].[FingerprintKey] ([MasterKeyVersionId]);
CREATE TABLE [keys].[DestroyLog] (
    [Id] uniqueidentifier NOT NULL,
    [SubjectId] uniqueidentifier NOT NULL,
    [GroupCode] varchar(60) NOT NULL,
    [DataRequestId] uniqueidentifier NULL,
    [DestroyedAt] datetime2(3) NOT NULL,
    [ApprovedByUserId] uniqueidentifier NOT NULL,
    [KeyBackupExpiresAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_keys_DestroyLog] PRIMARY KEY CLUSTERED ([Id])
);
GO
CREATE UNIQUE INDEX [UX_keys_SubjectKey] ON [keys].[SubjectKey] ([SubjectId], [GroupCode]);
CREATE ROLE [vms_keys_app];
GO
GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::[keys].[SubjectKey] TO [vms_keys_app];
GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::[keys].[FileKey] TO [vms_keys_app];
GRANT SELECT, INSERT, UPDATE ON OBJECT::[keys].[FingerprintKey] TO [vms_keys_app];
GRANT SELECT, INSERT, UPDATE ON OBJECT::[keys].[MasterKeyVersion] TO [vms_keys_app];
GRANT SELECT, INSERT ON OBJECT::[keys].[DestroyLog] TO [vms_keys_app];
GO
