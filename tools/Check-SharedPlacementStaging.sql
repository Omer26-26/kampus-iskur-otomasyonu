-- Read-only checks for the existing live SQL Server database.
-- Run with softetro_iskur selected. Never run the empty-database pilot import here.
IF DB_NAME() <> N'softetro_iskur'
    THROW 51021, N'Wrong database: expected softetro_iskur.', 1;

SELECT DB_NAME() AS DatabaseName,
       (SELECT COUNT(*) FROM dbo.ProgramMigrationHistory
        WHERE MigrationId = N'20261130164924_TurkishPhysicalDatabaseNames') AS RequiredBaseline,
       (SELECT COUNT(*) FROM dbo.ProgramMigrationHistory
        WHERE MigrationId = N'20261201161239_PlacementCohortStaging') AS CohortMigration;

SELECT OBJECT_ID(N'dbo.ProgramPilotAktarimPaketleri', N'U') AS BatchTableId,
       OBJECT_ID(N'dbo.ProgramPilotAktarimSatirlari', N'U') AS RowTableId;

IF OBJECT_ID(N'dbo.ProgramPilotAktarimPaketleri', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.ProgramPilotAktarimSatirlari', N'U') IS NOT NULL
BEGIN
    EXEC sys.sp_executesql N'
        SELECT p.Donem, p.DosyaSha256, p.SatirSayisi,
               COUNT(r.Id) AS StagedRows,
               SUM(CASE WHEN r.Secildi = 1 THEN 1 ELSE 0 END) AS SelectedRows,
               SUM(CASE WHEN r.PilotAktif = 1 THEN 1 ELSE 0 END) AS ActiveRows,
               SUM(CASE WHEN r.PilotGirisId IS NOT NULL THEN 1 ELSE 0 END) AS PreparedLogins
        FROM dbo.ProgramPilotAktarimPaketleri AS p
        LEFT JOIN dbo.ProgramPilotAktarimSatirlari AS r ON r.PaketId = p.Id
        GROUP BY p.Id, p.Donem, p.DosyaSha256, p.SatirSayisi
        ORDER BY p.Donem DESC, p.DosyaSha256;';
END;
