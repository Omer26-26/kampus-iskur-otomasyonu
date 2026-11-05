/* SQL SERVER / SSMS — ARAYÜZ İŞLEMLERİNİN VERİTABANI KARŞILIĞI
   SSMS veritabanı listesinden uygulamanın kullandığı AYNI test veritabanını seç.
   Bu dosya veri/şema değiştirmez. Parametreleri düzenleyip F5 ile çalıştır.
   Tek bölümü seçerek çalıştıracaksan aşağıdaki DECLARE satırlarını da seç.
   Tarih alanları UTC saklanır; *TR sütunları Türkiye saatine çevrilir.
   ProgramProgramStudent gibi çift Program öneki gerçek tablo adıdır.
*/
SET NOCOUNT ON;
DECLARE @StudentNo nvarchar(30) = N'263301801'; -- Hazır öğrenci hesabı
DECLARE @NewStudentNo nvarchar(30) = N'263301999'; -- 1. adımda ekleyeceğin numara
DECLARE @ManualStudentNo nvarchar(30) = N'263301801'; -- 2. adımdaki kazanan
DECLARE @Year int = 2026, @Month int = 11;
DECLARE @Period nvarchar(9) = N'2026-2027';
DECLARE @ParticipationId uniqueidentifier = NULL; -- NULL: öğrencinin tüm katılımları
DECLARE @Department nvarchar(150) = NULL; -- 6/9: ekrandaki bölümün tam adı
DECLARE @AdvisorId uniqueidentifier = NULL; -- 6A sonucundan kopyalanabilir
DECLARE @ReportUsername nvarchar(150) = N'dean_test@selcuk.edu.tr'; -- Raporu alan test hesabı
DECLARE @QrDate date = CONVERT(date, SWITCHOFFSET(SYSDATETIMEOFFSET(), '+03:00'));

-- 0. Doğru veritabanında mısın? Eksik tablolar varsa sorguları sürdürme.
SELECT @@SERVERNAME AS Sunucu, DB_NAME() AS Veritabani,
       @StudentNo AS HazirOgrenci, @Year AS Yil, @Month AS Ay;
SELECT v.Tablo, CASE WHEN OBJECT_ID(N'dbo.'+v.Tablo,N'U') IS NULL
       THEN N'EKSİK' ELSE N'VAR' END AS Durum
FROM (VALUES (N'ProgramProgramStudent'),(N'ProgramParticipation'),
 (N'ProgramMonthlyPlan'),(N'ProgramPlannedDay'),(N'ProgramProgramLeave'),
 (N'ProgramQrWindow'),(N'ProgramProgramAttendance'),(N'ProgramProgramAudit'),
 (N'ProgramManualRegistrationReview')) v(Tablo);

-- 1. ÖĞRENCİ EKLE: profil + ilk katılım oluşur, giriş hesabı kendiliğinden oluşmaz.
SELECT s.Id AS OgrenciId,s.StudentNo,s.Name,s.Department,s.RegistrationYear,s.Active,
 p.Id AS KatilimId,p.[Start],p.[End],p.Unit,p.Decision,
 link.AccountId AS BagliGirisHesabiId
FROM dbo.ProgramProgramStudent s
LEFT JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
LEFT JOIN dbo.StudentAccountLink link ON link.ProgramStudentId=s.Id
WHERE s.StudentNo=@NewStudentNo;
SELECT Id AS GirisHesabiId,StudentNo,FirstName,LastName
FROM dbo.Students WHERE StudentNo=@NewStudentNo;
-- İkinci sonuç boşsa bu, yönetimden eklenen profil için beklenen durum olabilir.

-- 2. MANUEL KONTROL: review kaydı ve katılım ayrı işlemlerdir.
SELECT m.Id AS KazananId,m.StudentNo,m.FirstName,m.LastName,m.IsActive,
 r.Period,r.ActorId AS KontrolEdenId,staff.FullName AS KontrolEden,
 DATEADD(hour,3,r.At) AS KontrolTarihiTR,
 s.Id AS ProgramOgrenciId,p.Id AS KatilimId,p.[Start] AS KatilimBaslangici,p.Decision
FROM dbo.LegacyMember m
LEFT JOIN dbo.ProgramManualRegistrationReview r ON r.MemberId=m.Id AND r.Period=@Period
LEFT JOIN dbo.Staff staff ON staff.Id=r.ActorId
LEFT JOIN dbo.ProgramProgramStudent s ON s.StudentNo=m.StudentNo AND s.TcNo=m.TcNo
LEFT JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
WHERE m.StudentNo=@ManualStudentNo
ORDER BY p.[Start];
-- Kontrolden sonra r.At dolmalı; başlangıç onayı verilmediyse KatilimId boş kalabilir.

-- 3. PROFİL: Program ekranındaki telefon/e-posta ProgramProgramStudent üzerinde.
SELECT Id,StudentNo,Name,Email,Phone FROM dbo.ProgramProgramStudent
WHERE StudentNo=@StudentNo;
-- Bağlı hesap varsa SQL Server'da giriş hesabı ve kazanan iletişimi de eşitlenir.
SELECT s.StudentNo,s.Phone AS ProfilTelefon,a.Phone AS HesapTelefon,m.Phone AS KazananTelefon,
 s.Email AS ProfilEposta,a.StudentEmail AS HesapEposta,m.Email AS KazananEposta
FROM dbo.ProgramProgramStudent s
LEFT JOIN dbo.StudentAccountLink link ON link.ProgramStudentId=s.Id
LEFT JOIN dbo.Students a ON a.Id=link.AccountId
LEFT JOIN dbo.LegacyMember m ON m.Id=link.MemberId
WHERE s.StudentNo=@StudentNo;

-- 4. AYLIK PLAN: PlanId sabit kalır; düzenleme gün satırlarını yeniden oluşturur.
SELECT p.Id AS KatilimId,mp.Id AS PlanId,mp.[Year],mp.[Month],mp.State,
 DATEADD(hour,3,mp.ChangedAt) AS SonDegisiklikTR,st.FullName AS Onaylayan,
 COUNT(d.Id) AS PlanlananGun,COALESCE(SUM(d.Hours),0) AS PlanlananSaat
FROM dbo.ProgramProgramStudent s
JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
JOIN dbo.ProgramMonthlyPlan mp ON mp.ParticipationId=p.Id
LEFT JOIN dbo.ProgramPlannedDay d ON d.PlanId=mp.Id
LEFT JOIN dbo.Staff st ON st.Id=mp.ApprovedBy
WHERE s.StudentNo=@StudentNo AND mp.[Year]=@Year AND mp.[Month]=@Month
 AND (@ParticipationId IS NULL OR p.Id=@ParticipationId)
GROUP BY p.Id,mp.Id,mp.[Year],mp.[Month],mp.State,mp.ChangedAt,st.FullName;
SELECT mp.Id AS PlanId,d.Id AS PlanGunuId,d.[Date],d.Slot,d.StartTime,d.EndTime,d.Hours,d.HasClass
FROM dbo.ProgramProgramStudent s
JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
JOIN dbo.ProgramMonthlyPlan mp ON mp.ParticipationId=p.Id
JOIN dbo.ProgramPlannedDay d ON d.PlanId=mp.Id
WHERE s.StudentNo=@StudentNo AND mp.[Year]=@Year AND mp.[Month]=@Month
 AND (@ParticipationId IS NULL OR p.Id=@ParticipationId)
ORDER BY p.[Start],d.[Date];

-- 5. YIL / AY: boş ay da sonuçta görünür. 2025/2026 planları farklı PlanId taşımalı.
SELECT periods.Yil,periods.Ay,p.Id AS KatilimId,mp.Id AS PlanId,mp.State,
 COUNT(d.Id) AS Gun,COALESCE(SUM(d.Hours),0) AS Saat
FROM (VALUES (2025,11),(2026,11),(@Year,CASE WHEN @Month=12 THEN 1 ELSE @Month+1 END)) periods(Yil,Ay)
CROSS JOIN dbo.ProgramProgramStudent s
JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
LEFT JOIN dbo.ProgramMonthlyPlan mp ON mp.ParticipationId=p.Id AND mp.[Year]=periods.Yil AND mp.[Month]=periods.Ay
LEFT JOIN dbo.ProgramPlannedDay d ON d.PlanId=mp.Id
WHERE s.StudentNo=@StudentNo AND (@ParticipationId IS NULL OR p.Id=@ParticipationId)
GROUP BY periods.Yil,periods.Ay,p.Id,mp.Id,mp.State
ORDER BY periods.Yil,periods.Ay;

-- 6A. GÜNCEL DANIŞMAN + TARİHÇE: değişiklikte eski satırın Until alanı dolar.
SELECT s.StudentNo,s.Name,s.Faculty,s.Department,p.Id AS KatilimId,
 p.AdvisorId AS GuncelDanismanId,currentStaff.FullName AS GuncelDanisman,
 a.Id AS AtamaId,historyStaff.FullName AS TarihcedekiDanisman,
 DATEADD(hour,3,a.[From]) AS AtamaTR,DATEADD(hour,3,a.Until) AS BitisTR
FROM dbo.ProgramProgramStudent s
JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
LEFT JOIN dbo.Staff currentStaff ON currentStaff.Id=p.AdvisorId
LEFT JOIN dbo.ProgramAdvisorAssignment a ON a.ParticipationId=p.Id
LEFT JOIN dbo.Staff historyStaff ON historyStaff.Id=a.AdvisorId
WHERE s.StudentNo=@StudentNo
ORDER BY p.[Start],a.[From];
-- 6B. Aynı öğrenci üzerinde ekrandaki bölüm/danışman filtrelerinin karşılığı.
SELECT s.StudentNo,s.Name,s.Department,p.AdvisorId,p.Unit
FROM dbo.ProgramProgramStudent s JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
WHERE s.StudentNo=@StudentNo
 AND (@Department IS NULL OR s.Department=@Department)
 AND (@AdvisorId IS NULL OR p.AdvisorId=@AdvisorId);
-- SQL sonucu yetkilendirme testi değildir. Başka kayıtları görememe ayrıca oturumla denenir.

-- 7A. İZİN: talepte Bekliyor, karardan sonra ReviewedBy/At/ReviewNote dolar.
SELECT l.Id AS IzinId,p.Id AS KatilimId,l.[Start],l.[End],l.Type,l.Days,l.State,
 l.Reason,l.DocumentName,DATEADD(hour,3,l.AppliedAt) AS BasvuruTR,
 st.FullName AS KararVeren,DATEADD(hour,3,l.ReviewedAt) AS KararTR,l.ReviewNote
FROM dbo.ProgramProgramStudent s
JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
JOIN dbo.ProgramProgramLeave l ON l.ParticipationId=p.Id
LEFT JOIN dbo.Staff st ON st.Id=l.ReviewedBy
WHERE s.StudentNo=@StudentNo AND (@ParticipationId IS NULL OR p.Id=@ParticipationId)
ORDER BY l.AppliedAt DESC;
-- İzin hakkı aylık değil, katılım dönemi toplamıdır. Sağlık/özel durum bu toplamı tüketmez.
SELECT p.Id AS KatilimId,COALESCE(policy.LeaveDays,10) AS ToplamHak,
 totals.Kullanilan,totals.Bekleyen,
 COALESCE(policy.LeaveDays,10)-totals.Kullanilan AS KalanHak,
 COALESCE(policy.LeaveDays,10)-totals.Kullanilan-totals.Bekleyen AS BekleyenSonrasi,
 CASE WHEN totals.Kullanilan+totals.Bekleyen>COALESCE(policy.LeaveDays,10)
 THEN N'Aşım veya aşım riski; yetkili incelemesi'
 WHEN COALESCE(policy.LeaveDays,10)-totals.Kullanilan<=COALESCE(policy.WarningDays,2)
 THEN N'İzin sınırına yaklaşıyor' ELSE N'' END AS Uyari
FROM dbo.ProgramProgramStudent s JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
LEFT JOIN dbo.ProgramProgramPolicy policy ON policy.Id=1
OUTER APPLY (SELECT
 COALESCE(SUM(CASE WHEN l.Type=N'İzin' AND l.State=N'Onaylandı' THEN l.Days ELSE 0 END),0) AS Kullanilan,
 COALESCE(SUM(CASE WHEN l.Type=N'İzin' AND l.State=N'Bekliyor' THEN l.Days ELSE 0 END),0) AS Bekleyen
 FROM dbo.ProgramProgramLeave l WHERE l.ParticipationId=p.Id) totals
WHERE s.StudentNo=@StudentNo AND (@ParticipationId IS NULL OR p.Id=@ParticipationId);

-- 7B. GÖREV + DEĞERLENDİRME: yeni notlar ayrı satırdır, eskileri korunur.
SELECT t.Id AS GorevId,t.Description,t.Due,t.Completed,
 DATEADD(hour,3,t.AssignedAt) AS AtamaTR,assigner.FullName AS Atayan,
 e.Id AS DegerlendirmeId,e.Note,e.Completed AS DegerlendirmeDurumu,
 DATEADD(hour,3,e.At) AS DegerlendirmeTR,reviewer.FullName AS Degerlendiren
FROM dbo.ProgramProgramStudent s JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
JOIN dbo.ProgramProgramTask t ON t.ParticipationId=p.Id
LEFT JOIN dbo.Staff assigner ON assigner.Id=t.AssignedBy
LEFT JOIN dbo.ProgramTaskEvaluation e ON e.TaskId=t.Id
LEFT JOIN dbo.Staff reviewer ON reviewer.Id=e.[By]
WHERE s.StudentNo=@StudentNo AND (@ParticipationId IS NULL OR p.Id=@ParticipationId)
ORDER BY t.AssignedAt,e.At;

-- 8A. YETKİLİNİN OLUŞTURDUĞU QR OTURUMLARI (Secret alanını sorgulamıyoruz).
SELECT w.Id AS QrOturumId,w.GroupId,w.Operation,w.Faculty,st.FullName AS Olusturan,
 SWITCHOFFSET(w.[Start],'+03:00') AS BaslangicTR,SWITCHOFFSET(w.[End],'+03:00') AS BitisTR
FROM dbo.ProgramQrWindow w LEFT JOIN dbo.Staff st ON st.Id=w.CreatedBy
WHERE CONVERT(date,SWITCHOFFSET(w.[Start],'+03:00'))=@QrDate
 AND EXISTS (SELECT 1 FROM dbo.ProgramProgramStudent s WHERE s.StudentNo=@StudentNo
             AND (w.Faculty=s.Faculty OR w.Faculty=N'ALL'))
ORDER BY w.[Start];
-- 8B. KİM HANGİ QR'I OKUTTU? Plan günü -> devam -> giriş/çıkış oturumları.
SELECT s.StudentNo,s.Name,d.[Date],d.Id AS PlanGunuId,a.Id AS DevamId,a.State,a.Hours,
 a.WindowId AS GirisQrId,wi.GroupId AS GirisGrubu,wi.Operation AS GirisTuru,
 SWITCHOFFSET(a.At,'+03:00') AS GirisVeyaKayitTR,
 a.CheckoutWindowId AS CikisQrId,wo.GroupId AS CikisGrubu,
 SWITCHOFFSET(a.CheckoutAt,'+03:00') AS CikisTR,a.Reason,
 correction.FullName AS DuzeltenYetkili
FROM dbo.ProgramProgramStudent s JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
JOIN dbo.ProgramMonthlyPlan mp ON mp.ParticipationId=p.Id
JOIN dbo.ProgramPlannedDay d ON d.PlanId=mp.Id
LEFT JOIN dbo.ProgramProgramAttendance a ON a.PlannedDayId=d.Id
LEFT JOIN dbo.ProgramQrWindow wi ON wi.Id=a.WindowId
LEFT JOIN dbo.ProgramQrWindow wo ON wo.Id=a.CheckoutWindowId
LEFT JOIN dbo.Staff correction ON correction.Id=a.CorrectedBy
WHERE s.StudentNo=@StudentNo AND d.[Date]=@QrDate
ORDER BY p.[Start];
-- İlk giriş: Open / 0 saat / CheckoutAt NULL. Çıkış: aynı satır Complete / plan saati.
-- Ret: başarılı devam satırı oluşturmaz; aşağıdaki denetim kaydı oluşur.
-- 30 saniyede bir yeni QrWindow satırı oluşmaz. Token zaman dilimi ayrı sütunda tutulmuyor.
SELECT TOP (30) a.Id,DATEADD(hour,3,a.At) AS IslemTR,a.Action,a.Record,a.Detail,a.RequestId
FROM dbo.ProgramProgramAudit a
WHERE a.Action IN (N'QR reddi',N'QR kayıt çakışması',N'QR giriş',N'QR çıkış')
 AND EXISTS (SELECT 1 FROM dbo.StudentAccountLink link
 JOIN dbo.ProgramProgramStudent s ON s.Id=link.ProgramStudentId
 WHERE s.StudentNo=@StudentNo AND a.Actor=CONVERT(nvarchar(36),link.AccountId))
ORDER BY a.Id DESC;

-- 9A. AYLIK RAPOR KONTROLÜ: join kaynaklı saat çoğalmasını önlemek için gün bazlı toplama.
SELECT s.StudentNo,s.Name,p.Id AS KatilimId,mp.Id AS PlanId,mp.[Year],mp.[Month],mp.State,
 COUNT(d.Id) AS PlanlananGun,COALESCE(SUM(d.Hours),0) AS PlanlananSaat,
 SUM(CASE WHEN a.State<>N'Open' AND a.Hours>0 THEN 1 ELSE 0 END) AS GerceklesenGun,
 COALESCE(SUM(CASE WHEN a.State<>N'Open' AND a.Hours>0 THEN a.Hours ELSE 0 END),0) AS GerceklesenSaat,
 SUM(CASE WHEN a.State=N'Open' THEN 1 ELSE 0 END) AS CikisBekleyenGun
FROM dbo.ProgramProgramStudent s JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
JOIN dbo.ProgramMonthlyPlan mp ON mp.ParticipationId=p.Id
LEFT JOIN dbo.ProgramPlannedDay d ON d.PlanId=mp.Id
LEFT JOIN dbo.ProgramProgramAttendance a ON a.PlannedDayId=d.Id
WHERE s.StudentNo=@StudentNo AND mp.[Year]=@Year AND mp.[Month]=@Month
 AND (@ParticipationId IS NULL OR p.Id=@ParticipationId)
 AND (@Department IS NULL OR s.Department=@Department)
 AND (@AdvisorId IS NULL OR p.AdvisorId=@AdvisorId)
GROUP BY s.StudentNo,s.Name,p.Id,mp.Id,mp.[Year],mp.[Month],mp.State;
-- CSV kişisel alanlarda planın kaydedildiği andaki ProfileSnapshot verisini kullanabilir.
-- Bu sorgu saat/gün kontrolüdür; tüm CSV sütunlarının kopyası değildir.

-- 9B. ER ZİNCİRİ: seçili ayın gerçek PK/FK değerleri.
SELECT s.Id AS StudentId,p.Id AS ParticipationId,p.StudentId AS ParticipationFK,
 mp.Id AS PlanId,mp.ParticipationId AS PlanFK,mp.[Year],mp.[Month],
 d.Id AS PlannedDayId,d.PlanId AS DayFK,d.[Date],a.Id AS AttendanceId,a.PlannedDayId AS AttendanceFK
FROM dbo.ProgramProgramStudent s JOIN dbo.ProgramParticipation p ON p.StudentId=s.Id
JOIN dbo.ProgramMonthlyPlan mp ON mp.ParticipationId=p.Id
LEFT JOIN dbo.ProgramPlannedDay d ON d.PlanId=mp.Id
LEFT JOIN dbo.ProgramProgramAttendance a ON a.PlannedDayId=d.Id
WHERE s.StudentNo=@StudentNo AND mp.[Year]=@Year AND mp.[Month]=@Month
ORDER BY p.[Start],d.[Date];

-- 9C. VERİTABANINDAKİ GERÇEK YABANCI ANAHTAR TANIMLARI.
SELECT fk.name AS Iliski,OBJECT_NAME(fkc.parent_object_id) AS CocukTablo,
 COL_NAME(fkc.parent_object_id,fkc.parent_column_id) AS FK,
 OBJECT_NAME(fkc.referenced_object_id) AS AnaTablo,
 COL_NAME(fkc.referenced_object_id,fkc.referenced_column_id) AS PK
FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id=fk.object_id
WHERE OBJECT_NAME(fkc.parent_object_id) IN
 (N'ProgramParticipation',N'ProgramMonthlyPlan',N'ProgramPlannedDay',N'ProgramProgramAttendance')
ORDER BY CocukTablo,Iliski;

-- 9D. Aylık planın katılım+yıl+ay benzersizlik kuralı.
SELECT ix.name AS Indeks,ix.is_unique AS Benzersiz,c.name AS Sutun,ic.key_ordinal AS Sira
FROM sys.indexes ix
JOIN sys.index_columns ic ON ic.object_id=ix.object_id AND ic.index_id=ix.index_id
JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE ix.object_id=OBJECT_ID(N'dbo.ProgramMonthlyPlan') AND ix.is_unique=1
ORDER BY ix.name,ic.key_ordinal;

-- 9E. Rapor/CSV ayrı rapor tablosu yaratmaz; okuma/dışa aktarma denetim kaydı bırakır.
SELECT TOP (20) a.Id,DATEADD(hour,3,a.At) AS IslemTR,st.FullName,
 a.Action,a.Record,a.Detail,a.RequestId
FROM dbo.ProgramProgramAudit a
JOIN dbo.Staff st ON a.Actor=CONVERT(nvarchar(36),st.Id)
WHERE st.Username=@ReportUsername AND a.Action IN (N'Rapor görüntüleme',N'CSV dışa aktarma')
ORDER BY a.Id DESC;
