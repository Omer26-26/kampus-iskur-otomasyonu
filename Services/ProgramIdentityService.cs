using System.Data;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Services;

public class ProgramIdentityService(ProgramDbContext db)
{
    // Hesap açmak programa kabul veya geçmiş çalışma tarihi üretmez.
    public async Task<Guid> EnsureAsync(SqlStudentEntity account)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if(db.Database.IsSqlServer())await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sp_getapplock @Resource=N'IskurLegacyStore',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000; IF @r<0 THROW 50000,'Kimlik kilidi alinamadi.',1;");
        var link=await db.AccountLinks.SingleOrDefaultAsync(l=>l.AccountId==account.Id);
        if(link!=null){await tx.CommitAsync();return link.ProgramStudentId;}
        var person=await db.Students.SingleOrDefaultAsync(s=>s.StudentNo==account.StudentNo||s.TcNo==account.TcNo||s.Email==account.StudentEmail);
        if(person!=null&&(person.TcNo!=account.TcNo||person.StudentNo!=account.StudentNo))throw new InvalidDataException("Hesap ile program kimliği çakışıyor; otomatik birleştirilmedi.");
        if(person==null){person=new(){TcNo=account.TcNo,StudentNo=account.StudentNo,Name=account.FirstName+" "+account.LastName,Faculty=account.Faculty,Department=account.Department,Email=account.StudentEmail,Phone=account.Phone,RegistrationYear=account.CreatedAt.Year,Iban=""};db.Students.Add(person);}
        var member=await db.LegacyMembers.SingleOrDefaultAsync(m=>m.StudentNo==account.StudentNo||m.TcNo==account.TcNo);
        if(member!=null&&(member.TcNo!=account.TcNo||member.StudentNo!=account.StudentNo))throw new InvalidDataException("Hesap ile üye kimliği çakışıyor; otomatik birleştirilmedi.");
        if(member==null){member=new(){Id=Guid.NewGuid(),FirstName=account.FirstName,LastName=account.LastName,TcNo=account.TcNo,StudentNo=account.StudentNo,Faculty=account.Faculty,Department=account.Department,Email=account.StudentEmail,Phone=account.Phone,CreatedAt=account.CreatedAt,IsActive=person.Active};db.LegacyMembers.Add(member);}
        db.AccountLinks.Add(new(){AccountId=account.Id,ProgramStudentId=person.Id,MemberId=member.Id});
        await db.SaveChangesAsync();await tx.CommitAsync();return person.Id;
    }
}
