using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

static class ManualRegistrationTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS " + name); checks++; }
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        await using var legacy = new LegacyDbContext(new DbContextOptionsBuilder<LegacyDbContext>().UseSqlite(connection).Options);
        await db.Database.ExecuteSqlRawAsync(legacy.Database.GenerateCreateScript());
        await using var accountConnection = new SqliteConnection("Data Source=:memory:"); await accountConnection.OpenAsync();
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        var clock = new FrozenClock(new DateTimeOffset(2026,11,2,12,0,0,TimeSpan.Zero));
        var mode = new RegistrationModeService(db, clock);
        async Task<bool> UploadActionRuns(RegistrationModeService selectedMode)
        {
            var route = new RouteData(); route.Values["controller"] = "Basvuru"; route.Values["action"] = "Submit";
            var action = new ActionContext(new DefaultHttpContext(), route, new ActionDescriptor());
            var controller = new BasvuruController(null!,null!,null!);
            var context = new ActionExecutingContext(action, new List<IFilterMetadata>(), new Dictionary<string,object?>(), controller);
            var ran = false;
            await new RegistrationModeFilter(selectedMode).OnActionExecutionAsync(context, () =>
            {
                ran = true;
                return Task.FromResult(new ActionExecutedContext(action, new List<IFilterMetadata>(), controller));
            });
            if (!ran) Check(context.Result is ConflictObjectResult, "Kapalı yükleme isteği 409 döner");
            return ran;
        }
        Check((await mode.CurrentAsync()).Manual, "2026-2027 manuel başlar");
        Check(!await UploadActionRuns(mode), "Manuel modda doğrudan yükleme isteği işlem yapamaz");
        Check(!(await new RegistrationModeService(db,new FrozenClock(new DateTimeOffset(2027,9,1,0,0,0,TimeSpan.Zero))).CurrentAsync()).Manual, "Yeni dönem otomatik manuel olmaz");
        Check(RegistrationModeService.PeriodFor(new DateTimeOffset(2027,8,31,21,0,0,TimeSpan.Zero)) == "2027-2028", "Dönem sınırı İstanbul saatinde hesaplanır");
        SqlStaffEntity Staff(string name,string role,string faculty) { var s = new SqlStaffEntity { Id=Guid.NewGuid(),Username=name+"@example.invalid", FullName=name,Role=role,Title="Dekan",Faculty=faculty,IsActive=true,PasswordHash="test",PasswordSalt="test" }; accounts.Staff.Add(s); return s; }
        var dean=Staff("dean","FACULTY","Teknoloji Fakültesi"); var admin=Staff("admin","SUPER",""); var advisor=Staff("advisor","ADVISOR","Teknoloji Fakültesi");
        var secretary=Staff("secretary",ProgramRoles.Secretary,ProgramRoles.ProgramFaculty);
        await accounts.SaveChangesAsync();
        MemberViewModel Member(int n,string faculty) { var m = new MemberViewModel { Id=Guid.NewGuid(),TcNo=$"10000000{n:000}",StudentNo=$"23330{n:0000}",FirstName="Test",LastName=n.ToString(),Faculty=faculty,Department="Test",Email=$"manual{n}@example.invalid",Phone="05000000000",IsActive=true }; db.LegacyMembers.Add(m); return m; }
        var first=Member(1,dean.Faculty); var second=Member(2,dean.Faculty); var other=Member(3,"Fen Fakültesi"); var closed=Member(4,dean.Faculty); closed.IsActive=false;
        await db.SaveChangesAsync();
        ManualRegistrationController Controller(SqlStaffEntity staff) {
            var session=new MemorySession(); session.SetString(LoginController.AdminSessionKey,"true"); session.SetString("StaffId",staff.Id.ToString());
            var c=new ManualRegistrationController(db,new ProgramAccess(accounts),new RegistrationModeService(db,clock),clock) { ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}} };
            c.TempData=new TempDataDictionary(c.HttpContext,new MemoryTempData()); return c;
        }
        var registration=new RegistrationService(null!,null!,db,mode);
        Check((await registration.ForMemberAsync(first,[])).State=="MANUEL_BEKLIYOR", "Belgesiz kayıt eksik evrak yerine manuel onay bekler");
        Check(await Controller(advisor).Complete([first.Id],"2026-2027") is StatusCodeResult {StatusCode:403}, "Danışman onay veremez");
        Check(await Controller(dean).Complete([first.Id,other.Id],"2026-2027") is StatusCodeResult {StatusCode:403}, "Başka fakülte içeren toplu işlem reddedilir");
        Check(await Controller(secretary).Complete([first.Id],"2026-2027") is StatusCodeResult {StatusCode:403}, "Eski manuel kayıt uç noktası sekretere açık değildir");
        Check(!await db.ManualRegistrationReviews.AnyAsync(), "Yetkisiz toplu işlem kısmi kayıt bırakmaz");
        Check(await Controller(admin).Complete([closed.Id],"2026-2027") is ConflictObjectResult, "Kapalı kayıt onaylanamaz");
        Check(await Controller(admin).Complete([first.Id],"2025-2026") is ConflictObjectResult, "Eski dönem formu reddedilir");
        Check(await Controller(admin).Start(first.Id,"2026-2027",new(2026,11,2)) is ConflictObjectResult, "Manuel kontrol olmadan manuel katılım başlatılamaz");
        Check(await Controller(admin).Complete([first.Id,second.Id,first.Id],"2026-2027") is RedirectToActionResult, "Toplu manuel kontrol kaydedilir");
        Check(await db.ManualRegistrationReviews.CountAsync()==2 && !await db.Participations.AnyAsync(), "Kontrol onayı katılım oluşturmaz");
        Check((await registration.ForMemberAsync(first,[])).State=="MANUEL_TAMAMLANDI", "Belge yüklenmeden manuel kontrol tamamlanır");
        var review=await db.ManualRegistrationReviews.SingleAsync(r=>r.MemberId==first.Id);
        Check(review.ActorId==admin.Id && review.At==clock.GetUtcNow().UtcDateTime, "Yetkili ve tarih kalıcı kaydedilir");
        await Controller(admin).Complete([first.Id],"2026-2027");
        Check(await db.ManualRegistrationReviews.CountAsync()==2 && review.ActorId==admin.Id, "Tekrar onay ilk kararı değiştirmez");
        Check(await Controller(admin).Start(first.Id,"2026-2027",new(2026,11,2)) is RedirectToActionResult, "Yetkili ayrı işlemle katılımı başlatır");
        Check(await Controller(admin).Start(first.Id,"2026-2027",new(2026,11,2)) is ConflictObjectResult && await db.Participations.CountAsync()==1, "Mükerrer katılım engellenir");
        Check(await Controller(dean).SetMode("2026-2027","Digital") is StatusCodeResult{StatusCode:403}, "Dönem ayarını yalnız sistem yöneticisi değiştirir");
        Check(await Controller(admin).SetMode("2026-2027","Digital") is RedirectToActionResult, "Dijital moda dönülebilir");
        Check(!(await new RegistrationModeService(db,clock).CurrentAsync()).Manual, "Yöntem değişikliği kalıcıdır");
        Check(await UploadActionRuns(new RegistrationModeService(db,clock)), "Dijital modda yükleme işlemi filtreyi geçer");
        Check(await Controller(admin).Complete([second.Id],"2026-2027") is ConflictObjectResult, "Dijital modda manuel onay kapalıdır");
        var digital=new RegistrationService(null!,null!,db,new RegistrationModeService(db,clock));
        Check((await digital.ForMemberAsync(second,[])).State=="BASLAMADI", "Dijital mod özgün belge kurallarına döner");
        Check(await db.ManualRegistrationReviews.CountAsync()==2, "Mod değişikliği geçmiş kararları korur");
        foreach(var route in new[]{("Basvuru","Submit"),("Basvuru","UploadMissingDocument"),("Admin","UpdateStatus"),("RegistrationDecisions","RejectDocument"),("RegistrationDecisions","StartWithoutDocuments")})
            Check(RegistrationModeFilter.IsDigitalWrite(route.Item1,route.Item2), "Manuel mod engeli: "+route);
        Check(!RegistrationModeFilter.IsDigitalWrite("OgrenciBelgeleri","Save") && !RegistrationModeFilter.IsDigitalWrite("Admin","DownloadDocument"), "Ders programı ve arşiv indirme açık kalır");
        Console.WriteLine($"RESULT: {checks} manual registration checks passed.");
    }
}
