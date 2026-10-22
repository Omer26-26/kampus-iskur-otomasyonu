> 21 Ekim 2026: Bu dosya önceki EF model dökümüdür. DbContext'ler arası ek fiziksel FK'leri ve güncel SQL metadata alanlarını içeren teslim için [güncel veritabanı tasarımına](veritabani-tasarimi/README.md) bakınız.

# İlişkisel veritabanı şeması

EF Core modelinden üretildi. Bu komut veritabanına bağlanmaz. Staff hesabı mevcut ApplicationDbContext tarafından yönetilir; ProgramMigrationHistory ayrı migration geçmişidir.

## ProgramAdvisorAssignment

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| AdvisorId | uniqueidentifier | True |  |
| From | datetime2 | True |  |
| ParticipationId | uniqueidentifier | True |  FK → ProgramParticipation |
| Until | datetime2 | False |  |

İndeks: ParticipationId

## ProgramMonthlyPlan

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| ApprovedBy | uniqueidentifier | False |  |
| ChangedAt | datetime2 | True |  |
| Explanation | nvarchar(max) | True |  |
| Month | int | True |  |
| ParticipationId | uniqueidentifier | True |  FK → ProgramParticipation |
| ProfileSnapshot | nvarchar(max) | True |  |
| State | nvarchar(max) | True |  |
| Year | int | True |  |

İndeks: ParticipationId, Year, Month — benzersiz

## ProgramParticipation

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| AdvisorId | uniqueidentifier | False |  |
| Decision | nvarchar(max) | True |  |
| End | date | False |  |
| Start | date | True |  |
| StudentId | uniqueidentifier | True |  FK → ProgramProgramStudent |
| Unit | nvarchar(200) | True |  |
| UnitId | uniqueidentifier | False |  FK → ProgramProgramWorkUnit |

İndeks: StudentId

İndeks: UnitId

## ProgramPlanExcludedDay

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| Date | date | True |  |
| PlanId | uniqueidentifier | True |  FK → ProgramMonthlyPlan |
| Reason | nvarchar(max) | True |  |

İndeks: PlanId, Date — benzersiz

## ProgramPlannedDay

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| Date | date | True |  |
| HasClass | bit | True |  |
| Hours | decimal(9,2) | True |  |
| PlanId | uniqueidentifier | True |  FK → ProgramMonthlyPlan |
| Slot | nvarchar(max) | True |  |

İndeks: PlanId, Date — benzersiz

## ProgramProgramAttendance

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| At | datetimeoffset | True |  |
| CorrectedBy | uniqueidentifier | False |  |
| Hours | decimal(9,2) | True |  |
| PlannedDayId | uniqueidentifier | True |  FK → ProgramPlannedDay |
| Reason | nvarchar(max) | True |  |
| WindowId | uniqueidentifier | False |  FK → ProgramQrWindow |

İndeks: PlannedDayId — benzersiz

İndeks: WindowId

## ProgramProgramAudit

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | bigint | True | PK |
| Action | nvarchar(max) | True |  |
| Actor | nvarchar(max) | True |  |
| At | datetime2 | True |  |
| Detail | nvarchar(max) | True |  |
| Record | nvarchar(max) | True |  |

## ProgramProgramDepartment

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| Active | bit | True |  |
| Faculty | nvarchar(200) | True |  |
| Name | nvarchar(150) | True |  |

İndeks: Faculty, Name — benzersiz

## ProgramProgramHoliday

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Date | date | True | PK |
| Name | nvarchar(max) | True |  |

## ProgramProgramLeave

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| AppliedAt | datetime2 | True |  |
| Days | decimal(9,2) | True |  |
| DocumentName | nvarchar(max) | False |  |
| DocumentPath | nvarchar(max) | False |  |
| End | date | True |  |
| ParticipationId | uniqueidentifier | True |  FK → ProgramParticipation |
| Reason | nvarchar(max) | True |  |
| ReviewNote | nvarchar(max) | True |  |
| ReviewedAt | datetime2 | False |  |
| ReviewedBy | uniqueidentifier | False |  |
| Start | date | True |  |
| State | nvarchar(max) | True |  |
| Type | nvarchar(max) | True |  |

İndeks: ParticipationId

## ProgramProgramNotice

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| At | datetime2 | True |  |
| By | uniqueidentifier | True |  |
| Date | date | True |  |
| Message | nvarchar(max) | True |  |
| ParticipationId | uniqueidentifier | True |  FK → ProgramParticipation |
| State | nvarchar(max) | True |  |

İndeks: ParticipationId

## ProgramProgramPolicy

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | int | True | PK |
| AbsenceLimit | int | True |  |
| DailyHours | decimal(9,2) | True |  |
| EditFromDay | int | True |  |
| EditUntilDay | int | True |  |
| LeaveDays | decimal(9,2) | True |  |
| MaxPlanningMonthsAhead | int | True |  |
| WarningDays | decimal(9,2) | True |  |

## ProgramProgramStudent

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| Active | bit | True |  |
| Department | nvarchar(150) | True |  |
| DepartmentId | uniqueidentifier | False |  FK → ProgramProgramDepartment |
| Email | nvarchar(150) | True |  |
| Faculty | nvarchar(200) | True |  |
| Iban | nvarchar(max) | True |  |
| Name | nvarchar(200) | True |  |
| Phone | nvarchar(30) | True |  |
| RegistrationYear | int | True |  |
| StudentNo | nvarchar(30) | True |  |
| TcNo | nvarchar(11) | True |  |

İndeks: DepartmentId

İndeks: Email — benzersiz

İndeks: StudentNo — benzersiz

İndeks: TcNo — benzersiz

## ProgramProgramTask

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| AssignedAt | datetime2 | True |  |
| AssignedBy | uniqueidentifier | True |  |
| Completed | bit | True |  |
| CompletedAt | datetime2 | False |  |
| Description | nvarchar(max) | True |  |
| Due | date | True |  |
| ParticipationId | uniqueidentifier | True |  FK → ProgramParticipation |

İndeks: ParticipationId

## ProgramProgramWorkUnit

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| Active | bit | True |  |
| Faculty | nvarchar(200) | True |  |
| Name | nvarchar(200) | True |  |

İndeks: Faculty, Name — benzersiz

## ProgramQrWindow

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| CreatedBy | uniqueidentifier | True |  |
| End | datetimeoffset | True |  |
| Faculty | nvarchar(max) | True |  |
| Secret | nvarchar(max) | True |  |
| Start | datetimeoffset | True |  |

## ProgramTaskEvaluation

| Alan | Tür | Zorunlu | Anahtar |
|---|---|---|---|
| Id | uniqueidentifier | True | PK |
| At | datetime2 | True |  |
| By | uniqueidentifier | True |  |
| Completed | bit | True |  |
| Note | nvarchar(max) | True |  |
| TaskId | uniqueidentifier | True |  FK → ProgramProgramTask |

İndeks: TaskId


