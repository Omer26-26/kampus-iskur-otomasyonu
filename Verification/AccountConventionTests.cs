using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
static class AccountConventionTests
{
    public static void Run(Action<bool,string> check)
    {
        check(DemoLoginCatalog.Accounts.Count == 10, "Beş öğrenci profili ve beş personel rolü listelenir");
        check(DemoLoginCatalog.Accounts.Select(a => a.Key).Distinct().Count() == 10,
            "Demo hesap anahtarları benzersizdir");
        check(DemoLoginCatalog.Find("student")?.Role == "STUDENT" &&
            DemoLoginCatalog.Find("dean")?.Title == "Dekan", "Öğrenci ve dekanlık rolleri doğru eşlenir");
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
        check(AccountConventions.NormalizeStaffUsername("ahmet_yilmaz")=="ahmet_yilmaz@selcuk.edu.tr","Personel alan adı otomatik tamamlanır");
        check(AccountConventions.NormalizeStaffUsername("  ÇAĞRI_ŞAHİN@SELCUK.EDU.TR  ")=="cagri_sahin@selcuk.edu.tr","Türkçe personel adı normalize edilir");
        foreach(var invalid in new[]{"dekanlik","ahmet.yilmaz","ahmet_yilmaz@example.invalid","ahmet_yilmaz@selcuk.edu.tr@selcuk.edu.tr"})check(AccountConventions.NormalizeStaffUsername(invalid)==null,"Personel kullanıcı adı reddi: "+invalid);
    }
}
