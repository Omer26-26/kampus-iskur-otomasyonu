-- Read-only preflight before the Technology Faculty role migration.
-- Run with sqlcmd -b -f 65001 against the target database. Review the printed identities;
-- never infer a secretary, unit responsible, or responsible staff role from HEAD/DEAN/ADVISOR.
SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.Staff', N'U') IS NULL OR COL_LENGTH(N'dbo.Staff', N'Title') IS NULL
    THROW 51020, N'Staff tablosu veya Title alanı bulunamadı; personel rol geçişi durduruldu.', 1;

SELECT Id, Username, FullName, Title, [Role], Faculty, IsActive,
    CASE
        WHEN [Role] = 'SECRETARY' THEN N'Mevcut sekreter; kimliği doğrulayın'
        WHEN [Role] = 'FACULTY' AND Title = N'Fakülte sekreteri'
            THEN N'Migration SECRETARY yapacak; kimliği doğrulayın'
        WHEN [Role] = 'FACULTY' AND Id = 'f1900000-0000-4000-8000-000000000104'
            AND Username = N'test_sekreter@selcuk.edu.tr'
            AND FullName = N'Test Fakülte Sekreteri'
            THEN N'Migration örnek sekreteri SECRETARY yapacak'
        WHEN [Role] IN ('FACULTY', 'HEAD', 'ADVISOR', 'DEAN')
            THEN N'Eski rol bloke olacak; kişi bazında yeni rol onayı gerekli'
        ELSE N'Yeni rol; görev ve birim atamasını doğrulayın'
    END AS MigrationReview
FROM dbo.Staff
WHERE Faculty = N'Teknoloji Fakültesi'
ORDER BY IsActive DESC, [Role], Username;

IF NOT EXISTS (
    SELECT 1 FROM dbo.Staff
    WHERE IsActive = 1 AND Faculty = N'Teknoloji Fakültesi'
      AND ([Role] = 'SECRETARY'
           OR [Role] = 'FACULTY' AND
              (Title = N'Fakülte sekreteri' OR
               Id = 'f1900000-0000-4000-8000-000000000104' AND
               Username = N'test_sekreter@selcuk.edu.tr' AND
               FullName = N'Test Fakülte Sekreteri')))
    THROW 51021, N'Etkin ve doğrulanabilir fakülte sekreteri yok; geçiş durduruldu.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.Staff
    WHERE IsActive = 1 AND Faculty = N'Teknoloji Fakültesi'
      AND ([Role] IN ('HEAD', 'ADVISOR', 'DEAN') OR
           [Role] = 'FACULTY' AND Title <> N'Fakülte sekreteri' AND
           NOT (Id = 'f1900000-0000-4000-8000-000000000104' AND
                Username = N'test_sekreter@selcuk.edu.tr' AND
                FullName = N'Test Fakülte Sekreteri')))
    THROW 51022, N'Etkin eski rol hesapları için kişi bazında eşleme onayı gerekli; geçiş durduruldu.', 1;
