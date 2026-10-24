-- Yalnız kurgusal Ata önizleme planlarına temsili saatler ekler.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'KampusIskurAtaPreview%' THROW 51000, 'Önizleme veritabanı dışında veri değiştirilemez.', 1;
IF COL_LENGTH('ProgramPlannedDay', 'StartTime') IS NULL OR COL_LENGTH('ProgramPlannedDay', 'EndTime') IS NULL
    THROW 51000, 'Önce saatli plan migration''ını uygulayın.', 1;
IF EXISTS (SELECT 1 FROM ProgramProgramAudit WHERE Action = N'AtaPreviewHourlyV1')
BEGIN
    PRINT 'Saatli takvim önizleme verileri zaten mevcut.';
    RETURN;
END;
IF NOT EXISTS (SELECT 1 FROM ProgramMonthlyPlan WHERE Id = 'a8000000-0000-0000-0000-000000000001' AND State = N'Onaylandı')
    THROW 51000, 'Önce temel Ata önizleme planını oluşturun.', 1;

BEGIN TRANSACTION;
UPDATE ProgramPlannedDay
SET StartTime = CASE Slot WHEN N'Öğleden sonra' THEN '13:00' ELSE '09:00' END,
    EndTime = CASE Slot WHEN N'Tam' THEN '17:00' WHEN N'Öğleden önce' THEN '12:45' ELSE '16:45' END
WHERE PlanId IN (
    'a8000000-0000-0000-0000-000000000001',
    'a8000000-0000-0000-0000-000000000002',
    'a8000000-0000-0000-0000-000000000003',
    'a8000000-0000-0000-0000-000000000004'
) AND StartTime IS NULL AND EndTime IS NULL;
INSERT ProgramProgramAudit(At, Actor, Action, Record, Detail)
VALUES (GETUTCDATE(), N'Kurgusal önizleme veri aracı', N'AtaPreviewHourlyV1', N'KampusIskurAtaPreview', N'Yalnız sentetik planlara 09.00–17.00 ve yarım gün için örnek saatler eklendi.');
COMMIT TRANSACTION;
