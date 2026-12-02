using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
static class AccountConventionTests
{
    public static void Run(Action<bool,string> check)
    {
        check(DemoLoginCatalog.Accounts.Count(a => a.Role == ProgramRoles.Student) == 5 &&
            DemoLoginCatalog.Accounts.Where(a => a.Role != ProgramRoles.Student).Select(a => a.Role).ToHashSet()
                .SetEquals([ProgramRoles.TechnicalAdmin, ProgramRoles.Secretary,
                    ProgramRoles.UnitResponsible, ProgramRoles.ResponsibleStaff]),
            "Beş öğrenci profili ve dört güncel personel hesabı listelenir");
        check(DemoLoginCatalog.Accounts.Select(a => a.Key).Distinct().Count() == DemoLoginCatalog.Accounts.Count,
            "Demo hesap anahtarları benzersizdir");
        check(DemoLoginCatalog.Find("student")?.Role == "STUDENT" &&
            DemoLoginCatalog.Find("secretary")?.Role == ProgramRoles.Secretary &&
            DemoLoginCatalog.Find("unit-responsible")?.Role == ProgramRoles.UnitResponsible &&
            DemoLoginCatalog.Find("responsible-staff")?.Role == ProgramRoles.ResponsibleStaff &&
            DemoLoginCatalog.Find("dean") == null && DemoLoginCatalog.Find("head") == null &&
            DemoLoginCatalog.Find("advisor") == null,
            "Güncel program rolleri eşlenir ve eski hızlı girişler kapalıdır");
        check(DemoLoginCatalog.Find("documents-student")?.Detail.EndsWith("@example.invalid") == true,
            "Kurgusal öğrenci profilleri güvenli örnek alan adı kullanır");
        check(DemoLoginCatalog.Find("unknown") == null && DemoLoginCatalog.Find("Student") == null,
            "Tanımsız demo anahtarı reddedilir");
        check(AccountConventions.TryParseStudentNumber("233301033",out var normal)&&normal is {EntryYear:2023,DepartmentCode:"33",EducationCode:"01",EntryOrder:"033"},"Öğrenci numarası yıl, bölüm, öğretim ve sıraya ayrılır");
        check(AccountConventions.TryParseStudentNumber("233311033",out var second)&&second!.Education=="İkinci öğretim","11 kodu ikinci öğretimdir");
        foreach(var invalid in new[]{"233302033","233313033","23330103","2333010330","2333x1033"," 233301033"})check(!AccountConventions.TryParseStudentNumber(invalid,out _),"Geçersiz öğrenci numarası reddi: "+invalid);
        check(AccountConventions.ValidStudentPassword("123456")&&AccountConventions.ValidStudentPassword("001234"),"Öğrenci parolası tam altı rakamdır");
        foreach(var invalid in new[]{"12345","1234567","abcdef","12345a"})check(!AccountConventions.ValidStudentPassword(invalid),"Öğrenci parola biçimi reddi: "+invalid);
        check(AccountConventions.ValidStaffPassword("abcdef"),"Personel parolası altı küçük harftir");
        foreach(var invalid in new[]{"abcde","abcdefg","123456","Abcdef","abcdeğ"})check(!AccountConventions.ValidStaffPassword(invalid),"Personel parola biçimi reddi: "+invalid);
        var adminPassword = AccountConventions.NewTechnicalAdminPassword();
        check(AccountConventions.ValidTechnicalAdminPassword(adminPassword) && adminPassword.Length == 24 &&
            !AccountConventions.ValidTechnicalAdminPassword("abcdef") && !AccountConventions.ValidTechnicalAdminPassword("123456"),
            "Teknik yönetici için güçlü ilk parola üretilir; eski ve öğrenci parolası geçmez");
        check(AccountConventions.NormalizeNumberedTechnicalAdminUsername(" 233301066 ") == "233301066" &&
            AccountConventions.NormalizeNumberedTechnicalAdminUsername("23330106") == null &&
            AccountConventions.NormalizeStaffUsername("233301066") == null,
            "Numaralı teknik yönetici girişi genel personel e-posta kuralını genişletmez");
        check(AccountConventions.NormalizeStaffUsername("ahmet_yilmaz")=="ahmet_yilmaz@selcuk.edu.tr" &&
            AccountConventions.NormalizeStaffUsername("ahmet.yilmaz")=="ahmet.yilmaz@selcuk.edu.tr" &&
            AccountConventions.NormalizeStaffUsername("omeratici")=="omeratici@selcuk.edu.tr",
            "Kurumsal kullanıcı adı tek başına veya noktalı yazılabilir");
        check(AccountConventions.NormalizeStaffUsername("  ÇAĞRI_ŞAHİN@SELCUK.EDU.TR  ")=="cagri_sahin@selcuk.edu.tr","Türkçe personel adı normalize edilir");
        check(AccountConventions.NormalizeStaffUsername("Çağrı.Şahin+iskur@selcuk.edu.tr")=="cagri.sahin+iskur@selcuk.edu.tr",
            "Kurumsal e-posta etiketi ve Türkçe karakterler normalize edilir");
        foreach(var invalid in new[]{"123456","ahmet..yilmaz","ahmet_yilmaz@example.invalid","ahmet_yilmaz@selcuk.edu.tr@selcuk.edu.tr"})check(AccountConventions.NormalizeStaffUsername(invalid)==null,"Personel kullanıcı adı reddi: "+invalid);
    }
}
