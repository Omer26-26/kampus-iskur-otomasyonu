-- Yalnız kurgusal Ata önizleme veritabanına, takvimin tüm renklerini gösterecek örnekler ekler.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'KampusIskurAtaPreview%' THROW 51000, 'Önizleme veritabanı dışında veri eklenemez.', 1;
IF EXISTS (SELECT 1 FROM ProgramProgramAudit WHERE Action = N'AtaPreviewCalendarV2')
BEGIN
    PRINT 'Takvim önizleme olayları zaten mevcut.';
    RETURN;
END;
IF NOT EXISTS (SELECT 1 FROM ProgramMonthlyPlan WHERE Id = 'a8000000-0000-0000-0000-000000000001' AND State = N'Onaylandı')
    THROW 51000, 'Önce temel Ata önizleme planını oluşturun.', 1;

BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM ProgramPlanExcludedDay WHERE PlanId = 'a8000000-0000-0000-0000-000000000001' AND [Date] = '2026-10-22')
    INSERT ProgramPlanExcludedDay(Id, PlanId, [Date], Reason)
    VALUES ('aa000000-0000-0000-0000-000000000001', 'a8000000-0000-0000-0000-000000000001', '2026-10-22', N'Kurgusal sınav günü öğrenci beyanı');
IF NOT EXISTS (SELECT 1 FROM ProgramProgramHoliday WHERE [Date] = '2026-10-29')
    INSERT ProgramProgramHoliday([Date], Name) VALUES ('2026-10-29', N'Cumhuriyet Bayramı (demo takvim kaydı)');
INSERT ProgramProgramAudit(At, Actor, Action, Record, Detail)
VALUES (GETUTCDATE(), N'Kurgusal önizleme veri aracı', N'AtaPreviewCalendarV2', N'KampusIskurAtaPreview', N'Bir sınav beyanı ve bir tatil gösterim kaydı eklendi.');
COMMIT TRANSACTION;
