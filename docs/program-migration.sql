IF OBJECT_ID(N'[ProgramMigrationHistory]') IS NULL
BEGIN
    CREATE TABLE [ProgramMigrationHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK_ProgramMigrationHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    IF COL_LENGTH('dbo.Staff','Department') IS NULL
        ALTER TABLE dbo.Staff ADD Department nvarchar(150) NOT NULL CONSTRAINT DF_Staff_Department DEFAULT N'';
    DECLARE @drop nvarchar(max) = N'';
    SELECT @drop = @drop + N'ALTER TABLE dbo.Staff DROP CONSTRAINT ' + QUOTENAME(name) + N';'
    FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID('dbo.Staff') AND definition LIKE '%Role%';
    EXEC sp_executesql @drop;
    ALTER TABLE dbo.Staff ADD CONSTRAINT CK_Staff_ProgramRole CHECK (Role IN ('SUPER','FACULTY','HEAD','ADVISOR'));
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramProgramAudit] (
        [Id] bigint NOT NULL IDENTITY,
        [At] datetime2 NOT NULL,
        [Actor] nvarchar(max) NOT NULL,
        [Action] nvarchar(max) NOT NULL,
        [Record] nvarchar(max) NOT NULL,
        [Detail] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_ProgramProgramAudit] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramProgramHoliday] (
        [Date] date NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_ProgramProgramHoliday] PRIMARY KEY ([Date])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramProgramPolicy] (
        [Id] int NOT NULL IDENTITY,
        [LeaveDays] decimal(9,2) NOT NULL,
        [WarningDays] decimal(9,2) NOT NULL,
        [AbsenceLimit] int NOT NULL,
        [DailyHours] decimal(9,2) NOT NULL,
        [EditFromDay] int NOT NULL,
        [EditUntilDay] int NOT NULL,
        CONSTRAINT [PK_ProgramProgramPolicy] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramProgramStudent] (
        [Id] uniqueidentifier NOT NULL,
        [TcNo] nvarchar(11) NOT NULL,
        [StudentNo] nvarchar(30) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Faculty] nvarchar(200) NOT NULL,
        [Department] nvarchar(150) NOT NULL,
        [Email] nvarchar(150) NOT NULL,
        [Phone] nvarchar(30) NOT NULL,
        [Iban] nvarchar(max) NOT NULL,
        [RegistrationYear] int NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_ProgramProgramStudent] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramQrWindow] (
        [Id] uniqueidentifier NOT NULL,
        [CreatedBy] uniqueidentifier NOT NULL,
        [Faculty] nvarchar(max) NOT NULL,
        [Start] datetimeoffset NOT NULL,
        [End] datetimeoffset NOT NULL,
        [Secret] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_ProgramQrWindow] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramParticipation] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Start] date NOT NULL,
        [End] date NULL,
        [Unit] nvarchar(200) NOT NULL,
        [AdvisorId] uniqueidentifier NULL,
        [Decision] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_ProgramParticipation] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProgramPeriod] CHECK ([End] IS NULL OR [End] >= [Start]),
        CONSTRAINT [FK_ProgramParticipation_ProgramProgramStudent_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [ProgramProgramStudent] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramAdvisorAssignment] (
        [Id] uniqueidentifier NOT NULL,
        [ParticipationId] uniqueidentifier NOT NULL,
        [AdvisorId] uniqueidentifier NOT NULL,
        [From] datetime2 NOT NULL,
        [Until] datetime2 NULL,
        CONSTRAINT [PK_ProgramAdvisorAssignment] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProgramAdvisorAssignment_ProgramParticipation_ParticipationId] FOREIGN KEY ([ParticipationId]) REFERENCES [ProgramParticipation] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramMonthlyPlan] (
        [Id] uniqueidentifier NOT NULL,
        [ParticipationId] uniqueidentifier NOT NULL,
        [Year] int NOT NULL,
        [Month] int NOT NULL,
        [State] nvarchar(max) NOT NULL,
        [ChangedAt] datetime2 NOT NULL,
        [ApprovedBy] uniqueidentifier NULL,
        [Explanation] nvarchar(max) NOT NULL,
        [ProfileSnapshot] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_ProgramMonthlyPlan] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProgramMonth] CHECK ([Month] BETWEEN 1 AND 12 AND [Year] BETWEEN 2000 AND 2100),
        CONSTRAINT [FK_ProgramMonthlyPlan_ProgramParticipation_ParticipationId] FOREIGN KEY ([ParticipationId]) REFERENCES [ProgramParticipation] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramProgramLeave] (
        [Id] uniqueidentifier NOT NULL,
        [ParticipationId] uniqueidentifier NOT NULL,
        [Start] date NOT NULL,
        [End] date NOT NULL,
        [Type] nvarchar(max) NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [State] nvarchar(max) NOT NULL,
        [Days] decimal(9,2) NOT NULL,
        [AppliedAt] datetime2 NOT NULL,
        [ReviewedBy] uniqueidentifier NULL,
        [ReviewedAt] datetime2 NULL,
        [ReviewNote] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_ProgramProgramLeave] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProgramLeave] CHECK ([End] >= [Start] AND [Days] >= 0),
        CONSTRAINT [FK_ProgramProgramLeave_ProgramParticipation_ParticipationId] FOREIGN KEY ([ParticipationId]) REFERENCES [ProgramParticipation] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramProgramNotice] (
        [Id] uniqueidentifier NOT NULL,
        [ParticipationId] uniqueidentifier NOT NULL,
        [By] uniqueidentifier NOT NULL,
        [Date] date NOT NULL,
        [Message] nvarchar(max) NOT NULL,
        [State] nvarchar(max) NOT NULL,
        [At] datetime2 NOT NULL,
        CONSTRAINT [PK_ProgramProgramNotice] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProgramProgramNotice_ProgramParticipation_ParticipationId] FOREIGN KEY ([ParticipationId]) REFERENCES [ProgramParticipation] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramProgramTask] (
        [Id] uniqueidentifier NOT NULL,
        [ParticipationId] uniqueidentifier NOT NULL,
        [AssignedBy] uniqueidentifier NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [AssignedAt] datetime2 NOT NULL,
        [Due] date NOT NULL,
        [Completed] bit NOT NULL,
        [CompletedAt] datetime2 NULL,
        CONSTRAINT [PK_ProgramProgramTask] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProgramProgramTask_ProgramParticipation_ParticipationId] FOREIGN KEY ([ParticipationId]) REFERENCES [ProgramParticipation] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramPlannedDay] (
        [Id] uniqueidentifier NOT NULL,
        [PlanId] uniqueidentifier NOT NULL,
        [Date] date NOT NULL,
        [Slot] nvarchar(max) NOT NULL,
        [Hours] decimal(9,2) NOT NULL,
        [HasClass] bit NOT NULL,
        CONSTRAINT [PK_ProgramPlannedDay] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProgramHours] CHECK (CAST([Hours] AS decimal(9,2)) > 0 AND CAST([Hours] AS decimal(9,2)) <= 12),
        CONSTRAINT [FK_ProgramPlannedDay_ProgramMonthlyPlan_PlanId] FOREIGN KEY ([PlanId]) REFERENCES [ProgramMonthlyPlan] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramTaskEvaluation] (
        [Id] uniqueidentifier NOT NULL,
        [TaskId] uniqueidentifier NOT NULL,
        [By] uniqueidentifier NOT NULL,
        [At] datetime2 NOT NULL,
        [Note] nvarchar(max) NOT NULL,
        [Completed] bit NOT NULL,
        CONSTRAINT [PK_ProgramTaskEvaluation] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProgramTaskEvaluation_ProgramProgramTask_TaskId] FOREIGN KEY ([TaskId]) REFERENCES [ProgramProgramTask] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE TABLE [ProgramProgramAttendance] (
        [Id] uniqueidentifier NOT NULL,
        [PlannedDayId] uniqueidentifier NOT NULL,
        [WindowId] uniqueidentifier NULL,
        [At] datetimeoffset NOT NULL,
        [Hours] decimal(9,2) NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [CorrectedBy] uniqueidentifier NULL,
        CONSTRAINT [PK_ProgramProgramAttendance] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProgramActualHours] CHECK (CAST([Hours] AS decimal(9,2)) >= 0 AND CAST([Hours] AS decimal(9,2)) <= 12),
        CONSTRAINT [FK_ProgramProgramAttendance_ProgramPlannedDay_PlannedDayId] FOREIGN KEY ([PlannedDayId]) REFERENCES [ProgramPlannedDay] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProgramProgramAttendance_ProgramQrWindow_WindowId] FOREIGN KEY ([WindowId]) REFERENCES [ProgramQrWindow] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE INDEX [IX_ProgramAdvisorAssignment_ParticipationId] ON [ProgramAdvisorAssignment] ([ParticipationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramMonthlyPlan_ParticipationId_Year_Month] ON [ProgramMonthlyPlan] ([ParticipationId], [Year], [Month]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE INDEX [IX_ProgramParticipation_StudentId] ON [ProgramParticipation] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramPlannedDay_PlanId_Date] ON [ProgramPlannedDay] ([PlanId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramProgramAttendance_PlannedDayId] ON [ProgramProgramAttendance] ([PlannedDayId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE INDEX [IX_ProgramProgramAttendance_WindowId] ON [ProgramProgramAttendance] ([WindowId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE INDEX [IX_ProgramProgramLeave_ParticipationId] ON [ProgramProgramLeave] ([ParticipationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE INDEX [IX_ProgramProgramNotice_ParticipationId] ON [ProgramProgramNotice] ([ParticipationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramProgramStudent_Email] ON [ProgramProgramStudent] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramProgramStudent_StudentNo] ON [ProgramProgramStudent] ([StudentNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramProgramStudent_TcNo] ON [ProgramProgramStudent] ([TcNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE INDEX [IX_ProgramProgramTask_ParticipationId] ON [ProgramProgramTask] ([ParticipationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    CREATE INDEX [IX_ProgramTaskEvaluation_TaskId] ON [ProgramTaskEvaluation] ([TaskId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020111258_ProgramInitial'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020111258_ProgramInitial', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    ALTER TABLE [ProgramProgramStudent] ADD [DepartmentId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    ALTER TABLE [ProgramProgramLeave] ADD [DocumentName] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    ALTER TABLE [ProgramProgramLeave] ADD [DocumentPath] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    ALTER TABLE [ProgramParticipation] ADD [UnitId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    CREATE TABLE [ProgramProgramDepartment] (
        [Id] uniqueidentifier NOT NULL,
        [Faculty] nvarchar(200) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_ProgramProgramDepartment] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    CREATE TABLE [ProgramProgramWorkUnit] (
        [Id] uniqueidentifier NOT NULL,
        [Faculty] nvarchar(200) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_ProgramProgramWorkUnit] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    CREATE INDEX [IX_ProgramProgramStudent_DepartmentId] ON [ProgramProgramStudent] ([DepartmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    CREATE INDEX [IX_ProgramParticipation_UnitId] ON [ProgramParticipation] ([UnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramProgramDepartment_Faculty_Name] ON [ProgramProgramDepartment] ([Faculty], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramProgramWorkUnit_Faculty_Name] ON [ProgramProgramWorkUnit] ([Faculty], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    ALTER TABLE [ProgramParticipation] ADD CONSTRAINT [FK_ProgramParticipation_ProgramProgramWorkUnit_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [ProgramProgramWorkUnit] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    ALTER TABLE [ProgramProgramStudent] ADD CONSTRAINT [FK_ProgramProgramStudent_ProgramProgramDepartment_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [ProgramProgramDepartment] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020112750_ProgramCatalogAndDocuments'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020112750_ProgramCatalogAndDocuments', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020113109_ProgramExamDeclarations'
)
BEGIN
    ALTER TABLE [ProgramProgramPolicy] ADD [MaxPlanningMonthsAhead] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020113109_ProgramExamDeclarations'
)
BEGIN
    CREATE TABLE [ProgramPlanExcludedDay] (
        [Id] uniqueidentifier NOT NULL,
        [PlanId] uniqueidentifier NOT NULL,
        [Date] date NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_ProgramPlanExcludedDay] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProgramPlanExcludedDay_ProgramMonthlyPlan_PlanId] FOREIGN KEY ([PlanId]) REFERENCES [ProgramMonthlyPlan] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020113109_ProgramExamDeclarations'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramPlanExcludedDay_PlanId_Date] ON [ProgramPlanExcludedDay] ([PlanId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020113109_ProgramExamDeclarations'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020113109_ProgramExamDeclarations', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020192505_ProgramIdentityMapping'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020192505_ProgramIdentityMapping', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261020193611_ProgramAccountRelations'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020193611_ProgramAccountRelations', N'9.0.0');
END;

COMMIT;
GO

