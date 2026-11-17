using System.Data;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Services;

public class ProgramLegacyBridge(ProgramDbContext program,LegacyDbContext legacy)
{
    public async Task<(int Profiles,int Periods,int AwaitingStart)> ImportAsync(string? faculty=null)
    {
        var members=await legacy.Members.AsNoTracking().Where(m=>faculty==null||m.Faculty==faculty).ToListAsync();
        var profiles=await legacy.Profiles.AsNoTracking().ToListAsync();var created=0;var periods=0;var waiting=0;
        await using var tx=await program.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        foreach(var m in members){
            var student=await program.Students.SingleOrDefaultAsync(s=>s.StudentNo==m.StudentNo||s.TcNo==m.TcNo);
            if(student!=null&&(student.TcNo!=m.TcNo||student.StudentNo!=m.StudentNo))throw new InvalidDataException("Eski üye/program kimliği çakışıyor.");
            if(student==null){student=new(){Id=m.Id,TcNo=m.TcNo,StudentNo=m.StudentNo,Name=m.FirstName+" "+m.LastName,Faculty=m.Faculty,Department=m.Department,Email=m.Email,Phone=m.Phone,RegistrationYear=m.CreatedAt.Year,Active=m.IsActive};program.Students.Add(student);created++;}
            var profile=profiles.SingleOrDefault(p=>p.MemberId==m.Id);
            if(profile?.StartDate==null){if(!await program.Participations.AnyAsync(p=>p.StudentId==student.Id))waiting++;continue;}
            if(await program.Participations.AnyAsync(p=>p.StudentId==student.Id))continue;
            program.Participations.Add(new(){Student=student,Start=profile.StartDate.Value,End=profile.EndDate,IsReserve=profile.IsReserve,Decision="SQL arşivindeki kayıtlı katılım tarihleriyle aktarıldı. Geçmiş gün durumları SQL puantaj arşivinde korunur; saat uydurulmadı."});periods++;
        }
        await program.SaveChangesAsync();await tx.CommitAsync();return(created,periods,waiting);
    }
}
