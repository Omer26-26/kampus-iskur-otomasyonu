using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Text.RegularExpressions;

namespace IskurOtomasyonu.Data;

/// <summary>
/// Physical SQL names. Keep this map stable after the rename migration has shipped;
/// historical migration operations must retain their original names.
/// </summary>
public static class TurkishDatabaseNames
{
    private static readonly IReadOnlyDictionary<string, string> ColumnWords =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["256"]="256", ["Absence"]="Devamsizlik", ["Absent"]="Gelmedi", ["Academic"]="Akademik",
            ["Account"]="Hesap", ["Action"]="Islem", ["Active"]="Aktif", ["Actor"]="IslemiYapan",
            ["Actual"]="Gerceklesen", ["Advisor"]="Danisman", ["After"]="Sonrasi", ["Afternoon"]="OgleSonra",
            ["Ahead"]="Ileri", ["Admin"]="Yonetici", ["Amount"]="Tutar", ["Announcement"]="Duyuru", ["Application"]="Basvuru",
            ["Applied"]="Uygulandi", ["Approved"]="Onaylandi", ["Assigned"]="Atandi", ["Assignment"]="Atama",
            ["At"]="Zaman", ["Attendance"]="Devam", ["Base"]="Temel", ["Batch"]="Paket",
            ["Before"]="Oncesi", ["Body"]="Icerik", ["Boundary"]="Sinir", ["By"]="Yapan",
            ["Campus"]="Yerleske", ["Capacity"]="Kapasite", ["Category"]="Kategori", ["Changed"]="Degisti", ["Checkout"]="Cikis",
            ["Class"]="Ders", ["Close"]="Kapanis", ["Closure"]="Kapanma", ["Code"]="Kod",
            ["Column"]="Sutun", ["Completed"]="Tamamlandi", ["Content"]="Icerik", ["Control"]="Kontrol",
            ["Corrected"]="Duzeltildi", ["Count"]="Sayi", ["Course"]="Ders", ["Created"]="Olusturuldu",
            ["Current"]="Guncel", ["Daily"]="Gunluk", ["Date"]="Tarih", ["Dates"]="Tarihler",
            ["Day"]="Gun", ["Days"]="Gunler", ["Debit"]="Dusum", ["Decision"]="Karar",
            ["Declaration"]="Beyan", ["Declared"]="BeyanEdildi", ["Delta"]="Degisim", ["Department"]="Bolum",
            ["Description"]="Aciklama", ["Detail"]="Ayrinti", ["Document"]="Belge", ["Documents"]="Belgeler", ["Due"]="Vade",
            ["Edit"]="Duzenleme", ["Education"]="Ogretim", ["Email"]="Eposta", ["End"]="Bitis",
            ["Ends"]="Biter", ["Entitlement"]="Hak", ["Entry"]="Giris", ["Event"]="Etkinlik",
            ["Excuse"]="Mazeret", ["Exit"]="Cikis", ["Explanation"]="Aciklama", ["Faculty"]="Fakulte",
            ["Gender"]="Cinsiyet", ["Activated"]="Etkinlestirildi", ["Selected"]="Secildi", ["Pilot"]="Pilot",
            ["Confirmed"]="Dogrulandi", ["Evidence"]="Dayanak",
            ["File"]="Dosya", ["Fingerprint"]="ParmakIzi", ["First"]="Ilk", ["From"]="GecerliBaslangic",
            ["Full"]="Tam", ["Grade"]="Sinif", ["Group"]="Grup", ["Has"]="Var", ["Hash"]="Ozet",
            ["Hours"]="Saat", ["Iban"]="Iban", ["Id"]="Id", ["Imported"]="Aktarildi",
            ["Is"]="Mi", ["Json"]="Json", ["Key"]="Anahtar", ["Kind"]="Tur",
            ["Last"]="Son", ["Latitude"]="Enlem", ["Leave"]="Izin", ["Legacy"]="Arsiv",
            ["Limit"]="Sinir", ["Location"]="Konum", ["Locked"]="Kilitlendi", ["Login"]="Giris",
            ["Longitude"]="Boylam", ["Main"]="Ana", ["Manual"]="Manuel", ["Max"]="Azami",
            ["Meaning"]="Anlam", ["Member"]="Uye", ["Message"]="Mesaj", ["Meters"]="Metre",
            ["Method"]="Yontem", ["Minutes"]="Dakika", ["Month"]="Ay", ["Months"]="Aylar",
            ["Morning"]="Sabah", ["Name"]="Ad", ["Names"]="Adlar", ["New"]="Yeni",
            ["No"]="No", ["Note"]="Not", ["Notes"]="Notlar", ["Number"]="Numara", ["On"]="Tarihinde",
            ["Operation"]="Islem", ["Original"]="Asil", ["Outside"]="Disinda", ["Owner"]="Sahip",
            ["Parent"]="Ust", ["Participation"]="Katilim", ["Password"]="Parola", ["Path"]="Yol",
            ["Payment"]="Odeme", ["Period"]="Donem", ["Personnel"]="Sicil", ["Phone"]="Telefon",
            ["Place"]="Yer", ["Plan"]="Plan", ["Planned"]="Planlanan", ["Planning"]="Planlama",
            ["Poster"]="Afis", ["Previous"]="Onceki", ["Profile"]="Profil", ["Program"]="Program",
            ["Quota"]="Kota", ["Radius"]="Yaricap", ["Read"]="Okundu", ["Ready"]="Hazir",
            ["Reason"]="Gerekce", ["Received"]="Alindi", ["Recipient"]="Alici", ["Record"]="Kayit",
            ["Recorded"]="Kaydedildi", ["Reference"]="Basvuru", ["Registration"]="Kayit",
            ["Related"]="Ilgili", ["Reliability"]="Guvenilirlik", ["Request"]="Talep",
            ["Requested"]="Istendi", ["Reserve"]="Yedek", ["Resolved"]="Cozuldu",
            ["Responsible"]="Sorumlu", ["Revert"]="GeriAl", ["Reverted"]="GeriAlindi",
            ["Review"]="Inceleme", ["Reviewed"]="Incelendi", ["Revision"]="Surum",
            ["Role"]="Rol", ["Row"]="Satir", ["Salt"]="Tuz", ["Schedule"]="Takvim", ["Scope"]="Kapsam",
            ["Secret"]="GizliAnahtar", ["Section"]="Sube", ["Sender"]="Gonderen",
            ["Sent"]="Gonderildi", ["Sha"]="Sha", ["Sheet"]="Sayfa", ["Signed"]="Imzalandi",
            ["Size"]="Boyut", ["Slot"]="Dilim", ["Snapshot"]="AnlikGoruntu",
            ["Source"]="Kaynak", ["Staff"]="Personel", ["Start"]="Baslangic", ["Starts"]="Baslar",
            ["State"]="Durum", ["Status"]="DurumKodu", ["Stored"]="Saklandi", ["Student"]="Ogrenci",
            ["Subject"]="Konu", ["Submitted"]="Gonderildi", ["Supervisor"]="Amir", ["Task"]="Gorev",
            ["Tc"]="Tc", ["Term"]="Yariyil", ["Time"]="Saat", ["Title"]="Unvan",
            ["Total"]="Toplam", ["Tracking"]="Takip", ["Training"]="Egitim", ["Type"]="TurKodu",
            ["Unit"]="Birim", ["Until"]="GecerliBitis", ["Updated"]="Guncellendi", ["Uploaded"]="Yuklendi",
            ["Username"]="KullaniciAdi", ["Verification"]="Dogrulama", ["Verified"]="Dogrulandi",
            ["Version"]="SurumNo", ["Warning"]="Uyari", ["Week"]="Hafta",
            ["Weekday"]="HaftaGunu", ["Window"]="Pencere", ["Withdrawn"]="Cekildi",
            ["Work"]="Calisma", ["Year"]="Yil"
        };

    private static readonly IReadOnlyDictionary<string, string> ColumnOverrides =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Id"] = "Id", ["TcNo"] = "TcNo", ["IsActive"] = "AktifMi",
            ["HasClass"] = "DersVarMi", ["OutsideFaculty"] = "FakulteDisindaMi",
            ["AssignedBy"] = "AtayanId", ["ApprovedBy"] = "OnaylayanId",
            ["ChangedBy"] = "DegistirenId", ["CorrectedBy"] = "DuzeltenId",
            ["CreatedBy"] = "OlusturanId", ["ImportedBy"] = "AktaranId",
            ["LockedBy"] = "KilitleyenId", ["RecordedBy"] = "KaydedenId",
            ["ReviewedBy"] = "InceleyenId", ["RevertedBy"] = "GeriAlanId",
            ["SubmittedBy"] = "GonderenId", ["VerifiedBy"] = "DogrulayanId",
            ["LeaveReceivedBy"] = "IzniAlanId", ["IbanVerifiedBy"] = "IbanDogrulayanId",
            ["FullName"] = "AdSoyad", ["FirstName"] = "Ad", ["LastName"] = "Soyad",
            ["StudentNo"] = "OgrenciNo", ["PersonnelNumber"] = "SicilNo",
            ["RowCount"] = "SatirSayisi", ["IsReserve"] = "YedekMi",
            ["IsMainCampus"] = "AnaYerleskeMi", ["PaymentReady"] = "OdemeHazirMi",
            ["TrainingVerified"] = "EgitimDogrulandiMi"
        };

    public static readonly IReadOnlyDictionary<string, string> Tables =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Applications"] = "Basvurular",
            ["ApplicationDocuments"] = "BasvuruBelgeleri",
            ["Units"] = "BasvuruBirimleri",
            ["Students"] = "OgrenciHesaplari",
            ["Staff"] = "Personeller",
            ["StudentAccountLink"] = "OgrenciHesapBaglantilari",
            ["LegacyCell"] = "ArsivHucreler",
            ["LegacyChange"] = "ArsivDegisiklikler",
            ["LegacyCompletion"] = "ArsivTamamlamalar",
            ["LegacyCorrection"] = "ArsivDuzeltmeler",
            ["LegacyEntry"] = "ArsivDevamKayitlari",
            ["LegacyMember"] = "ArsivUyeler",
            ["LegacyMonth"] = "ArsivAylar",
            ["LegacyProfile"] = "ArsivProfiller",
            ["LegacyProfileDay"] = "ArsivProfilGunleri",
            ["LegacySnapshot"] = "ArsivAnlikGoruntuler",
            ["LegacyState"] = "ArsivDurumu",
            ["LegacyTraining"] = "ArsivEgitimler",
            ["LegacyWeek"] = "ArsivHaftalar",
            ["LegacyWeekDay"] = "ArsivHaftaGunleri",
            ["LegacyWorkdayChange"] = "ArsivCalismaGunuTalepleri",
            ["ProgramAcademicEvent"] = "ProgramAkademikEtkinlikler",
            ["ProgramAdvisorAssignment"] = "ProgramEskiDanismanAtamalari",
            ["ProgramArchiveBatch"] = "ProgramArsivAktarimPaketleri",
            ["ProgramArchiveEvent"] = "ProgramArsivOlaylari",
            ["ProgramAttendanceCampus"] = "ProgramYerleskeler",
            ["ProgramCourse"] = "ProgramDersler",
            ["ProgramCourseDeclaration"] = "ProgramDersBeyanlari",
            ["ProgramCourseEventLink"] = "ProgramDersEtkinlikBaglantilari",
            ["ProgramCourseSection"] = "ProgramDersSubeleri",
            ["ProgramCourseSession"] = "ProgramDersOturumlari",
            ["ProgramDocumentReview"] = "ProgramBelgeIncelemeleri",
            ["ProgramEnrollmentOverride"] = "ProgramKayitIstisnalari",
            ["ProgramFacultyCampus"] = "ProgramFakulteYerleskeleri",
            ["ProgramLeaveMovement"] = "ProgramIzinHareketleri",
            ["ProgramManualRegistrationReview"] = "ProgramManuelKayitKontrolleri",
            ["ProgramMessage"] = "ProgramMesajlar",
            ["ProgramMonthlyClose"] = "ProgramAylikKapanislar",
            ["ProgramMonthlyCloseDay"] = "ProgramAylikKapanisGunleri",
            ["ProgramMonthlyCloseRow"] = "ProgramAylikKapanisSatirlari",
            ["ProgramMonthlyPlan"] = "ProgramAylikPlanlar",
            ["ProgramParticipation"] = "ProgramKatilimlar",
            ["ProgramPlacementCohortBatch"] = "ProgramPilotAktarimPaketleri",
            ["ProgramPlacementCohortRow"] = "ProgramPilotAktarimSatirlari",
            ["ProgramPlanExcludedDay"] = "ProgramPlanDisiGunler",
            ["ProgramPlannedDay"] = "ProgramPlanliGunler",
            ["ProgramProgramAttendance"] = "ProgramDevamKayitlari",
            ["ProgramProgramAudit"] = "ProgramIslemKayitlari",
            ["ProgramProgramDepartment"] = "ProgramBolumler",
            ["ProgramProgramDepartmentLeadership"] = "ProgramBolumYonetimleri",
            ["ProgramProgramHoliday"] = "ProgramResmiTatiller",
            ["ProgramProgramIbanChange"] = "ProgramIbanDegisiklikleri",
            ["ProgramProgramLeave"] = "ProgramIzinler",
            ["ProgramProgramNotice"] = "ProgramBildirimler",
            ["ProgramProgramPlanChangeRequest"] = "ProgramPlanDegisiklikTalepleri",
            ["ProgramProgramPlanDraft"] = "ProgramPlanTaslaklari",
            ["ProgramProgramPlanRevision"] = "ProgramPlanSurumleri",
            ["ProgramProgramPolicy"] = "ProgramKurallar",
            ["ProgramProgramStudent"] = "ProgramOgrenciler",
            ["ProgramProgramStudentStaffAssignment"] = "ProgramOgrenciSorumluAtamalari",
            ["ProgramProgramStudentUnitAssignment"] = "ProgramOgrenciBirimAtamalari",
            ["ProgramProgramTask"] = "ProgramGorevler",
            ["ProgramProgramUnitStaffAssignment"] = "ProgramBirimPersonelAtamalari",
            ["ProgramProgramWorkUnit"] = "ProgramCalismaBirimleri",
            ["ProgramQrSchedule"] = "ProgramQrZamanlamalari",
            ["ProgramQrWindow"] = "ProgramQrPencereleri",
            ["ProgramRegistrationPeriod"] = "ProgramKayitDonemleri",
            ["ProgramStudentRegistrationBatch"] = "ProgramOgrenciKayitPaketleri",
            ["ProgramStudentRegistrationRow"] = "ProgramOgrenciKayitSatirlari",
            ["ProgramSignatureEvent"] = "ProgramImzaKayitlari",
            ["ProgramSignedAttendanceDocument"] = "ProgramImzaliDevamBelgeleri",
            ["ProgramTaskEvaluation"] = "ProgramGorevDegerlendirmeleri",
            ["ProgramTraining"] = "ProgramEgitimler",
            ["ProgramTrainingAttendance"] = "ProgramEgitimKatilimlari",
            ["ProgramTrainingExcuse"] = "ProgramEgitimMazeretleri",
            ["ProgramWeeklyClassDay"] = "ProgramHaftalikDersGunleri"
        };

    public static void Apply(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            var oldName = entity.GetTableName();
            if (oldName is not null && Tables.TryGetValue(oldName, out var newName))
                entity.SetTableName(newName);
            foreach (var property in entity.GetProperties())
            {
                var oldColumn = property.GetColumnName();
                if (oldColumn is not null)
                    property.SetColumnName(TranslateColumn(oldColumn));
            }
        }
    }

    public static string TranslateColumn(string name)
    {
        if (ColumnOverrides.TryGetValue(name, out var replacement)) return replacement;
        var result = new StringBuilder();
        foreach (Match token in Regex.Matches(name, @"[A-Z]+(?=[A-Z][a-z]|\d|$)|[A-Z]?[a-z]+|\d+"))
        {
            if (!ColumnWords.TryGetValue(token.Value, out var word))
                throw new InvalidOperationException($"Veritabanı alan sözcüğü çevrilmedi: {name} / {token.Value}");
            result.Append(word);
        }
        if (result.Length == 0) throw new InvalidOperationException($"Veritabanı alan adı çevrilemedi: {name}");
        return result.ToString();
    }

    public static string TranslateSqlIdentifiers(string sql) =>
        Regex.Replace(sql, @"\[([A-Za-z][A-Za-z0-9]*)\]",
            match => "[" + TranslateColumn(match.Groups[1].Value) + "]");
}
