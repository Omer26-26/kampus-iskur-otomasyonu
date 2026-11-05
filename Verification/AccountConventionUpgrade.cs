using System.Data;
using System.Security.Cryptography;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

static class AccountConventionUpgrade
{
    public static async Task Run()
    {
        var cs=Environment.GetEnvironmentVariable("ISKUR_ACCOUNT_SQL")??throw new Exception("Hedef SQL bağlantısı gerekli.");
        if(new SqlConnectionStringBuilder(cs).InitialCatalog!="IskurOtomasyonuDb")throw new Exception("Yalnız yetkilendirilmiş yerel uygulama veritabanı.");
        await using var connection=new SqlConnection(cs);await connection.OpenAsync();
        await using var tx=await connection.BeginTransactionAsync(IsolationLevel.Serializable);
        await using var accounts=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        await using var program=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options);
        await accounts.Database.UseTransactionAsync(tx);await program.Database.UseTransactionAsync(tx);
        var students=new[]{("Deniz Örnek","900000027","233301034"),("Atakan Arslan","233301033","233301033"),("Ahmet Yılmaz","211213045","211201045"),("Mehmet Demir","221215088","221211088"),("Ayşe Kaya","201214012","201201012")};
        var manifest=new List<string>{"# Örnek kullanıcı hesapları","","Öğrenci numarası: YY BB OO SSS. OO=01 normal öğretim, OO=11 ikinci öğretim.","Personel girişinde yalnız isim_soyisim yazılabilir. Veritabanında tam @selcuk.edu.tr adresi saklanır.","","| Tür | Ad soyad | Kullanıcı adı | Parola | Durum |","|---|---|---|---|---|"};
        foreach(var (name,oldNo,newNo) in students){
            if(!AccountConventions.TryParseStudentNumber(newNo,out _))throw new Exception("Geçersiz hedef numara.");
            var person=await program.Students.SingleAsync(p=>p.Name==name&&(p.StudentNo==oldNo||p.StudentNo==newNo));
            if(await program.Students.AnyAsync(p=>p.StudentNo==newNo&&p.Id!=person.Id))throw new Exception("Öğrenci numarası çakışıyor.");
            var member=await program.LegacyMembers.SingleAsync(m=>m.TcNo==person.TcNo&&(m.StudentNo==oldNo||m.StudentNo==newNo));
            var account=await accounts.Students.SingleOrDefaultAsync(a=>a.TcNo==person.TcNo);
            if(account!=null&&account.StudentNo!=oldNo&&account.StudentNo!=newNo)throw new Exception("Hesap kimliği uyuşmuyor.");
            var email=newNo+"@ogr.selcuk.edu.tr";
            if(account==null){account=new(){Id=Guid.NewGuid(),FirstName=member.FirstName,LastName=member.LastName,TcNo=member.TcNo,Faculty=member.Faculty,Department=member.Department,Phone=member.Phone};accounts.Students.Add(account);}
            account.StudentNo=newNo;account.StudentEmail=email;account.Password=StudentPassword.Hash("123456");
            person.StudentNo=newNo;person.Email=email;member.StudentNo=newNo;member.Email=email;
            await accounts.SaveChangesAsync();
            var link=await program.AccountLinks.SingleOrDefaultAsync(l=>l.AccountId==account.Id);
            if(link==null)program.AccountLinks.Add(new(){AccountId=account.Id,ProgramStudentId=person.Id,MemberId=member.Id});
            else if(link.ProgramStudentId!=person.Id||link.MemberId!=member.Id)throw new Exception("Yanlış kimlik bağlantısı.");
            foreach(var app in await accounts.Applications.Where(a=>a.TcNo==person.TcNo).ToListAsync()){app.StudentNo=newNo;app.Email=email;}
            program.Audits.Add(new(){Actor="Yerel kullanıcı düzenlemesi",Action="Kullanıcı numara biçimi",Record=person.Id.ToString(),Detail=$"Önceki numara: {oldNo}; Yeni numara: {newNo}. Hesap ve profil kimlikleri korundu.",Faculty=person.Faculty});
            manifest.Add($"| Öğrenci | {name} | {newNo} | 123456 | Aktif |");
        }
        var staffRows=new[]{
            ("99927DFE-27EE-4254-9CBB-92939279A3C5","Mert Arslan","mert_arslan","yoneti",""),
            ("17BE9B47-8FC3-499C-AB23-489124542320","Ahmet Yılmaz","ahmet_yilmaz","dekanx","Dekan"),
            ("AC2BF337-4731-4FE3-833E-5B3C3EDEAC6B","Elif Çelik","elif_celik","danism",""),
            ("CAD0EC94-A4F9-40CF-A961-A52FFE8210A8","Murat Demir","murat_demir","bolumb",""),
            ("24721E8F-D10E-4C3E-BC14-AF1B7741F676","Selin Aydın","selin_aydin","fendek","Dekan")};
        foreach(var (id,name,username,password,title) in staffRows){
            var staff=await accounts.Staff.SingleAsync(s=>s.Id==Guid.Parse(id));
            var normalized=AccountConventions.NormalizeStaffUsername(username)!;
            if(await accounts.Staff.AnyAsync(s=>s.Username==normalized&&s.Id!=staff.Id))throw new Exception("Personel adı çakışıyor.");
            staff.Username=normalized;staff.FullName=name;staff.Title=title;SetPassword(staff,password);
            program.Audits.Add(new(){Actor="Yerel kullanıcı düzenlemesi",Action="Personel giriş biçimi",Record=staff.Id.ToString(),Detail=$"{normalized}; Rol: {staff.Role}; Unvan: {title}",Faculty=staff.Faculty});
            manifest.Add($"| {Title(staff)} | {name} | {normalized} | {password} | {(staff.IsActive?"Aktif":"Pasif")} |");
        }
        var secretary=await accounts.Staff.SingleOrDefaultAsync(s=>s.Username=="ayse_kaya@selcuk.edu.tr");
        if(secretary==null){secretary=new(){Id=Guid.NewGuid(),Username="ayse_kaya@selcuk.edu.tr",FullName="Ayşe Kaya",Role="FACULTY",Title="Fakülte sekreteri",Faculty="Teknoloji Fakültesi",Department="Bilgisayar Mühendisliği"};accounts.Staff.Add(secretary);}
        if(secretary.Role!="FACULTY"||secretary.Faculty!="Teknoloji Fakültesi")throw new Exception("Sekreter hesabı çakışması.");
        SetPassword(secretary,"sekret");manifest.Add("| Fakülte sekreteri | Ayşe Kaya | ayse_kaya@selcuk.edu.tr | sekret | Aktif |");
        program.Audits.Add(new(){Actor="Yerel kullanıcı düzenlemesi",Action="Personel giriş biçimi",Record=secretary.Id.ToString(),Detail="Ayrı fakülte sekreteri hesabı, dekanla aynı FACULTY yetkisi.",Faculty=secretary.Faculty});
        await accounts.SaveChangesAsync();await program.SaveChangesAsync();await tx.CommitAsync();
        Directory.CreateDirectory("docs");await File.WriteAllLinesAsync("docs/OrnekHesaplar.md",manifest);
        Console.WriteLine("5 öğrenci hesabı ve 6 personel hesabı hazır. Parolalar özetlenmiş, ilişkiler ve geçmiş planlar korunmuştur.");
    }
    static void SetPassword(SqlStaffEntity staff,string password){if(!AccountConventions.ValidStaffPassword(password))throw new Exception("Parola biçimi hatalı.");var salt=RandomNumberGenerator.GetBytes(16);staff.PasswordSalt=Convert.ToBase64String(salt);staff.PasswordHash=Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password,salt,100_000,HashAlgorithmName.SHA256,32));}
    static string Title(SqlStaffEntity s)=>s.Role switch{"SUPER"=>"Sistem yöneticisi","HEAD"=>"Bölüm başkanı","ADVISOR"=>"Danışman",_=>s.Title};
}
