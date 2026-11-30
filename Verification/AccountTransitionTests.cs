using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

internal static class AccountTransitionTests
{
    public static void Run(Action<bool, string> check)
    {
        check(AccountProvisioningPolicy.CanCreateStaff(ProgramRoles.TechnicalAdmin,
                ProgramRoles.TechnicalAdmin) &&
              AccountProvisioningPolicy.CanCreateStaff(ProgramRoles.TechnicalAdmin,
                ProgramRoles.Secretary) &&
              !AccountProvisioningPolicy.CanCreateStaff(ProgramRoles.TechnicalAdmin,
                ProgramRoles.ResponsibleStaff),
            "Teknik yönetici yalnız teknik yönetici veya sekreter hesabı açar");
        check(AccountProvisioningPolicy.CanCreateStaff(ProgramRoles.Secretary,
                ProgramRoles.UnitResponsible) &&
              AccountProvisioningPolicy.CanCreateStaff(ProgramRoles.Secretary,
                ProgramRoles.ResponsibleStaff) &&
              !AccountProvisioningPolicy.CanCreateStaff(ProgramRoles.Secretary,
                ProgramRoles.TechnicalAdmin) &&
              !AccountProvisioningPolicy.CanCreateStaff(ProgramRoles.Student,
                ProgramRoles.ResponsibleStaff),
            "Sekreter yalnız iki sorumlu rolünü açar; öğrenci personel açamaz");

        var student = new ProgramStudent
        {
            TcNo = "10000000146", StudentNo = "233301066",
            Faculty = ProgramRoles.ProgramFaculty, Active = true
        };
        var member = new MemberViewModel
        {
            TcNo = student.TcNo, StudentNo = student.StudentNo,
            Faculty = student.Faculty, IsActive = true
        };
        check(AccountProvisioningPolicy.MatchesStudentRecord(student, member),
            "Öğrenci hesabı ancak aynı etkin kayıt kimliğine bağlanır");
        member.TcNo = "10000000147";
        check(!AccountProvisioningPolicy.MatchesStudentRecord(student, member),
            "Kimlik numarası uyuşmayan kayıtla hesap açılamaz");
        member.TcNo = student.TcNo;
        member.StudentNo = "233301067";
        check(!AccountProvisioningPolicy.MatchesStudentRecord(student, member),
            "Öğrenci numarası uyuşmayan kayıtla hesap açılamaz");
        member.StudentNo = student.StudentNo;
        member.IsActive = false;
        check(!AccountProvisioningPolicy.MatchesStudentRecord(student, member),
            "Pasif eski kayıtla hesap açılamaz");
        member.IsActive = true;
        member.Faculty = "Başka Fakülte";
        check(!AccountProvisioningPolicy.MatchesStudentRecord(student, member),
            "Başka fakülte kaydıyla hesap açılamaz");

        var manager = HostedDemoAccountCatalog.Accounts.Single(a => a.Key == "manager");
        var secretary = HostedDemoAccountCatalog.Accounts.Single(a => a.Key == "secretary");
        var demoStudent = HostedDemoAccountCatalog.Accounts.Single(a => a.Key == "student-one");
        check(HostedDemoAccountCatalog.IsHostedStaff(manager.Id) &&
              HostedDemoAccountCatalog.IsHostedStaff(secretary.Id) &&
              !HostedDemoAccountCatalog.IsHostedStaff(demoStudent.Id) &&
              !HostedDemoAccountCatalog.IsHostedStaff(Guid.NewGuid()),
            "Yalnız sabit test personeli kimlikleri giriş ve oturum denetiminde reddedilir");
        check(HostedDemoAccountCatalog.IsHostedStudent(demoStudent.Id) &&
              !HostedDemoAccountCatalog.IsHostedStudent(manager.Id),
            "Sabit test öğrencisi normal giriş ve oturum denetiminde reddedilir");
        check(AccountConventions.NormalizeStaffUsername("Ad.Soyad@selcuk.edu.tr") ==
                "ad.soyad@selcuk.edu.tr" &&
              AccountConventions.NormalizeStaffUsername("ad.soyad@example.invalid") == null,
            "Gerçek kurumsal e-posta biçimi kabul edilir, dış alan adı reddedilir");
    }
}
