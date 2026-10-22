# Fiziksel veri sözlüğü

SQL Server sys.tables/sys.columns/sys.foreign_keys metadata çıktısıdır. Kaynak: IskurVerification_DatabaseDesign_20261021. Örnek kişi verisi bu dosyada yer almaz. Tarih: 21 Ekim 2026.

## LegacyMember

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| FirstName | nvarchar(100) | Hayır |  |  |
| LastName | nvarchar(100) | Hayır |  |  |
| TcNo | nvarchar(450) | Hayır |  |  |
| StudentNo | nvarchar(450) | Hayır |  |  |
| Faculty | nvarchar(200) | Hayır |  |  |
| Department | nvarchar(150) | Hayır |  |  |
| Email | nvarchar(150) | Hayır |  |  |
| Phone | nvarchar(30) | Hayır |  |  |
| CreatedAt | datetime2 | Hayır |  |  |
| IsActive | bit | Hayır |  |  |
| ClosureReason | nvarchar(max) | Evet |  |  |

İndeks **IX_LegacyMember_StudentNo** (StudentNo); benzersiz: True.

İndeks **IX_LegacyMember_TcNo** (TcNo); benzersiz: True.

İndeks **PK_LegacyMember** (Id); benzersiz: True.

## ProgramAdvisorAssignment

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| ParticipationId | uniqueidentifier | Hayır | FK |  |
| AdvisorId | uniqueidentifier | Hayır | FK |  |
| From | datetime2 | Hayır |  |  |
| Until | datetime2 | Evet |  |  |

FK **FK_ProgramAdvisorAssignment_ProgramParticipation_ParticipationId**: ParticipationId → ProgramParticipation.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_ProgramAdvisorAssignment_Staff_AdvisorId**: AdvisorId → Staff.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_ProgramAdvisorAssignment_ParticipationId** (ParticipationId); benzersiz: False.

İndeks **IX_ProgramAdvisorAssignment_Period_From** (ParticipationId, From); benzersiz: False.

İndeks **IX_Relation_ProgramAdvisorAssignment_AdvisorId** (AdvisorId); benzersiz: False.

İndeks **PK_ProgramAdvisorAssignment** (Id); benzersiz: True.

CHECK **CK_ProgramAssignmentPeriod**: `([Until] IS NULL OR [Until]>=[From])`.

## ProgramIntegrityHistory

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| VersionId | nvarchar(100) | Hayır | PK |  |
| AppliedAt | datetime2 | Hayır |  | (sysutcdatetime()) |

İndeks **PK__ProgramI__16C6400F079ABB59** (VersionId); benzersiz: True.

## ProgramMonthlyPlan

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| ParticipationId | uniqueidentifier | Hayır | FK |  |
| Year | int | Hayır |  |  |
| Month | int | Hayır |  |  |
| State | nvarchar(max) | Hayır |  |  |
| ChangedAt | datetime2 | Hayır |  |  |
| ApprovedBy | uniqueidentifier | Evet | FK |  |
| Explanation | nvarchar(max) | Hayır |  |  |
| ProfileSnapshot | nvarchar(max) | Hayır |  |  |

FK **FK_ProgramMonthlyPlan_ProgramParticipation_ParticipationId**: ParticipationId → ProgramParticipation.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_ProgramMonthlyPlan_Staff_ApprovedBy**: ApprovedBy → Staff.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_ProgramMonthlyPlan_ParticipationId_Year_Month** (ParticipationId, Year, Month); benzersiz: True.

İndeks **IX_ProgramMonthlyPlan_Year_Month_Participation** (Year, Month, ParticipationId); benzersiz: False.

İndeks **IX_Relation_ProgramMonthlyPlan_ApprovedBy** (ApprovedBy); benzersiz: False.

İndeks **PK_ProgramMonthlyPlan** (Id); benzersiz: True.

CHECK **CK_ProgramMonth**: `([Month]>=(1) AND [Month]<=(12) AND ([Year]>=(2000) AND [Year]<=(2100)))`.

## ProgramParticipation

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| StudentId | uniqueidentifier | Hayır | FK |  |
| Start | date | Hayır |  |  |
| End | date | Evet |  |  |
| Unit | nvarchar(200) | Hayır |  |  |
| AdvisorId | uniqueidentifier | Evet | FK |  |
| Decision | nvarchar(max) | Hayır |  |  |
| UnitId | uniqueidentifier | Evet | FK |  |

FK **FK_ProgramParticipation_ProgramProgramStudent_StudentId**: StudentId → ProgramProgramStudent.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_ProgramParticipation_ProgramProgramWorkUnit_UnitId**: UnitId → ProgramProgramWorkUnit.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_ProgramParticipation_Staff_AdvisorId**: AdvisorId → Staff.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_ProgramParticipation_Student_Start** (StudentId, Start); benzersiz: False.

İndeks **IX_ProgramParticipation_StudentId** (StudentId); benzersiz: False.

İndeks **IX_ProgramParticipation_UnitId** (UnitId); benzersiz: False.

İndeks **IX_Relation_ProgramParticipation_AdvisorId** (AdvisorId); benzersiz: False.

İndeks **PK_ProgramParticipation** (Id); benzersiz: True.

CHECK **CK_ProgramPeriod**: `([End] IS NULL OR [End]>=[Start])`.

## ProgramPlanExcludedDay

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| PlanId | uniqueidentifier | Hayır | FK |  |
| Date | date | Hayır |  |  |
| Reason | nvarchar(max) | Hayır |  |  |

FK **FK_ProgramPlanExcludedDay_ProgramMonthlyPlan_PlanId**: PlanId → ProgramMonthlyPlan.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_ProgramPlanExcludedDay_PlanId_Date** (PlanId, Date); benzersiz: True.

İndeks **PK_ProgramPlanExcludedDay** (Id); benzersiz: True.

## ProgramPlannedDay

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| PlanId | uniqueidentifier | Hayır | FK |  |
| Date | date | Hayır |  |  |
| Slot | nvarchar(max) | Hayır |  |  |
| Hours | decimal(9,2) | Hayır |  |  |
| HasClass | bit | Hayır |  |  |

FK **FK_ProgramPlannedDay_ProgramMonthlyPlan_PlanId**: PlanId → ProgramMonthlyPlan.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_ProgramPlannedDay_PlanId_Date** (PlanId, Date); benzersiz: True.

İndeks **PK_ProgramPlannedDay** (Id); benzersiz: True.

CHECK **CK_ProgramHours**: `(CONVERT([decimal](9,2),[Hours])>(0) AND CONVERT([decimal](9,2),[Hours])<=(12))`.

## ProgramProgramAttendance

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| PlannedDayId | uniqueidentifier | Hayır | FK |  |
| WindowId | uniqueidentifier | Evet | FK |  |
| At | datetimeoffset | Hayır |  |  |
| Hours | decimal(9,2) | Hayır |  |  |
| Reason | nvarchar(max) | Hayır |  |  |
| CorrectedBy | uniqueidentifier | Evet | FK |  |

FK **FK_ProgramProgramAttendance_ProgramPlannedDay_PlannedDayId**: PlannedDayId → ProgramPlannedDay.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_ProgramProgramAttendance_ProgramQrWindow_WindowId**: WindowId → ProgramQrWindow.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_ProgramProgramAttendance_Staff_CorrectedBy**: CorrectedBy → Staff.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_ProgramProgramAttendance_PlannedDayId** (PlannedDayId); benzersiz: True.

İndeks **IX_ProgramProgramAttendance_WindowId** (WindowId); benzersiz: False.

İndeks **IX_Relation_ProgramProgramAttendance_CorrectedBy** (CorrectedBy); benzersiz: False.

İndeks **PK_ProgramProgramAttendance** (Id); benzersiz: True.

CHECK **CK_ProgramActualHours**: `(CONVERT([decimal](9,2),[Hours])>=(0) AND CONVERT([decimal](9,2),[Hours])<=(12))`.

## ProgramProgramAudit

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | bigint | Hayır | PK IDENTITY |  |
| At | datetime2 | Hayır |  |  |
| Actor | nvarchar(max) | Hayır |  |  |
| Action | nvarchar(max) | Hayır |  |  |
| Record | nvarchar(max) | Hayır |  |  |
| Detail | nvarchar(max) | Hayır |  |  |

İndeks **PK_ProgramProgramAudit** (Id); benzersiz: True.

## ProgramProgramDepartment

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| Faculty | nvarchar(200) | Hayır |  |  |
| Name | nvarchar(150) | Hayır |  |  |
| Active | bit | Hayır |  |  |

İndeks **IX_ProgramProgramDepartment_Faculty_Name** (Faculty, Name); benzersiz: True.

İndeks **PK_ProgramProgramDepartment** (Id); benzersiz: True.

## ProgramProgramHoliday

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Date | date | Hayır | PK |  |
| Name | nvarchar(max) | Hayır |  |  |

İndeks **PK_ProgramProgramHoliday** (Date); benzersiz: True.

## ProgramProgramLeave

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| ParticipationId | uniqueidentifier | Hayır | FK |  |
| Start | date | Hayır |  |  |
| End | date | Hayır |  |  |
| Type | nvarchar(max) | Hayır |  |  |
| Reason | nvarchar(max) | Hayır |  |  |
| State | nvarchar(max) | Hayır |  |  |
| Days | decimal(9,2) | Hayır |  |  |
| AppliedAt | datetime2 | Hayır |  |  |
| ReviewedBy | uniqueidentifier | Evet | FK |  |
| ReviewedAt | datetime2 | Evet |  |  |
| ReviewNote | nvarchar(max) | Hayır |  |  |
| DocumentName | nvarchar(max) | Evet |  |  |
| DocumentPath | nvarchar(max) | Evet |  |  |

FK **FK_ProgramProgramLeave_ProgramParticipation_ParticipationId**: ParticipationId → ProgramParticipation.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_ProgramProgramLeave_Staff_ReviewedBy**: ReviewedBy → Staff.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_ProgramProgramLeave_ParticipationId** (ParticipationId); benzersiz: False.

İndeks **IX_Relation_ProgramProgramLeave_ReviewedBy** (ReviewedBy); benzersiz: False.

İndeks **PK_ProgramProgramLeave** (Id); benzersiz: True.

CHECK **CK_ProgramLeave**: `([End]>=[Start] AND [Days]>=(0))`.

## ProgramProgramNotice

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| ParticipationId | uniqueidentifier | Hayır | FK |  |
| By | uniqueidentifier | Hayır | FK |  |
| Date | date | Hayır |  |  |
| Message | nvarchar(max) | Hayır |  |  |
| State | nvarchar(max) | Hayır |  |  |
| At | datetime2 | Hayır |  |  |

FK **FK_ProgramProgramNotice_ProgramParticipation_ParticipationId**: ParticipationId → ProgramParticipation.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_ProgramProgramNotice_Staff_By**: By → Staff.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_ProgramProgramNotice_ParticipationId** (ParticipationId); benzersiz: False.

İndeks **IX_Relation_ProgramProgramNotice_By** (By); benzersiz: False.

İndeks **PK_ProgramProgramNotice** (Id); benzersiz: True.

## ProgramProgramPolicy

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | int | Hayır | PK IDENTITY |  |
| LeaveDays | decimal(9,2) | Hayır |  |  |
| WarningDays | decimal(9,2) | Hayır |  |  |
| AbsenceLimit | int | Hayır |  |  |
| DailyHours | decimal(9,2) | Hayır |  |  |
| EditFromDay | int | Hayır |  |  |
| EditUntilDay | int | Hayır |  |  |
| MaxPlanningMonthsAhead | int | Hayır |  | ((0)) |

İndeks **PK_ProgramProgramPolicy** (Id); benzersiz: True.

## ProgramProgramStudent

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| TcNo | nvarchar(11) | Hayır |  |  |
| StudentNo | nvarchar(30) | Hayır |  |  |
| Name | nvarchar(200) | Hayır |  |  |
| Faculty | nvarchar(200) | Hayır |  |  |
| Department | nvarchar(150) | Hayır |  |  |
| Email | nvarchar(150) | Hayır |  |  |
| Phone | nvarchar(30) | Hayır |  |  |
| Iban | nvarchar(max) | Hayır |  |  |
| RegistrationYear | int | Hayır |  |  |
| Active | bit | Hayır |  |  |
| DepartmentId | uniqueidentifier | Evet | FK |  |

FK **FK_ProgramProgramStudent_ProgramProgramDepartment_DepartmentId**: DepartmentId → ProgramProgramDepartment.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_ProgramProgramStudent_DepartmentId** (DepartmentId); benzersiz: False.

İndeks **IX_ProgramProgramStudent_Email** (Email); benzersiz: True.

İndeks **IX_ProgramProgramStudent_StudentNo** (StudentNo); benzersiz: True.

İndeks **IX_ProgramProgramStudent_TcNo** (TcNo); benzersiz: True.

İndeks **PK_ProgramProgramStudent** (Id); benzersiz: True.

## ProgramProgramTask

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| ParticipationId | uniqueidentifier | Hayır | FK |  |
| AssignedBy | uniqueidentifier | Hayır | FK |  |
| Description | nvarchar(max) | Hayır |  |  |
| AssignedAt | datetime2 | Hayır |  |  |
| Due | date | Hayır |  |  |
| Completed | bit | Hayır |  |  |
| CompletedAt | datetime2 | Evet |  |  |

FK **FK_ProgramProgramTask_ProgramParticipation_ParticipationId**: ParticipationId → ProgramParticipation.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_ProgramProgramTask_Staff_AssignedBy**: AssignedBy → Staff.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_ProgramProgramTask_ParticipationId** (ParticipationId); benzersiz: False.

İndeks **IX_Relation_ProgramProgramTask_AssignedBy** (AssignedBy); benzersiz: False.

İndeks **PK_ProgramProgramTask** (Id); benzersiz: True.

## ProgramProgramWorkUnit

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| Faculty | nvarchar(200) | Hayır |  |  |
| Name | nvarchar(200) | Hayır |  |  |
| Active | bit | Hayır |  |  |

İndeks **IX_ProgramProgramWorkUnit_Faculty_Name** (Faculty, Name); benzersiz: True.

İndeks **PK_ProgramProgramWorkUnit** (Id); benzersiz: True.

## ProgramQrWindow

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| CreatedBy | uniqueidentifier | Hayır | FK |  |
| Faculty | nvarchar(max) | Hayır |  |  |
| Start | datetimeoffset | Hayır |  |  |
| End | datetimeoffset | Hayır |  |  |
| Secret | nvarchar(max) | Hayır |  |  |

FK **FK_ProgramQrWindow_Staff_CreatedBy**: CreatedBy → Staff.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_Relation_ProgramQrWindow_CreatedBy** (CreatedBy); benzersiz: False.

İndeks **PK_ProgramQrWindow** (Id); benzersiz: True.

## ProgramTaskEvaluation

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK |  |
| TaskId | uniqueidentifier | Hayır | FK |  |
| By | uniqueidentifier | Hayır | FK |  |
| At | datetime2 | Hayır |  |  |
| Note | nvarchar(max) | Hayır |  |  |
| Completed | bit | Hayır |  |  |

FK **FK_ProgramTaskEvaluation_ProgramProgramTask_TaskId**: TaskId → ProgramProgramTask.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_ProgramTaskEvaluation_Staff_By**: By → Staff.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_ProgramTaskEvaluation_TaskId** (TaskId); benzersiz: False.

İndeks **IX_Relation_ProgramTaskEvaluation_By** (By); benzersiz: False.

İndeks **PK_ProgramTaskEvaluation** (Id); benzersiz: True.

## Staff

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK | (newid()) |
| Username | nvarchar(150) | Hayır |  |  |
| FullName | nvarchar(200) | Hayır |  |  |
| PasswordHash | nvarchar(100) | Hayır |  |  |
| PasswordSalt | nvarchar(100) | Hayır |  |  |
| Role | nvarchar(20) | Hayır |  |  |
| Faculty | nvarchar(200) | Hayır |  |  |
| Department | nvarchar(150) | Hayır |  | (N'') |
| IsActive | bit | Hayır |  | ((1)) |

İndeks **PK__Staff__3214EC079EDECC89** (Id); benzersiz: True.

İndeks **UQ__Staff__536C85E446F23E07** (Username); benzersiz: True.

CHECK **CK_Staff_ProgramRole**: `([Role]='ADVISOR' OR [Role]='HEAD' OR [Role]='FACULTY' OR [Role]='SUPER')`.

## StudentAccountLink

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| AccountId | uniqueidentifier | Hayır | PK, FK |  |
| ProgramStudentId | uniqueidentifier | Hayır | FK |  |
| MemberId | uniqueidentifier | Hayır | FK |  |

FK **FK_StudentAccountLink_LegacyMember_MemberId**: MemberId → LegacyMember.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_StudentAccountLink_ProgramProgramStudent_ProgramStudentId**: ProgramStudentId → ProgramProgramStudent.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

FK **FK_StudentAccountLink_Students_AccountId**: AccountId → Students.Id; silme: NO_ACTION; etkin: True; doğrulanmış: True.

İndeks **IX_StudentAccountLink_MemberId** (MemberId); benzersiz: True.

İndeks **IX_StudentAccountLink_ProgramStudentId** (ProgramStudentId); benzersiz: True.

İndeks **PK_StudentAccountLink** (AccountId); benzersiz: True.

## Students

| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |
|---|---|---|---|---|
| Id | uniqueidentifier | Hayır | PK | (newsequentialid()) |
| StudentEmail | nvarchar(150) | Hayır |  |  |
| Password | nvarchar(255) | Hayır |  |  |
| FirstName | nvarchar(100) | Hayır |  |  |
| LastName | nvarchar(100) | Hayır |  |  |
| TcNo | nvarchar(11) | Hayır |  |  |
| StudentNo | nvarchar(30) | Hayır |  |  |
| Faculty | nvarchar(150) | Hayır |  |  |
| Department | nvarchar(150) | Hayır |  |  |
| Grade | nvarchar(50) | Hayır |  | (N'1. SÄ±nÄ±f') |
| Phone | nvarchar(30) | Hayır |  |  |
| CreatedAt | datetime2 | Hayır |  | (getutcdate()) |
| LastLogin | datetime2 | Evet |  |  |

İndeks **IX_Students_Email** (StudentEmail); benzersiz: False.

İndeks **IX_Students_Faculty** (Faculty); benzersiz: False.

İndeks **PK_Students** (Id); benzersiz: True.

İndeks **UQ_Students_Email** (StudentEmail); benzersiz: True.

İndeks **UQ_Students_StudentNo** (StudentNo); benzersiz: True.

İndeks **UQ_Students_TcNo** (TcNo); benzersiz: True.


