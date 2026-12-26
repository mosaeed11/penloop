-- PenLoop, phase 2: the tables this phase adds (SQL Server 2022).
-- Run the phases in order. For the real database use the EF Core migrations, not this file.

CREATE TABLE [projects] (
    [Id] uniqueidentifier NOT NULL,
    [OrgId] uniqueidentifier NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [Notes] nvarchar(2000) NULL,
    [CreatedBy] uniqueidentifier NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_projects] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_projects_organizations_OrgId] FOREIGN KEY ([OrgId]) REFERENCES [organizations] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_projects_users_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [users] ([Id])
);

CREATE INDEX [IX_projects_CreatedBy] ON [projects] ([CreatedBy]);

CREATE INDEX [IX_projects_OrgId_CreatedAt] ON [projects] ([OrgId], [CreatedAt]);
