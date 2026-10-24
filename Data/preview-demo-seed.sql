-- Yalnız ayrı Ata önizleme veritabanı. Gerçek kişi veya belge içermez.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'KampusIskurAtaPreview%' THROW 51000, 'Önizleme veritabanı dışında veri eklenemez.', 1;
IF EXISTS (SELECT 1 FROM ProgramProgramAudit WHERE Action = N'AtaPreviewSeedV1')
BEGIN
    PRINT 'Önizleme verileri zaten mevcut; kayıtlar çoğaltılmadı.';
    RETURN;
END;

DECLARE @demoAccount uniqueidentifier = 'df1ec769-7bda-4ad7-a77e-5d39c3910001';
DECLARE @manager uniqueidentifier = 'df1ec769-7bda-4ad7-a77e-5d39c3910002';
DECLARE @advisor uniqueidentifier = 'df1ec769-7bda-4ad7-a77e-5d39c3910003';
DECLARE @secretary uniqueidentifier = 'df1ec769-7bda-4ad7-a77e-5d39c3910005';
DECLARE @demoProgram uniqueidentifier = (SELECT ProgramStudentId FROM StudentAccountLink WHERE AccountId = @demoAccount);
IF @demoProgram IS NULL OR (SELECT COUNT(*) FROM Staff WHERE Id IN (@manager,@advisor,@secretary)) <> 3
    THROW 51000, 'Önce giriş ekranından öğrenci, yönetici, danışman ve sekreterlik demo hesaplarını açın.', 1;

DECLARE @people TABLE (
    Seq int PRIMARY KEY, AccountId uniqueidentifier, ProgramId uniqueidentifier,
    MemberId uniqueidentifier, ApplicationId uniqueidentifier, ParticipationId uniqueidentifier,
    FirstName nvarchar(100), LastName nvarchar(100), Faculty nvarchar(200),
    Department nvarchar(150), Status nvarchar(30), ApplicationType nvarchar(50),
    Notes nvarchar(300), StudentNo nvarchar(30), TcNo nvarchar(11), Email nvarchar(150)
);
INSERT @people
SELECT v.Seq,
    CONVERT(uniqueidentifier, 'a1000000-0000-0000-0000-' + x.Suffix),
    CONVERT(uniqueidentifier, 'a2000000-0000-0000-0000-' + x.Suffix),
    CONVERT(uniqueidentifier, 'a3000000-0000-0000-0000-' + x.Suffix),
    CONVERT(uniqueidentifier, 'a4000000-0000-0000-0000-' + x.Suffix),
    CONVERT(uniqueidentifier, 'a5000000-0000-0000-0000-' + x.Suffix),
    v.FirstName, v.LastName, v.Faculty, v.Department, v.Status, v.ApplicationType,
    v.Notes, '260101' + RIGHT('000' + CONVERT(varchar(3), v.Seq + 1), 3),
    '100000010' + RIGHT('00' + CONVERT(varchar(2), v.Seq + 1), 2),
    'demo.student' + CONVERT(varchar(2), v.Seq) + '@example.invalid'
FROM (VALUES
    (1,N'Aslı',N'Deneme',N'Teknoloji Fakültesi',N'Bilgisayar Mühendisliği',N'ONAYLANDI',N'YURTTA_KALAN',N'Kurgusal kabul ve birim ataması'),
    (2,N'Mert',N'Örnek',N'Teknoloji Fakültesi',N'Bilgisayar Mühendisliği',N'ONAYLANDI',N'YURTTA_KALMAYAN',N'Kurgusal aktif katılım'),
    (3,N'Ece',N'Taslak',N'Teknoloji Fakültesi',N'Bilgisayar Mühendisliği',N'ONAYLANDI',N'YURTTA_KALAN',N'Katılım başlangıcı bekleniyor'),
    (4,N'Baran',N'Kurgu',N'Teknoloji Fakültesi',N'Bilgisayar Mühendisliği',N'BEKLEMEDE',N'YURTTA_KALMAYAN',N'İnceleme sırasında'),
    (5,N'Selin',N'Numune',N'Edebiyat Fakültesi',N'Tarih',N'EKSIK_BELGE',N'YURTTA_KALAN',N'Öğrenci belgesi yeniden yüklenmeli'),
    (6,N'Cem',N'Görsel',N'Edebiyat Fakültesi',N'Tarih',N'REDDEDILDI',N'YURTTA_KALMAYAN',N'Kurgusal ret gerekçesi: başvuru koşulu sağlanmadı'),
    (7,N'Deniz',N'Test',N'Teknoloji Fakültesi',N'Bilgisayar Mühendisliği',N'ONAYLANDI',N'YURTTA_KALMAYAN',N'Kurgusal aktif katılım'),
    (8,N'Ada',N'Senaryo',N'Edebiyat Fakültesi',N'Tarih',N'BEKLEMEDE',N'YURTTA_KALAN',N'İnceleme sırasında')
) v(Seq,FirstName,LastName,Faculty,Department,Status,ApplicationType,Notes)
CROSS APPLY (SELECT RIGHT('000000000000' + CONVERT(varchar(12),v.Seq),12) Suffix) x;

IF EXISTS (SELECT 1 FROM @people p JOIN Students s ON s.Id = p.AccountId OR s.StudentNo = p.StudentNo OR s.TcNo = p.TcNo OR s.StudentEmail = p.Email)
    THROW 51000, 'Önizleme öğrenci kimliği mevcut bir kayıtla çakışıyor; veri değiştirilmedi.', 1;

BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @unitLibrary uniqueidentifier = 'a6000000-0000-0000-0000-000000000001';
    DECLARE @unitTechnology uniqueidentifier = 'a6000000-0000-0000-0000-000000000002';
    DECLARE @programLibrary uniqueidentifier = 'a7000000-0000-0000-0000-000000000001';
    DECLARE @programTechnology uniqueidentifier = 'a7000000-0000-0000-0000-000000000002';
    DECLARE @demoParticipation uniqueidentifier = 'a5000000-0000-0000-0000-000000000000';

    INSERT ProgramProgramDepartment(Id,Faculty,Name,Active) VALUES
    ('b5000000-0000-0000-0000-000000000001',N'Teknoloji Fakültesi',N'Bilgisayar Mühendisliği',1),
    ('b5000000-0000-0000-0000-000000000002',N'Edebiyat Fakültesi',N'Tarih',1);
    INSERT ProgramProgramWorkUnit(Id,Faculty,Name,Active) VALUES
    (@programLibrary,N'Teknoloji Fakültesi',N'Merkez Kütüphane',1),
    (@programTechnology,N'Teknoloji Fakültesi',N'Bilgi İşlem Destek',1),
    ('a7000000-0000-0000-0000-000000000003',N'Edebiyat Fakültesi',N'Bölüm Arşivi',1);
    INSERT Units(Id,Name,Code,Category,FacultyScope,TotalQuota,AssignedCount,SupervisorName,SupervisorTitle,SupervisorEmail,SupervisorPhone,WorkLocation,Description,IsActive,CreatedAt) VALUES
    (@unitLibrary,N'Merkez Kütüphane',N'DEMO-KUT',N'Kütüphane',N'Teknoloji Fakültesi',8,3,N'Demo Danışman',N'Danışman',N'demo_danisman@selcuk.edu.tr',N'00000000000',N'Alaeddin Keykubat Yerleşkesi',N'Kurgusal raf düzeni ve katalog desteği',1,GETUTCDATE()),
    (@unitTechnology,N'Bilgi İşlem Destek',N'DEMO-BIM',N'Teknik Destek',N'Teknoloji Fakültesi',5,2,N'Demo Danışman',N'Danışman',N'demo_danisman@selcuk.edu.tr',N'00000000000',N'Teknoloji Fakültesi',N'Kurgusal cihaz ve laboratuvar desteği',1,GETUTCDATE()),
    ('a6000000-0000-0000-0000-000000000003',N'Bölüm Arşivi',N'DEMO-ARS',N'Arşiv',N'Edebiyat Fakültesi',4,0,N'Demo Birim Yetkilisi',N'Birim Yetkilisi',N'demo_birim@example.invalid',N'00000000000',N'Edebiyat Fakültesi',N'Kurgusal belge tasnifi',1,GETUTCDATE());

    INSERT Students(Id,StudentEmail,Password,FirstName,LastName,TcNo,StudentNo,Faculty,Department,Grade,Phone,CreatedAt,LastLogin)
    SELECT AccountId,Email,N'PBKDF2$'+N'$(PreviewStudentSalt)'+N'$'+N'$(PreviewStudentDigest)',FirstName,LastName,TcNo,StudentNo,Faculty,Department,N'2. Sınıf',N'00000000000',DATEADD(day,-Seq,GETUTCDATE()),NULL FROM @people;
    INSERT ProgramProgramStudent(Id,TcNo,StudentNo,Name,Faculty,Department,DepartmentId,Email,Phone,Iban,RegistrationYear,Active)
    SELECT ProgramId,TcNo,StudentNo,FirstName+N' '+LastName,Faculty,Department,
        CASE WHEN Faculty=N'Teknoloji Fakültesi' THEN 'b5000000-0000-0000-0000-000000000001' ELSE 'b5000000-0000-0000-0000-000000000002' END,
        Email,N'00000000000',N'TR000000000000000000000000',2026,1 FROM @people;
    INSERT LegacyMember(Id,FirstName,LastName,TcNo,StudentNo,Faculty,Department,Email,Phone,CreatedAt,IsActive,ClosureReason)
    SELECT MemberId,FirstName,LastName,TcNo,StudentNo,Faculty,Department,Email,N'00000000000',DATEADD(day,-Seq,GETUTCDATE()),1,NULL FROM @people;
    INSERT StudentAccountLink(AccountId,ProgramStudentId,MemberId)
    SELECT AccountId,ProgramId,MemberId FROM @people;

    INSERT Applications(Id,TcNo,FirstName,LastName,Phone,Email,StudentNo,Faculty,Department,Iban,ApplicationType,Status,TrackingCode,AdminNotes,AssignedUnitId,AssignedUnitName,AssignmentDate,AssignmentNotes,WorkStartDate,CreatedAt,UpdatedAt)
    SELECT ApplicationId,TcNo,FirstName,LastName,N'00000000000',Email,StudentNo,Faculty,Department,
        N'TR000000000000000000000000',ApplicationType,Status,
        'DEMO-2026-' + RIGHT('000'+CONVERT(varchar(3),Seq+1),3),Notes,
        CASE WHEN Status=N'ONAYLANDI' THEN CASE WHEN Seq IN (2,7) THEN @unitTechnology ELSE @unitLibrary END END,
        CASE WHEN Status=N'ONAYLANDI' THEN CASE WHEN Seq IN (2,7) THEN N'Bilgi İşlem Destek' ELSE N'Merkez Kütüphane' END END,
        CASE WHEN Status=N'ONAYLANDI' THEN '2026-10-01' END,
        CASE WHEN Status=N'ONAYLANDI' THEN N'Kurgusal önizleme ataması' END,
        CASE WHEN Seq IN (1,2,7) THEN '2026-10-05' END,
        DATEADD(day,-(20-Seq),GETUTCDATE()),DATEADD(day,-Seq,GETUTCDATE()) FROM @people;
    INSERT Applications(Id,TcNo,FirstName,LastName,Phone,Email,StudentNo,Faculty,Department,Iban,ApplicationType,Status,TrackingCode,AdminNotes,AssignedUnitId,AssignedUnitName,AssignmentDate,AssignmentNotes,WorkStartDate,CreatedAt,UpdatedAt)
    SELECT 'a4000000-0000-0000-0000-000000000000',TcNo,FirstName,LastName,Phone,StudentEmail,StudentNo,Faculty,Department,
        N'TR000000000000000000000000',N'YURTTA_KALMAYAN',N'ONAYLANDI',N'DEMO-2026-001',N'Kurgusal çalışan öğrenci',
        @unitLibrary,N'Merkez Kütüphane','2026-10-01',N'Kurgusal önizleme ataması','2026-10-05','2026-10-01','2026-10-02'
    FROM Students WHERE Id=@demoAccount;

    INSERT ProgramParticipation(Id,StudentId,[Start],[End],Unit,UnitId,AdvisorId,Decision) VALUES
    (@demoParticipation,@demoProgram,'2026-10-01',NULL,N'Merkez Kütüphane',@programLibrary,@advisor,N'Kurgusal önizleme katılımı');
    INSERT ProgramParticipation(Id,StudentId,[Start],[End],Unit,UnitId,AdvisorId,Decision)
    SELECT ParticipationId,ProgramId,'2026-10-01',NULL,
        CASE WHEN Seq IN (2,7) THEN N'Bilgi İşlem Destek' ELSE N'Merkez Kütüphane' END,
        CASE WHEN Seq IN (2,7) THEN @programTechnology ELSE @programLibrary END,
        @advisor,N'Kurgusal önizleme katılımı' FROM @people WHERE Seq IN (1,2,7);
    INSERT ProgramAdvisorAssignment(Id,ParticipationId,AdvisorId,[From],[Until]) VALUES
    ('b4000000-0000-0000-0000-000000000000',@demoParticipation,@advisor,'2026-10-01',NULL);
    INSERT ProgramAdvisorAssignment(Id,ParticipationId,AdvisorId,[From],[Until])
    SELECT CONVERT(uniqueidentifier,'b4000000-0000-0000-0000-'+RIGHT('000000000000'+CONVERT(varchar(12),Seq),12)),ParticipationId,@advisor,'2026-10-01',NULL FROM @people WHERE Seq IN (1,2,7);

    INSERT ProgramMonthlyPlan(Id,ParticipationId,[Year],[Month],State,ChangedAt,ApprovedBy,Explanation,ProfileSnapshot) VALUES
    ('a8000000-0000-0000-0000-000000000001',@demoParticipation,2026,10,N'Onaylandı','2026-10-02',@secretary,N'Ders günlerine göre düzenlenen kurgusal çalışma planı',N'{"Name":"Demo Öğrenci","TcNo":"10000000000","Iban":"TR000000000000000000000000","Department":"Bilgisayar Mühendisliği","Unit":"Merkez Kütüphane"}');
    INSERT ProgramMonthlyPlan(Id,ParticipationId,[Year],[Month],State,ChangedAt,ApprovedBy,Explanation,ProfileSnapshot)
    SELECT CONVERT(uniqueidentifier,'a8000000-0000-0000-0000-'+RIGHT('000000000000'+CONVERT(varchar(12),CASE Seq WHEN 7 THEN 4 ELSE Seq+1 END),12)),
        ParticipationId,2026,10,CASE WHEN Seq=1 THEN N'Bekliyor' WHEN Seq=2 THEN N'Onaylandı' ELSE N'Reddedildi' END,
        DATEADD(day,-Seq,GETUTCDATE()),CASE WHEN Seq=1 THEN NULL ELSE @secretary END,
        CASE WHEN Seq=7 THEN N'Ders çakışması nedeniyle düzeltme istendi' ELSE N'Kurgusal aylık çalışma planı' END,
        N'{"Name":"'+FirstName+N' '+LastName+N'","TcNo":"'+TcNo+N'","Iban":"TR000000000000000000000000","Department":"'+Department+N'","Unit":"'+CASE WHEN Seq IN (2,7) THEN N'Bilgi İşlem Destek' ELSE N'Merkez Kütüphane' END+N'"}'
    FROM @people WHERE Seq IN (1,2,7);
    INSERT ProgramPlannedDay(Id,PlanId,[Date],Slot,Hours,HasClass) VALUES
    ('a9000000-0000-0000-0000-000000000001','a8000000-0000-0000-0000-000000000001','2026-10-05',N'Tam',7.50,0),
    ('a9000000-0000-0000-0000-000000000002','a8000000-0000-0000-0000-000000000001','2026-10-07',N'Öğleden sonra',3.75,1),
    ('a9000000-0000-0000-0000-000000000003','a8000000-0000-0000-0000-000000000001','2026-10-12',N'Tam',7.50,0),
    ('a9000000-0000-0000-0000-000000000004','a8000000-0000-0000-0000-000000000001','2026-10-14',N'Öğleden sonra',3.75,1),
    ('a9000000-0000-0000-0000-000000000005','a8000000-0000-0000-0000-000000000001','2026-10-19',N'Tam',7.50,0),
    ('a9000000-0000-0000-0000-000000000006','a8000000-0000-0000-0000-000000000001','2026-10-21',N'Öğleden sonra',3.75,1),
    ('a9000000-0000-0000-0000-000000000007','a8000000-0000-0000-0000-000000000001','2026-10-26',N'Tam',7.50,0),
    ('a9000000-0000-0000-0000-000000000008','a8000000-0000-0000-0000-000000000001','2026-10-28',N'Öğleden sonra',3.75,1),
    ('a9000000-0000-0000-0000-000000000009','a8000000-0000-0000-0000-000000000002','2026-10-06',N'Tam',7.50,0),
    ('a9000000-0000-0000-0000-000000000010','a8000000-0000-0000-0000-000000000002','2026-10-13',N'Tam',7.50,0),
    ('a9000000-0000-0000-0000-000000000011','a8000000-0000-0000-0000-000000000002','2026-10-20',N'Öğleden önce',3.75,1),
    ('a9000000-0000-0000-0000-000000000012','a8000000-0000-0000-0000-000000000003','2026-10-08',N'Tam',7.50,0),
    ('a9000000-0000-0000-0000-000000000013','a8000000-0000-0000-0000-000000000003','2026-10-15',N'Tam',7.50,0),
    ('a9000000-0000-0000-0000-000000000014','a8000000-0000-0000-0000-000000000004','2026-10-09',N'Tam',7.50,0);
    INSERT ProgramProgramAttendance(Id,PlannedDayId,WindowId,At,Hours,Reason,CorrectedBy,State) VALUES
    ('b3000000-0000-0000-0000-000000000001','a9000000-0000-0000-0000-000000000001',NULL,'2026-10-05T09:00:00+03:00',7.50,N'Kurgusal yönetici devam onayı',@manager,N'Legacy'),
    ('b3000000-0000-0000-0000-000000000002','a9000000-0000-0000-0000-000000000003',NULL,'2026-10-12T09:00:00+03:00',7.50,N'Kurgusal yönetici devam onayı',@manager,N'Legacy'),
    ('b3000000-0000-0000-0000-000000000003','a9000000-0000-0000-0000-000000000012',NULL,'2026-10-08T09:00:00+03:00',7.50,N'Kurgusal yönetici devam onayı',@manager,N'Legacy');

    INSERT ProgramProgramTask(Id,ParticipationId,AssignedBy,Description,AssignedAt,Due,Completed,CompletedAt) VALUES
    ('b1000000-0000-0000-0000-000000000001',@demoParticipation,@advisor,N'Kütüphane raflarını katalog sırasına göre düzenle','2026-10-10','2026-10-28',0,NULL),
    ('b1000000-0000-0000-0000-000000000002',@demoParticipation,@advisor,N'Yeni gelen kitapların envanter kontrolünü tamamla','2026-10-08','2026-10-19',1,'2026-10-18'),
    ('b1000000-0000-0000-0000-000000000003',@demoParticipation,@advisor,N'Haftalık çalışma özetini danışmana ilet','2026-10-20','2026-10-30',0,NULL);
    INSERT ProgramProgramTask(Id,ParticipationId,AssignedBy,Description,AssignedAt,Due,Completed,CompletedAt)
    SELECT CONVERT(uniqueidentifier,'b1000000-0000-0000-0000-'+RIGHT('000000000000'+CONVERT(varchar(12),Seq+3),12)),
        ParticipationId,@advisor,N'Kurgusal birim çalışması için haftalık kontrol listesi hazırla','2026-10-21','2026-10-29',0,NULL
    FROM @people WHERE Seq IN (1,2);
    INSERT ProgramTaskEvaluation(Id,TaskId,[By],At,Note,Completed) VALUES
    ('b2000000-0000-0000-0000-000000000001','b1000000-0000-0000-0000-000000000002',@advisor,'2026-10-18',N'Envanter kontrolü tamamlandı.',1);
    INSERT ProgramProgramLeave(Id,ParticipationId,[Start],[End],Type,Reason,State,Days,AppliedAt,ReviewedBy,ReviewedAt,ReviewNote,DocumentPath,DocumentName) VALUES
    ('b6000000-0000-0000-0000-000000000001',@demoParticipation,'2026-10-30','2026-10-30',N'İzin',N'Kurgusal aile ziyareti',N'Bekliyor',1,'2026-10-22',NULL,NULL,N'',NULL,NULL),
    ('b6000000-0000-0000-0000-000000000002',(SELECT ParticipationId FROM @people WHERE Seq=1),'2026-10-14','2026-10-14',N'Sağlık raporu',N'Kurgusal sağlık izni',N'Onaylandı',0.5,'2026-10-10',@secretary,'2026-10-11',N'Önizleme onayı',NULL,NULL);
    INSERT ProgramProgramNotice(Id,ParticipationId,[Date],Message,State,[By],At)
    VALUES('b7000000-0000-0000-0000-000000000001',(SELECT ParticipationId FROM @people WHERE Seq=2),'2026-10-16',N'Kurgusal devamsızlık açıklaması bekleniyor',N'Bölümde',@advisor,'2026-10-17');
    INSERT ProgramProgramAudit(At,Actor,Action,Record,Detail)
    VALUES(GETUTCDATE(),N'Kurgusal önizleme veri aracı',N'AtaPreviewSeedV1',N'KampusIskurAtaPreview',N'8 öğrenci, 9 başvuru, 3 birim, 4 katılım, aylık planlar, görevler ve izinler; gerçek kişi veya belge yok.');
    COMMIT TRANSACTION;
    PRINT 'Ata önizleme verileri oluşturuldu.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
