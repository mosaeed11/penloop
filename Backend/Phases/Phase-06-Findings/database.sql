-- PenLoop, phase 6: the tables this phase adds (SQL Server 2022).
-- Run the phases in order. For the real database use the EF Core migrations, not this file.

CREATE TABLE [findings] (
    [Id] uniqueidentifier NOT NULL,
    [OrgId] uniqueidentifier NOT NULL,
    [ProjectId] uniqueidentifier NOT NULL,
    [Fingerprint] char(64) NOT NULL,
    [TestId] varchar(50) NOT NULL,
    [Category] nvarchar(100) NOT NULL,
    [Asset] varchar(253) NOT NULL,
    [Endpoint] nvarchar(2000) NOT NULL,
    [Parameter] nvarchar(200) NULL,
    [FirstSeenScanId] uniqueidentifier NOT NULL,
    [LastSeenScanId] uniqueidentifier NOT NULL,
    [FirstSeenAt] datetimeoffset NOT NULL,
    [LastSeenAt] datetimeoffset NOT NULL,
    [IsFalsePositive] bit NOT NULL,
    [FalsePositiveReason] nvarchar(1000) NULL,
    [FalsePositiveMarkedBy] uniqueidentifier NULL,
    [FalsePositiveMarkedAt] datetimeoffset NULL,
    CONSTRAINT [PK_findings] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_findings_organizations_OrgId] FOREIGN KEY ([OrgId]) REFERENCES [organizations] ([Id]),
    CONSTRAINT [FK_findings_projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [projects] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_findings_users_FalsePositiveMarkedBy] FOREIGN KEY ([FalsePositiveMarkedBy]) REFERENCES [users] ([Id])
);

CREATE TABLE [scan_findings] (
    [Id] uniqueidentifier NOT NULL,
    [OrgId] uniqueidentifier NOT NULL,
    [ScanId] uniqueidentifier NOT NULL,
    [FindingId] uniqueidentifier NOT NULL,
    [Status] nvarchar(20) NULL,
    [Severity] nvarchar(20) NOT NULL,
    [Title] nvarchar(300) NOT NULL,
    [Description] nvarchar(max) NULL,
    [Impact] nvarchar(max) NULL,
    [Remediation] nvarchar(max) NULL,
    [HttpMethod] varchar(10) NULL,
    [EvidenceJson] nvarchar(max) NULL,
    [Source] nvarchar(20) NOT NULL,
    [AddedByExpertId] uniqueidentifier NULL,
    [DetectedAt] datetimeoffset NOT NULL,
    [ValidationStatus] nvarchar(20) NOT NULL,
    [ValidationNote] nvarchar(1000) NULL,
    [ValidatedBy] uniqueidentifier NULL,
    [ValidatedAt] datetimeoffset NULL,
    CONSTRAINT [PK_scan_findings] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_scan_findings_findings_FindingId] FOREIGN KEY ([FindingId]) REFERENCES [findings] ([Id]),
    CONSTRAINT [FK_scan_findings_organizations_OrgId] FOREIGN KEY ([OrgId]) REFERENCES [organizations] ([Id]),
    CONSTRAINT [FK_scan_findings_scans_ScanId] FOREIGN KEY ([ScanId]) REFERENCES [scans] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_scan_findings_users_AddedByExpertId] FOREIGN KEY ([AddedByExpertId]) REFERENCES [users] ([Id]),
    CONSTRAINT [FK_scan_findings_users_ValidatedBy] FOREIGN KEY ([ValidatedBy]) REFERENCES [users] ([Id])
);

CREATE INDEX [IX_findings_FalsePositiveMarkedBy] ON [findings] ([FalsePositiveMarkedBy]);

CREATE INDEX [IX_findings_OrgId] ON [findings] ([OrgId]);

CREATE UNIQUE INDEX [IX_findings_ProjectId_Fingerprint] ON [findings] ([ProjectId], [Fingerprint]);

CREATE INDEX [IX_scan_findings_AddedByExpertId] ON [scan_findings] ([AddedByExpertId]);

CREATE INDEX [IX_scan_findings_FindingId_DetectedAt] ON [scan_findings] ([FindingId], [DetectedAt]);

CREATE INDEX [IX_scan_findings_OrgId] ON [scan_findings] ([OrgId]);

CREATE UNIQUE INDEX [IX_scan_findings_ScanId_FindingId] ON [scan_findings] ([ScanId], [FindingId]);

CREATE INDEX [IX_scan_findings_ValidatedBy] ON [scan_findings] ([ValidatedBy]);

IF COL_LENGTH('scan_findings', 'NotRetested') IS NULL
    ALTER TABLE [scan_findings] ADD [NotRetested] bit NOT NULL CONSTRAINT [DF_scan_findings_NotRetested] DEFAULT CAST(0 AS bit);
