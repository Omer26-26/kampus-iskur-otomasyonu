using System.Data;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Services;

public class RelationalAttendanceStore(IDbContextFactory<LegacyDbContext> factory)
{
    public static T Copy<T>(object source) where T:new() {var result=new T();foreach(var p in typeof(T).GetProperties()){var from=source.GetType().GetProperty(p.Name);if(from!=null&&p.CanWrite)p.SetValue(result,from.GetValue(source));}return result;}
    public static async Task Lock(LegacyDbContext db)
    {
        if(db.Database.IsSqlServer()) await db.Database.ExecuteSqlRawAsync("DECLARE @result int; EXEC @result=sp_getapplock @Resource=N'IskurLegacyStore', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000; IF @result<0 THROW 50000,'Veri kilidi alinamadi.',1;");
    }
    public async Task<AttendanceData> ReadAsync()
    {
        await using var db=await factory.CreateDbContextAsync();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await Lock(db); var data=await Read(db); await tx.CommitAsync();return data;
    }
    public async Task<string?> UpdateAsync(Func<AttendanceData,string?> change)
    {
        await using var db=await factory.CreateDbContextAsync();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await Lock(db);var data=await Read(db);var error=change(data);if(error!=null)return error;
        await Replace(db,data);await tx.CommitAsync();return null;
    }
    public static async Task<AttendanceData> Read(LegacyDbContext db)
    {
        var data=new AttendanceData { Version=(await db.States.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1))?.Version??2,
            Profiles=await db.Profiles.AsNoTracking().ToListAsync(),Trainings=await db.Trainings.AsNoTracking().ToListAsync(),Entries=await db.Entries.AsNoTracking().ToListAsync(),
            Completions=await db.Completions.AsNoTracking().ToListAsync(),Changes=await db.Changes.AsNoTracking().OrderBy(x=>x.At).ThenBy(x=>x.Id).ToListAsync(),
            Corrections=await db.Corrections.AsNoTracking().ToListAsync(),WorkdayChanges=await db.WorkdayChanges.AsNoTracking().ToListAsync() };
        var days=await db.Days.AsNoTracking().ToListAsync();var weeks=await db.Weeks.AsNoTracking().ToListAsync();var weekDays=await db.WeekDays.AsNoTracking().ToListAsync();
        foreach(var p in data.Profiles){p.Days=days.Where(d=>d.MemberId==p.MemberId).Select(d=>d.Day).Order().ToList();p.Weeks=weeks.Where(w=>w.MemberId==p.MemberId).ToDictionary(w=>w.Week.ToString("yyyy-MM-dd"),w=>weekDays.Where(d=>d.MemberId==p.MemberId&&d.Week==w.Week).Select(d=>d.Day).Order().ToList());}
        var snapshots=await db.Snapshots.AsNoTracking().ToListAsync();var cells=await db.Cells.AsNoTracking().ToListAsync();
        foreach(var month in await db.Months.AsNoTracking().ToListAsync())data.Months.Add(new(){Month=month.Month,Faculty=month.Faculty,Locked=month.Locked,ApprovedAt=month.ApprovedAt,ApprovedBy=month.ApprovedBy,
            Rows=snapshots.Where(r=>r.MonthId==month.Id).Select(r=>new AttendanceSnapshot{Member=Copy<MemberViewModel>(r.Member),Unit=r.Unit,Cells=cells.Where(c=>c.SnapshotId==r.Id).ToDictionary(c=>c.Date.ToString("yyyy-MM-dd"),c=>c.Status)}).ToList()});
        return data;
    }
    public static async Task Replace(LegacyDbContext db,AttendanceData data)
    {
        // Tek işlem: okuyucular hiçbir zaman kısmi ay veya eksik geçmiş görmez.
        await db.Cells.ExecuteDeleteAsync();await db.Snapshots.ExecuteDeleteAsync();await db.Months.ExecuteDeleteAsync();
        await db.WeekDays.ExecuteDeleteAsync();await db.Weeks.ExecuteDeleteAsync();await db.Days.ExecuteDeleteAsync();await db.Profiles.ExecuteDeleteAsync();
        await db.Entries.ExecuteDeleteAsync();await db.Trainings.ExecuteDeleteAsync();await db.Completions.ExecuteDeleteAsync();
        await db.Changes.ExecuteDeleteAsync();await db.Corrections.ExecuteDeleteAsync();await db.WorkdayChanges.ExecuteDeleteAsync();
        db.Profiles.AddRange(data.Profiles);db.Entries.AddRange(data.Entries);db.Trainings.AddRange(data.Trainings);db.Completions.AddRange(data.Completions);
        db.Changes.AddRange(data.Changes);db.Corrections.AddRange(data.Corrections);db.WorkdayChanges.AddRange(data.WorkdayChanges);
        foreach(var p in data.Profiles){db.Days.AddRange(p.Days.Distinct().Select(d=>new LegacyProfileDay{MemberId=p.MemberId,Day=d}));foreach(var week in p.Weeks){var date=DateOnly.ParseExact(week.Key,"yyyy-MM-dd");db.Weeks.Add(new(){MemberId=p.MemberId,Week=date});db.WeekDays.AddRange(week.Value.Distinct().Select(d=>new LegacyWeekDay{MemberId=p.MemberId,Week=date,Day=d}));}}
        foreach(var m in data.Months){var month=new LegacyMonth{Month=m.Month,Faculty=m.Faculty,Locked=m.Locked,ApprovedAt=m.ApprovedAt,ApprovedBy=m.ApprovedBy};db.Months.Add(month);foreach(var r in m.Rows){var row=new LegacySnapshot{MonthId=month.Id,MemberId=r.Member.Id,Member=Copy<LegacySnapshotMember>(r.Member),Unit=r.Unit};db.Snapshots.Add(row);db.Cells.AddRange(r.Cells.Select(c=>new LegacyCell{SnapshotId=row.Id,Date=DateOnly.ParseExact(c.Key,"yyyy-MM-dd"),Status=c.Value}));}}
        var state=await db.States.SingleOrDefaultAsync(x=>x.Id==1);if(state==null){state=new();db.States.Add(state);}state.Version=data.Version;
        await db.SaveChangesAsync();
    }
}
