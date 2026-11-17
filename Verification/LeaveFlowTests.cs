using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

static class LeaveFlowTests
{
    public static async Task Run()
    {
        int checks=0;
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);checks++;}
        using(var schema=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer("Server=localhost;Database=SchemaOnly;Trusted_Connection=True;TrustServerCertificate=True").Options))
        {
            Check(!schema.Database.HasPendingModelChanges(),"Migration snapshot matches model");
            var script=schema.GetService<IMigrator>().GenerateScript("20261105210810_AcademicCalendarEvents","20261117120000_ParticipationLeaveEntitlement");
            Check(script.Contains("[IsReserve]")&&script.Contains("lp.StartDate = p.Start"),"Migration preserves matching legacy reserve status");
        }
        Check(ProgramLeaveRules.Entitlement(false)==10&&ProgramLeaveRules.Entitlement(true)==7,"Asil 10 / yedek 7");
        var holidays=new HashSet<DateOnly>{new(2026,11,19)};
        Check(ProgramLeaveRules.CountDays(new[]{new PlannedDay{Date=new(2026,11,17)},new PlannedDay{Date=new(2026,11,18),Slot="Öğleden önce"},new PlannedDay{Date=new(2026,11,19)},new PlannedDay{Date=new(2026,11,21)},new PlannedDay{Date=new(2026,11,22)}},holidays)==2m,"Each work date counts one full day; holidays and weekends excluded");
        await using var conn=new SqliteConnection("Data Source=:memory:");await conn.OpenAsync();
        await using var db=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlite(conn).Options);await db.Database.EnsureCreatedAsync();
        await using var ac=new SqliteConnection("Data Source=:memory:");await ac.OpenAsync();
        await using var accounts=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(ac).Options);await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync("CREATE TABLE StudentAccountLink (AccountId TEXT PRIMARY KEY, ProgramStudentId TEXT NOT NULL, MemberId TEXT NOT NULL)");
        var student=new ProgramStudent{TcNo="10000000001",StudentNo="233301033",Name="Sentetik",Faculty="Teknoloji Fakültesi",Department="Test",Email="leave@example.invalid"};
        var p=new Participation{Student=student,Start=new(2026,11,1),End=new(2026,11,30),IsReserve=true};
        var other=new Participation{Student=new(){TcNo="10000000002",StudentNo="233301034",Email="other@example.invalid",Faculty="Fen Fakültesi"},Start=p.Start};
        db.Participations.AddRange(p,other);
        var plan=new MonthlyPlan{Participation=p,Year=2026,Month=11,State="Onaylandı",Days=[new(){Date=new(2026,11,17)},new(){Date=new(2026,11,18),Slot="Öğleden önce"},new(){Date=new(2026,11,19)},new(){Date=new(2026,11,20)},new(){Date=new(2026,11,21)}]};
        foreach(var d in plan.Days)d.Hours=d.Slot=="Tam"?7.5m:3.75m;
        db.Plans.Add(plan);db.Holidays.Add(new(){Date=new(2026,11,19),Name="Test tatili"});await db.SaveChangesAsync();
        var account=new SqlStudentEntity{Id=Guid.NewGuid(),StudentNo=student.StudentNo,TcNo=student.TcNo,StudentEmail=student.Email,Faculty=student.Faculty};
        accounts.Students.Add(account);accounts.AccountLinks.Add(new(){AccountId=account.Id,ProgramStudentId=student.Id,MemberId=Guid.NewGuid()});await accounts.SaveChangesAsync();
        async Task<ProgramController> Api(string role,string title="",string? faculty=null)
        {
            var session=new MemorySession();
            if(role=="STUDENT")session.SetString(IskurController.StudentIdKey,account.Id.ToString());
            else {var staff=new SqlStaffEntity{Id=Guid.NewGuid(),Username=Guid.NewGuid().ToString(),Role=role,Title=title,Faculty=faculty??student.Faculty,Department="Test",IsActive=true};accounts.Staff.Add(staff);await accounts.SaveChangesAsync();session.SetString(LoginController.AdminSessionKey,"true");session.SetString("StaffId",staff.Id.ToString());}
            var access=new ProgramAccess(accounts);Check(await access.Load(session),"Load "+role+"/"+title);
            var controller=new ProgramController(db,accounts,access,new FrozenClock(new DateTimeOffset(2026,11,17,9,0,0,TimeSpan.FromHours(3)))){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};
            controller.TempData=new TempDataDictionary(controller.HttpContext,new MemoryTempData());return controller;
        }
        var own=await Api("STUDENT");var dean=await Api("FACULTY","Dekan");var secretary=await Api("FACULTY","Fakülte sekreteri");var stranger=await Api("FACULTY","Dekan","Fen Fakültesi");var advisor=await Api("ADVISOR");var otherFacultyRole=await Api("FACULTY","Diğer");
        DateOnly D(int day)=>new(2026,11,day);
        Task<IActionResult> Request(int start,int end,string type="İzin",string reason="Sentetik izin gerekçesi")=>own.Leave(p.Id,D(start),D(end),type,reason);
        async Task Reset(decimal used=0){db.Leaves.RemoveRange(await db.Leaves.ToListAsync());await db.SaveChangesAsync();if(used>0){db.Leaves.Add(new(){ParticipationId=p.Id,Start=D(2),End=D(3),Days=used,State="Onaylandı",Reason="Geçmiş sentetik izin"});await db.SaveChangesAsync();}}
        Check(await own.Leave(other.Id,D(17),D(17),"İzin","Sentetik izin gerekçesi") is StatusCodeResult{StatusCode:403},"Other student's request blocked");
        Check(await Request(18,17) is BadRequestResult,"Reversed dates rejected");
        Check(await Request(17,17,"Yanlış") is BadRequestResult,"Unknown type rejected");
        Check(await Request(17,17,reason:"Kısa") is BadRequestObjectResult,"Short reason rejected");
        Check(await Request(17,17,reason:new string('a',501)) is BadRequestObjectResult,"Long reason rejected");
        Check(await Request(19,19) is BadRequestObjectResult,"Holiday-only request rejected");
        Check(await Request(21,21) is BadRequestObjectResult,"Weekend-only request rejected");
        Check(await Request(23,23) is BadRequestObjectResult,"Unscheduled day rejected");
        Check(await own.Leave(p.Id,D(30),new(2026,12,1),"İzin","Sentetik izin gerekçesi") is StatusCodeResult{StatusCode:403},"Outside participation rejected");
        await Reset(6);
        Check(await Request(17,18) is BadRequestObjectResult,"Reserve request exceeding 7 rejected");
        Check(await Request(18,18) is RedirectToActionResult,"Reserve exact 7 accepted for one work date");
        var pending=await db.Leaves.SingleAsync(l=>l.State=="Bekliyor");
        Check(pending.Days==1m&&ProgramLeaveRules.Available(7,await db.Leaves.ToListAsync())==0,"Pending reserves balance");
        Check(await Request(18,18) is ConflictObjectResult,"Overlapping requests blocked");
        Check(await own.ReviewLeave(pending.Id,true,"Gerekçe") is StatusCodeResult{StatusCode:403},"Student cannot approve");
        Check(await advisor.ReviewLeave(pending.Id,true,"Gerekçe") is StatusCodeResult{StatusCode:403},"Advisor cannot approve");
        Check(await otherFacultyRole.ReviewLeave(pending.Id,true,"Gerekçe") is StatusCodeResult{StatusCode:403},"Other faculty title cannot approve");
        Check(await stranger.ReviewLeave(pending.Id,true,"Gerekçe") is StatusCodeResult{StatusCode:403},"Other faculty cannot approve");
        Check(await dean.ReviewLeave(pending.Id,true,"") is BadRequestObjectResult,"Decision reason required");
        Check(await secretary.ReviewLeave(pending.Id,true,"Uygun bulundu") is RedirectToActionResult,"Secretary approves within limit");
        Check(ProgramRules.Used(await db.Leaves.ToListAsync())==7,"Approved balance exactly 7");
        Check(await dean.ReviewLeave(pending.Id,false,"Tekrar") is ConflictResult,"Decision cannot be applied twice");
        Check(await own.CancelLeave(pending.Id) is ConflictObjectResult,"Approved request cannot be withdrawn");
        await Reset();
        Check(await Request(17,17) is RedirectToActionResult,"New pending request");pending=await db.Leaves.SingleAsync();
        Check(await stranger.CancelLeave(pending.Id) is StatusCodeResult{StatusCode:403},"Staff cannot withdraw student's request");
        Check(await own.CancelLeave(pending.Id) is RedirectToActionResult&&ProgramLeaveRules.Available(7,await db.Leaves.ToListAsync())==7,"Withdrawal releases balance");
        Check(await Request(17,17) is RedirectToActionResult,"Withdrawn request does not block same dates");pending=await db.Leaves.SingleAsync(l=>l.State=="Bekliyor");
        Check(await dean.ReviewLeave(pending.Id,false,"Uygun görülmedi") is RedirectToActionResult&&ProgramRules.Used(await db.Leaves.ToListAsync())==0,"Rejection does not consume balance");
        await Reset(7);
        p.IsReserve=false;await db.SaveChangesAsync();
        Check(await Request(17,17) is RedirectToActionResult,"Asil can exceed reserve limit");pending=await db.Leaves.SingleAsync(l=>l.State=="Bekliyor");
        Check(await dean.ParticipationKind(p.Id,true,"Yedek düzeltmesi") is ConflictObjectResult,"Cannot reduce entitlement below allocated days");
        p.IsReserve=true;await db.SaveChangesAsync();
        Check(await dean.ReviewLeave(pending.Id,true,"Onay") is ConflictObjectResult,"Approval rechecks current entitlement");
        await Reset(9);p.IsReserve=false;await db.SaveChangesAsync();
        Check(await Request(17,17) is RedirectToActionResult,"Asil exact 10 accepted");
        Check(await Request(20,20) is BadRequestObjectResult,"Asil cannot exceed 10 including pending");
        await Reset();p.IsReserve=true;await db.SaveChangesAsync();
        Check(await Request(17,17,"Sağlık raporu") is RedirectToActionResult,"Medical request allowed");pending=await db.Leaves.SingleAsync();
        Check(await dean.ReviewLeave(pending.Id,true,"Onay") is BadRequestObjectResult,"Medical approval requires document");
        pending.DocumentPath="test.pdf";await db.SaveChangesAsync();
        Check(await dean.ReviewLeave(pending.Id,true,"Rapor uygun") is RedirectToActionResult&&ProgramRules.Used(await db.Leaves.ToListAsync())==0,"Medical report separate from normal allowance");
        await Reset();await Request(17,17);pending=await db.Leaves.SingleAsync();
        var day=plan.Days.Single(d=>d.Date==D(17));var attendance=new ProgramAttendance{PlannedDayId=day.Id,Hours=1,State="Corrected"};db.Attendance.Add(attendance);await db.SaveChangesAsync();
        Check(await dean.ReviewLeave(pending.Id,true,"Onay") is ConflictObjectResult,"Attendance blocks approval");
        await Reset();Check(await Request(17,17) is BadRequestObjectResult,"Attendance blocks request");db.Attendance.Remove(attendance);await db.SaveChangesAsync();
        student.Active=false;await db.SaveChangesAsync();Check(await Request(17,17) is StatusCodeResult{StatusCode:403},"Inactive student blocked");student.Active=true;await db.SaveChangesAsync();
        Check(await own.ParticipationKind(p.Id,false,"Kendi hakkımı arttır") is StatusCodeResult{StatusCode:403},"Student cannot change entitlement");
        Check(await dean.ParticipationKind(p.Id,false,"Asil kayıt düzeltmesi") is RedirectToActionResult&&!p.IsReserve,"Dean may correct participant type with audit");
        Check(await db.Audits.AnyAsync(a=>a.Action=="Katılım türü"),"Participant type change audited");
        var admin=await Api("SUPER");
        Check(await admin.Settings(12,7.5m,2,3,1,31) is BadRequestResult,"Settings cannot override fixed entitlement");
        Console.WriteLine($"RESULT: {checks} leave checks passed.");
    }
}
