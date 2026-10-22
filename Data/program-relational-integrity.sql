-- DbContext'ler arası ilişkiler SQL Server seviyesinde bu sürümlü betikle yönetilir.
-- Seed, silme, kural kapatma veya yetim referansı gizlice temizleme içermez.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @lock int;
    EXEC @lock=sp_getapplock @Resource=N'IskurRelationalIntegrity',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
    IF @lock<0 THROW 51000,'Schema lock could not be acquired.',1;

    IF OBJECT_ID(N'dbo.Staff',N'U') IS NULL OR OBJECT_ID(N'dbo.ProgramMonthlyPlan',N'U') IS NULL
        THROW 51000,'Install account and program schemas first.',1;

    DECLARE @relations TABLE(TableName sysname,ColumnName sysname,ConstraintName sysname);
    INSERT @relations VALUES
        (N'ProgramParticipation',N'AdvisorId',N'FK_ProgramParticipation_Staff_AdvisorId'),
        (N'ProgramAdvisorAssignment',N'AdvisorId',N'FK_ProgramAdvisorAssignment_Staff_AdvisorId'),
        (N'ProgramMonthlyPlan',N'ApprovedBy',N'FK_ProgramMonthlyPlan_Staff_ApprovedBy'),
        (N'ProgramProgramLeave',N'ReviewedBy',N'FK_ProgramProgramLeave_Staff_ReviewedBy'),
        (N'ProgramQrWindow',N'CreatedBy',N'FK_ProgramQrWindow_Staff_CreatedBy'),
        (N'ProgramProgramAttendance',N'CorrectedBy',N'FK_ProgramProgramAttendance_Staff_CorrectedBy'),
        (N'ProgramProgramTask',N'AssignedBy',N'FK_ProgramProgramTask_Staff_AssignedBy'),
        (N'ProgramTaskEvaluation',N'By',N'FK_ProgramTaskEvaluation_Staff_By'),
        (N'ProgramProgramNotice',N'By',N'FK_ProgramProgramNotice_Staff_By');

    DECLARE @table sysname,@column sysname,@name sysname,@sql nvarchar(max);
    DECLARE relations CURSOR LOCAL FAST_FORWARD FOR SELECT TableName,ColumnName,ConstraintName FROM @relations;
    OPEN relations;
    FETCH NEXT FROM relations INTO @table,@column,@name;
    WHILE @@FETCH_STATUS=0
    BEGIN
        SET @sql=N'IF EXISTS(SELECT 1 FROM dbo.'+QUOTENAME(@table)+N' t LEFT JOIN dbo.Staff s ON s.Id=t.'+QUOTENAME(@column)+N' WHERE t.'+QUOTENAME(@column)+N' IS NOT NULL AND s.Id IS NULL) THROW 51000,''Unresolved staff reference: '+@table+N'.'+@column+N'. No data was deleted.'',1;';
        EXEC sp_executesql @sql;
        IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name=@name AND parent_object_id=OBJECT_ID(N'dbo.'+@table))
        BEGIN
            SET @sql=N'ALTER TABLE dbo.'+QUOTENAME(@table)+N' WITH CHECK ADD CONSTRAINT '+QUOTENAME(@name)+N' FOREIGN KEY('+QUOTENAME(@column)+N') REFERENCES dbo.Staff(Id) ON DELETE NO ACTION;';
            EXEC sp_executesql @sql;
        END;
        SET @sql=N'ALTER TABLE dbo.'+QUOTENAME(@table)+N' WITH CHECK CHECK CONSTRAINT '+QUOTENAME(@name)+N';';
        EXEC sp_executesql @sql;
        SET @name=N'IX_Relation_'+@table+N'_'+@column;
        IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.'+@table) AND name=@name)
        BEGIN
            SET @sql=N'CREATE INDEX '+QUOTENAME(@name)+N' ON dbo.'+QUOTENAME(@table)+N'('+QUOTENAME(@column)+N');';
            EXEC sp_executesql @sql;
        END;
        FETCH NEXT FROM relations INTO @table,@column,@name;
    END;
    CLOSE relations;
    DEALLOCATE relations;

    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.ProgramMonthlyPlan') AND name=N'IX_ProgramMonthlyPlan_Year_Month_Participation')
        CREATE INDEX IX_ProgramMonthlyPlan_Year_Month_Participation ON dbo.ProgramMonthlyPlan([Year],[Month],ParticipationId);
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.ProgramParticipation') AND name=N'IX_ProgramParticipation_Student_Start')
        CREATE INDEX IX_ProgramParticipation_Student_Start ON dbo.ProgramParticipation(StudentId,[Start]);
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.ProgramAdvisorAssignment') AND name=N'IX_ProgramAdvisorAssignment_Period_From')
        CREATE INDEX IX_ProgramAdvisorAssignment_Period_From ON dbo.ProgramAdvisorAssignment(ParticipationId,[From]);
    IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.ProgramAdvisorAssignment') AND name=N'CK_ProgramAssignmentPeriod')
        ALTER TABLE dbo.ProgramAdvisorAssignment WITH CHECK ADD CONSTRAINT CK_ProgramAssignmentPeriod CHECK([Until] IS NULL OR [Until]>=[From]);

    IF OBJECT_ID(N'dbo.ProgramIntegrityHistory',N'U') IS NULL
        CREATE TABLE dbo.ProgramIntegrityHistory(VersionId nvarchar(100) NOT NULL PRIMARY KEY,AppliedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
    IF NOT EXISTS(SELECT 1 FROM dbo.ProgramIntegrityHistory WHERE VersionId=N'20261021_StaffReferencesAndHistoryIndexes')
        INSERT dbo.ProgramIntegrityHistory(VersionId) VALUES(N'20261021_StaffReferencesAndHistoryIndexes');
    COMMIT;
    PRINT 'Relational integrity: 9 trusted staff foreign keys and historical query indexes ready.';
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
