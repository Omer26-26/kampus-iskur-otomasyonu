BEGIN TRANSACTION;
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

