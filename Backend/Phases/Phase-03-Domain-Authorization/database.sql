-- PenLoop, phase 3: the tables this phase adds (SQL Server 2022).
-- Run the phases in order. For the real database use the EF Core migrations, not this file.

CREATE TABLE [domains] (
    [Id] uniqueidentifier NOT NULL,
    [OrgId] uniqueidentifier NOT NULL,
    [ProjectId] uniqueidentifier NOT NULL,
    [Hostname] varchar(253) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [VerificationToken] varchar(100) NULL,
    [TokenIssuedAt] datetimeoffset NULL,
    [VerifiedAt] datetimeoffset NULL,
    [LastCheckedAt] datetimeoffset NULL,
    [LastCheckOutcome] nvarchar(30) NULL,
    CONSTRAINT [PK_domains] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_domains_organizations_OrgId] FOREIGN KEY ([OrgId]) REFERENCES [organizations] ([Id]),
    CONSTRAINT [FK_domains_projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [projects] ([Id]) ON DELETE CASCADE
);

CREATE UNIQUE INDEX [IX_domains_OrgId_Hostname] ON [domains] ([OrgId], [Hostname]);

CREATE UNIQUE INDEX [IX_domains_ProjectId] ON [domains] ([ProjectId]);

CREATE TABLE [authorizations] (
    [Id] uniqueidentifier NOT NULL,
    [OrgId] uniqueidentifier NOT NULL,
    [ProjectId] uniqueidentifier NOT NULL,
    [Hostname] varchar(253) NOT NULL,
    [InScopeJson] nvarchar(max) NOT NULL,
    [OutOfScopeJson] nvarchar(max) NOT NULL,
    [Profile] nvarchar(20) NOT NULL,
    [RulesOfEngagement] nvarchar(4000) NOT NULL,
    [PolicyVersion] nvarchar(20) NOT NULL,
    [AcceptedBy] uniqueidentifier NOT NULL,
    [AcceptedAt] datetimeoffset NOT NULL,
    [AcceptedFromIp] varchar(45) NULL,
    [ExpiresAt] datetimeoffset NOT NULL,
    [RevokedAt] datetimeoffset NULL,
    [RevokedReason] nvarchar(40) NULL,
    CONSTRAINT [PK_authorizations] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_authorizations_organizations_OrgId] FOREIGN KEY ([OrgId]) REFERENCES [organizations] ([Id]),
    CONSTRAINT [FK_authorizations_projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [projects] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_authorizations_users_AcceptedBy] FOREIGN KEY ([AcceptedBy]) REFERENCES [users] ([Id])
);

CREATE INDEX [IX_authorizations_AcceptedBy] ON [authorizations] ([AcceptedBy]);

CREATE INDEX [IX_authorizations_OrgId] ON [authorizations] ([OrgId]);

CREATE INDEX [IX_authorizations_ProjectId_RevokedAt_ExpiresAt] ON [authorizations] ([ProjectId], [RevokedAt], [ExpiresAt]);

CREATE TABLE [audit_logs] (
    [Id]           uniqueidentifier   NOT NULL,
    [OccurredAt]   datetimeoffset     NOT NULL,
    [ActorType]    nvarchar(20)       NOT NULL,
    [ActorId]      uniqueidentifier   NULL,
    [OrgId]        uniqueidentifier   NULL,
    [Action]       varchar(100)       NOT NULL,
    [TargetType]   varchar(50)        NOT NULL,
    [TargetId]     uniqueidentifier   NULL,
    [MetadataJson] nvarchar(max)      NULL,
    [IpAddress]    varchar(45)        NULL,
    CONSTRAINT [PK_audit_logs] PRIMARY KEY NONCLUSTERED ([Id])
)
WITH (LEDGER = ON (APPEND_ONLY = ON));

CREATE CLUSTERED INDEX [IX_audit_logs_OccurredAt] ON [audit_logs] ([OccurredAt]);

CREATE INDEX [IX_audit_logs_OrgId_OccurredAt] ON [audit_logs] ([OrgId], [OccurredAt]);

CREATE INDEX [IX_audit_logs_Action_OccurredAt] ON [audit_logs] ([Action], [OccurredAt]);

CREATE INDEX [IX_audit_logs_TargetId] ON [audit_logs] ([TargetId]);

IF COL_LENGTH('domains', 'RowVersion') IS NULL
    ALTER TABLE [domains] ADD [RowVersion] rowversion NULL;

CREATE UNIQUE INDEX [UX_authorizations_one_active_per_project] ON [authorizations] ([ProjectId]) WHERE [RevokedAt] IS NULL;
