-- Run in the selected database. Review the default preview, then set @Apply = 1
-- and rerun the entire batch to commit. All checks are repeated before writes.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET QUOTED_IDENTIFIER ON;
DECLARE @Apply bit = 0;

IF DB_NAME() <> N'softetro_iskur' AND DB_NAME() NOT LIKE N'IskurVerification[_]%'
    THROW 51100, N'Beklenmeyen veritabanı. İşlem durduruldu.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.ProgramMigrationHistory
    WHERE MigrationId = N'20261130164924_TurkishPhysicalDatabaseNames')
    THROW 51101, N'Türkçe fiziksel şema geçişi doğrulanamadı.', 1;

DECLARE @Now datetime2 = SYSUTCDATETIME();
DECLARE @Today date = CONVERT(date, DATEADD(hour, 3, @Now));
DECLARE @Yesterday date = DATEADD(day, -1, @Today);
DECLARE @Faculty nvarchar(200) = N'Teknoloji Fakültesi';
DECLARE @SeedLibraryId uniqueidentifier = 'f1910000-0000-4000-8000-000000000002';
DECLARE @LibraryId uniqueidentifier;
DECLARE @LibraryName nvarchar(200) = N'Demo Kütüphane';
DECLARE @TestAccountId uniqueidentifier = 'f1900000-0000-4000-8000-000000000001';
DECLARE @TestNo nvarchar(30) = N'990101901';
DECLARE @TestEmail nvarchar(150) = N'test.ogrenci1@example.invalid';
DECLARE @AtakanNo nvarchar(30) = N'990101903';
DECLARE @AtakanId uniqueidentifier = '723c2f34-9ef9-459c-9b13-74e71538e143';
DECLARE @AtakanParticipationId uniqueidentifier = 'c575aca8-471b-4487-ac87-e674195ca97f';
DECLARE @RequestId nvarchar(128) = CONVERT(nvarchar(36), NEWID());

SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @LockResult int;
    EXEC @LockResult = sys.sp_getapplock @Resource = N'iskur:retire-demo-library-20261206',
        @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
    IF @LockResult < 0
        THROW 51111, N'Demo temizliği için veritabanı kilidi alınamadı.', 1;

    IF EXISTS (SELECT 1 FROM dbo.OgrenciHesaplari
        WHERE (Id = @TestAccountId AND (OgrenciNo <> @TestNo OR OgrenciEposta <> @TestEmail
                    OR Fakulte <> @Faculty OR Ad NOT IN (N'Test', N'Test 1')
                    OR Soyad NOT IN (N'Öğrenci 1', N'Öğrenci Bir')))
           OR (Id <> @TestAccountId AND OgrenciNo = @TestNo))
        THROW 51103, N'Test Öğrenci 1 hesabının kimliği doğrulanamadı.', 1;

    IF EXISTS (SELECT 1 FROM dbo.ProgramOgrenciler
        WHERE OgrenciNo = @TestNo AND (Fakulte <> @Faculty OR Eposta <> @TestEmail
           OR Ad NOT IN (N'Test Öğrenci 1', N'Test 1 Öğrenci 1', N'Test Öğrenci Bir')))
      OR EXISTS (SELECT 1 FROM dbo.ArsivUyeler
        WHERE OgrenciNo = @TestNo AND (Fakulte <> @Faculty OR ISNULL(Eposta, N'') <> @TestEmail
           OR Ad NOT IN (N'Test', N'Test 1') OR Soyad NOT IN (N'Öğrenci 1', N'Öğrenci Bir')))
      OR EXISTS (SELECT 1 FROM dbo.OgrenciHesapBaglantilari AS link
          LEFT JOIN dbo.ProgramOgrenciler AS s ON s.Id = link.ProgramOgrenciId
          LEFT JOIN dbo.ArsivUyeler AS m ON m.Id = link.UyeId
          WHERE (link.HesapId = @TestAccountId AND
                    (s.Id IS NULL OR s.OgrenciNo <> @TestNo OR m.Id IS NULL OR m.OgrenciNo <> @TestNo))
             OR (link.HesapId <> @TestAccountId AND (s.OgrenciNo = @TestNo OR m.OgrenciNo = @TestNo)))
        THROW 51104, N'Test Öğrenci 1 profil veya hesap bağlantısı doğrulanamadı.', 1;

    IF EXISTS (SELECT 1 FROM dbo.ProgramOgrenciler
        WHERE (Id = @AtakanId AND (OgrenciNo <> @AtakanNo OR Fakulte <> @Faculty
              OR Ad NOT IN (N'Atakan Arslan', N'Atakan Arslan (demo)')))
           OR (Id <> @AtakanId AND OgrenciNo = @AtakanNo))
      OR EXISTS (SELECT 1 FROM dbo.ProgramKatilimlar
        WHERE (Id = @AtakanParticipationId AND OgrenciId <> @AtakanId)
           OR (Id <> @AtakanParticipationId AND OgrenciId = @AtakanId AND (Bitis IS NULL OR Bitis >= @Today)))
        THROW 51105, N'Atakan’ın test profili veya güncel katılımı doğrulanamadı.', 1;

    IF @Apply = 1 AND NOT EXISTS (SELECT 1 FROM dbo.ProgramKatilimlar AS p
        JOIN dbo.ProgramOgrenciler AS s ON s.Id = p.OgrenciId
        WHERE p.Id = @AtakanParticipationId AND s.Id = @AtakanId AND s.Aktif = 1
          AND p.Baslangic <= @Today AND (p.Bitis IS NULL OR p.Bitis >= @Today))
        THROW 51109, N'Atakan için aktif test katılımı bulunamadı. Hiçbir işlem yapılmadı.', 1;

    DECLARE @AtakanUnitId uniqueidentifier;
    DECLARE @AtakanUnitName nvarchar(200);
    SELECT @AtakanUnitId = BirimId, @AtakanUnitName = Birim
    FROM dbo.ProgramKatilimlar
    WHERE Id = @AtakanParticipationId AND OgrenciId = @AtakanId;

    -- Production may use a different ID than the preview seed. Resolve only an
    -- exact faculty/name match and prefer Atakan's verified dated or direct unit.
    DECLARE @Candidates table (Id uniqueidentifier PRIMARY KEY, Active bit NOT NULL, LinkedToAtakan bit NOT NULL);
    INSERT @Candidates (Id, Active, LinkedToAtakan)
    SELECT u.Id, u.Aktif,
           CASE WHEN u.Id = @AtakanUnitId OR EXISTS (SELECT 1 FROM dbo.ProgramOgrenciBirimAtamalari AS a
                WHERE a.KatilimId = @AtakanParticipationId AND a.BirimId = u.Id
                  AND (a.GecerliBitis IS NULL OR a.GecerliBitis >= @Today)) THEN 1 ELSE 0 END
    FROM dbo.ProgramCalismaBirimleri AS u
    WHERE u.Fakulte = @Faculty AND u.Ad = @LibraryName;

    DECLARE @LinkedCandidates int = (SELECT COUNT(*) FROM @Candidates WHERE LinkedToAtakan = 1);
    DECLARE @CandidateCount int = (SELECT COUNT(*) FROM @Candidates);
    IF @LinkedCandidates = 1
        SELECT @LibraryId = Id FROM @Candidates WHERE LinkedToAtakan = 1;
    ELSE IF @CandidateCount = 1
        SELECT @LibraryId = Id FROM @Candidates
        WHERE Id = @SeedLibraryId OR (@AtakanUnitId IS NULL AND
            (@AtakanUnitName = @LibraryName OR Active = 0 AND @AtakanUnitName IN (N'', N'Atanmadı')));
    IF @CandidateCount > 0 AND @LibraryId IS NULL
        THROW 51102, N'Demo Kütüphane güvenli biçimde eşleştirilemedi.', 1;

    DECLARE @Targets table (Id uniqueidentifier PRIMARY KEY, IsAtakan bit NOT NULL, LibraryAssigned bit NOT NULL);
    INSERT @Targets (Id, IsAtakan, LibraryAssigned)
    SELECT p.Id,
           CASE WHEN p.Id = @AtakanParticipationId THEN 1 ELSE 0 END,
           CASE WHEN p.BirimId = @LibraryId OR (@LibraryId IS NOT NULL AND p.BirimId IS NULL AND p.Birim = @LibraryName) OR EXISTS (
                SELECT 1 FROM dbo.ProgramOgrenciBirimAtamalari AS a
                WHERE a.KatilimId = p.Id AND a.BirimId = @LibraryId
                    AND (a.GecerliBitis IS NULL OR a.GecerliBitis >= @Today)) THEN 1 ELSE 0 END
    FROM dbo.ProgramKatilimlar AS p
    JOIN dbo.ProgramOgrenciler AS s ON s.Id = p.OgrenciId
    WHERE (s.OgrenciNo = @TestNo OR p.Id = @AtakanParticipationId)
      AND (p.Bitis IS NULL OR p.Bitis >= @Today);

    IF EXISTS (SELECT 1 FROM dbo.ProgramKatilimlar AS p JOIN @Targets AS t ON t.Id = p.Id
        WHERE t.IsAtakan = 1 AND ((p.BirimId IS NOT NULL AND (@LibraryId IS NULL OR p.BirimId <> @LibraryId))
              OR (p.BirimId IS NULL AND p.Birim NOT IN (N'', N'Atanmadı', @LibraryName))))
      OR EXISTS (SELECT 1 FROM dbo.ProgramOgrenciBirimAtamalari AS a JOIN @Targets AS t ON t.Id = a.KatilimId
        WHERE t.IsAtakan = 1 AND (@LibraryId IS NULL OR a.BirimId <> @LibraryId)
          AND (a.GecerliBitis IS NULL OR a.GecerliBitis >= @Today))
        THROW 51106, N'Atakan’ın başka birime ait güncel veya ileri tarihli ataması var.', 1;

    IF EXISTS (SELECT 1 FROM dbo.ProgramOgrenciBirimAtamalari AS a
        WHERE a.BirimId = @LibraryId AND (a.GecerliBitis IS NULL OR a.GecerliBitis >= @Today)
          AND NOT EXISTS (SELECT 1 FROM @Targets AS t WHERE t.Id = a.KatilimId))
      OR EXISTS (SELECT 1 FROM dbo.ProgramKatilimlar AS p
        WHERE (p.BirimId = @LibraryId OR (p.BirimId IS NULL AND p.Birim = @LibraryName))
          AND (p.Bitis IS NULL OR p.Bitis >= @Today)
          AND NOT EXISTS (SELECT 1 FROM @Targets AS t WHERE t.Id = p.Id))
      OR EXISTS (SELECT 1 FROM dbo.ProgramCalismaBirimleri WHERE UstBirimId = @LibraryId AND Aktif = 1)
      OR EXISTS (SELECT 1 FROM dbo.ProgramBirimPersonelAtamalari WHERE BirimId = @LibraryId
        AND (GecerliBitis IS NULL OR GecerliBitis >= @Today))
      OR EXISTS (SELECT 1 FROM dbo.ProgramQrPencereleri WHERE BirimId = @LibraryId
        AND Bitis > TODATETIMEOFFSET(@Now, '+00:00'))
        THROW 51107, N'Demo Kütüphane’de hedef dışı güncel veya ileri tarihli kayıt var.', 1;

    IF EXISTS (SELECT 1 FROM dbo.ProgramAylikPlanlar AS p
        JOIN @Targets AS t ON t.Id = p.KatilimId
        JOIN dbo.ProgramPlanliGunler AS d ON d.PlanId = p.Id
        WHERE (t.IsAtakan = 0 OR t.LibraryAssigned = 1) AND d.Tarih >= @Today AND
            (EXISTS (SELECT 1 FROM dbo.ProgramDevamKayitlari AS a WHERE a.PlanlananGunId = d.Id)
             OR EXISTS (SELECT 1 FROM dbo.ProgramImzaKayitlari AS a WHERE a.PlanlananGunId = d.Id)))
        THROW 51108, N'Bugün veya sonraki tarihler için gerçekleşmiş devam kaydı var.', 1;

    DECLARE @Assignments table (Id uniqueidentifier PRIMARY KEY, Kind nvarchar(20) NOT NULL,
        ParticipationId uniqueidentifier NOT NULL, WhoOrWhere uniqueidentifier NOT NULL,
        StartDate date NOT NULL, EndDate date NULL, AssignedBy uniqueidentifier NOT NULL,
        AssignedAt datetime2 NOT NULL);
    INSERT @Assignments
    SELECT a.Id, a.Tur, a.KatilimId, a.BirimId, a.GecerliBaslangic, a.GecerliBitis, a.AtayanId, a.AtandiZaman
    FROM dbo.ProgramOgrenciBirimAtamalari AS a JOIN @Targets AS t ON t.Id = a.KatilimId
    WHERE a.BirimId = @LibraryId AND (a.GecerliBitis IS NULL OR a.GecerliBitis >= @Today)
    UNION ALL
    SELECT a.Id, N'PersonalStaff', a.KatilimId, a.PersonelId, a.GecerliBaslangic, a.GecerliBitis, a.AtayanId, a.AtandiZaman
    FROM dbo.ProgramOgrenciSorumluAtamalari AS a JOIN @Targets AS t ON t.Id = a.KatilimId
    WHERE t.LibraryAssigned = 1 AND (a.GecerliBitis IS NULL OR a.GecerliBitis >= @Today);

    DECLARE @Programs int = (SELECT COUNT(*) FROM dbo.ProgramOgrenciler WHERE OgrenciNo = @TestNo AND Aktif = 1);
    DECLARE @Members int = (SELECT COUNT(*) FROM dbo.ArsivUyeler WHERE OgrenciNo = @TestNo AND AktifMi = 1);
    DECLARE @Libraries int = (SELECT COUNT(*) FROM dbo.ProgramCalismaBirimleri WHERE Id = @LibraryId AND Aktif = 1);
    DECLARE @AssignmentsToEnd int = (SELECT COUNT(*) FROM @Assignments WHERE StartDate < @Today);
    DECLARE @AssignmentsToCancel int = (SELECT COUNT(*) FROM @Assignments WHERE StartDate >= @Today);
    DECLARE @UnitLabels int = (SELECT COUNT(*) FROM @Targets AS t JOIN dbo.ProgramKatilimlar AS p ON p.Id = t.Id
        WHERE (t.IsAtakan = 1 AND t.LibraryAssigned = 1) OR p.BirimId = @LibraryId
           OR (p.BirimId IS NULL AND p.Birim = @LibraryName));
    DECLARE @Changes int = @Programs + @Members + @Libraries + @AssignmentsToEnd + @AssignmentsToCancel + @UnitLabels;

    IF @Apply = 1 AND @Changes > 0
    BEGIN
        -- The fixed preview account is already denied by the login and session guards.
        UPDATE dbo.ProgramOgrenciler SET Aktif = 0 WHERE OgrenciNo = @TestNo AND Aktif = 1;
        UPDATE dbo.ArsivUyeler SET AktifMi = 0 WHERE OgrenciNo = @TestNo AND AktifMi = 1;
        UPDATE dbo.ProgramCalismaBirimleri SET Aktif = 0 WHERE Id = @LibraryId AND Aktif = 1;
        UPDATE p SET BirimId = NULL, Birim = N'Atanmadı'
        FROM dbo.ProgramKatilimlar AS p JOIN @Targets AS t ON t.Id = p.Id
        WHERE (t.IsAtakan = 1 AND t.LibraryAssigned = 1) OR p.BirimId = @LibraryId
           OR (p.BirimId IS NULL AND p.Birim = @LibraryName);

        UPDATE a SET GecerliBitis = @Yesterday
        FROM dbo.ProgramOgrenciBirimAtamalari AS a JOIN @Assignments AS x ON x.Id = a.Id
        WHERE x.Kind <> N'PersonalStaff' AND x.StartDate < @Today;
        UPDATE a SET GecerliBitis = @Yesterday
        FROM dbo.ProgramOgrenciSorumluAtamalari AS a JOIN @Assignments AS x ON x.Id = a.Id
        WHERE x.Kind = N'PersonalStaff' AND x.StartDate < @Today;
        -- A cancellation is limited to named rows starting today or later, with
        -- no attendance evidence. The full before-image remains in the audit.
        DELETE a FROM dbo.ProgramOgrenciBirimAtamalari AS a JOIN @Assignments AS x ON x.Id = a.Id
        WHERE x.Kind <> N'PersonalStaff' AND x.StartDate >= @Today;
        DELETE a FROM dbo.ProgramOgrenciSorumluAtamalari AS a JOIN @Assignments AS x ON x.Id = a.Id
        WHERE x.Kind = N'PersonalStaff' AND x.StartDate >= @Today;

        INSERT dbo.ProgramIslemKayitlari (Zaman, IslemiYapan, Fakulte, TalepId, Islem, Kayit, Ayrinti)
        VALUES (@Now, SUSER_SNAME(), @Faculty, @RequestId, N'Demo birim ve test öğrenci temizliği',
            COALESCE(CONVERT(nvarchar(36), @LibraryId), N'DemoLibrary20261206'),
            (SELECT @Today AS [Tarih], @Programs AS [PasifProfil], @Members AS [PasifÜye],
                    @Libraries AS [PasifBirim], @UnitLabels AS [TemizlenenBirim],
                    @AtakanParticipationId AS [AtakanKatılım],
                    JSON_QUERY((SELECT x.*, CASE WHEN x.StartDate >= @Today THEN N'İptal'
                         ELSE N'Bitiş' END AS [İşlem] FROM @Assignments AS x FOR JSON PATH)) AS [Atamalar]
             FOR JSON PATH, WITHOUT_ARRAY_WRAPPER));
    END;

    DECLARE @AtakanUnassigned bit = CASE WHEN EXISTS (SELECT 1 FROM dbo.ProgramKatilimlar AS p
        JOIN dbo.ProgramOgrenciler AS s ON s.Id = p.OgrenciId
        WHERE p.Id = @AtakanParticipationId AND s.Id = @AtakanId AND s.Aktif = 1
          AND p.Baslangic <= @Today AND (p.Bitis IS NULL OR p.Bitis >= @Today)
          AND p.BirimId IS NULL AND p.Birim IN (N'', N'Atanmadı')
          AND NOT EXISTS (SELECT 1 FROM dbo.ProgramOgrenciBirimAtamalari AS a
              WHERE a.KatilimId = p.Id AND (a.GecerliBitis IS NULL OR a.GecerliBitis >= @Today)))
        THEN 1 ELSE 0 END;
    DECLARE @TestInactive bit = CASE WHEN NOT EXISTS (SELECT 1 FROM dbo.ProgramOgrenciler
        WHERE OgrenciNo = @TestNo AND Aktif = 1) AND NOT EXISTS (SELECT 1 FROM dbo.ArsivUyeler
        WHERE OgrenciNo = @TestNo AND AktifMi = 1) THEN 1 ELSE 0 END;
    DECLARE @LibraryInactive bit = CASE WHEN NOT EXISTS (SELECT 1 FROM dbo.ProgramCalismaBirimleri
        WHERE Id = @LibraryId AND Aktif = 1) THEN 1 ELSE 0 END;
    IF @Apply = 1 AND (@AtakanUnassigned = 0 OR @TestInactive = 0 OR @LibraryInactive = 0)
        THROW 51110, N'Demo temizliğinin son durumu doğrulanamadı. İşlem geri alındı.', 1;

    COMMIT TRANSACTION;
    SELECT @Apply AS Uygulandi, @Programs AS PasifProfiller, @Members AS PasifUyeler,
           @Libraries AS PasifBirimler, @UnitLabels AS TemizlenenBirimAlani, @AssignmentsToEnd AS BitirilenAtama,
           @AssignmentsToCancel AS IptalEdilenAtama, @AtakanUnassigned AS AtakanBirimsiz,
           @TestInactive AS TestOgrenciPasif, @LibraryInactive AS DemoBirimPasif;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
