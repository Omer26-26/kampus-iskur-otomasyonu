using IskurOtomasyonu.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;
using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

// Kazanan öğrenci kayıtları, öğrenci hesaplarından ve evrak onaylarından bağımsızdır.
public class MemberService
{
    private readonly IDbContextFactory<LegacyDbContext> factory;
    private readonly SemaphoreSlim _gate = new(1, 1);
    public MemberService(IDbContextFactory<LegacyDbContext> factory) { this.factory=factory; }
    private async Task<List<MemberViewModel>> ReadAsync()
    {
        await using var db=await factory.CreateDbContextAsync();
        return await db.Members.AsNoTracking().ToListAsync();
    }
    public async Task<List<MemberViewModel>> GetAllAsync()
    {
        await _gate.WaitAsync();
        try { return await ReadAsync(); }
        finally { _gate.Release(); }
    }
    public async Task<string?> SaveAsync(MemberViewModel member, string? scope)
    {
        member.Email = $"{member.StudentNo}@ogr.selcuk.edu.tr";
        await _gate.WaitAsync();
        try
        {
            await using var db=await factory.CreateDbContextAsync();
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            await RelationalAttendanceStore.Lock(db);
            var members = await db.Members.ToListAsync();
            var existing = members.FirstOrDefault(m => m.Id == member.Id);
            if (member.Id != Guid.Empty && existing == null) return "Kayıt bulunamadı.";
            if (scope != null && (member.Faculty != scope || (existing != null && existing.Faculty != scope)))
                return "Bu fakültenin kayıtlarını değiştirme yetkiniz yok.";
            if (members.Any(m => m.Id != member.Id && (m.TcNo == member.TcNo || m.StudentNo == member.StudentNo ||
                string.Equals(m.Email, member.Email, StringComparison.OrdinalIgnoreCase))))
                return "Bu T.C. kimlik numarası, öğrenci numarası veya e-posta ile kayıtlı bir üye var.";
            member.CreatedAt = existing?.CreatedAt ?? DateTime.UtcNow;
            member.IsActive = existing?.IsActive ?? true;
            member.ClosureReason = existing?.ClosureReason;
            if (existing != null) members.Remove(existing);
            else member.Id = Guid.NewGuid();
            members.Add(member);
            if(existing!=null)db.Entry(existing).CurrentValues.SetValues(member);else db.Members.Add(member);
            await db.SaveChangesAsync();
            if(db.Database.IsSqlServer()){
                // The legacy member editor also updates an existing program profile.
                // Keep its academic department FK in sync; clearing it breaks course catalog scope.
                await db.Database.ExecuteSqlInterpolatedAsync($@"
IF {member.Faculty} = N'Teknoloji Fakültesi'
   AND EXISTS (SELECT 1 FROM StudentAccountLink l WHERE l.MemberId={member.Id})
   AND NOT EXISTS (SELECT 1 FROM ProgramProgramDepartment d WHERE d.Faculty={member.Faculty} AND d.Name={member.Department})
    INSERT INTO ProgramProgramDepartment (Id,Faculty,Name,Active)
    VALUES (NEWID(),{member.Faculty},{member.Department},1);
UPDATE p SET Name={member.FirstName+" "+member.LastName},TcNo={member.TcNo},StudentNo={member.StudentNo},Faculty={member.Faculty},Department={member.Department},DepartmentId=(SELECT TOP (1) d.Id FROM ProgramProgramDepartment d WHERE d.Faculty={member.Faculty} AND d.Name={member.Department}),Email={member.Email},Phone={member.Phone} FROM ProgramProgramStudent p JOIN StudentAccountLink l ON l.ProgramStudentId=p.Id WHERE l.MemberId={member.Id};
UPDATE s SET FirstName={member.FirstName},LastName={member.LastName},TcNo={member.TcNo},StudentNo={member.StudentNo},Faculty={member.Faculty},Department={member.Department},StudentEmail={member.Email},Phone={member.Phone} FROM Students s JOIN StudentAccountLink l ON l.AccountId=s.Id WHERE l.MemberId={member.Id};");
            }
            await tx.CommitAsync();
            return null;
        }
        finally { _gate.Release(); }
    }
    public async Task<bool> CloseAsync(Guid id, string? scope, string reason)
    {
        await _gate.WaitAsync();
        try
        {
            await using var db=await factory.CreateDbContextAsync();
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            await RelationalAttendanceStore.Lock(db);
            var list = await db.Members.ToListAsync();
            var member = list.FirstOrDefault(m => m.Id == id && (scope == null || m.Faculty == scope));
            if (member == null || !member.IsActive) return false;
            member.IsActive = false;
            member.ClosureReason = reason;
            if(db.Database.IsSqlServer())await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE p SET Active=0 FROM ProgramProgramStudent p JOIN StudentAccountLink l ON l.ProgramStudentId=p.Id WHERE l.MemberId={member.Id}");
            await db.SaveChangesAsync();await tx.CommitAsync();
            return true;
        }
        finally { _gate.Release(); }
    }
}
