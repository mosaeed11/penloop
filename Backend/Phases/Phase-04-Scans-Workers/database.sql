-- PenLoop, phase 4: the tables this phase adds (SQL Server 2022).
-- Run the phases in order. For the real database use the EF Core migrations, not this file.

CREATE TABLE [methodology_versions] (
    [Id] uniqueidentifier NOT NULL,
    [Version] varchar(20) NOT NULL,
    [Changelog] nvarchar(4000) NULL,
    [Status] nvarchar(20) NOT NULL,
    [CreatedBy] uniqueidentifier NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [ReleasedAt] datetimeoffset NULL,
    CONSTRAINT [PK_methodology_versions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_methodology_versions_users_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [users] ([Id]) ON DELETE SET NULL
);

CREATE TABLE [workers] (
    [Id] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [ApiKeyHash] char(64) NOT NULL,
    [ApiKeyPrefix] varchar(12) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [LastHeartbeatAt] datetimeoffset NULL,
    [Load] int NULL,
    [CpuPercent] float NULL,
    [MemoryMb] int NULL,
    [Version] nvarchar(50) NULL,
    [CurrentScanId] uniqueidentifier NULL,
    [DisabledAt] datetimeoffset NULL,
    CONSTRAINT [PK_workers] PRIMARY KEY ([Id])
);

CREATE TABLE [methodology_tests] (
    [Id] uniqueidentifier NOT NULL,
    [VersionId] uniqueidentifier NOT NULL,
    [TestId] varchar(50) NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [Category] nvarchar(100) NOT NULL,
    [OwaspMapping] nvarchar(100) NULL,
    [Conditions] nvarchar(4000) NULL,
    [EvidenceRequirements] nvarchar(4000) NULL,
    [AdvancedOnly] bit NOT NULL,
    CONSTRAINT [PK_methodology_tests] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_methodology_tests_methodology_versions_VersionId] FOREIGN KEY ([VersionId]) REFERENCES [methodology_versions] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [scans] (
    [Id] uniqueidentifier NOT NULL,
    [OrgId] uniqueidentifier NOT NULL,
    [ProjectId] uniqueidentifier NOT NULL,
    [AuthorizationId] uniqueidentifier NOT NULL,
    [MethodologyVersionId] uniqueidentifier NOT NULL,
    [Profile] nvarchar(20) NOT NULL,
    [Trigger] nvarchar(20) NOT NULL,
    [ScheduleId] uniqueidentifier NULL,
    [RequestedBy] uniqueidentifier NULL,
    [Status] nvarchar(20) NOT NULL,
    [Stage] nvarchar(20) NULL,
    [WorkerId] uniqueidentifier NULL,
    [QueuedAt] datetimeoffset NOT NULL,
    [StartedAt] datetimeoffset NULL,
    [FinishedAt] datetimeoffset NULL,
    [LastProgressAt] datetimeoffset NULL,
    [FailureReason] nvarchar(1000) NULL,
    [IsBaseline] bit NOT NULL,
    [RowVersion] rowversion NULL,
    [Summary_Critical] int NOT NULL,
    [Summary_Fixed] int NOT NULL,
    [Summary_High] int NOT NULL,
    [Summary_Info] int NOT NULL,
    [Summary_Low] int NOT NULL,
    [Summary_Medium] int NOT NULL,
    [Summary_New] int NOT NULL,
    [Summary_Regression] int NOT NULL,
    CONSTRAINT [PK_scans] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_scans_authorizations_AuthorizationId] FOREIGN KEY ([AuthorizationId]) REFERENCES [authorizations] ([Id]),
    CONSTRAINT [FK_scans_methodology_versions_MethodologyVersionId] FOREIGN KEY ([MethodologyVersionId]) REFERENCES [methodology_versions] ([Id]),
    CONSTRAINT [FK_scans_organizations_OrgId] FOREIGN KEY ([OrgId]) REFERENCES [organizations] ([Id]),
    CONSTRAINT [FK_scans_projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [projects] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_scans_users_RequestedBy] FOREIGN KEY ([RequestedBy]) REFERENCES [users] ([Id]),
    CONSTRAINT [FK_scans_workers_WorkerId] FOREIGN KEY ([WorkerId]) REFERENCES [workers] ([Id]) ON DELETE SET NULL
);

CREATE TABLE [worker_commands] (
    [Id] uniqueidentifier NOT NULL,
    [WorkerId] uniqueidentifier NOT NULL,
    [Type] nvarchar(30) NOT NULL,
    [ScanId] uniqueidentifier NULL,
    [RequestedBy] uniqueidentifier NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [DeliveredAt] datetimeoffset NULL,
    CONSTRAINT [PK_worker_commands] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_worker_commands_users_RequestedBy] FOREIGN KEY ([RequestedBy]) REFERENCES [users] ([Id]) ON DELETE SET NULL,
    CONSTRAINT [FK_worker_commands_workers_WorkerId] FOREIGN KEY ([WorkerId]) REFERENCES [workers] ([Id]) ON DELETE CASCADE
);

CREATE UNIQUE INDEX [IX_methodology_tests_VersionId_TestId] ON [methodology_tests] ([VersionId], [TestId]);

CREATE INDEX [IX_methodology_versions_CreatedBy] ON [methodology_versions] ([CreatedBy]);

CREATE UNIQUE INDEX [IX_methodology_versions_Version] ON [methodology_versions] ([Version]);

CREATE INDEX [IX_scans_AuthorizationId] ON [scans] ([AuthorizationId]);

CREATE INDEX [IX_scans_MethodologyVersionId] ON [scans] ([MethodologyVersionId]);

CREATE INDEX [IX_scans_OrgId_QueuedAt] ON [scans] ([OrgId], [QueuedAt]);

CREATE INDEX [IX_scans_ProjectId_QueuedAt] ON [scans] ([ProjectId], [QueuedAt]);

CREATE INDEX [IX_scans_RequestedBy] ON [scans] ([RequestedBy]);

CREATE INDEX [IX_scans_Status_QueuedAt] ON [scans] ([Status], [QueuedAt]);

CREATE INDEX [IX_scans_WorkerId] ON [scans] ([WorkerId]);

CREATE UNIQUE INDEX [UX_scans_one_active_per_project] ON [scans] ([ProjectId]) WHERE [Status] IN ('Queued', 'Running', 'Cancelling');

CREATE INDEX [IX_worker_commands_RequestedBy] ON [worker_commands] ([RequestedBy]);

CREATE INDEX [IX_worker_commands_WorkerId_Status] ON [worker_commands] ([WorkerId], [Status]);

CREATE UNIQUE INDEX [IX_workers_ApiKeyHash] ON [workers] ([ApiKeyHash]);

CREATE UNIQUE INDEX [IX_workers_Name] ON [workers] ([Name]);

ALTER TABLE [scans] ADD [Attempts] int NOT NULL DEFAULT 0;
