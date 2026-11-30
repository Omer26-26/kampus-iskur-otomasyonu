using Microsoft.EntityFrameworkCore.Migrations;

namespace IskurOtomasyonu.Data.ProgramMigrations;

// Frozen physical-name map for the 2026-11-30 data-preserving migration.
// Do not derive an old migration from the mutable runtime TurkishDatabaseNames map.
internal static class TurkishPhysicalRenameOperations
{
    private static readonly (string OldName, string NewName)[] Tables =
    [
        ("ApplicationDocuments", "BasvuruBelgeleri"),
        ("Applications", "Basvurular"),
        ("LegacyCell", "ArsivHucreler"),
        ("LegacyChange", "ArsivDegisiklikler"),
        ("LegacyCompletion", "ArsivTamamlamalar"),
        ("LegacyCorrection", "ArsivDuzeltmeler"),
        ("LegacyEntry", "ArsivDevamKayitlari"),
        ("LegacyMember", "ArsivUyeler"),
        ("LegacyMonth", "ArsivAylar"),
        ("LegacyProfile", "ArsivProfiller"),
        ("LegacyProfileDay", "ArsivProfilGunleri"),
        ("LegacySnapshot", "ArsivAnlikGoruntuler"),
        ("LegacyState", "ArsivDurumu"),
        ("LegacyTraining", "ArsivEgitimler"),
        ("LegacyWeek", "ArsivHaftalar"),
        ("LegacyWeekDay", "ArsivHaftaGunleri"),
        ("LegacyWorkdayChange", "ArsivCalismaGunuTalepleri"),
        ("ProgramAcademicEvent", "ProgramAkademikEtkinlikler"),
        ("ProgramAdvisorAssignment", "ProgramEskiDanismanAtamalari"),
        ("ProgramArchiveBatch", "ProgramArsivAktarimPaketleri"),
        ("ProgramArchiveEvent", "ProgramArsivOlaylari"),
        ("ProgramAttendanceCampus", "ProgramYerleskeler"),
        ("ProgramCourse", "ProgramDersler"),
        ("ProgramCourseDeclaration", "ProgramDersBeyanlari"),
        ("ProgramCourseEventLink", "ProgramDersEtkinlikBaglantilari"),
        ("ProgramCourseSection", "ProgramDersSubeleri"),
        ("ProgramCourseSession", "ProgramDersOturumlari"),
        ("ProgramDocumentReview", "ProgramBelgeIncelemeleri"),
        ("ProgramEnrollmentOverride", "ProgramKayitIstisnalari"),
        ("ProgramFacultyCampus", "ProgramFakulteYerleskeleri"),
        ("ProgramLeaveMovement", "ProgramIzinHareketleri"),
        ("ProgramManualRegistrationReview", "ProgramManuelKayitKontrolleri"),
        ("ProgramMessage", "ProgramMesajlar"),
        ("ProgramMonthlyClose", "ProgramAylikKapanislar"),
        ("ProgramMonthlyCloseDay", "ProgramAylikKapanisGunleri"),
        ("ProgramMonthlyCloseRow", "ProgramAylikKapanisSatirlari"),
        ("ProgramMonthlyPlan", "ProgramAylikPlanlar"),
        ("ProgramParticipation", "ProgramKatilimlar"),
        ("ProgramPlanExcludedDay", "ProgramPlanDisiGunler"),
        ("ProgramPlannedDay", "ProgramPlanliGunler"),
        ("ProgramProgramAttendance", "ProgramDevamKayitlari"),
        ("ProgramProgramAudit", "ProgramIslemKayitlari"),
        ("ProgramProgramDepartment", "ProgramBolumler"),
        ("ProgramProgramHoliday", "ProgramResmiTatiller"),
        ("ProgramProgramIbanChange", "ProgramIbanDegisiklikleri"),
        ("ProgramProgramLeave", "ProgramIzinler"),
        ("ProgramProgramNotice", "ProgramBildirimler"),
        ("ProgramProgramPlanChangeRequest", "ProgramPlanDegisiklikTalepleri"),
        ("ProgramProgramPlanDraft", "ProgramPlanTaslaklari"),
        ("ProgramProgramPlanRevision", "ProgramPlanSurumleri"),
        ("ProgramProgramPolicy", "ProgramKurallar"),
        ("ProgramProgramStudent", "ProgramOgrenciler"),
        ("ProgramProgramStudentStaffAssignment", "ProgramOgrenciSorumluAtamalari"),
        ("ProgramProgramStudentUnitAssignment", "ProgramOgrenciBirimAtamalari"),
        ("ProgramProgramTask", "ProgramGorevler"),
        ("ProgramProgramUnitStaffAssignment", "ProgramBirimPersonelAtamalari"),
        ("ProgramProgramWorkUnit", "ProgramCalismaBirimleri"),
        ("ProgramQrSchedule", "ProgramQrZamanlamalari"),
        ("ProgramQrWindow", "ProgramQrPencereleri"),
        ("ProgramRegistrationPeriod", "ProgramKayitDonemleri"),
        ("ProgramSignatureEvent", "ProgramImzaKayitlari"),
        ("ProgramTaskEvaluation", "ProgramGorevDegerlendirmeleri"),
        ("ProgramTraining", "ProgramEgitimler"),
        ("ProgramTrainingAttendance", "ProgramEgitimKatilimlari"),
        ("ProgramTrainingExcuse", "ProgramEgitimMazeretleri"),
        ("ProgramWeeklyClassDay", "ProgramHaftalikDersGunleri"),
        ("Staff", "Personeller"),
        ("StudentAccountLink", "OgrenciHesapBaglantilari"),
        ("Students", "OgrenciHesaplari"),
        ("Units", "BasvuruBirimleri"),
    ];

    private static readonly (string OldTable, string OldName, string NewName)[] Columns =
    [
        ("ApplicationDocuments", "ApplicationId", "BasvuruId"),
        ("ApplicationDocuments", "ContentType", "IcerikTurKodu"),
        ("ApplicationDocuments", "CreatedAt", "OlusturulduZaman"),
        ("ApplicationDocuments", "DocumentCategory", "BelgeKategori"),
        ("ApplicationDocuments", "DocumentName", "BelgeAd"),
        ("ApplicationDocuments", "FileName", "DosyaAd"),
        ("ApplicationDocuments", "FilePath", "DosyaYol"),
        ("ApplicationDocuments", "FileSize", "DosyaBoyut"),
        ("Applications", "AdminNotes", "YoneticiNotlar"),
        ("Applications", "ApplicationType", "BasvuruTurKodu"),
        ("Applications", "AssignedUnitId", "AtandiBirimId"),
        ("Applications", "AssignedUnitName", "AtandiBirimAd"),
        ("Applications", "AssignmentDate", "AtamaTarih"),
        ("Applications", "AssignmentNotes", "AtamaNotlar"),
        ("Applications", "CreatedAt", "OlusturulduZaman"),
        ("Applications", "Department", "Bolum"),
        ("Applications", "Email", "Eposta"),
        ("Applications", "Faculty", "Fakulte"),
        ("Applications", "FirstName", "Ad"),
        ("Applications", "LastName", "Soyad"),
        ("Applications", "Phone", "Telefon"),
        ("Applications", "Status", "DurumKodu"),
        ("Applications", "StudentNo", "OgrenciNo"),
        ("Applications", "TrackingCode", "TakipKod"),
        ("Applications", "UpdatedAt", "GuncellendiZaman"),
        ("Applications", "WorkStartDate", "CalismaBaslangicTarih"),
        ("LegacyCell", "Date", "Tarih"),
        ("LegacyCell", "SnapshotId", "AnlikGoruntuId"),
        ("LegacyCell", "Status", "DurumKodu"),
        ("LegacyChange", "Action", "Islem"),
        ("LegacyChange", "After", "Sonrasi"),
        ("LegacyChange", "At", "Zaman"),
        ("LegacyChange", "Before", "Oncesi"),
        ("LegacyChange", "By", "Yapan"),
        ("LegacyChange", "Date", "Tarih"),
        ("LegacyChange", "Faculty", "Fakulte"),
        ("LegacyChange", "MemberId", "UyeId"),
        ("LegacyChange", "Reason", "Gerekce"),
        ("LegacyCompletion", "At", "Zaman"),
        ("LegacyCompletion", "By", "Yapan"),
        ("LegacyCompletion", "Date", "Tarih"),
        ("LegacyCompletion", "Faculty", "Fakulte"),
        ("LegacyCorrection", "CreatedAt", "OlusturulduZaman"),
        ("LegacyCorrection", "Date", "Tarih"),
        ("LegacyCorrection", "MemberId", "UyeId"),
        ("LegacyCorrection", "Reason", "Gerekce"),
        ("LegacyCorrection", "RequestedStatus", "IstendiDurumKodu"),
        ("LegacyCorrection", "ReviewNote", "IncelemeNot"),
        ("LegacyCorrection", "ReviewedAt", "IncelendiZaman"),
        ("LegacyCorrection", "ReviewedBy", "InceleyenId"),
        ("LegacyCorrection", "State", "Durum"),
        ("LegacyEntry", "Date", "Tarih"),
        ("LegacyEntry", "LeaveReceivedAt", "IzinAlindiZaman"),
        ("LegacyEntry", "LeaveReceivedBy", "IzniAlanId"),
        ("LegacyEntry", "MemberId", "UyeId"),
        ("LegacyEntry", "Status", "DurumKodu"),
        ("LegacyMember", "ClosureReason", "KapanmaGerekce"),
        ("LegacyMember", "CreatedAt", "OlusturulduZaman"),
        ("LegacyMember", "Department", "Bolum"),
        ("LegacyMember", "Email", "Eposta"),
        ("LegacyMember", "Faculty", "Fakulte"),
        ("LegacyMember", "FirstName", "Ad"),
        ("LegacyMember", "IsActive", "AktifMi"),
        ("LegacyMember", "LastName", "Soyad"),
        ("LegacyMember", "Phone", "Telefon"),
        ("LegacyMember", "StudentNo", "OgrenciNo"),
        ("LegacyMonth", "ApprovedAt", "OnaylandiZaman"),
        ("LegacyMonth", "ApprovedBy", "OnaylayanId"),
        ("LegacyMonth", "Faculty", "Fakulte"),
        ("LegacyMonth", "Locked", "Kilitlendi"),
        ("LegacyMonth", "Month", "Ay"),
        ("LegacyProfile", "EndDate", "BitisTarih"),
        ("LegacyProfile", "Grade", "Sinif"),
        ("LegacyProfile", "IsReserve", "YedekMi"),
        ("LegacyProfile", "MemberId", "UyeId"),
        ("LegacyProfile", "ScheduleFile", "TakvimDosya"),
        ("LegacyProfile", "ScheduleName", "TakvimAd"),
        ("LegacyProfile", "StartDate", "BaslangicTarih"),
        ("LegacyProfileDay", "Day", "Gun"),
        ("LegacyProfileDay", "MemberId", "UyeId"),
        ("LegacySnapshot", "MemberId", "UyeId"),
        ("LegacySnapshot", "Member_ClosureReason", "UyeKapanmaGerekce"),
        ("LegacySnapshot", "Member_CreatedAt", "UyeOlusturulduZaman"),
        ("LegacySnapshot", "Member_Department", "UyeBolum"),
        ("LegacySnapshot", "Member_Email", "UyeEposta"),
        ("LegacySnapshot", "Member_Faculty", "UyeFakulte"),
        ("LegacySnapshot", "Member_FirstName", "UyeIlkAd"),
        ("LegacySnapshot", "Member_IsActive", "UyeMiAktif"),
        ("LegacySnapshot", "Member_LastName", "UyeSonAd"),
        ("LegacySnapshot", "Member_Phone", "UyeTelefon"),
        ("LegacySnapshot", "Member_StudentNo", "UyeOgrenciNo"),
        ("LegacySnapshot", "Member_TcNo", "UyeTcNo"),
        ("LegacySnapshot", "MonthId", "AyId"),
        ("LegacySnapshot", "SnapshotMemberId", "AnlikGoruntuUyeId"),
        ("LegacySnapshot", "Unit", "Birim"),
        ("LegacyState", "ImportedAt", "AktarildiZaman"),
        ("LegacyState", "SourceFingerprint", "KaynakParmakIzi"),
        ("LegacyState", "Version", "SurumNo"),
        ("LegacyTraining", "Date", "Tarih"),
        ("LegacyTraining", "Faculty", "Fakulte"),
        ("LegacyTraining", "Title", "Unvan"),
        ("LegacyWeek", "MemberId", "UyeId"),
        ("LegacyWeek", "Week", "Hafta"),
        ("LegacyWeekDay", "Day", "Gun"),
        ("LegacyWeekDay", "MemberId", "UyeId"),
        ("LegacyWeekDay", "Week", "Hafta"),
        ("LegacyWorkdayChange", "AfternoonClass", "OgleSonraDers"),
        ("LegacyWorkdayChange", "CreatedAt", "OlusturulduZaman"),
        ("LegacyWorkdayChange", "CreatedBy", "OlusturanId"),
        ("LegacyWorkdayChange", "Date", "Tarih"),
        ("LegacyWorkdayChange", "MemberId", "UyeId"),
        ("LegacyWorkdayChange", "MorningClass", "SabahDers"),
        ("LegacyWorkdayChange", "NewDays", "YeniGunler"),
        ("LegacyWorkdayChange", "Reason", "Gerekce"),
        ("LegacyWorkdayChange", "ResolvedAt", "CozulduZaman"),
        ("LegacyWorkdayChange", "State", "Durum"),
        ("ProgramAcademicEvent", "Date", "Tarih"),
        ("ProgramAcademicEvent", "EndTime", "BitisSaat"),
        ("ProgramAcademicEvent", "Kind", "Tur"),
        ("ProgramAcademicEvent", "ParticipationId", "KatilimId"),
        ("ProgramAcademicEvent", "Source", "Kaynak"),
        ("ProgramAcademicEvent", "StartTime", "BaslangicSaat"),
        ("ProgramAcademicEvent", "Title", "Unvan"),
        ("ProgramAdvisorAssignment", "AdvisorId", "DanismanId"),
        ("ProgramAdvisorAssignment", "From", "GecerliBaslangic"),
        ("ProgramAdvisorAssignment", "ParticipationId", "KatilimId"),
        ("ProgramAdvisorAssignment", "Until", "GecerliBitis"),
        ("ProgramArchiveBatch", "AcademicPeriod", "AkademikDonem"),
        ("ProgramArchiveBatch", "ColumnMeaning", "SutunAnlam"),
        ("ProgramArchiveBatch", "Faculty", "Fakulte"),
        ("ProgramArchiveBatch", "FileSha256", "DosyaSha256"),
        ("ProgramArchiveBatch", "ImportedAt", "AktarildiZaman"),
        ("ProgramArchiveBatch", "ImportedBy", "AktaranId"),
        ("ProgramArchiveBatch", "Kind", "Tur"),
        ("ProgramArchiveBatch", "ReliabilityNote", "GuvenilirlikNot"),
        ("ProgramArchiveBatch", "RevertReason", "GeriAlGerekce"),
        ("ProgramArchiveBatch", "RevertedAt", "GeriAlindiZaman"),
        ("ProgramArchiveBatch", "RevertedBy", "GeriAlanId"),
        ("ProgramArchiveBatch", "RowCount", "SatirSayisi"),
        ("ProgramArchiveBatch", "SourceFileName", "KaynakDosyaAd"),
        ("ProgramArchiveBatch", "SourceOwner", "KaynakSahip"),
        ("ProgramArchiveBatch", "Status", "DurumKodu"),
        ("ProgramArchiveBatch", "UploadedAt", "YuklendiZaman"),
        ("ProgramArchiveEvent", "AcademicDepartment", "AkademikBolum"),
        ("ProgramArchiveEvent", "AcademicPeriod", "AkademikDonem"),
        ("ProgramArchiveEvent", "Active", "Aktif"),
        ("ProgramArchiveEvent", "ActualMinutes", "GerceklesenDakika"),
        ("ProgramArchiveEvent", "BatchId", "PaketId"),
        ("ProgramArchiveEvent", "Date", "Tarih"),
        ("ProgramArchiveEvent", "Faculty", "Fakulte"),
        ("ProgramArchiveEvent", "Kind", "Tur"),
        ("ProgramArchiveEvent", "PlannedMinutes", "PlanlananDakika"),
        ("ProgramArchiveEvent", "ResponsibleStaffName", "SorumluPersonelAd"),
        ("ProgramArchiveEvent", "SourceReference", "KaynakBasvuru"),
        ("ProgramArchiveEvent", "SourceRow", "KaynakSatir"),
        ("ProgramArchiveEvent", "StudentName", "OgrenciAd"),
        ("ProgramArchiveEvent", "StudentNo", "OgrenciNo"),
        ("ProgramArchiveEvent", "UnitResponsibleName", "BirimSorumluAd"),
        ("ProgramArchiveEvent", "WorkUnitName", "CalismaBirimAd"),
        ("ProgramAttendanceCampus", "Active", "Aktif"),
        ("ProgramAttendanceCampus", "BoundaryJson", "SinirJson"),
        ("ProgramAttendanceCampus", "IsMainCampus", "AnaYerleskeMi"),
        ("ProgramAttendanceCampus", "Latitude", "Enlem"),
        ("ProgramAttendanceCampus", "Longitude", "Boylam"),
        ("ProgramAttendanceCampus", "Name", "Ad"),
        ("ProgramAttendanceCampus", "RadiusMeters", "YaricapMetre"),
        ("ProgramAttendanceCampus", "Revision", "Surum"),
        ("ProgramAttendanceCampus", "Source", "Kaynak"),
        ("ProgramCourse", "Active", "Aktif"),
        ("ProgramCourse", "Code", "Kod"),
        ("ProgramCourse", "DepartmentId", "BolumId"),
        ("ProgramCourse", "EndsOn", "BiterTarihinde"),
        ("ProgramCourse", "Faculty", "Fakulte"),
        ("ProgramCourse", "Name", "Ad"),
        ("ProgramCourse", "StartsOn", "BaslarTarihinde"),
        ("ProgramCourse", "Term", "Yariyil"),
        ("ProgramCourseDeclaration", "CourseId", "DersId"),
        ("ProgramCourseDeclaration", "DeclaredAt", "BeyanEdildiZaman"),
        ("ProgramCourseDeclaration", "ParticipationId", "KatilimId"),
        ("ProgramCourseDeclaration", "SectionId", "SubeId"),
        ("ProgramCourseDeclaration", "WithdrawnAt", "CekildiZaman"),
        ("ProgramCourseEventLink", "AcademicEventId", "AkademikEtkinlikId"),
        ("ProgramCourseEventLink", "DeclarationId", "BeyanId"),
        ("ProgramCourseSection", "Active", "Aktif"),
        ("ProgramCourseSection", "Code", "Kod"),
        ("ProgramCourseSection", "CourseId", "DersId"),
        ("ProgramCourseSection", "EducationCode", "OgretimKod"),
        ("ProgramCourseSession", "EndTime", "BitisSaat"),
        ("ProgramCourseSession", "Place", "Yer"),
        ("ProgramCourseSession", "SectionId", "SubeId"),
        ("ProgramCourseSession", "StartTime", "BaslangicSaat"),
        ("ProgramCourseSession", "Weekday", "HaftaGunu"),
        ("ProgramDocumentReview", "ActorId", "IslemiYapanId"),
        ("ProgramDocumentReview", "ApplicationId", "BasvuruId"),
        ("ProgramDocumentReview", "At", "Zaman"),
        ("ProgramDocumentReview", "DocumentId", "BelgeId"),
        ("ProgramDocumentReview", "Reason", "Gerekce"),
        ("ProgramDocumentReview", "State", "Durum"),
        ("ProgramEnrollmentOverride", "ActorId", "IslemiYapanId"),
        ("ProgramEnrollmentOverride", "At", "Zaman"),
        ("ProgramEnrollmentOverride", "MemberId", "UyeId"),
        ("ProgramEnrollmentOverride", "ParticipationId", "KatilimId"),
        ("ProgramEnrollmentOverride", "Reason", "Gerekce"),
        ("ProgramEnrollmentOverride", "Start", "Baslangic"),
        ("ProgramFacultyCampus", "CampusId", "YerleskeId"),
        ("ProgramFacultyCampus", "Faculty", "Fakulte"),
        ("ProgramFacultyCampus", "PosterId", "AfisId"),
        ("ProgramLeaveMovement", "ActorId", "IslemiYapanId"),
        ("ProgramLeaveMovement", "At", "Zaman"),
        ("ProgramLeaveMovement", "Delta", "Degisim"),
        ("ProgramLeaveMovement", "Kind", "Tur"),
        ("ProgramLeaveMovement", "LeaveId", "IzinId"),
        ("ProgramLeaveMovement", "ParticipationId", "KatilimId"),
        ("ProgramLeaveMovement", "Reason", "Gerekce"),
        ("ProgramManualRegistrationReview", "ActorId", "IslemiYapanId"),
        ("ProgramManualRegistrationReview", "At", "Zaman"),
        ("ProgramManualRegistrationReview", "MemberId", "UyeId"),
        ("ProgramManualRegistrationReview", "Period", "Donem"),
        ("ProgramMessage", "Body", "Icerik"),
        ("ProgramMessage", "Faculty", "Fakulte"),
        ("ProgramMessage", "ParticipationId", "KatilimId"),
        ("ProgramMessage", "ReadAt", "OkunduZaman"),
        ("ProgramMessage", "RecipientId", "AliciId"),
        ("ProgramMessage", "RecipientRole", "AliciRol"),
        ("ProgramMessage", "RelatedKind", "IlgiliTur"),
        ("ProgramMessage", "RelatedRecordId", "IlgiliKayitId"),
        ("ProgramMessage", "SenderId", "GonderenId"),
        ("ProgramMessage", "SenderRole", "GonderenRol"),
        ("ProgramMessage", "SentAt", "GonderildiZaman"),
        ("ProgramMessage", "Subject", "Konu"),
        ("ProgramMessage", "UnitId", "BirimId"),
        ("ProgramMonthlyClose", "Faculty", "Fakulte"),
        ("ProgramMonthlyClose", "LockedAt", "KilitlendiZaman"),
        ("ProgramMonthlyClose", "LockedBy", "KilitleyenId"),
        ("ProgramMonthlyClose", "Month", "Ay"),
        ("ProgramMonthlyClose", "PreviousVersionId", "OncekiSurumNoId"),
        ("ProgramMonthlyClose", "Reason", "Gerekce"),
        ("ProgramMonthlyClose", "SourceSha256", "KaynakSha256"),
        ("ProgramMonthlyClose", "State", "Durum"),
        ("ProgramMonthlyClose", "Version", "SurumNo"),
        ("ProgramMonthlyClose", "Year", "Yil"),
        ("ProgramMonthlyCloseDay", "ActualMinutes", "GerceklesenDakika"),
        ("ProgramMonthlyCloseDay", "ActualUnitName", "GerceklesenBirimAd"),
        ("ProgramMonthlyCloseDay", "Date", "Tarih"),
        ("ProgramMonthlyCloseDay", "ResponsibleName", "SorumluAd"),
        ("ProgramMonthlyCloseDay", "RowId", "SatirId"),
        ("ProgramMonthlyCloseDay", "TrainingExcuse", "EgitimMazeret"),
        ("ProgramMonthlyCloseDay", "TrainingVerified", "EgitimDogrulandiMi"),
        ("ProgramMonthlyCloseDay", "WorkCode", "CalismaKod"),
        ("ProgramMonthlyCloseRow", "AbsentDates", "GelmediTarihler"),
        ("ProgramMonthlyCloseRow", "AcademicDepartment", "AkademikBolum"),
        ("ProgramMonthlyCloseRow", "ActualUnitNames", "GerceklesenBirimAdlar"),
        ("ProgramMonthlyCloseRow", "Amount", "Tutar"),
        ("ProgramMonthlyCloseRow", "CloseId", "KapanisId"),
        ("ProgramMonthlyCloseRow", "ControlState", "KontrolDurum"),
        ("ProgramMonthlyCloseRow", "IbanVerificationStatus", "IbanDogrulamaDurumKodu"),
        ("ProgramMonthlyCloseRow", "LeaveDates", "IzinTarihler"),
        ("ProgramMonthlyCloseRow", "LeaveDebit", "IzinDusum"),
        ("ProgramMonthlyCloseRow", "ParticipationId", "KatilimId"),
        ("ProgramMonthlyCloseRow", "PaymentReady", "OdemeHazirMi"),
        ("ProgramMonthlyCloseRow", "ResponsibleNames", "SorumluAdlar"),
        ("ProgramMonthlyCloseRow", "StudentName", "OgrenciAd"),
        ("ProgramMonthlyCloseRow", "StudentNo", "OgrenciNo"),
        ("ProgramMonthlyCloseRow", "TrainingExcuseDates", "EgitimMazeretTarihler"),
        ("ProgramMonthlyCloseRow", "VerifiedTrainingDates", "DogrulandiEgitimTarihler"),
        ("ProgramMonthlyCloseRow", "VerifiedWorkDates", "DogrulandiCalismaTarihler"),
        ("ProgramMonthlyCloseRow", "VerifiedWorkMinutes", "DogrulandiCalismaDakika"),
        ("ProgramMonthlyPlan", "ApprovedBy", "OnaylayanId"),
        ("ProgramMonthlyPlan", "ChangedAt", "DegistiZaman"),
        ("ProgramMonthlyPlan", "Explanation", "Aciklama"),
        ("ProgramMonthlyPlan", "Month", "Ay"),
        ("ProgramMonthlyPlan", "ParticipationId", "KatilimId"),
        ("ProgramMonthlyPlan", "ProfileSnapshot", "ProfilAnlikGoruntu"),
        ("ProgramMonthlyPlan", "State", "Durum"),
        ("ProgramMonthlyPlan", "Version", "SurumNo"),
        ("ProgramMonthlyPlan", "Year", "Yil"),
        ("ProgramParticipation", "AdvisorId", "DanismanId"),
        ("ProgramParticipation", "Decision", "Karar"),
        ("ProgramParticipation", "End", "Bitis"),
        ("ProgramParticipation", "IsReserve", "YedekMi"),
        ("ProgramParticipation", "LeaveEntitlement", "IzinHak"),
        ("ProgramParticipation", "PlannedEnd", "PlanlananBitis"),
        ("ProgramParticipation", "Start", "Baslangic"),
        ("ProgramParticipation", "StudentId", "OgrenciId"),
        ("ProgramParticipation", "Unit", "Birim"),
        ("ProgramParticipation", "UnitId", "BirimId"),
        ("ProgramPlanExcludedDay", "Date", "Tarih"),
        ("ProgramPlanExcludedDay", "Reason", "Gerekce"),
        ("ProgramPlannedDay", "Date", "Tarih"),
        ("ProgramPlannedDay", "EndTime", "BitisSaat"),
        ("ProgramPlannedDay", "HasClass", "DersVarMi"),
        ("ProgramPlannedDay", "Hours", "Saat"),
        ("ProgramPlannedDay", "Slot", "Dilim"),
        ("ProgramPlannedDay", "StartTime", "BaslangicSaat"),
        ("ProgramProgramAttendance", "At", "Zaman"),
        ("ProgramProgramAttendance", "CampusId", "YerleskeId"),
        ("ProgramProgramAttendance", "CheckoutAt", "CikisZaman"),
        ("ProgramProgramAttendance", "CheckoutWindowId", "CikisPencereId"),
        ("ProgramProgramAttendance", "CorrectedBy", "DuzeltenId"),
        ("ProgramProgramAttendance", "Hours", "Saat"),
        ("ProgramProgramAttendance", "PlannedDayId", "PlanlananGunId"),
        ("ProgramProgramAttendance", "Reason", "Gerekce"),
        ("ProgramProgramAttendance", "State", "Durum"),
        ("ProgramProgramAttendance", "WindowId", "PencereId"),
        ("ProgramProgramAudit", "Action", "Islem"),
        ("ProgramProgramAudit", "Actor", "IslemiYapan"),
        ("ProgramProgramAudit", "At", "Zaman"),
        ("ProgramProgramAudit", "Detail", "Ayrinti"),
        ("ProgramProgramAudit", "Faculty", "Fakulte"),
        ("ProgramProgramAudit", "Record", "Kayit"),
        ("ProgramProgramAudit", "RequestId", "TalepId"),
        ("ProgramProgramDepartment", "Active", "Aktif"),
        ("ProgramProgramDepartment", "Faculty", "Fakulte"),
        ("ProgramProgramDepartment", "Name", "Ad"),
        ("ProgramProgramHoliday", "Date", "Tarih"),
        ("ProgramProgramHoliday", "Name", "Ad"),
        ("ProgramProgramIbanChange", "ActorId", "IslemiYapanId"),
        ("ProgramProgramIbanChange", "At", "Zaman"),
        ("ProgramProgramIbanChange", "CurrentIban", "GuncelIban"),
        ("ProgramProgramIbanChange", "OwnerName", "SahipAd"),
        ("ProgramProgramIbanChange", "PreviousIban", "OncekiIban"),
        ("ProgramProgramIbanChange", "Reason", "Gerekce"),
        ("ProgramProgramIbanChange", "Source", "Kaynak"),
        ("ProgramProgramIbanChange", "Status", "DurumKodu"),
        ("ProgramProgramIbanChange", "StudentId", "OgrenciId"),
        ("ProgramProgramLeave", "AppliedAt", "UygulandiZaman"),
        ("ProgramProgramLeave", "Days", "Gunler"),
        ("ProgramProgramLeave", "DocumentName", "BelgeAd"),
        ("ProgramProgramLeave", "DocumentPath", "BelgeYol"),
        ("ProgramProgramLeave", "End", "Bitis"),
        ("ProgramProgramLeave", "ParticipationId", "KatilimId"),
        ("ProgramProgramLeave", "Reason", "Gerekce"),
        ("ProgramProgramLeave", "ReviewNote", "IncelemeNot"),
        ("ProgramProgramLeave", "ReviewedAt", "IncelendiZaman"),
        ("ProgramProgramLeave", "ReviewedBy", "InceleyenId"),
        ("ProgramProgramLeave", "Start", "Baslangic"),
        ("ProgramProgramLeave", "State", "Durum"),
        ("ProgramProgramLeave", "Type", "TurKodu"),
        ("ProgramProgramNotice", "At", "Zaman"),
        ("ProgramProgramNotice", "By", "Yapan"),
        ("ProgramProgramNotice", "Date", "Tarih"),
        ("ProgramProgramNotice", "Message", "Mesaj"),
        ("ProgramProgramNotice", "ParticipationId", "KatilimId"),
        ("ProgramProgramNotice", "State", "Durum"),
        ("ProgramProgramPlanChangeRequest", "BaseVersion", "TemelSurumNo"),
        ("ProgramProgramPlanChangeRequest", "Reason", "Gerekce"),
        ("ProgramProgramPlanChangeRequest", "ReviewNote", "IncelemeNot"),
        ("ProgramProgramPlanChangeRequest", "ReviewedAt", "IncelendiZaman"),
        ("ProgramProgramPlanChangeRequest", "ReviewedBy", "InceleyenId"),
        ("ProgramProgramPlanChangeRequest", "SnapshotJson", "AnlikGoruntuJson"),
        ("ProgramProgramPlanChangeRequest", "State", "Durum"),
        ("ProgramProgramPlanChangeRequest", "SubmittedAt", "GonderildiZaman"),
        ("ProgramProgramPlanChangeRequest", "SubmittedBy", "GonderenId"),
        ("ProgramProgramPlanDraft", "BasePlanVersion", "TemelPlanSurumNo"),
        ("ProgramProgramPlanDraft", "ChangedAt", "DegistiZaman"),
        ("ProgramProgramPlanDraft", "ChangedBy", "DegistirenId"),
        ("ProgramProgramPlanDraft", "Month", "Ay"),
        ("ProgramProgramPlanDraft", "ParticipationId", "KatilimId"),
        ("ProgramProgramPlanDraft", "Revision", "Surum"),
        ("ProgramProgramPlanDraft", "SnapshotJson", "AnlikGoruntuJson"),
        ("ProgramProgramPlanDraft", "Year", "Yil"),
        ("ProgramProgramPlanRevision", "Action", "Islem"),
        ("ProgramProgramPlanRevision", "ActorId", "IslemiYapanId"),
        ("ProgramProgramPlanRevision", "At", "Zaman"),
        ("ProgramProgramPlanRevision", "Reason", "Gerekce"),
        ("ProgramProgramPlanRevision", "SnapshotJson", "AnlikGoruntuJson"),
        ("ProgramProgramPlanRevision", "State", "Durum"),
        ("ProgramProgramPlanRevision", "Version", "SurumNo"),
        ("ProgramProgramPolicy", "AbsenceLimit", "DevamsizlikSinir"),
        ("ProgramProgramPolicy", "DailyHours", "GunlukSaat"),
        ("ProgramProgramPolicy", "EditFromDay", "DuzenlemeGecerliBaslangicGun"),
        ("ProgramProgramPolicy", "EditUntilDay", "DuzenlemeGecerliBitisGun"),
        ("ProgramProgramPolicy", "LeaveDays", "IzinGunler"),
        ("ProgramProgramPolicy", "MaxPlanningMonthsAhead", "AzamiPlanlamaAylarIleri"),
        ("ProgramProgramPolicy", "WarningDays", "UyariGunler"),
        ("ProgramProgramStudent", "Active", "Aktif"),
        ("ProgramProgramStudent", "Department", "Bolum"),
        ("ProgramProgramStudent", "DepartmentId", "BolumId"),
        ("ProgramProgramStudent", "Email", "Eposta"),
        ("ProgramProgramStudent", "Faculty", "Fakulte"),
        ("ProgramProgramStudent", "IbanOwnerName", "IbanSahipAd"),
        ("ProgramProgramStudent", "IbanVerificationSource", "IbanDogrulamaKaynak"),
        ("ProgramProgramStudent", "IbanVerificationStatus", "IbanDogrulamaDurumKodu"),
        ("ProgramProgramStudent", "IbanVerifiedAt", "IbanDogrulandiZaman"),
        ("ProgramProgramStudent", "IbanVerifiedBy", "IbanDogrulayanId"),
        ("ProgramProgramStudent", "Name", "Ad"),
        ("ProgramProgramStudent", "Phone", "Telefon"),
        ("ProgramProgramStudent", "RegistrationYear", "KayitYil"),
        ("ProgramProgramStudent", "StudentNo", "OgrenciNo"),
        ("ProgramProgramStudentStaffAssignment", "AssignedAt", "AtandiZaman"),
        ("ProgramProgramStudentStaffAssignment", "AssignedBy", "AtayanId"),
        ("ProgramProgramStudentStaffAssignment", "From", "GecerliBaslangic"),
        ("ProgramProgramStudentStaffAssignment", "ParticipationId", "KatilimId"),
        ("ProgramProgramStudentStaffAssignment", "StaffId", "PersonelId"),
        ("ProgramProgramStudentStaffAssignment", "Until", "GecerliBitis"),
        ("ProgramProgramStudentUnitAssignment", "AssignedAt", "AtandiZaman"),
        ("ProgramProgramStudentUnitAssignment", "AssignedBy", "AtayanId"),
        ("ProgramProgramStudentUnitAssignment", "From", "GecerliBaslangic"),
        ("ProgramProgramStudentUnitAssignment", "Kind", "Tur"),
        ("ProgramProgramStudentUnitAssignment", "ParticipationId", "KatilimId"),
        ("ProgramProgramStudentUnitAssignment", "UnitId", "BirimId"),
        ("ProgramProgramStudentUnitAssignment", "Until", "GecerliBitis"),
        ("ProgramProgramTask", "AssignedAt", "AtandiZaman"),
        ("ProgramProgramTask", "AssignedBy", "AtayanId"),
        ("ProgramProgramTask", "Completed", "Tamamlandi"),
        ("ProgramProgramTask", "CompletedAt", "TamamlandiZaman"),
        ("ProgramProgramTask", "Description", "Aciklama"),
        ("ProgramProgramTask", "Due", "Vade"),
        ("ProgramProgramTask", "ParticipationId", "KatilimId"),
        ("ProgramProgramUnitStaffAssignment", "AssignedAt", "AtandiZaman"),
        ("ProgramProgramUnitStaffAssignment", "AssignedBy", "AtayanId"),
        ("ProgramProgramUnitStaffAssignment", "From", "GecerliBaslangic"),
        ("ProgramProgramUnitStaffAssignment", "Period", "Donem"),
        ("ProgramProgramUnitStaffAssignment", "Role", "Rol"),
        ("ProgramProgramUnitStaffAssignment", "StaffId", "PersonelId"),
        ("ProgramProgramUnitStaffAssignment", "UnitId", "BirimId"),
        ("ProgramProgramUnitStaffAssignment", "Until", "GecerliBitis"),
        ("ProgramProgramWorkUnit", "AcademicDepartmentId", "AkademikBolumId"),
        ("ProgramProgramWorkUnit", "Active", "Aktif"),
        ("ProgramProgramWorkUnit", "AttendanceMethod", "DevamYontem"),
        ("ProgramProgramWorkUnit", "Capacity", "Kapasite"),
        ("ProgramProgramWorkUnit", "Code", "Kod"),
        ("ProgramProgramWorkUnit", "Faculty", "Fakulte"),
        ("ProgramProgramWorkUnit", "Latitude", "Enlem"),
        ("ProgramProgramWorkUnit", "LocationDescription", "KonumAciklama"),
        ("ProgramProgramWorkUnit", "LocationType", "KonumTurKodu"),
        ("ProgramProgramWorkUnit", "Longitude", "Boylam"),
        ("ProgramProgramWorkUnit", "Name", "Ad"),
        ("ProgramProgramWorkUnit", "OutsideFaculty", "FakulteDisindaMi"),
        ("ProgramProgramWorkUnit", "ParentUnitId", "UstBirimId"),
        ("ProgramProgramWorkUnit", "RadiusMeters", "YaricapMetre"),
        ("ProgramQrSchedule", "DayKey", "GunAnahtar"),
        ("ProgramQrSchedule", "EntryTime", "GirisSaat"),
        ("ProgramQrSchedule", "ExitTime", "CikisSaat"),
        ("ProgramQrSchedule", "Scope", "Kapsam"),
        ("ProgramQrSchedule", "WindowMinutes", "PencereDakika"),
        ("ProgramQrWindow", "CreatedBy", "OlusturanId"),
        ("ProgramQrWindow", "End", "Bitis"),
        ("ProgramQrWindow", "Faculty", "Fakulte"),
        ("ProgramQrWindow", "GroupId", "GrupId"),
        ("ProgramQrWindow", "Operation", "Islem"),
        ("ProgramQrWindow", "Secret", "GizliAnahtar"),
        ("ProgramQrWindow", "Start", "Baslangic"),
        ("ProgramQrWindow", "UnitId", "BirimId"),
        ("ProgramRegistrationPeriod", "Manual", "Manuel"),
        ("ProgramRegistrationPeriod", "Period", "Donem"),
        ("ProgramSignatureEvent", "Kind", "Tur"),
        ("ProgramSignatureEvent", "Note", "Not"),
        ("ProgramSignatureEvent", "PlannedDayId", "PlanlananGunId"),
        ("ProgramSignatureEvent", "RecordedAt", "KaydedildiZaman"),
        ("ProgramSignatureEvent", "RecordedBy", "KaydedenId"),
        ("ProgramSignatureEvent", "SheetReference", "SayfaBasvuru"),
        ("ProgramSignatureEvent", "SignedAt", "ImzalandiZaman"),
        ("ProgramSignatureEvent", "UnitId", "BirimId"),
        ("ProgramTaskEvaluation", "At", "Zaman"),
        ("ProgramTaskEvaluation", "By", "Yapan"),
        ("ProgramTaskEvaluation", "Completed", "Tamamlandi"),
        ("ProgramTaskEvaluation", "Note", "Not"),
        ("ProgramTaskEvaluation", "TaskId", "GorevId"),
        ("ProgramTraining", "Announcement", "Duyuru"),
        ("ProgramTraining", "CreatedAt", "OlusturulduZaman"),
        ("ProgramTraining", "CreatedBy", "OlusturanId"),
        ("ProgramTraining", "Date", "Tarih"),
        ("ProgramTraining", "Faculty", "Fakulte"),
        ("ProgramTraining", "Title", "Unvan"),
        ("ProgramTrainingAttendance", "Note", "Not"),
        ("ProgramTrainingAttendance", "ParticipationId", "KatilimId"),
        ("ProgramTrainingAttendance", "TrainingId", "EgitimId"),
        ("ProgramTrainingAttendance", "VerifiedAt", "DogrulandiZaman"),
        ("ProgramTrainingAttendance", "VerifiedBy", "DogrulayanId"),
        ("ProgramTrainingExcuse", "Explanation", "Aciklama"),
        ("ProgramTrainingExcuse", "OriginalFileName", "AsilDosyaAd"),
        ("ProgramTrainingExcuse", "ParticipationId", "KatilimId"),
        ("ProgramTrainingExcuse", "StoredFileName", "SaklandiDosyaAd"),
        ("ProgramTrainingExcuse", "SubmittedAt", "GonderildiZaman"),
        ("ProgramTrainingExcuse", "TrainingId", "EgitimId"),
        ("ProgramWeeklyClassDay", "AfternoonClass", "OgleSonraDers"),
        ("ProgramWeeklyClassDay", "MorningClass", "SabahDers"),
        ("ProgramWeeklyClassDay", "StudentId", "OgrenciId"),
        ("ProgramWeeklyClassDay", "Weekday", "HaftaGunu"),
        ("Staff", "Department", "Bolum"),
        ("Staff", "Faculty", "Fakulte"),
        ("Staff", "FullName", "AdSoyad"),
        ("Staff", "IsActive", "AktifMi"),
        ("Staff", "PasswordHash", "ParolaOzet"),
        ("Staff", "PasswordSalt", "ParolaTuz"),
        ("Staff", "PersonnelNumber", "SicilNo"),
        ("Staff", "Role", "Rol"),
        ("Staff", "Title", "Unvan"),
        ("Staff", "Username", "KullaniciAdi"),
        ("StudentAccountLink", "AccountId", "HesapId"),
        ("StudentAccountLink", "MemberId", "UyeId"),
        ("StudentAccountLink", "ProgramStudentId", "ProgramOgrenciId"),
        ("Students", "CreatedAt", "OlusturulduZaman"),
        ("Students", "Department", "Bolum"),
        ("Students", "Faculty", "Fakulte"),
        ("Students", "FirstName", "Ad"),
        ("Students", "Grade", "Sinif"),
        ("Students", "LastLogin", "SonGiris"),
        ("Students", "LastName", "Soyad"),
        ("Students", "Password", "Parola"),
        ("Students", "Phone", "Telefon"),
        ("Students", "StudentEmail", "OgrenciEposta"),
        ("Students", "StudentNo", "OgrenciNo"),
        ("Units", "AssignedCount", "AtandiSayi"),
        ("Units", "Category", "Kategori"),
        ("Units", "Code", "Kod"),
        ("Units", "CreatedAt", "OlusturulduZaman"),
        ("Units", "Description", "Aciklama"),
        ("Units", "FacultyScope", "FakulteKapsam"),
        ("Units", "IsActive", "AktifMi"),
        ("Units", "Name", "Ad"),
        ("Units", "SupervisorEmail", "AmirEposta"),
        ("Units", "SupervisorName", "AmirAd"),
        ("Units", "SupervisorPhone", "AmirTelefon"),
        ("Units", "SupervisorTitle", "AmirUnvan"),
        ("Units", "TotalQuota", "ToplamKota"),
        ("Units", "WorkLocation", "CalismaKonum"),
    ];

    private static readonly (string OldTable, string Name, string OldSql, string NewSql)[] Checks =
    [
        ("Applications", "CK_Applications_Status", "[Status] IN (N'BEKLEMEDE', N'ONAYLANDI', N'REDDEDILDI', N'EKSIK_BELGE', N'BIRIM_ATANDI', N'TAMAMLANDI')", "[DurumKodu] IN (N'BEKLEMEDE', N'ONAYLANDI', N'REDDEDILDI', N'EKSIK_BELGE', N'BIRIM_ATANDI', N'TAMAMLANDI')"),
        ("ProgramAcademicEvent", "CK_ProgramAcademicEvent", "[Kind] IN ('Class','Exam') AND [StartTime] < [EndTime]", "[Tur] IN ('Class','Exam') AND [BaslangicSaat] < [BitisSaat]"),
        ("ProgramAdvisorAssignment", "CK_ProgramAssignmentPeriod", "[Until] IS NULL OR [Until]>=[From]", "[GecerliBitis] IS NULL OR [GecerliBitis]>=[GecerliBaslangic]"),
        ("ProgramCourse", "CK_ProgramCourseDates", "[EndsOn] >= [StartsOn]", "[BiterTarihinde] >= [BaslarTarihinde]"),
        ("ProgramCourseSection", "CK_ProgramEducationCode", "[EducationCode] IN ('01','11')", "[OgretimKod] IN ('01','11')"),
        ("ProgramCourseSession", "CK_ProgramCourseSession", "[Weekday] BETWEEN 1 AND 7 AND [EndTime] > [StartTime]", "[HaftaGunu] BETWEEN 1 AND 7 AND [BitisSaat] > [BaslangicSaat]"),
        ("ProgramLeaveMovement", "CK_LeaveMovementDelta", "[Delta] <> 0", "[Degisim] <> 0"),
        ("ProgramMonthlyPlan", "CK_ProgramMonth", "[Month] BETWEEN 1 AND 12 AND [Year] BETWEEN 2000 AND 2100", "[Ay] BETWEEN 1 AND 12 AND [Yil] BETWEEN 2000 AND 2100"),
        ("ProgramParticipation", "CK_ProgramPeriod", "[End] IS NULL OR [End] >= [Start]", "[Bitis] IS NULL OR [Bitis] >= [Baslangic]"),
        ("ProgramPlannedDay", "CK_ProgramHours", "CAST([Hours] AS decimal(9,2)) > 0 AND CAST([Hours] AS decimal(9,2)) <= 12", "CAST([Saat] AS decimal(9,2)) > 0 AND CAST([Saat] AS decimal(9,2)) <= 12"),
        ("ProgramProgramAttendance", "CK_AttendanceLifecycle", "[State] IN ('Legacy','Open','Evidence','Complete','Corrected') AND ([State] <> 'Open' OR ([CheckoutAt] IS NULL AND CAST([Hours] AS decimal(9,2)) = 0)) AND ([State] <> 'Evidence' OR ([CheckoutAt] IS NOT NULL AND CAST([Hours] AS decimal(9,2)) = 0)) AND ([State] <> 'Complete' OR [CheckoutAt] IS NOT NULL) AND ([CheckoutAt] IS NULL OR [CheckoutAt] > [At])", "[Durum] IN ('Legacy','Open','Evidence','Complete','Corrected') AND ([Durum] <> 'Open' OR ([CikisZaman] IS NULL AND CAST([Saat] AS decimal(9,2)) = 0)) AND ([Durum] <> 'Evidence' OR ([CikisZaman] IS NOT NULL AND CAST([Saat] AS decimal(9,2)) = 0)) AND ([Durum] <> 'Complete' OR [CikisZaman] IS NOT NULL) AND ([CikisZaman] IS NULL OR [CikisZaman] > [Zaman])"),
        ("ProgramProgramAttendance", "CK_ProgramActualHours", "CAST([Hours] AS decimal(9,2)) >= 0 AND CAST([Hours] AS decimal(9,2)) <= 12", "CAST([Saat] AS decimal(9,2)) >= 0 AND CAST([Saat] AS decimal(9,2)) <= 12"),
        ("ProgramProgramLeave", "CK_ProgramLeave", "[End] >= [Start] AND [Days] >= 0", "[Bitis] >= [Baslangic] AND [Gunler] >= 0"),
        ("ProgramProgramStudent", "CK_ProgramIbanStatus", "[IbanVerificationStatus] IN ('Unverified','Verified','Rejected')", "[IbanDogrulamaDurumKodu] IN ('Unverified','Verified','Rejected')"),
        ("ProgramProgramStudentStaffAssignment", "CK_ProgramStudentStaffDates", "[Until] IS NULL OR [Until] >= [From]", "[GecerliBitis] IS NULL OR [GecerliBitis] >= [GecerliBaslangic]"),
        ("ProgramProgramStudentUnitAssignment", "CK_ProgramStudentUnitDates", "[Kind] IN ('Initial','Actual') AND ([Until] IS NULL OR [Until] >= [From])", "[Tur] IN ('Initial','Actual') AND ([GecerliBitis] IS NULL OR [GecerliBitis] >= [GecerliBaslangic])"),
        ("ProgramProgramUnitStaffAssignment", "CK_ProgramUnitStaffDates", "[Until] IS NULL OR [Until] >= [From]", "[GecerliBitis] IS NULL OR [GecerliBitis] >= [GecerliBaslangic]"),
        ("ProgramProgramWorkUnit", "CK_ProgramUnitAttendance", "([OutsideFaculty] = 0 AND [AttendanceMethod] = 'QR') OR ([OutsideFaculty] = 1 AND [AttendanceMethod] = 'Signature')", "([FakulteDisindaMi] = 0 AND [DevamYontem] = 'QR') OR ([FakulteDisindaMi] = 1 AND [DevamYontem] = 'Signature')"),
        ("ProgramQrSchedule", "CK_QrScheduleMinutes", "[WindowMinutes] BETWEEN 1 AND 120", "[PencereDakika] BETWEEN 1 AND 120"),
        ("ProgramQrWindow", "CK_QrOperation", "[Operation] IN ('Entry','Exit')", "[Islem] IN ('Entry','Exit')"),
        ("ProgramSignatureEvent", "CK_SignatureKind", "[Kind] IN ('Entry','Exit')", "[Tur] IN ('Entry','Exit')"),
        ("ProgramWeeklyClassDay", "CK_WeeklyClassWeekday", "[Weekday] BETWEEN 1 AND 5", "[HaftaGunu] BETWEEN 1 AND 5"),
        ("Staff", "CK_Staff_ProgramRoles", "[Role] IN ('SUPER','SECRETARY','UNIT_RESPONSIBLE','RESPONSIBLE_STAFF','FACULTY','HEAD','ADVISOR','DEAN')", "[Rol] IN ('SUPER','SECRETARY','UNIT_RESPONSIBLE','RESPONSIBLE_STAFF','FACULTY','HEAD','ADVISOR','DEAN')"),
        ("Units", "CK_Units_Quota", "[AssignedCount] <= [TotalQuota]", "[AtandiSayi] <= [ToplamKota]"),
    ];

    private static readonly (string OldTable, string OldName, string NewName,
        string OldKeys, string NewKeys, string OldFilter, string NewFilter)[] FilteredIndexes =
    [
        ("Staff", "IX_Staff_PersonnelNumber", "IX_Personeller_SicilNo",
            "[PersonnelNumber]", "[SicilNo]", "[PersonnelNumber] IS NOT NULL", "[SicilNo] IS NOT NULL"),
        ("ProgramProgramPlanChangeRequest", "IX_ProgramProgramPlanChangeRequest_PlanId_State",
            "IX_ProgramPlanDegisiklikTalepleri_PlanId_Durum",
            "[PlanId], [State]", "[PlanId], [Durum]", "[State] = 'Bekliyor'", "[Durum] = 'Bekliyor'"),
        ("ProgramProgramWorkUnit", "IX_ProgramProgramWorkUnit_Code", "IX_ProgramCalismaBirimleri_Kod",
            "[Code]", "[Kod]", "[Code] <> ''", "[Kod] <> ''"),
        ("ProgramArchiveEvent", "IX_ProgramArchiveEvent_Faculty_AcademicPeriod_Kind_StudentNo_Date",
            "IX_ProgramArsivOlaylari_Fakulte_AkademikDonem_Tur_OgrenciNo_Tarih",
            "[Faculty], [AcademicPeriod], [Kind], [StudentNo], [Date]",
            "[Fakulte], [AkademikDonem], [Tur], [OgrenciNo], [Tarih]",
            "[Active] = 1", "[Aktif] = 1"),
        ("ProgramCourseDeclaration", "IX_ProgramCourseDeclaration_ParticipationId_CourseId",
            "IX_ProgramDersBeyanlari_KatilimId_DersId",
            "[ParticipationId], [CourseId]", "[KatilimId], [DersId]",
            "[WithdrawnAt] IS NULL", "[CekildiZaman] IS NULL")
    ];

    // These indexes are installed by the cross-context relational-integrity SQL,
    // not by EF. Their original names deliberately differ from EF's defaults.
    private static readonly (string OldTable, string OldName, string NewName)[] RelationIndexes =
    [
        ("ProgramParticipation", "IX_Relation_ProgramParticipation_AdvisorId", "IX_Iliski_ProgramKatilimlar_DanismanId"),
        ("ProgramAdvisorAssignment", "IX_Relation_ProgramAdvisorAssignment_AdvisorId", "IX_Iliski_ProgramEskiDanismanAtamalari_DanismanId"),
        ("ProgramMonthlyPlan", "IX_Relation_ProgramMonthlyPlan_ApprovedBy", "IX_Iliski_ProgramAylikPlanlar_OnaylayanId"),
        ("ProgramProgramLeave", "IX_Relation_ProgramProgramLeave_ReviewedBy", "IX_Iliski_ProgramIzinler_InceleyenId"),
        ("ProgramQrWindow", "IX_Relation_ProgramQrWindow_CreatedBy", "IX_Iliski_ProgramQrPencereleri_OlusturanId"),
        ("ProgramProgramAttendance", "IX_Relation_ProgramProgramAttendance_CorrectedBy", "IX_Iliski_ProgramDevamKayitlari_DuzeltenId"),
        ("ProgramProgramTask", "IX_Relation_ProgramProgramTask_AssignedBy", "IX_Iliski_ProgramGorevler_AtayanId"),
        ("ProgramTaskEvaluation", "IX_Relation_ProgramTaskEvaluation_By", "IX_Iliski_ProgramGorevDegerlendirmeleri_Yapan"),
        ("ProgramProgramNotice", "IX_Relation_ProgramProgramNotice_By", "IX_Iliski_ProgramBildirimler_Yapan")
    ];

    // The source SQL bootstrap has a few historical names that cannot be
    // reconstructed from the key column list when rolling the migration back.
    private static readonly (string OldTable, string CanonicalOldName, string HistoricalOldName)[] HistoricalIndexes =
    [
        ("ApplicationDocuments", "IX_ApplicationDocuments_ApplicationId", "IX_AppDocs_ApplicationId"),
        ("ApplicationDocuments", "IX_ApplicationDocuments_DocumentCategory", "IX_AppDocs_Category"),
        ("Students", "IX_Students_StudentEmail", "IX_Students_Email"),
        ("ProgramMonthlyPlan", "IX_ProgramMonthlyPlan_Year_Month_ParticipationId", "IX_ProgramMonthlyPlan_Year_Month_Participation"),
        ("ProgramParticipation", "IX_ProgramParticipation_StudentId_Start", "IX_ProgramParticipation_Student_Start"),
        ("ProgramAdvisorAssignment", "IX_ProgramAdvisorAssignment_ParticipationId_From", "IX_ProgramAdvisorAssignment_Period_From")
    ];

    public static void Up(MigrationBuilder migrationBuilder)
    {
        PreflightTables(migrationBuilder, up: true);
        DropFilteredIndexes(migrationBuilder, up: true);
        DropChecks(migrationBuilder, up: true);
        foreach (var table in Tables)
            migrationBuilder.RenameTable(name: table.OldName, schema: "dbo", newName: table.NewName, newSchema: "dbo");
        var tableNames = Tables.ToDictionary(t => t.OldName, t => t.NewName, StringComparer.Ordinal);
        foreach (var column in Columns)
            migrationBuilder.RenameColumn(name: column.OldName, table: tableNames[column.OldTable], schema: "dbo", newName: column.NewName);
        RenameSupportingObjects(migrationBuilder, up: true);
        RenameRelationIndexes(migrationBuilder, up: true);
        AddChecks(migrationBuilder, up: true);
        CreateFilteredIndexes(migrationBuilder, up: true);
    }

    public static void Down(MigrationBuilder migrationBuilder)
    {
        PreflightTables(migrationBuilder, up: false);
        DropFilteredIndexes(migrationBuilder, up: false);
        DropChecks(migrationBuilder, up: false);
        var tableNames = Tables.ToDictionary(t => t.OldName, t => t.NewName, StringComparer.Ordinal);
        foreach (var column in Columns.Reverse())
            migrationBuilder.RenameColumn(name: column.NewName, table: tableNames[column.OldTable], schema: "dbo", newName: column.OldName);
        foreach (var table in Tables.Reverse())
            migrationBuilder.RenameTable(name: table.NewName, schema: "dbo", newName: table.OldName, newSchema: "dbo");
        RenameSupportingObjects(migrationBuilder, up: false);
        RenameRelationIndexes(migrationBuilder, up: false);
        RestoreHistoricalIndexNames(migrationBuilder);
        AddChecks(migrationBuilder, up: false);
        CreateFilteredIndexes(migrationBuilder, up: false);
    }

    private static void PreflightTables(MigrationBuilder migrationBuilder, bool up)
    {
        foreach (var table in Tables)
        {
            var oldName = up ? table.OldName : table.NewName;
            var newName = up ? table.NewName : table.OldName;
            migrationBuilder.Sql($"IF OBJECT_ID(N'[dbo].[{oldName}]', N'U') IS NULL THROW 51100, 'Expected source table is missing: {oldName}', 1;");
            migrationBuilder.Sql($"IF OBJECT_ID(N'[dbo].[{newName}]', N'U') IS NOT NULL THROW 51101, 'Target table already exists: {newName}', 1;");
        }
    }

    private static void DropChecks(MigrationBuilder migrationBuilder, bool up)
    {
        var tableNames = Tables.ToDictionary(t => t.OldName, t => t.NewName, StringComparer.Ordinal);
        foreach (var check in Checks)
        {
            var table = up ? check.OldTable : tableNames[check.OldTable];
            migrationBuilder.Sql($"IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'[dbo].[{table}]') AND name = N'{check.Name}') ALTER TABLE [dbo].[{table}] DROP CONSTRAINT [{check.Name}];");
        }
    }

    private static void AddChecks(MigrationBuilder migrationBuilder, bool up)
    {
        var tableNames = Tables.ToDictionary(t => t.OldName, t => t.NewName, StringComparer.Ordinal);
        foreach (var check in Checks)
        {
            var table = up ? tableNames[check.OldTable] : check.OldTable;
            var expression = up ? check.NewSql : check.OldSql;
            migrationBuilder.Sql($"ALTER TABLE [dbo].[{table}] WITH CHECK ADD CONSTRAINT [{check.Name}] CHECK ({expression});");
        }
    }

    private static void DropFilteredIndexes(MigrationBuilder migrationBuilder, bool up)
    {
        var tableNames = Tables.ToDictionary(t => t.OldName, t => t.NewName, StringComparer.Ordinal);
        foreach (var index in FilteredIndexes)
        {
            var table = up ? index.OldTable : tableNames[index.OldTable];
            var name = up ? index.OldName : index.NewName;
            migrationBuilder.Sql($"""
                IF NOT EXISTS (SELECT 1 FROM sys.indexes
                    WHERE object_id = OBJECT_ID(N'[dbo].[{table}]') AND name = N'{name}' AND has_filter = 1)
                    THROW 51105, 'Expected filtered index is missing.', 1;
                DROP INDEX [{name}] ON [dbo].[{table}];
                """);
        }
    }

    private static void CreateFilteredIndexes(MigrationBuilder migrationBuilder, bool up)
    {
        var tableNames = Tables.ToDictionary(t => t.OldName, t => t.NewName, StringComparer.Ordinal);
        foreach (var index in FilteredIndexes)
        {
            var table = up ? tableNames[index.OldTable] : index.OldTable;
            var name = up ? index.NewName : index.OldName;
            var columns = up ? index.NewKeys : index.OldKeys;
            var filter = up ? index.NewFilter : index.OldFilter;
            migrationBuilder.Sql($"CREATE UNIQUE INDEX [{name}] ON [dbo].[{table}] ({columns}) WHERE {filter};");
        }
    }

    private static void RenameRelationIndexes(MigrationBuilder migrationBuilder, bool up)
    {
        var tableNames = Tables.ToDictionary(t => t.OldName, t => t.NewName, StringComparer.Ordinal);
        foreach (var index in RelationIndexes)
        {
            var table = up ? tableNames[index.OldTable] : index.OldTable;
            var oldName = up ? index.OldName : index.NewName;
            var newName = up ? index.NewName : index.OldName;
            migrationBuilder.Sql($"""
                IF EXISTS (SELECT 1 FROM sys.indexes
                    WHERE object_id = OBJECT_ID(N'[dbo].[{table}]') AND name = N'{oldName}')
                    EXEC sys.sp_rename N'[dbo].[{table}].[{oldName}]', N'{newName}', N'INDEX';
                """);
        }
    }

    private static void RestoreHistoricalIndexNames(MigrationBuilder migrationBuilder)
    {
        foreach (var index in HistoricalIndexes)
            migrationBuilder.Sql($"""
                IF EXISTS (SELECT 1 FROM sys.indexes
                    WHERE object_id = OBJECT_ID(N'[dbo].[{index.OldTable}]') AND name = N'{index.CanonicalOldName}')
                    EXEC sys.sp_rename N'[dbo].[{index.OldTable}].[{index.CanonicalOldName}]',
                        N'{index.HistoricalOldName}', N'INDEX';
                """);
    }

    private static void RenameSupportingObjects(MigrationBuilder migrationBuilder, bool up)
    {
        // sp_rename updates relationships and index columns, but leaves the names
        // of their SQL Server objects unchanged. Align those names with EF's new
        // table/column conventions so later migrations can address them.
        var names = string.Join(", ", Tables.Select(t => $"(N'{(up ? t.NewName : t.OldName)}')"));
        migrationBuilder.Sql($"""
            DECLARE @tables TABLE ([Name] sysname PRIMARY KEY);
            INSERT INTO @tables ([Name]) VALUES {names};
            DECLARE @renames TABLE
            (
                Kind char(2) NOT NULL,
                SchemaName sysname NOT NULL,
                TableName sysname NOT NULL,
                OldName sysname NOT NULL,
                NewName nvarchar(4000) NOT NULL
            );

            INSERT INTO @renames (Kind, SchemaName, TableName, OldName, NewName)
            SELECT 'PK', s.name, t.name, k.name, N'PK_' + t.name
            FROM sys.key_constraints k
            JOIN sys.tables t ON t.object_id = k.parent_object_id
            JOIN sys.schemas s ON s.schema_id = t.schema_id
            JOIN @tables selected ON selected.Name = t.name
            WHERE s.name = N'dbo' AND k.type = 'PK';

            INSERT INTO @renames (Kind, SchemaName, TableName, OldName, NewName)
            SELECT 'FK', s.name, parent.name, fk.name,
                N'FK_' + parent.name + N'_' + principal.name + N'_' +
                STUFF((
                    SELECT N'_' + c.name
                    FROM sys.foreign_key_columns fkc
                    JOIN sys.columns c ON c.object_id = fkc.parent_object_id
                        AND c.column_id = fkc.parent_column_id
                    WHERE fkc.constraint_object_id = fk.object_id
                    ORDER BY fkc.constraint_column_id
                    FOR XML PATH(''), TYPE
                ).value('.', 'nvarchar(max)'), 1, 1, N'')
            FROM sys.foreign_keys fk
            JOIN sys.tables parent ON parent.object_id = fk.parent_object_id
            JOIN sys.tables principal ON principal.object_id = fk.referenced_object_id
            JOIN sys.schemas s ON s.schema_id = parent.schema_id
            JOIN @tables selected ON selected.Name = parent.name
            WHERE s.name = N'dbo';

            INSERT INTO @renames (Kind, SchemaName, TableName, OldName, NewName)
            SELECT 'IX', s.name, t.name, i.name,
                N'IX_' + t.name + N'_' +
                STUFF((
                    SELECT N'_' + c.name
                    FROM sys.index_columns ic
                    JOIN sys.columns c ON c.object_id = ic.object_id
                        AND c.column_id = ic.column_id
                    WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                        AND ic.key_ordinal > 0
                    ORDER BY ic.key_ordinal
                    FOR XML PATH(''), TYPE
                ).value('.', 'nvarchar(max)'), 1, 1, N'')
            FROM sys.indexes i
            JOIN sys.tables t ON t.object_id = i.object_id
            JOIN sys.schemas s ON s.schema_id = t.schema_id
            JOIN @tables selected ON selected.Name = t.name
            WHERE s.name = N'dbo' AND i.name LIKE N'IX[_]%'
                AND i.name NOT LIKE N'IX[_]Relation[_]%'
                AND i.name NOT LIKE N'IX[_]Iliski[_]%'
                AND i.is_primary_key = 0 AND i.is_unique_constraint = 0;

            DECLARE @kind char(2), @schema sysname, @table sysname,
                @old sysname, @new nvarchar(4000), @objname nvarchar(500), @objtype varchar(10);
            DECLARE rename_cursor CURSOR LOCAL FAST_FORWARD FOR
                SELECT Kind, SchemaName, TableName, OldName, NewName
                FROM @renames ORDER BY Kind, TableName, OldName;
            OPEN rename_cursor;
            FETCH NEXT FROM rename_cursor INTO @kind, @schema, @table, @old, @new;
            WHILE @@FETCH_STATUS = 0
            BEGIN
                IF @old <> @new
                BEGIN
                    IF LEN(@new) > 128 OR LEN(@new) = 0
                        THROW 51102, 'Renamed SQL object name is invalid.', 1;
                    IF @kind = 'IX'
                    BEGIN
                        IF EXISTS (SELECT 1 FROM sys.indexes
                            WHERE object_id = OBJECT_ID(QUOTENAME(@schema) + N'.' + QUOTENAME(@table))
                                AND name = @new)
                            THROW 51103, 'Renamed index name already exists.', 1;
                        SET @objname = QUOTENAME(@schema) + N'.' + QUOTENAME(@table) + N'.' + QUOTENAME(@old);
                        SET @objtype = 'INDEX';
                    END
                    ELSE
                    BEGIN
                        IF OBJECT_ID(QUOTENAME(@schema) + N'.' + QUOTENAME(@new)) IS NOT NULL
                            THROW 51104, 'Renamed constraint name already exists.', 1;
                        SET @objname = QUOTENAME(@schema) + N'.' + QUOTENAME(@old);
                        SET @objtype = 'OBJECT';
                    END
                    EXEC sys.sp_rename @objname = @objname, @newname = @new, @objtype = @objtype;
                END
                FETCH NEXT FROM rename_cursor INTO @kind, @schema, @table, @old, @new;
            END
            CLOSE rename_cursor;
            DEALLOCATE rename_cursor;
            """);
    }
}
