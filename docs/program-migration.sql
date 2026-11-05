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

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023110359_WorkUnitAttendanceLocation'
)
BEGIN
    ALTER TABLE [ProgramProgramWorkUnit] ADD [Latitude] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023110359_WorkUnitAttendanceLocation'
)
BEGIN
    ALTER TABLE [ProgramProgramWorkUnit] ADD [Longitude] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023110359_WorkUnitAttendanceLocation'
)
BEGIN
    ALTER TABLE [ProgramProgramWorkUnit] ADD [RadiusMeters] float NOT NULL DEFAULT 50.0E0;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023110359_WorkUnitAttendanceLocation'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023110359_WorkUnitAttendanceLocation', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    ALTER TABLE [ProgramQrWindow] ADD [GroupId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    ALTER TABLE [ProgramQrWindow] ADD [Operation] nvarchar(10) NOT NULL DEFAULT N'Entry';
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    ALTER TABLE [ProgramProgramAudit] ADD [Faculty] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    ALTER TABLE [ProgramProgramAudit] ADD [RequestId] nvarchar(128) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    ALTER TABLE [ProgramProgramAttendance] ADD [CampusId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    ALTER TABLE [ProgramProgramAttendance] ADD [CheckoutAt] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    ALTER TABLE [ProgramProgramAttendance] ADD [CheckoutWindowId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    ALTER TABLE [ProgramProgramAttendance] ADD [State] nvarchar(20) NOT NULL DEFAULT N'Legacy';
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    CREATE TABLE [ProgramAttendanceCampus] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [IsMainCampus] bit NOT NULL,
        [Active] bit NOT NULL,
        [Latitude] float NULL,
        [Longitude] float NULL,
        [RadiusMeters] float NOT NULL,
        [BoundaryJson] nvarchar(max) NOT NULL,
        [Source] nvarchar(1000) NOT NULL,
        [Revision] int NOT NULL,
        CONSTRAINT [PK_ProgramAttendanceCampus] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    CREATE TABLE [ProgramFacultyCampus] (
        [Faculty] nvarchar(200) NOT NULL,
        [CampusId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_ProgramFacultyCampus] PRIMARY KEY ([Faculty]),
        CONSTRAINT [FK_ProgramFacultyCampus_ProgramAttendanceCampus_CampusId] FOREIGN KEY ([CampusId]) REFERENCES [ProgramAttendanceCampus] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Active', N'BoundaryJson', N'IsMainCampus', N'Latitude', N'Longitude', N'Name', N'RadiusMeters', N'Revision', N'Source') AND [object_id] = OBJECT_ID(N'[ProgramAttendanceCampus]'))
        SET IDENTITY_INSERT [ProgramAttendanceCampus] ON;
    EXEC(N'INSERT INTO [ProgramAttendanceCampus] ([Id], [Active], [BoundaryJson], [IsMainCampus], [Latitude], [Longitude], [Name], [RadiusMeters], [Revision], [Source])
    VALUES (''123f0802-59a8-2f89-763a-1422fdff3fa9'', CAST(1 AS bit), N''[[36.3276902,33.8768532],[36.3273785,33.8762479],[36.3272226,33.876367],[36.3270507,33.8760197],[36.3275943,33.8755335],[36.3281259,33.8764117],[36.3276902,33.8768532]]'', CAST(0 AS bit), NULL, NULL, N''Silifke Taşucu Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://www.openstreetmap.org/way/371448946 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı''),
    (''17512606-8a16-9e94-31d3-4eb6a9329578'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Kulu Sağlık Bilimleri Fakültesi yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''20d23ab6-9d23-db61-845e-2f8fcff972a7'', CAST(1 AS bit), N''[[37.6525231,31.7031348],[37.6532424,31.7033367],[37.6536721,31.7035333],[37.65422,31.7038794],[37.6547306,31.7040446],[37.6549921,31.7040524],[37.6548801,31.7031716],[37.654961,31.7030851],[37.654494,31.7022907],[37.6546372,31.701984],[37.6544629,31.7015199],[37.6541951,31.7011424],[37.6541328,31.7011188],[37.6537474,31.7015308],[37.6532486,31.7019289],[37.6526408,31.7027607],[37.6525231,31.7031348]]'', CAST(0 AS bit), NULL, NULL, N''Beyşehir Ali Akkanat Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://www.openstreetmap.org/way/852065324 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı''),
    (''21812b14-12f6-935f-359d-fd84549ab892'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''İlahiyat Fakültesi yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''25b1a6e2-4de3-ff0b-7bd4-0e7ed056cee9'', CAST(1 AS bit), N''[[38.645274,32.9229114],[38.6445919,32.9234391],[38.6444925,32.924134],[38.6452768,32.9243524],[38.6457713,32.924003],[38.6457855,32.9239157],[38.645274,32.9229114]]'', CAST(0 AS bit), NULL, NULL, N''Cihanbeyli Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://www.openstreetmap.org/way/291290098 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı''),
    (''366c5480-b899-ec32-7e3f-78adaf23b1b4'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Yunak Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''4fa424a2-7f59-792a-1a30-0d923b27a235'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Kadınhanı Faik İçil Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''5d3c6813-aae4-7918-ad3a-e27d6012e7d9'', CAST(1 AS bit), N''[[38.009182,32.5170368],[38.008952,32.5138879],[38.0083714,32.5127789],[38.0075855,32.5113382],[38.0107435,32.5054449],[38.0114575,32.5043437],[38.0120574,32.5036283],[38.015951,32.4989847],[38.0172654,32.4963607],[38.0193134,32.4934479],[38.0210884,32.4935938],[38.0273253,32.4966681],[38.031307,32.4976969],[38.0335173,32.4989451],[38.0379837,32.499868],[38.039301,32.505344],[38.0393515,32.5084394],[38.0395701,32.5126942],[38.0397057,32.5163571],[38.0337817,32.5164133],[38.0277728,32.5162356],[38.0187633,32.5163466],[38.0169123,32.5161946],[38.0152091,32.5167203],[38.0136526,32.5157214],[38.010226,32.5159639],[38.009964,32.5161195],[38.0100781,32.5166827],[38.0097146,32.51679],[38.0097484,32.5172085],[38.0094314,32.5172836],[38.0094356,32.5170046],[38.009182,32.5170368]]'', CAST(1 AS bit), NULL, NULL, N''Alaeddin Keykubat Kampüsü'', 100.0E0, 1, N''OpenStreetMap way/127157586 v12 (2026-04-14), yaklaşık harita sınırı; © OpenStreetMap contributors, ODbL 1.0; https://www.openstreetmap.org/way/127157586''),
    (''61dbd75b-add0-17af-5174-b4dd060557b8'', CAST(1 AS bit), N'''', CAST(0 AS bit), 38.402110700000001E0, 31.4271317E0, N''Akşehir Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://www.openstreetmap.org/node/10297488309; Kozağaç Cad. 132/1 resmî okul adresiyle eşleştirme; yaklaşık 100 m alan. © OpenStreetMap contributors, ODbL 1.0''),
    (''67d673e6-ad2c-5bde-4f60-0ab84152c561'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Hadim Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''6bbe88c3-ef45-5aba-4ebb-61542835d0b1'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Eğitim Fakültesi yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''799d7c7d-8e30-57fd-8f7c-c5f7e3a64466'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Ilgın Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''7a751803-0c60-336b-9ae5-66c3afe623de'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Çumra Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''801fffb8-e0a5-3724-183d-d8a761498c4e'', CAST(1 AS bit), N''[[37.7104107,33.5417379],[37.7103882,33.5417853],[37.7103545,33.5418205],[37.7103261,33.5418357],[37.7102956,33.5418418],[37.7102695,33.5418397],[37.7102443,33.541831],[37.7096829,33.5416022],[37.7102227,33.540141],[37.7102719,33.5400865],[37.7103316,33.540053],[37.7103657,33.5400447],[37.7104042,33.5400437],[37.7104414,33.540051],[37.7104759,33.5400657],[37.7105077,33.5400871],[37.7105339,33.5401123],[37.7105569,33.5401422],[37.7108235,33.540707],[37.7108292,33.5407219],[37.7108315,33.5407382],[37.7108304,33.5407547],[37.710826,33.5407703],[37.7108177,33.540785],[37.7107196,33.5409499],[37.7106615,33.5410474],[37.7106027,33.5411872],[37.7105104,33.5414278],[37.7104107,33.5417379]]'', CAST(0 AS bit), NULL, NULL, N''Karapınar Aydoğanlar Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://www.openstreetmap.org/way/1372156876 v2; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı''),
    (''8dd41b07-42f5-0575-98b5-54934d8bbdf5'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Atçılık Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''a7fccf76-2078-8943-b074-393d317b2941'', CAST(1 AS bit), N'''', CAST(0 AS bit), 38.402110700000001E0, 31.4271317E0, N''Akşehir İktisadi ve İdari Bilimler Fakültesi yerleşkesi'', 100.0E0, 1, N''https://www.openstreetmap.org/node/10297488309; Kozağaç Cad. 132/1 resmî okul adresiyle eşleştirme; yaklaşık 100 m alan. © OpenStreetMap contributors, ODbL 1.0''),
    (''a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Kulu Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''b749400d-dbcc-febd-28ce-8b136af44804'', CAST(1 AS bit), N''[[37.6525231,31.7031348],[37.6532424,31.7033367],[37.6536721,31.7035333],[37.65422,31.7038794],[37.6547306,31.7040446],[37.6549921,31.7040524],[37.6548801,31.7031716],[37.654961,31.7030851],[37.654494,31.7022907],[37.6546372,31.701984],[37.6544629,31.7015199],[37.6541951,31.7011424],[37.6541328,31.7011188],[37.6537474,31.7015308],[37.6532486,31.7019289],[37.6526408,31.7027607],[37.6525231,31.7031348]]'', CAST(0 AS bit), NULL, NULL, N''Beyşehir Ali Akkanat Turizm Fakültesi yerleşkesi'', 100.0E0, 1, N''https://www.openstreetmap.org/way/852065324 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı''),
    (''bdacd6ef-8410-3bc5-caee-5c6522b94537'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Güneysınır Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''c8dfb2fc-7dd7-05c3-91aa-fbeeb3f0bb0a'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Taşkent Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''ca3ad080-9d7d-ce34-c746-1f99504eb9b1'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Lisansüstü Eğitim Enstitüsü / Diğer yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''ccfd4144-9206-cb84-c182-407e0292a8f1'', CAST(1 AS bit), N''[[37.6525231,31.7031348],[37.6532424,31.7033367],[37.6536721,31.7035333],[37.65422,31.7038794],[37.6547306,31.7040446],[37.6549921,31.7040524],[37.6548801,31.7031716],[37.654961,31.7030851],[37.654494,31.7022907],[37.6546372,31.701984],[37.6544629,31.7015199],[37.6541951,31.7011424],[37.6541328,31.7011188],[37.6537474,31.7015308],[37.6532486,31.7019289],[37.6526408,31.7027607],[37.6525231,31.7031348]]'', CAST(0 AS bit), NULL, NULL, N''Beyşehir Ali Akkanat İşletme Fakültesi yerleşkesi'', 100.0E0, 1, N''https://www.openstreetmap.org/way/852065324 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı''),
    (''cd743b88-9eff-b08b-ca68-c2ed2ceddf2a'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Doğanhisar Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''d2b2580f-1228-194a-13f7-0024dad8f996'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Sarayönü Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''d42802c2-9bbf-1d2a-4d3d-6d82687e15e2'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Bozkır Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''d8ec6f16-7c4f-32ea-0cab-cc949b76c261'', CAST(1 AS bit), N''[[37.4576949,32.3615384],[37.4583847,32.3629734],[37.459709,32.3619112],[37.4592641,32.3605245],[37.4594748,32.3604253],[37.4593428,32.3601678],[37.4588957,32.3603502],[37.4585934,32.3593122],[37.4570178,32.3600256],[37.4576949,32.3615384]]'', CAST(0 AS bit), NULL, NULL, N''Akören Ali Rıza Ercan Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://www.openstreetmap.org/way/739659087 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı''),
    (''f84aee2d-1271-ea99-789d-2920ccbc1f03'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Teknik Bilimler Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''fbc27b84-48b3-1340-cda5-a81a36e26019'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Huğlu Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor''),
    (''fdf5a6c2-7a89-b2e2-8db6-22552894b0e5'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Akşehir Mühendislik ve Mimarlık Fakültesi yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Active', N'BoundaryJson', N'IsMainCampus', N'Latitude', N'Longitude', N'Name', N'RadiusMeters', N'Revision', N'Source') AND [object_id] = OBJECT_ID(N'[ProgramAttendanceCampus]'))
        SET IDENTITY_INSERT [ProgramAttendanceCampus] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Faculty', N'CampusId') AND [object_id] = OBJECT_ID(N'[ProgramFacultyCampus]'))
        SET IDENTITY_INSERT [ProgramFacultyCampus] ON;
    EXEC(N'INSERT INTO [ProgramFacultyCampus] ([Faculty], [CampusId])
    VALUES (N''Adalet Meslek Yüksekokulu'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Akören Ali Rıza Ercan Meslek Yüksekokulu'', ''d8ec6f16-7c4f-32ea-0cab-cc949b76c261''),
    (N''Akşehir İktisadi ve İdari Bilimler Fakültesi'', ''a7fccf76-2078-8943-b074-393d317b2941''),
    (N''Akşehir Meslek Yüksekokulu'', ''61dbd75b-add0-17af-5174-b4dd060557b8''),
    (N''Akşehir Mühendislik ve Mimarlık Fakültesi'', ''fdf5a6c2-7a89-b2e2-8db6-22552894b0e5''),
    (N''Atçılık Meslek Yüksekokulu'', ''8dd41b07-42f5-0575-98b5-54934d8bbdf5''),
    (N''Beyşehir Ali Akkanat İşletme Fakültesi'', ''ccfd4144-9206-cb84-c182-407e0292a8f1''),
    (N''Beyşehir Ali Akkanat Meslek Yüksekokulu'', ''20d23ab6-9d23-db61-845e-2f8fcff972a7''),
    (N''Beyşehir Ali Akkanat Turizm Fakültesi'', ''b749400d-dbcc-febd-28ce-8b136af44804''),
    (N''Bozkır Meslek Yüksekokulu'', ''d42802c2-9bbf-1d2a-4d3d-6d82687e15e2''),
    (N''Cihanbeyli Meslek Yüksekokulu'', ''25b1a6e2-4de3-ff0b-7bd4-0e7ed056cee9''),
    (N''Çumra Meslek Yüksekokulu'', ''7a751803-0c60-336b-9ae5-66c3afe623de''),
    (N''Diş Hekimliği Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Doğanhisar Meslek Yüksekokulu'', ''cd743b88-9eff-b08b-ca68-c2ed2ceddf2a''),
    (N''Eczacılık Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Edebiyat Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Eğitim Fakültesi'', ''6bbe88c3-ef45-5aba-4ebb-61542835d0b1''),
    (N''Fen Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Güneysınır Meslek Yüksekokulu'', ''bdacd6ef-8410-3bc5-caee-5c6522b94537''),
    (N''Güzel Sanatlar Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Hadim Meslek Yüksekokulu'', ''67d673e6-ad2c-5bde-4f60-0ab84152c561''),
    (N''Hemşirelik Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Huğlu Meslek Yüksekokulu'', ''fbc27b84-48b3-1340-cda5-a81a36e26019''),
    (N''Hukuk Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Ilgın Meslek Yüksekokulu'', ''799d7c7d-8e30-57fd-8f7c-c5f7e3a64466''),
    (N''İktisadi ve İdari Bilimler Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''İlahiyat Fakültesi'', ''21812b14-12f6-935f-359d-fd84549ab892''),
    (N''İletişim Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Kadınhanı Faik İçil Meslek Yüksekokulu'', ''4fa424a2-7f59-792a-1a30-0d923b27a235''),
    (N''Karapınar Aydoğanlar Meslek Yüksekokulu'', ''801fffb8-e0a5-3724-183d-d8a761498c4e''),
    (N''Kulu Meslek Yüksekokulu'', ''a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe''),
    (N''Kulu Sağlık Bilimleri Fakültesi'', ''17512606-8a16-9e94-31d3-4eb6a9329578''),
    (N''Lisansüstü Eğitim Enstitüsü / Diğer'', ''ca3ad080-9d7d-ce34-c746-1f99504eb9b1''),
    (N''Mimarlık ve Tasarım Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Sağlık Bilimleri Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Sağlık Hizmetleri Meslek Yüksekokulu'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Sarayönü Meslek Yüksekokulu'', ''d2b2580f-1228-194a-13f7-0024dad8f996''),
    (N''Silifke Taşucu Meslek Yüksekokulu'', ''123f0802-59a8-2f89-763a-1422fdff3fa9''),
    (N''Sosyal Bilimler Meslek Yüksekokulu'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Spor Bilimleri Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Tasarım Meslek Yüksekokulu'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Taşkent Meslek Yüksekokulu'', ''c8dfb2fc-7dd7-05c3-91aa-fbeeb3f0bb0a'');
    INSERT INTO [ProgramFacultyCampus] ([Faculty], [CampusId])
    VALUES (N''Teknik Bilimler Meslek Yüksekokulu'', ''f84aee2d-1271-ea99-789d-2920ccbc1f03''),
    (N''Teknoloji Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Tıp Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Turizm Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Veteriner Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Yunak Meslek Yüksekokulu'', ''366c5480-b899-ec32-7e3f-78adaf23b1b4''),
    (N''Ziraat Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Faculty', N'CampusId') AND [object_id] = OBJECT_ID(N'[ProgramFacultyCampus]'))
        SET IDENTITY_INSERT [ProgramFacultyCampus] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    EXEC(N'ALTER TABLE [ProgramQrWindow] ADD CONSTRAINT [CK_QrOperation] CHECK ([Operation] IN (''Entry'',''Exit''))');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    CREATE INDEX [IX_ProgramProgramAttendance_CampusId] ON [ProgramProgramAttendance] ([CampusId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    CREATE INDEX [IX_ProgramProgramAttendance_CheckoutWindowId] ON [ProgramProgramAttendance] ([CheckoutWindowId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    EXEC(N'ALTER TABLE [ProgramProgramAttendance] ADD CONSTRAINT [CK_AttendanceLifecycle] CHECK ([State] IN (''Legacy'',''Open'',''Complete'',''Corrected'') AND ([State] <> ''Open'' OR ([CheckoutAt] IS NULL AND CAST([Hours] AS decimal(9,2)) = 0)) AND ([State] <> ''Complete'' OR [CheckoutAt] IS NOT NULL) AND ([CheckoutAt] IS NULL OR [CheckoutAt] > [At]))');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramAttendanceCampus_Name] ON [ProgramAttendanceCampus] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    CREATE INDEX [IX_ProgramFacultyCampus_CampusId] ON [ProgramFacultyCampus] ([CampusId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    ALTER TABLE [ProgramProgramAttendance] ADD CONSTRAINT [FK_ProgramProgramAttendance_ProgramAttendanceCampus_CampusId] FOREIGN KEY ([CampusId]) REFERENCES [ProgramAttendanceCampus] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    ALTER TABLE [ProgramProgramAttendance] ADD CONSTRAINT [FK_ProgramProgramAttendance_ProgramQrWindow_CheckoutWindowId] FOREIGN KEY ([CheckoutWindowId]) REFERENCES [ProgramQrWindow] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113317_CampusEntryExitAttendance'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023113317_CampusEntryExitAttendance', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113734_CurrentAcademicSchoolNames'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Active', N'BoundaryJson', N'IsMainCampus', N'Latitude', N'Longitude', N'Name', N'RadiusMeters', N'Revision', N'Source') AND [object_id] = OBJECT_ID(N'[ProgramAttendanceCampus]'))
        SET IDENTITY_INSERT [ProgramAttendanceCampus] ON;
    EXEC(N'INSERT INTO [ProgramAttendanceCampus] ([Id], [Active], [BoundaryJson], [IsMainCampus], [Latitude], [Longitude], [Name], [RadiusMeters], [Revision], [Source])
    VALUES (''881c42c3-b399-20d1-9e5f-9bc8015e1b27'', CAST(1 AS bit), N'''', CAST(0 AS bit), NULL, NULL, N''Siber Güvenlik Meslek Yüksekokulu yerleşkesi'', 100.0E0, 1, N''https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Active', N'BoundaryJson', N'IsMainCampus', N'Latitude', N'Longitude', N'Name', N'RadiusMeters', N'Revision', N'Source') AND [object_id] = OBJECT_ID(N'[ProgramAttendanceCampus]'))
        SET IDENTITY_INSERT [ProgramAttendanceCampus] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113734_CurrentAcademicSchoolNames'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Faculty', N'CampusId') AND [object_id] = OBJECT_ID(N'[ProgramFacultyCampus]'))
        SET IDENTITY_INSERT [ProgramFacultyCampus] ON;
    EXEC(N'INSERT INTO [ProgramFacultyCampus] ([Faculty], [CampusId])
    VALUES (N''Nezahat Keleşoğlu Diş Hekimliği Fakültesi'', ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''),
    (N''Siber Güvenlik Meslek Yüksekokulu'', ''881c42c3-b399-20d1-9e5f-9bc8015e1b27'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Faculty', N'CampusId') AND [object_id] = OBJECT_ID(N'[ProgramFacultyCampus]'))
        SET IDENTITY_INSERT [ProgramFacultyCampus] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023113734_CurrentAcademicSchoolNames'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023113734_CurrentAcademicSchoolNames', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023114551_KuluBozkirCampusLocations'
)
BEGIN
    IF (SELECT COUNT(*) FROM ProgramAttendanceCampus WHERE Id IN ('a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe','d42802c2-9bbf-1d2a-4d3d-6d82687e15e2')) <> 2
        THROW 51000, N'Kulu ve Bozkır yerleşke kayıtları bulunamadı.', 1;
    IF EXISTS (SELECT 1 FROM ProgramAttendanceCampus WHERE Id IN ('a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe','d42802c2-9bbf-1d2a-4d3d-6d82687e15e2') AND (Latitude IS NOT NULL OR Longitude IS NOT NULL OR BoundaryJson <> N'' OR Revision <> 1 OR RadiusMeters <> 100))
        THROW 51000, N'Yerleşke ayarı daha önce düzenlenmiş; mevcut ayarı otomatik değiştirmek yerine yetkili incelemesi gerekir.', 1;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023114551_KuluBozkirCampusLocations'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Latitude] = 39.0654094E0, [Longitude] = 33.056861599999998E0, [Revision] = 2, [Source] = N''Kullanıcının paylaştığı Google Maps okul işareti: https://www.google.com/maps/search/?api=1&query=39.0654094,33.0568616 ; 100 m başlangıç alanı''
    WHERE [Id] = ''a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023114551_KuluBozkirCampusLocations'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Latitude] = 37.194035999999997E0, [Longitude] = 32.227370999999998E0, [Revision] = 2, [Source] = N''Kullanıcının paylaştığı Google Maps okul işareti: https://www.google.com/maps/search/?api=1&query=37.194036,32.227371 ; 100 m başlangıç alanı''
    WHERE [Id] = ''d42802c2-9bbf-1d2a-4d3d-6d82687e15e2'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023114551_KuluBozkirCampusLocations'
)
BEGIN
    INSERT ProgramProgramAudit ([At], Actor, Faculty, RequestId, [Action], Record, Detail)
    SELECT SYSUTCDATETIME(), N'Kullanıcı talebiyle konum kurulumu', REPLACE(c.Name,N' yerleşkesi',N''),
        N'20261023114551_KuluBozkirCampusLocations', N'Yerleşke alanı değişikliği', CONVERT(nvarchar(36),c.Id),
        (SELECT N'Kullanıcının paylaştığı Google Maps okul işareti eklendi.' AS Reason,
            CAST(NULL AS float) AS PreviousLatitude, CAST(NULL AS float) AS PreviousLongitude, 1 AS PreviousRevision,
            c.Latitude, c.Longitude, c.RadiusMeters, c.Revision, c.Source FOR JSON PATH, INCLUDE_NULL_VALUES, WITHOUT_ARRAY_WRAPPER)
    FROM ProgramAttendanceCampus c WHERE c.Id IN ('a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe','d42802c2-9bbf-1d2a-4d3d-6d82687e15e2');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023114551_KuluBozkirCampusLocations'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023114551_KuluBozkirCampusLocations', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    INSERT ProgramProgramAudit ([At],Actor,Faculty,RequestId,[Action],Record,Detail)
    SELECT SYSUTCDATETIME(),N'Kullanıcı talebiyle fakülte kapsamı düzenlemesi',f.Faculty,
        N'20261023135221_LimitAttendanceTo24Faculties',N'Yerleşke kapsamı önceki durum',f.Faculty,
        (SELECT N'Kapsam kullanıcı tarafından verilen 24 fakülteyle sınırlandırılıyor; geçmiş devam kayıtları korunur.' AS Reason,
            f.CampusId,c.Name,c.Active,c.Latitude,c.Longitude,c.RadiusMeters,c.Revision FOR JSON PATH,INCLUDE_NULL_VALUES,WITHOUT_ARRAY_WRAPPER)
    FROM ProgramFacultyCampus f JOIN ProgramAttendanceCampus c ON c.Id=f.CampusId;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Adalet Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Akören Ali Rıza Ercan Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Akşehir Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Atçılık Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Beyşehir Ali Akkanat Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Bozkır Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Cihanbeyli Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Çumra Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Doğanhisar Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Güneysınır Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Hadim Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Huğlu Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Ilgın Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Kadınhanı Faik İçil Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Karapınar Aydoğanlar Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Kulu Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Lisansüstü Eğitim Enstitüsü / Diğer'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Nezahat Keleşoğlu Diş Hekimliği Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Sağlık Hizmetleri Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Sarayönü Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Siber Güvenlik Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Silifke Taşucu Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Sosyal Bilimler Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Tasarım Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Taşkent Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Teknik Bilimler Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'DELETE FROM [ProgramFacultyCampus]
    WHERE [Faculty] = N''Yunak Meslek Yüksekokulu'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''123f0802-59a8-2f89-763a-1422fdff3fa9'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Latitude] = 39.0654094E0, [Longitude] = 33.056861599999998E0, [Revision] = 2, [Source] = N''Kullanıcının paylaştığı Google Maps okul işareti: https://www.google.com/maps/search/?api=1&query=39.0654094,33.0568616 ; 100 m başlangıç alanı''
    WHERE [Id] = ''17512606-8a16-9e94-31d3-4eb6a9329578'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''20d23ab6-9d23-db61-845e-2f8fcff972a7'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''21812b14-12f6-935f-359d-fd84549ab892'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''25b1a6e2-4de3-ff0b-7bd4-0e7ed056cee9'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''366c5480-b899-ec32-7e3f-78adaf23b1b4'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''4fa424a2-7f59-792a-1a30-0d923b27a235'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''61dbd75b-add0-17af-5174-b4dd060557b8'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''67d673e6-ad2c-5bde-4f60-0ab84152c561'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''6bbe88c3-ef45-5aba-4ebb-61542835d0b1'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''799d7c7d-8e30-57fd-8f7c-c5f7e3a64466'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''7a751803-0c60-336b-9ae5-66c3afe623de'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''801fffb8-e0a5-3724-183d-d8a761498c4e'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''881c42c3-b399-20d1-9e5f-9bc8015e1b27'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''8dd41b07-42f5-0575-98b5-54934d8bbdf5'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''bdacd6ef-8410-3bc5-caee-5c6522b94537'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''c8dfb2fc-7dd7-05c3-91aa-fbeeb3f0bb0a'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''ca3ad080-9d7d-ce34-c746-1f99504eb9b1'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''cd743b88-9eff-b08b-ca68-c2ed2ceddf2a'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''d2b2580f-1228-194a-13f7-0024dad8f996'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''d42802c2-9bbf-1d2a-4d3d-6d82687e15e2'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''d8ec6f16-7c4f-32ea-0cab-cc949b76c261'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''f84aee2d-1271-ea99-789d-2920ccbc1f03'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Active] = CAST(0 AS bit)
    WHERE [Id] = ''fbc27b84-48b3-1340-cda5-a81a36e26019'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramAttendanceCampus] SET [Latitude] = 38.3752359E0, [Longitude] = 31.421326499999999E0, [Revision] = 2, [Source] = N''Kullanıcının paylaştığı Google Maps okul işareti: https://www.google.com/maps/search/?api=1&query=38.3752359,31.4213265 ; 100 m başlangıç alanı''
    WHERE [Id] = ''fdf5a6c2-7a89-b2e2-8db6-22552894b0e5'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [CampusId] = ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''
    WHERE [Faculty] = N''Eğitim Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [CampusId] = ''5d3c6813-aae4-7918-ad3a-e27d6012e7d9''
    WHERE [Faculty] = N''İlahiyat Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    INSERT ProgramProgramAudit ([At],Actor,Faculty,RequestId,[Action],Record,Detail)
    SELECT SYSUTCDATETIME(),N'Kullanıcı talebiyle fakülte kapsamı düzenlemesi',f.Faculty,
        N'20261023135221_LimitAttendanceTo24Faculties',N'Yerleşke kapsamı güncellendi',f.Faculty,
        (SELECT N'Yalnız 24 fakülte. Eğitim ve İlahiyat ana kampüste; Kulu konumu kullanıcının isteğiyle fakülteye uygulandı. MYO alanları arşivde pasif.' AS Reason,
            f.CampusId,c.Name,c.Active,c.Latitude,c.Longitude,c.RadiusMeters,c.Revision,c.Source FOR JSON PATH,INCLUDE_NULL_VALUES,WITHOUT_ARRAY_WRAPPER)
    FROM ProgramFacultyCampus f JOIN ProgramAttendanceCampus c ON c.Id=f.CampusId;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023135221_LimitAttendanceTo24Faculties'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023135221_LimitAttendanceTo24Faculties', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023150129_QrDailyScheduleSettings'
)
BEGIN
    CREATE TABLE [ProgramQrSchedule] (
        [Id] uniqueidentifier NOT NULL,
        [Scope] nvarchar(200) NOT NULL,
        [DayKey] nvarchar(10) NOT NULL,
        [EntryTime] time NOT NULL,
        [ExitTime] time NOT NULL,
        [WindowMinutes] int NOT NULL,
        CONSTRAINT [PK_ProgramQrSchedule] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_QrScheduleMinutes] CHECK ([WindowMinutes] BETWEEN 1 AND 120)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023150129_QrDailyScheduleSettings'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramQrSchedule_Scope_DayKey] ON [ProgramQrSchedule] ([Scope], [DayKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023150129_QrDailyScheduleSettings'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023150129_QrDailyScheduleSettings', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    ALTER TABLE [ProgramFacultyCampus] ADD [PosterId] uniqueidentifier NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''fc3287ee-67c1-ec94-07f7-21002c9381f0''
    WHERE [Faculty] = N''Akşehir İktisadi ve İdari Bilimler Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''c73a0a50-6ac0-5823-0132-32519c2c28ca''
    WHERE [Faculty] = N''Akşehir Mühendislik ve Mimarlık Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''a2175510-a721-ff69-8336-473ebf4521d7''
    WHERE [Faculty] = N''Beyşehir Ali Akkanat İşletme Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''04d5fbee-8216-82a5-b198-e297c3a2ec3a''
    WHERE [Faculty] = N''Beyşehir Ali Akkanat Turizm Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''e617b04c-40dd-2b79-0e1e-bf6d262f03d3''
    WHERE [Faculty] = N''Diş Hekimliği Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''3055e4c1-a7c6-6e3c-b77d-58a17251283e''
    WHERE [Faculty] = N''Eczacılık Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''f4ba48a6-6380-41d5-e7d3-8cf769df5e22''
    WHERE [Faculty] = N''Edebiyat Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''3a820275-51c4-cf07-be67-ee31c6390768''
    WHERE [Faculty] = N''Eğitim Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''9a85c316-ee91-4f91-8416-0f20b3399794''
    WHERE [Faculty] = N''Fen Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''bff7b4af-1032-49f9-904d-49857707a512''
    WHERE [Faculty] = N''Güzel Sanatlar Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''f322e643-2a80-35b6-6ca7-294b00d93333''
    WHERE [Faculty] = N''Hemşirelik Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''53855962-f812-e9a8-583e-acffb1e7cdb1''
    WHERE [Faculty] = N''Hukuk Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''9ab5b372-cd64-a596-7536-6dea708850f7''
    WHERE [Faculty] = N''İktisadi ve İdari Bilimler Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''c76f3592-3602-8d3f-e76b-9b568b44784a''
    WHERE [Faculty] = N''İlahiyat Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''17b4763e-5dbd-6ef4-608e-57240050ebc3''
    WHERE [Faculty] = N''İletişim Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''ca799a4e-fa99-5f88-3cf6-4864bf856a45''
    WHERE [Faculty] = N''Kulu Sağlık Bilimleri Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''58d4225d-f2e1-22a9-fa21-58487e6e1440''
    WHERE [Faculty] = N''Mimarlık ve Tasarım Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''2a37b53f-6860-3ccb-870e-1da542d8b9bb''
    WHERE [Faculty] = N''Sağlık Bilimleri Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''2032ccc6-1a6f-8ce9-c970-316cab1f3bad''
    WHERE [Faculty] = N''Spor Bilimleri Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''4ee3cbec-75e9-9f01-17ee-2c3948132c3e''
    WHERE [Faculty] = N''Teknoloji Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''d004b180-5ee9-46dc-61be-2b9c6ca9462a''
    WHERE [Faculty] = N''Tıp Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''9de61890-e7e7-81c4-eaf2-2a5cf06aa87d''
    WHERE [Faculty] = N''Turizm Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''5be4c325-0466-bcce-b6b2-2120e9706f87''
    WHERE [Faculty] = N''Veteriner Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    EXEC(N'UPDATE [ProgramFacultyCampus] SET [PosterId] = ''a0e8ebc9-53cd-dc32-d173-59678784cbc2''
    WHERE [Faculty] = N''Ziraat Fakültesi'';
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramFacultyCampus_PosterId] ON [ProgramFacultyCampus] ([PosterId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023151752_StaticFacultyQrPosters'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023151752_StaticFacultyQrPosters', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023173037_RegistrationDecisions'
)
BEGIN
    CREATE TABLE [ProgramDocumentReview] (
        [DocumentId] uniqueidentifier NOT NULL,
        [ApplicationId] uniqueidentifier NOT NULL,
        [State] nvarchar(20) NOT NULL,
        [Reason] nvarchar(2000) NOT NULL,
        [ActorId] uniqueidentifier NOT NULL,
        [At] datetime2 NOT NULL,
        CONSTRAINT [PK_ProgramDocumentReview] PRIMARY KEY ([DocumentId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023173037_RegistrationDecisions'
)
BEGIN
    CREATE TABLE [ProgramEnrollmentOverride] (
        [MemberId] uniqueidentifier NOT NULL,
        [ParticipationId] uniqueidentifier NOT NULL,
        [Start] date NOT NULL,
        [Reason] nvarchar(2000) NOT NULL,
        [ActorId] uniqueidentifier NOT NULL,
        [At] datetime2 NOT NULL,
        CONSTRAINT [PK_ProgramEnrollmentOverride] PRIMARY KEY ([MemberId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023173037_RegistrationDecisions'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023173037_RegistrationDecisions', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023174302_RegistrationDecisionIntegrity'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProgramEnrollmentOverride_ParticipationId] ON [ProgramEnrollmentOverride] ([ParticipationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023174302_RegistrationDecisionIntegrity'
)
BEGIN
    CREATE INDEX [IX_ProgramDocumentReview_ApplicationId] ON [ProgramDocumentReview] ([ApplicationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023174302_RegistrationDecisionIntegrity'
)
BEGIN
    ALTER TABLE [ProgramEnrollmentOverride] ADD CONSTRAINT [FK_ProgramEnrollmentOverride_LegacyMember_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [LegacyMember] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023174302_RegistrationDecisionIntegrity'
)
BEGIN
    ALTER TABLE [ProgramEnrollmentOverride] ADD CONSTRAINT [FK_ProgramEnrollmentOverride_ProgramParticipation_ParticipationId] FOREIGN KEY ([ParticipationId]) REFERENCES [ProgramParticipation] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261023174302_RegistrationDecisionIntegrity'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023174302_RegistrationDecisionIntegrity', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261024142012_HourlyPlannedWork'
)
BEGIN
    ALTER TABLE [ProgramPlannedDay] ADD [EndTime] time NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261024142012_HourlyPlannedWork'
)
BEGIN
    ALTER TABLE [ProgramPlannedDay] ADD [StartTime] time NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261024142012_HourlyPlannedWork'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261024142012_HourlyPlannedWork', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261102183543_ManualRegistrationPeriod'
)
BEGIN
    CREATE TABLE [ProgramManualRegistrationReview] (
        [MemberId] uniqueidentifier NOT NULL,
        [Period] nvarchar(9) NOT NULL,
        [ActorId] uniqueidentifier NOT NULL,
        [At] datetime2 NOT NULL,
        CONSTRAINT [PK_ProgramManualRegistrationReview] PRIMARY KEY ([MemberId], [Period]),
        CONSTRAINT [FK_ProgramManualRegistrationReview_LegacyMember_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [LegacyMember] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261102183543_ManualRegistrationPeriod'
)
BEGIN
    CREATE TABLE [ProgramRegistrationPeriod] (
        [Period] nvarchar(9) NOT NULL,
        [Manual] bit NOT NULL,
        CONSTRAINT [PK_ProgramRegistrationPeriod] PRIMARY KEY ([Period])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261102183543_ManualRegistrationPeriod'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Period', N'Manual') AND [object_id] = OBJECT_ID(N'[ProgramRegistrationPeriod]'))
        SET IDENTITY_INSERT [ProgramRegistrationPeriod] ON;
    EXEC(N'INSERT INTO [ProgramRegistrationPeriod] ([Period], [Manual])
    VALUES (N''2026-2027'', CAST(1 AS bit))');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Period', N'Manual') AND [object_id] = OBJECT_ID(N'[ProgramRegistrationPeriod]'))
        SET IDENTITY_INSERT [ProgramRegistrationPeriod] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261102183543_ManualRegistrationPeriod'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261102183543_ManualRegistrationPeriod', N'9.0.0');
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261105210810_AcademicCalendarEvents'
)
BEGIN
    CREATE TABLE [ProgramAcademicEvent] (
        [Id] uniqueidentifier NOT NULL,
        [ParticipationId] uniqueidentifier NOT NULL,
        [Date] date NOT NULL,
        [Kind] nvarchar(20) NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [StartTime] time NOT NULL,
        [EndTime] time NOT NULL,
        [Source] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_ProgramAcademicEvent] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProgramAcademicEvent] CHECK ([Kind] IN ('Class','Exam') AND [StartTime] < [EndTime]),
        CONSTRAINT [FK_ProgramAcademicEvent_ProgramParticipation_ParticipationId] FOREIGN KEY ([ParticipationId]) REFERENCES [ProgramParticipation] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261105210810_AcademicCalendarEvents'
)
BEGIN
    CREATE INDEX [IX_ProgramAcademicEvent_ParticipationId_Date] ON [ProgramAcademicEvent] ([ParticipationId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [ProgramMigrationHistory]
    WHERE [MigrationId] = N'20261105210810_AcademicCalendarEvents'
)
BEGIN
    INSERT INTO [ProgramMigrationHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261105210810_AcademicCalendarEvents', N'9.0.0');
END;

COMMIT;
GO

