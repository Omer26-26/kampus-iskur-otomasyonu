using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

static class DocumentDownloadTests
{
    public static async Task Run(Action<bool,string> check)
    {
        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        var options=new DbContextOptionsBuilder<LegacyDbContext>().UseSqlite(connection).Options;
        await using var db=new LegacyDbContext(options);await db.Database.EnsureCreatedAsync();
        var member=new MemberViewModel{Id=Guid.NewGuid(),StudentNo="233301001",TcNo="10000000146",Faculty="Sentetik",IsActive=true};
        db.Members.Add(member);await db.SaveChangesAsync();
        var factory=new RelationalTests.Factory(options);var attendance=new AttendanceService(new RelationalAttendanceStore(factory));
        var root=Path.GetFullPath(Path.Combine("outputs/test-run-20261031","document-fixtures"));
        Directory.CreateDirectory(Path.Combine(root,"App_Data/schedules"));
        var session=new MemorySession();session.SetString(IskurController.StudentIdKey,Guid.NewGuid().ToString());session.SetString(IskurController.StudentNoKey,member.StudentNo);session.SetString(IskurController.StudentTcNoKey,member.TcNo);
        var controller=new OgrenciBelgeleriController(new MemberService(factory),attendance,new StoreEnvironment(root)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};
        foreach(var item in new[]{(".pdf","application/pdf"),(".png","image/png"),(".jpg","image/jpeg"),(".jpeg","image/jpeg"),(".docx","application/vnd.openxmlformats-officedocument.wordprocessingml.document")}){
            var bytes=new byte[]{1,2,3};var name="sentetik"+item.Item1;
            await File.WriteAllBytesAsync(Path.Combine(root,"App_Data/schedules",name),bytes);
            await attendance.UpdateAsync(data=>{data.Profiles.Clear();data.Profiles.Add(new(){MemberId=member.Id,ScheduleFile=name,ScheduleName=name});return null;});
            var result=await controller.Schedule(member.Id);
            check(result is FileContentResult file&&file.ContentType==item.Item2&&file.FileContents.SequenceEqual(bytes)&&file.FileDownloadName==name,$"TC-0096 {item.Item1} ders programı doğru MIME, ad ve baytlarla indirilir");
        }
        session.Clear();check(await controller.Schedule(member.Id) is UnauthorizedResult,"TC-0097 anonim ders programı indirme reddi");
    }
}
