-- Yalnız bağımsız IskurVerification_ veritabanında çalışır. Kurgusal kişiler.
-- Parola özetleri tools/Test-DatabaseDesign.ps1 tarafından sağlanır.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE N'IskurVerification[_]%' THROW 51000,'Synthetic seed is allowed only in IskurVerification_ databases.',1;
BEGIN TRANSACTION;
IF EXISTS(SELECT 1 FROM ProgramProgramStudent WHERE Id='21000000-0000-0000-0000-000000000001')
BEGIN
    IF NOT EXISTS(SELECT 1 FROM ProgramProgramAudit WHERE Action=N'DatabaseDesignSeed-v1')
        THROW 51000,'Seed identity already exists without the fixture marker.',1;
    COMMIT;
    PRINT 'Database design fixture already exists; no records overwritten.';
    RETURN;
END;

DECLARE @faculty nvarchar(200)=N'Teknoloji Fakültesi',@department nvarchar(150)=N'Bilgisayar Mühendisliği';
DECLARE @secretary uniqueidentifier='91000000-0000-0000-0000-000000000002',@dean uniqueidentifier='91000000-0000-0000-0000-000000000003',@advisor uniqueidentifier='91000000-0000-0000-0000-000000000005',@previous uniqueidentifier='91000000-0000-0000-0000-000000000006';
INSERT Staff(Id,Username,FullName,PasswordHash,PasswordSalt,Role,Faculty,Department,IsActive) VALUES
('91000000-0000-0000-0000-000000000001',N'design-super@example.invalid',N'Örnek Teknik Yönetici',N'$(ISKUR_DESIGN_STAFF_HASH)',N'$(ISKUR_DESIGN_STAFF_SALT)','SUPER',N'',N'',1),
(@secretary,N'design-secretary@example.invalid',N'Örnek Fakülte Sekreterliği',N'$(ISKUR_DESIGN_STAFF_HASH)',N'$(ISKUR_DESIGN_STAFF_SALT)','FACULTY',@faculty,N'',1),
(@dean,N'design-dean@example.invalid',N'Örnek Dekanlık',N'$(ISKUR_DESIGN_STAFF_HASH)',N'$(ISKUR_DESIGN_STAFF_SALT)','FACULTY',@faculty,N'',1),
('91000000-0000-0000-0000-000000000004',N'design-head@example.invalid',N'Örnek Bölüm Başkanı',N'$(ISKUR_DESIGN_STAFF_HASH)',N'$(ISKUR_DESIGN_STAFF_SALT)','HEAD',@faculty,@department,1),
(@advisor,N'design-advisor@example.invalid',N'Örnek Güncel Danışman',N'$(ISKUR_DESIGN_STAFF_HASH)',N'$(ISKUR_DESIGN_STAFF_SALT)','ADVISOR',@faculty,@department,1),
(@previous,N'design-previous@example.invalid',N'Örnek Önceki Danışman',N'$(ISKUR_DESIGN_STAFF_HASH)',N'$(ISKUR_DESIGN_STAFF_SALT)','ADVISOR',@faculty,@department,0);

INSERT ProgramProgramDepartment(Id,Faculty,Name,Active) VALUES
('41000000-0000-0000-0000-000000000001',@faculty,@department,1),
('41000000-0000-0000-0000-000000000002',@faculty,N'Elektrik-Elektronik Mühendisliği',1);
INSERT ProgramProgramWorkUnit(Id,Faculty,Name,Active) VALUES('42000000-0000-0000-0000-000000000001',@faculty,N'Örnek Kütüphane Birimi',1);
INSERT Students(Id,StudentEmail,Password,FirstName,LastName,TcNo,StudentNo,Faculty,Department,Grade,Phone,CreatedAt,LastLogin)
VALUES('11000000-0000-0000-0000-000000000001',N'design-student@example.invalid',N'$(ISKUR_DESIGN_STUDENT_HASH)',N'Örnek',N'Öğrenci',N'10000000000',N'990000101',@faculty,@department,N'2. Sınıf',N'00000000000','2025-08-01',NULL);
INSERT ProgramProgramStudent(Id,TcNo,StudentNo,Name,Faculty,Department,DepartmentId,Email,Phone,Iban,RegistrationYear,Active)
VALUES('21000000-0000-0000-0000-000000000001',N'10000000000',N'990000101',N'Örnek Öğrenci',@faculty,@department,'41000000-0000-0000-0000-000000000001',N'design-student@example.invalid',N'00000000000',N'TR000000000000000000000000',2025,1);
INSERT LegacyMember(Id,FirstName,LastName,TcNo,StudentNo,Faculty,Department,Email,Phone,CreatedAt,IsActive,ClosureReason)
VALUES('31000000-0000-0000-0000-000000000001',N'Örnek',N'Öğrenci',N'10000000000',N'990000101',@faculty,@department,N'design-student@example.invalid',N'00000000000','2025-08-01',1,NULL);
INSERT StudentAccountLink(AccountId,ProgramStudentId,MemberId) VALUES('11000000-0000-0000-0000-000000000001','21000000-0000-0000-0000-000000000001','31000000-0000-0000-0000-000000000001');

INSERT ProgramParticipation(Id,StudentId,[Start],[End],Unit,UnitId,AdvisorId,Decision) VALUES
('51000000-0000-0000-0000-000000000001','21000000-0000-0000-0000-000000000001','2025-09-01','2026-07-31',N'Örnek Kütüphane Birimi','42000000-0000-0000-0000-000000000001',@previous,N'Örnek dönem sonu'),
('51000000-0000-0000-0000-000000000002','21000000-0000-0000-0000-000000000001','2026-09-01',NULL,N'Örnek Kütüphane Birimi','42000000-0000-0000-0000-000000000001',@advisor,N'');
INSERT ProgramAdvisorAssignment(Id,ParticipationId,AdvisorId,[From],[Until]) VALUES
('52000000-0000-0000-0000-000000000001','51000000-0000-0000-0000-000000000001',@previous,'2025-09-01','2026-07-31'),
('52000000-0000-0000-0000-000000000002','51000000-0000-0000-0000-000000000002',@previous,'2026-09-01','2026-09-30'),
('52000000-0000-0000-0000-000000000003','51000000-0000-0000-0000-000000000002',@advisor,'2026-10-01',NULL);

DECLARE @snapshot nvarchar(max)=N'{"Name":"Örnek Öğrenci - Tarihi Profil","TcNo":"10000000000","Iban":"TR000000000000000000000000","Department":"Bilgisayar Mühendisliği","Unit":"Örnek Kütüphane Birimi"}';
INSERT ProgramMonthlyPlan(Id,ParticipationId,[Year],[Month],State,ChangedAt,ApprovedBy,Explanation,ProfileSnapshot) VALUES
('61000000-0000-0000-0000-000000000001','51000000-0000-0000-0000-000000000001',2025,10,N'Onaylandı','2025-10-01',@secretary,N'Örnek geçmiş ay',@snapshot),
('61000000-0000-0000-0000-000000000002','51000000-0000-0000-0000-000000000001',2025,11,N'Onaylandı','2025-11-01',@secretary,N'Örnek ikinci ay',@snapshot),
('61000000-0000-0000-0000-000000000003','51000000-0000-0000-0000-000000000002',2026,10,N'Onaylandı','2026-10-01',@dean,N'Örnek aynı ay farklı yıl',@snapshot),
('61000000-0000-0000-0000-000000000004','51000000-0000-0000-0000-000000000002',2027,1,N'Onaylandı','2026-12-31',@dean,N'Örnek sonraki yıl',@snapshot);
INSERT ProgramPlannedDay(Id,PlanId,[Date],Slot,Hours,HasClass) VALUES
('71000000-0000-0000-0000-000000000001','61000000-0000-0000-0000-000000000001','2025-10-01',N'Tam',7.5,0),
('71000000-0000-0000-0000-000000000002','61000000-0000-0000-0000-000000000001','2025-10-15',N'Öğleden önce',3.75,0),
('71000000-0000-0000-0000-000000000003','61000000-0000-0000-0000-000000000002','2025-11-05',N'Tam',7.5,0),
('71000000-0000-0000-0000-000000000004','61000000-0000-0000-0000-000000000002','2025-11-12',N'Öğleden sonra',3.75,0),
('71000000-0000-0000-0000-000000000005','61000000-0000-0000-0000-000000000003','2026-10-01',N'Tam',7.5,0),
('71000000-0000-0000-0000-000000000006','61000000-0000-0000-0000-000000000003','2026-10-14',N'Öğleden önce',3.75,0),
('71000000-0000-0000-0000-000000000007','61000000-0000-0000-0000-000000000004','2027-01-04',N'Tam',7.5,0),
('71000000-0000-0000-0000-000000000008','61000000-0000-0000-0000-000000000004','2027-01-13',N'Öğleden sonra',3.75,0);
INSERT ProgramPlanExcludedDay(Id,PlanId,[Date],Reason) VALUES('72000000-0000-0000-0000-000000000001','61000000-0000-0000-0000-000000000003','2026-10-21',N'Örnek sınav günü');
INSERT ProgramProgramLeave(Id,ParticipationId,[Start],[End],Type,Reason,State,Days,AppliedAt,ReviewedBy,ReviewedAt,ReviewNote,DocumentPath,DocumentName)
VALUES('81000000-0000-0000-0000-000000000001','51000000-0000-0000-0000-000000000002','2026-10-14','2026-10-14',N'İzin',N'Örnek izin',N'Onaylandı',0.5,'2026-10-10',@dean,'2026-10-11',N'Örnek karar',NULL,NULL);
INSERT ProgramQrWindow(Id,CreatedBy,Faculty,[Start],[End],Secret) VALUES('82000000-0000-0000-0000-000000000001',@secretary,@faculty,'2026-10-01T08:00:00+03:00','2026-10-01T12:00:00+03:00',REPLICATE('A',64));
INSERT ProgramProgramAttendance(Id,PlannedDayId,WindowId,At,Hours,Reason,CorrectedBy)
VALUES('83000000-0000-0000-0000-000000000001','71000000-0000-0000-0000-000000000005','82000000-0000-0000-0000-000000000001','2026-10-01T09:00:00+03:00',7.5,N'Örnek devam',NULL);
INSERT ProgramProgramTask(Id,ParticipationId,AssignedBy,Description,AssignedAt,Due,Completed,CompletedAt)
VALUES('84000000-0000-0000-0000-000000000001','51000000-0000-0000-0000-000000000002',@advisor,N'Örnek kütüphane görevi','2026-10-01','2026-10-07',1,'2026-10-07');
INSERT ProgramTaskEvaluation(Id,TaskId,[By],At,Note,Completed) VALUES
('85000000-0000-0000-0000-000000000001','84000000-0000-0000-0000-000000000001',@advisor,'2026-10-03',N'Örnek ara değerlendirme',0),
('85000000-0000-0000-0000-000000000002','84000000-0000-0000-0000-000000000001',@advisor,'2026-10-07',N'Örnek sonuç değerlendirmesi',1);
INSERT ProgramProgramNotice(Id,ParticipationId,Date,Message,State,[By],At)
VALUES('86000000-0000-0000-0000-000000000001','51000000-0000-0000-0000-000000000002','2026-10-05',N'Örnek devamsızlık incelemesi',N'Dekanlıkta',@advisor,'2026-10-06');
INSERT ProgramProgramAudit(At,Actor,Action,Record,Detail) VALUES(SYSUTCDATETIME(),N'Test veri üreticisi',N'DatabaseDesignSeed-v1',N'990000101',N'Kurgusal test verileri: 2 katılım, 4 ay, 3 yıl. Uygun her haftayı kapsayan gerçek öğrenci planı değildir; şema örneğidir.');
COMMIT;
PRINT 'Synthetic database design fixture created.';

