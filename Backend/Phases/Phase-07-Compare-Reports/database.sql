-- PenLoop, phase 7: the tables this phase adds (SQL Server 2022).
-- Run the phases in order. For the real database use the EF Core migrations, not this file.

CREATE TABLE [reports] (
    [Id] uniqueidentifier NOT NULL,
    [OrgId] uniqueidentifier NOT NULL,
    [ScanId] uniqueidentifier NOT NULL,
    [Kind] nvarchar(20) NOT NULL,
    [ExpertRequestId] uniqueidentifier NULL,
    [Status] nvarchar(20) NOT NULL,
    [GeneratedBy] uniqueidentifier NULL,
    [RequestedAt] datetimeoffset NOT NULL,
    [GeneratedAt] datetimeoffset NULL,
    [FilePath] nvarchar(300) NULL,
    [SizeBytes] bigint NULL,
    [FailureReason] nvarchar(1000) NULL,
    CONSTRAINT [PK_reports] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_reports_organizations_OrgId] FOREIGN KEY ([OrgId]) REFERENCES [organizations] ([Id]),
    CONSTRAINT [FK_reports_scans_ScanId] FOREIGN KEY ([ScanId]) REFERENCES [scans] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_reports_users_GeneratedBy] FOREIGN KEY ([GeneratedBy]) REFERENCES [users] ([Id])
);

CREATE INDEX [IX_reports_GeneratedBy] ON [reports] ([GeneratedBy]);

CREATE INDEX [IX_reports_OrgId] ON [reports] ([OrgId]);

CREATE UNIQUE INDEX [IX_reports_ScanId_Kind_ExpertRequestId] ON [reports] ([ScanId], [Kind], [ExpertRequestId]);
