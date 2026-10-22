-- Salt okunur örnekler. Parametreli uygulama sorgularında aynı kimlik zinciri kullanılır.
DECLARE @StudentNo nvarchar(30)=N'990000101',@Year int=2026,@Month int=10;

-- 1) Aynı öğrencinin bütün ayları, yılları ve katılım dönemleri.
SELECT s.StudentNo,s.Name,t.Id ParticipationId,t.[Start],t.[End],p.Id PlanId,p.[Year],p.[Month],p.State,
       SUM(d.Hours) PlannedHours
FROM ProgramProgramStudent s
JOIN ProgramParticipation t ON t.StudentId=s.Id
JOIN ProgramMonthlyPlan p ON p.ParticipationId=t.Id
LEFT JOIN ProgramPlannedDay d ON d.PlanId=p.Id
WHERE s.StudentNo=@StudentNo
GROUP BY s.StudentNo,s.Name,t.Id,t.[Start],t.[End],p.Id,p.[Year],p.[Month],p.State
ORDER BY p.[Year],p.[Month],t.[Start];

-- 2) Belirli yıl ve ay. Yalnız Month ile filtrelemek geçmiş yılları karıştırır.
SELECT p.Id PlanId,t.Id ParticipationId,p.[Year],p.[Month],d.[Date],d.Slot,d.Hours
FROM ProgramProgramStudent s
JOIN ProgramParticipation t ON t.StudentId=s.Id
JOIN ProgramMonthlyPlan p ON p.ParticipationId=t.Id
JOIN ProgramPlannedDay d ON d.PlanId=p.Id
WHERE s.StudentNo=@StudentNo AND p.[Year]=@Year AND p.[Month]=@Month
ORDER BY t.[Start],d.[Date];

-- 3) Yıllık toplam: kişi bilgisini her ay için çoğaltmadan hesaplanır.
SELECT p.[Year],COUNT(DISTINCT p.Id) PlanCount,SUM(d.Hours) PlannedHours
FROM ProgramProgramStudent s
JOIN ProgramParticipation t ON t.StudentId=s.Id
JOIN ProgramMonthlyPlan p ON p.ParticipationId=t.Id
JOIN ProgramPlannedDay d ON d.PlanId=p.Id
WHERE s.StudentNo=@StudentNo
GROUP BY p.[Year] ORDER BY p.[Year];

-- 4) Pasifleşmiş danışmanlar dahil atama geçmişi.
SELECT t.Id ParticipationId,a.[From],a.[Until],u.FullName,u.IsActive
FROM ProgramProgramStudent s
JOIN ProgramParticipation t ON t.StudentId=s.Id
JOIN ProgramAdvisorAssignment a ON a.ParticipationId=t.Id
JOIN Staff u ON u.Id=a.AdvisorId
WHERE s.StudentNo=@StudentNo ORDER BY a.[From];

-- 5) Tarihi ad ile güncel profilin ayrılması. JSON verisi uygulamada rol kapsamında gösterilir.
SELECT p.[Year],p.[Month],s.Name CurrentName,JSON_VALUE(p.ProfileSnapshot,'$.Name') HistoricalName
FROM ProgramProgramStudent s
JOIN ProgramParticipation t ON t.StudentId=s.Id
JOIN ProgramMonthlyPlan p ON p.ParticipationId=t.Id
WHERE s.StudentNo=@StudentNo ORDER BY p.[Year],p.[Month];
