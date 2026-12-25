-- PenLoop, phase 8: the tables this phase adds (SQL Server 2022).
-- Run the phases in order. For the real database use the EF Core migrations, not this file.

CREATE TABLE [expert_requests] (
    [Id] uniqueidentifier NOT NULL,
    [OrgId] uniqueidentifier NOT NULL,
    [ProjectId] uniqueidentifier NOT NULL,
    [ScanId] uniqueidentifier NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [Notes] nvarchar(4000) NULL,
    [RequestedBy] uniqueidentifier NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [AssignedExpertId] uniqueidentifier NULL,
    [AssignedAt] datetimeoffset NULL,
    [StartedAt] datetimeoffset NULL,
    [CompletedAt] datetimeoffset NULL,
    [FinalSummary] nvarchar(max) NULL,
    [FinalReportId] uniqueidentifier NULL,
    [AssessmentPackageJson] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_expert_requests] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_expert_requests_organizations_OrgId] FOREIGN KEY ([OrgId]) REFERENCES [organizations] ([Id]),
    CONSTRAINT [FK_expert_requests_projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [projects] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_expert_requests_reports_FinalReportId] FOREIGN KEY ([FinalReportId]) REFERENCES [reports] ([Id]),
    CONSTRAINT [FK_expert_requests_scans_ScanId] FOREIGN KEY ([ScanId]) REFERENCES [scans] ([Id]),
    CONSTRAINT [FK_expert_requests_users_AssignedExpertId] FOREIGN KEY ([AssignedExpertId]) REFERENCES [users] ([Id]),
    CONSTRAINT [FK_expert_requests_users_RequestedBy] FOREIGN KEY ([RequestedBy]) REFERENCES [users] ([Id])
);

CREATE TABLE [notifications] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [Type] nvarchar(40) NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [PayloadJson] nvarchar(2000) NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [ReadAt] datetimeoffset NULL,
    CONSTRAINT [PK_notifications] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_notifications_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [schedules] (
    [Id] uniqueidentifier NOT NULL,
    [OrgId] uniqueidentifier NOT NULL,
    [ProjectId] uniqueidentifier NOT NULL,
    [Frequency] nvarchar(20) NOT NULL,
    [NextRunAt] datetimeoffset NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedBy] uniqueidentifier NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [LastRunAt] datetimeoffset NULL,
    [LastRunOutcome] nvarchar(20) NULL,
    [LastRunMessage] nvarchar(500) NULL,
    [LastScanId] uniqueidentifier NULL,
    CONSTRAINT [PK_schedules] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_schedules_organizations_OrgId] FOREIGN KEY ([OrgId]) REFERENCES [organizations] ([Id]),
    CONSTRAINT [FK_schedules_projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [projects] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_schedules_scans_LastScanId] FOREIGN KEY ([LastScanId]) REFERENCES [scans] ([Id]),
    CONSTRAINT [FK_schedules_users_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [users] ([Id])
);

CREATE TABLE [expert_request_messages] (
    [Id] uniqueidentifier NOT NULL,
    [RequestId] uniqueidentifier NOT NULL,
    [SenderId] uniqueidentifier NOT NULL,
    [SenderRole] nvarchar(20) NOT NULL,
    [Body] nvarchar(4000) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_expert_request_messages] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_expert_request_messages_expert_requests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [expert_requests] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_expert_request_messages_users_SenderId] FOREIGN KEY ([SenderId]) REFERENCES [users] ([Id])
);

CREATE INDEX [IX_expert_request_messages_RequestId_CreatedAt] ON [expert_request_messages] ([RequestId], [CreatedAt]);

CREATE INDEX [IX_expert_request_messages_SenderId] ON [expert_request_messages] ([SenderId]);

CREATE INDEX [IX_expert_requests_AssignedExpertId_Status] ON [expert_requests] ([AssignedExpertId], [Status]);

CREATE INDEX [IX_expert_requests_FinalReportId] ON [expert_requests] ([FinalReportId]);

CREATE INDEX [IX_expert_requests_OrgId] ON [expert_requests] ([OrgId]);

CREATE INDEX [IX_expert_requests_ProjectId] ON [expert_requests] ([ProjectId]);

CREATE INDEX [IX_expert_requests_RequestedBy] ON [expert_requests] ([RequestedBy]);

CREATE INDEX [IX_expert_requests_Status_CreatedAt] ON [expert_requests] ([Status], [CreatedAt]);

CREATE UNIQUE INDEX [UX_expert_requests_one_open_per_scan] ON [expert_requests] ([ScanId]) WHERE [Status] IN ('Open', 'Assigned', 'InReview');

CREATE INDEX [IX_notifications_UserId_ReadAt_CreatedAt] ON [notifications] ([UserId], [ReadAt], [CreatedAt]);

CREATE INDEX [IX_schedules_CreatedBy] ON [schedules] ([CreatedBy]);

CREATE INDEX [IX_schedules_IsActive_NextRunAt] ON [schedules] ([IsActive], [NextRunAt]);

CREATE INDEX [IX_schedules_LastScanId] ON [schedules] ([LastScanId]);

CREATE INDEX [IX_schedules_OrgId] ON [schedules] ([OrgId]);

CREATE UNIQUE INDEX [IX_schedules_ProjectId] ON [schedules] ([ProjectId]);

CREATE TABLE [org_invitations] (
    [Id] uniqueidentifier NOT NULL,
    [OrgId] uniqueidentifier NOT NULL,
    [Email] nvarchar(256) NOT NULL,
    [Role] nvarchar(20) NOT NULL,
    [TokenHash] char(64) NOT NULL,
    [InvitedBy] uniqueidentifier NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [ExpiresAt] datetimeoffset NOT NULL,
    [AcceptedAt] datetimeoffset NULL,
    [RevokedAt] datetimeoffset NULL,
    CONSTRAINT [PK_org_invitations] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_org_invitations_organizations_OrgId] FOREIGN KEY ([OrgId]) REFERENCES [organizations] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_org_invitations_users_InvitedBy] FOREIGN KEY ([InvitedBy]) REFERENCES [users] ([Id])
);

CREATE INDEX [IX_org_invitations_InvitedBy] ON [org_invitations] ([InvitedBy]);

CREATE UNIQUE INDEX [IX_org_invitations_TokenHash] ON [org_invitations] ([TokenHash]);

CREATE UNIQUE INDEX [UX_org_invitations_one_open_per_email] ON [org_invitations] ([OrgId], [Email]) WHERE [AcceptedAt] IS NULL AND [RevokedAt] IS NULL;

ALTER TABLE [expert_requests] ADD [RowVersion] rowversion NULL;

ALTER TABLE [schedules] ADD [AnchorDay] int NOT NULL DEFAULT 0;
