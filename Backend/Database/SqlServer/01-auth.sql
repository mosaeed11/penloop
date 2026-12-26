-- PenLoop, phase 1: the tables this phase adds (SQL Server 2022).
-- Run the phases in order. For the real database use the EF Core migrations, not this file.

CREATE TABLE [legal_versions] (
    [Id] uniqueidentifier NOT NULL,
    [Version] nvarchar(20) NOT NULL,
    [PublishedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_legal_versions] PRIMARY KEY ([Id])
);

CREATE TABLE [login_attempts] (
    [Id] bigint NOT NULL IDENTITY,
    [Email] nvarchar(256) NOT NULL,
    [IpAddress] varchar(45) NULL,
    [Succeeded] bit NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_login_attempts] PRIMARY KEY ([Id])
);

CREATE TABLE [organizations] (
    [Id] uniqueidentifier NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_organizations] PRIMARY KEY ([Id])
);

CREATE TABLE [roles] (
    [Id] uniqueidentifier NOT NULL,
    [Name] nvarchar(256) NULL,
    [NormalizedName] nvarchar(256) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    CONSTRAINT [PK_roles] PRIMARY KEY ([Id])
);

CREATE TABLE [users] (
    [Id] uniqueidentifier NOT NULL,
    [FullName] nvarchar(200) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [UserName] nvarchar(256) NULL,
    [NormalizedUserName] nvarchar(256) NULL,
    [Email] nvarchar(256) NULL,
    [NormalizedEmail] nvarchar(256) NULL,
    [EmailConfirmed] bit NOT NULL,
    [PasswordHash] nvarchar(max) NULL,
    [SecurityStamp] nvarchar(max) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    [PhoneNumber] nvarchar(max) NULL,
    [PhoneNumberConfirmed] bit NOT NULL,
    [TwoFactorEnabled] bit NOT NULL,
    [LockoutEnd] datetimeoffset NULL,
    [LockoutEnabled] bit NOT NULL,
    [AccessFailedCount] int NOT NULL,
    CONSTRAINT [PK_users] PRIMARY KEY ([Id])
);

CREATE TABLE [role_claims] (
    [Id] int NOT NULL IDENTITY,
    [RoleId] uniqueidentifier NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_role_claims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_role_claims_roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [roles] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [org_members] (
    [OrgId] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [Role] nvarchar(20) NOT NULL,
    [JoinedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_org_members] PRIMARY KEY ([OrgId], [UserId]),
    CONSTRAINT [FK_org_members_organizations_OrgId] FOREIGN KEY ([OrgId]) REFERENCES [organizations] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_org_members_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [user_claims] (
    [Id] int NOT NULL IDENTITY,
    [UserId] uniqueidentifier NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_user_claims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_user_claims_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [user_legal_acceptances] (
    [UserId] uniqueidentifier NOT NULL,
    [LegalVersionId] uniqueidentifier NOT NULL,
    [AcceptedAt] datetimeoffset NOT NULL,
    [IpAddress] varchar(45) NULL,
    CONSTRAINT [PK_user_legal_acceptances] PRIMARY KEY ([UserId], [LegalVersionId]),
    CONSTRAINT [FK_user_legal_acceptances_legal_versions_LegalVersionId] FOREIGN KEY ([LegalVersionId]) REFERENCES [legal_versions] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_user_legal_acceptances_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [user_logins] (
    [LoginProvider] nvarchar(450) NOT NULL,
    [ProviderKey] nvarchar(450) NOT NULL,
    [ProviderDisplayName] nvarchar(max) NULL,
    [UserId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_user_logins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
    CONSTRAINT [FK_user_logins_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [user_roles] (
    [UserId] uniqueidentifier NOT NULL,
    [RoleId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_user_roles] PRIMARY KEY ([UserId], [RoleId]),
    CONSTRAINT [FK_user_roles_roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [roles] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_user_roles_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [user_sessions] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [RefreshTokenHash] varchar(64) NOT NULL,
    [UserAgent] nvarchar(512) NULL,
    [IpAddress] varchar(45) NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [LastUsedAt] datetimeoffset NOT NULL,
    [ExpiresAt] datetimeoffset NOT NULL,
    [RevokedAt] datetimeoffset NULL,
    CONSTRAINT [PK_user_sessions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_user_sessions_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [user_tokens] (
    [UserId] uniqueidentifier NOT NULL,
    [LoginProvider] nvarchar(450) NOT NULL,
    [Name] nvarchar(450) NOT NULL,
    [Value] nvarchar(max) NULL,
    CONSTRAINT [PK_user_tokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
    CONSTRAINT [FK_user_tokens_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
);

CREATE UNIQUE INDEX [IX_legal_versions_Version] ON [legal_versions] ([Version]);

CREATE INDEX [IX_login_attempts_Email_CreatedAt] ON [login_attempts] ([Email], [CreatedAt]);

CREATE INDEX [IX_login_attempts_IpAddress_CreatedAt] ON [login_attempts] ([IpAddress], [CreatedAt]);

CREATE INDEX [IX_role_claims_RoleId] ON [role_claims] ([RoleId]);

CREATE UNIQUE INDEX [RoleNameIndex] ON [roles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL;

CREATE INDEX [IX_user_claims_UserId] ON [user_claims] ([UserId]);

CREATE INDEX [IX_user_legal_acceptances_LegalVersionId] ON [user_legal_acceptances] ([LegalVersionId]);

CREATE INDEX [IX_user_logins_UserId] ON [user_logins] ([UserId]);

CREATE INDEX [IX_user_roles_RoleId] ON [user_roles] ([RoleId]);

CREATE UNIQUE INDEX [IX_user_sessions_RefreshTokenHash] ON [user_sessions] ([RefreshTokenHash]);

CREATE INDEX [IX_user_sessions_UserId] ON [user_sessions] ([UserId]);

CREATE INDEX [EmailIndex] ON [users] ([NormalizedEmail]);

CREATE UNIQUE INDEX [UserNameIndex] ON [users] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;

CREATE TABLE [used_refresh_tokens] (
    [TokenHash] varchar(64) NOT NULL,
    [SessionId] uniqueidentifier NOT NULL,
    [UsedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_used_refresh_tokens] PRIMARY KEY ([TokenHash]),
    CONSTRAINT [FK_used_refresh_tokens_user_sessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [user_sessions] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_used_refresh_tokens_SessionId] ON [used_refresh_tokens] ([SessionId]);

CREATE TABLE [data_protection_keys] (
    [Id] int NOT NULL IDENTITY,
    [FriendlyName] nvarchar(max) NULL,
    [Xml] nvarchar(max) NULL,
    CONSTRAINT [PK_data_protection_keys] PRIMARY KEY ([Id])
);

CREATE UNIQUE INDEX [IX_org_members_UserId] ON [org_members] ([UserId]);
