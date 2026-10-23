IF OBJECT_ID(N'[LegacyMigrationHistory]') IS NULL
BEGIN
    CREATE TABLE [LegacyMigrationHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK_LegacyMigrationHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyCompletion] (
        [Date] date NOT NULL,
        [Faculty] nvarchar(450) NOT NULL,
        [At] datetime2 NOT NULL,
        [By] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_LegacyCompletion] PRIMARY KEY ([Date], [Faculty])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyMember] (
        [Id] uniqueidentifier NOT NULL,
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(100) NOT NULL,
        [TcNo] nvarchar(450) NOT NULL,
        [StudentNo] nvarchar(450) NOT NULL,
        [Faculty] nvarchar(200) NOT NULL,
        [Department] nvarchar(150) NOT NULL,
        [Email] nvarchar(150) NOT NULL,
        [Phone] nvarchar(30) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [IsActive] bit NOT NULL,
        [ClosureReason] nvarchar(max) NULL,
        CONSTRAINT [PK_LegacyMember] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyMonth] (
        [Id] uniqueidentifier NOT NULL,
        [Month] nvarchar(450) NOT NULL,
        [Faculty] nvarchar(450) NOT NULL,
        [Locked] bit NOT NULL,
        [ApprovedAt] datetime2 NULL,
        [ApprovedBy] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_LegacyMonth] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyState] (
        [Id] int NOT NULL,
        [Version] int NOT NULL,
        [SourceFingerprint] nvarchar(max) NULL,
        [ImportedAt] datetime2 NULL,
        CONSTRAINT [PK_LegacyState] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyTraining] (
        [Id] uniqueidentifier NOT NULL,
        [Date] date NOT NULL,
        [Title] nvarchar(max) NOT NULL,
        [Faculty] nvarchar(max) NULL,
        CONSTRAINT [PK_LegacyTraining] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyChange] (
        [Id] uniqueidentifier NOT NULL,
        [At] datetime2 NOT NULL,
        [By] nvarchar(max) NOT NULL,
        [Faculty] nvarchar(max) NOT NULL,
        [MemberId] uniqueidentifier NULL,
        [Date] date NOT NULL,
        [Action] nvarchar(max) NOT NULL,
        [Before] nvarchar(max) NOT NULL,
        [After] nvarchar(max) NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_LegacyChange] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LegacyChange_LegacyMember_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [LegacyMember] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyCorrection] (
        [Id] uniqueidentifier NOT NULL,
        [MemberId] uniqueidentifier NOT NULL,
        [Date] date NOT NULL,
        [RequestedStatus] nvarchar(max) NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [State] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ReviewNote] nvarchar(max) NOT NULL,
        [ReviewedBy] nvarchar(max) NOT NULL,
        [ReviewedAt] datetime2 NULL,
        CONSTRAINT [PK_LegacyCorrection] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LegacyCorrection_LegacyMember_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [LegacyMember] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyEntry] (
        [MemberId] uniqueidentifier NOT NULL,
        [Date] date NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [LeaveReceivedAt] datetime2 NULL,
        [LeaveReceivedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_LegacyEntry] PRIMARY KEY ([MemberId], [Date]),
        CONSTRAINT [FK_LegacyEntry_LegacyMember_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [LegacyMember] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyProfile] (
        [MemberId] uniqueidentifier NOT NULL,
        [IsReserve] bit NOT NULL,
        [Grade] nvarchar(max) NULL,
        [ScheduleFile] nvarchar(max) NULL,
        [ScheduleName] nvarchar(max) NULL,
        [StartDate] date NULL,
        [EndDate] date NULL,
        CONSTRAINT [PK_LegacyProfile] PRIMARY KEY ([MemberId]),
        CONSTRAINT [FK_LegacyProfile_LegacyMember_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [LegacyMember] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyWorkdayChange] (
        [Id] uniqueidentifier NOT NULL,
        [MemberId] uniqueidentifier NOT NULL,
        [Date] date NOT NULL,
        [MorningClass] bit NOT NULL,
        [AfternoonClass] bit NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [CreatedBy] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [State] nvarchar(max) NOT NULL,
        [ResolvedAt] datetime2 NULL,
        [NewDays] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_LegacyWorkdayChange] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LegacyWorkdayChange_LegacyMember_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [LegacyMember] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [StudentAccountLink] (
        [AccountId] uniqueidentifier NOT NULL,
        [ProgramStudentId] uniqueidentifier NOT NULL,
        [MemberId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_StudentAccountLink] PRIMARY KEY ([AccountId]),
        CONSTRAINT [FK_StudentAccountLink_LegacyMember_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [LegacyMember] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentAccountLink_ProgramProgramStudent_ProgramStudentId] FOREIGN KEY ([ProgramStudentId]) REFERENCES [ProgramProgramStudent] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentAccountLink_Students_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacySnapshot] (
        [Id] uniqueidentifier NOT NULL,
        [MonthId] uniqueidentifier NOT NULL,
        [MemberId] uniqueidentifier NOT NULL,
        [SnapshotMemberId] uniqueidentifier NOT NULL,
        [Member_FirstName] nvarchar(max) NOT NULL,
        [Member_LastName] nvarchar(max) NOT NULL,
        [Member_TcNo] nvarchar(max) NOT NULL,
        [Member_StudentNo] nvarchar(max) NOT NULL,
        [Member_Faculty] nvarchar(max) NOT NULL,
        [Member_Department] nvarchar(max) NOT NULL,
        [Member_Email] nvarchar(max) NOT NULL,
        [Member_Phone] nvarchar(max) NOT NULL,
        [Member_CreatedAt] datetime2 NOT NULL,
        [Member_IsActive] bit NOT NULL,
        [Member_ClosureReason] nvarchar(max) NULL,
        [Unit] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_LegacySnapshot] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LegacySnapshot_LegacyMonth_MonthId] FOREIGN KEY ([MonthId]) REFERENCES [LegacyMonth] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyProfileDay] (
        [MemberId] uniqueidentifier NOT NULL,
        [Day] int NOT NULL,
        CONSTRAINT [PK_LegacyProfileDay] PRIMARY KEY ([MemberId], [Day]),
        CONSTRAINT [FK_LegacyProfileDay_LegacyProfile_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [LegacyProfile] ([MemberId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyWeek] (
        [MemberId] uniqueidentifier NOT NULL,
        [Week] date NOT NULL,
        CONSTRAINT [PK_LegacyWeek] PRIMARY KEY ([MemberId], [Week]),
        CONSTRAINT [FK_LegacyWeek_LegacyProfile_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [LegacyProfile] ([MemberId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyCell] (
        [SnapshotId] uniqueidentifier NOT NULL,
        [Date] date NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_LegacyCell] PRIMARY KEY ([SnapshotId], [Date]),
        CONSTRAINT [FK_LegacyCell_LegacySnapshot_SnapshotId] FOREIGN KEY ([SnapshotId]) REFERENCES [LegacySnapshot] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE TABLE [LegacyWeekDay] (
        [MemberId] uniqueidentifier NOT NULL,
        [Week] date NOT NULL,
        [Day] int NOT NULL,
        CONSTRAINT [PK_LegacyWeekDay] PRIMARY KEY ([MemberId], [Week], [Day]),
        CONSTRAINT [FK_LegacyWeekDay_LegacyWeek_MemberId_Week] FOREIGN KEY ([MemberId], [Week]) REFERENCES [LegacyWeek] ([MemberId], [Week]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE INDEX [IX_LegacyChange_MemberId] ON [LegacyChange] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE INDEX [IX_LegacyCorrection_MemberId] ON [LegacyCorrection] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE UNIQUE INDEX [IX_LegacyMember_StudentNo] ON [LegacyMember] ([StudentNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE UNIQUE INDEX [IX_LegacyMember_TcNo] ON [LegacyMember] ([TcNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE UNIQUE INDEX [IX_LegacyMonth_Month_Faculty] ON [LegacyMonth] ([Month], [Faculty]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE UNIQUE INDEX [IX_LegacySnapshot_MonthId_MemberId] ON [LegacySnapshot] ([MonthId], [MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE INDEX [IX_LegacyWorkdayChange_MemberId] ON [LegacyWorkdayChange] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StudentAccountLink_MemberId] ON [StudentAccountLink] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StudentAccountLink_ProgramStudentId] ON [StudentAccountLink] ([ProgramStudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261020192321_RelationalLegacyStore'
)
BEGIN
    INSERT INTO [LegacyMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020192321_RelationalLegacyStore', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261021195737_LegacyIndexWidths'
)
BEGIN
    IF EXISTS(SELECT 1 FROM LegacyMonth WHERE DATALENGTH([Month])>14 OR DATALENGTH(Faculty)>400) OR EXISTS(SELECT 1 FROM LegacyCompletion WHERE DATALENGTH(Faculty)>400) THROW 51000,'Archive values exceed the documented lengths; no truncation was applied.',1;
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261021195737_LegacyIndexWidths'
)
BEGIN
    ALTER TABLE [LegacyCompletion] DROP CONSTRAINT [PK_LegacyCompletion];
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261021195737_LegacyIndexWidths'
)
BEGIN
    DROP INDEX [IX_LegacyMonth_Month_Faculty] ON [LegacyMonth];
    DECLARE @var0 sysname;
    SELECT @var0 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[LegacyMonth]') AND [c].[name] = N'Month');
    IF @var0 IS NOT NULL EXEC(N'ALTER TABLE [LegacyMonth] DROP CONSTRAINT [' + @var0 + '];');
    ALTER TABLE [LegacyMonth] ALTER COLUMN [Month] nvarchar(7) NOT NULL;
    CREATE UNIQUE INDEX [IX_LegacyMonth_Month_Faculty] ON [LegacyMonth] ([Month], [Faculty]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261021195737_LegacyIndexWidths'
)
BEGIN
    DROP INDEX [IX_LegacyMonth_Month_Faculty] ON [LegacyMonth];
    DECLARE @var1 sysname;
    SELECT @var1 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[LegacyMonth]') AND [c].[name] = N'Faculty');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [LegacyMonth] DROP CONSTRAINT [' + @var1 + '];');
    ALTER TABLE [LegacyMonth] ALTER COLUMN [Faculty] nvarchar(200) NOT NULL;
    CREATE UNIQUE INDEX [IX_LegacyMonth_Month_Faculty] ON [LegacyMonth] ([Month], [Faculty]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261021195737_LegacyIndexWidths'
)
BEGIN
    DECLARE @var2 sysname;
    SELECT @var2 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[LegacyCompletion]') AND [c].[name] = N'Faculty');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [LegacyCompletion] DROP CONSTRAINT [' + @var2 + '];');
    ALTER TABLE [LegacyCompletion] ALTER COLUMN [Faculty] nvarchar(200) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261021195737_LegacyIndexWidths'
)
BEGIN
    ALTER TABLE [LegacyCompletion] ADD CONSTRAINT [PK_LegacyCompletion] PRIMARY KEY ([Date], [Faculty]);
END;

IF NOT EXISTS (
    SELECT * FROM [LegacyMigrationHistory]
    WHERE [MigrationId] = N'20261021195737_LegacyIndexWidths'
)
BEGIN
    INSERT INTO [LegacyMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261021195737_LegacyIndexWidths', N'9.0.0');
END;

COMMIT;
GO

