using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Services;

public class RelationalLegacyImporter(LegacyDbContext db)
{
    public static string Canonical(object value)=>CanonicalNode(JsonSerializer.SerializeToNode(value));
    private static string CanonicalNode(JsonNode? node)=>node switch {
        JsonObject obj=>"{"+string.Join(",",obj.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>JsonSerializer.Serialize(p.Key)+":"+CanonicalNode(p.Value)))+"}",
        JsonArray array=>"["+string.Join(",",array.Select(CanonicalNode).Order(StringComparer.Ordinal))+"]",
        _=>node?.ToJsonString()??"null"};
    public async Task<object> ImportAsync(string folder,bool apply)
    {
        var memberPath=Path.Combine(folder,"members.json");var attendancePath=Path.Combine(folder,"attendance.json");
        if(!File.Exists(memberPath)||!File.Exists(attendancePath))throw new InvalidDataException("İki kaynak dosya da gerekli; eksik dosya boş veri sayılmaz.");
        var memberBytes=await File.ReadAllBytesAsync(memberPath);var attendanceBytes=await File.ReadAllBytesAsync(attendancePath);
        var jsonOptions=new JsonSerializerOptions{UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow};
        var members=JsonSerializer.Deserialize<List<MemberViewModel>>(memberBytes,jsonOptions)??throw new InvalidDataException("Üye kaynağı geçersiz.");
        var data=JsonSerializer.Deserialize<AttendanceData>(attendanceBytes,jsonOptions)??throw new InvalidDataException("Puantaj kaynağı geçersiz.");
        if(data.Version>2)throw new InvalidDataException("Kaynak puantaj sürümü desteklenmiyor.");
        if(data.Version<1){foreach(var entry in data.Entries)entry.Status=entry.Status=="G"?"1":entry.Status=="Y"?"G":entry.Status;data.Version=1;}
        if(data.Version<2){foreach(var t in data.Trainings)t.Id=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"{t.Date:yyyy-MM-dd}|{t.Faculty}|{t.Title}"))[..16]);data.Version=2;}
        if(members.Any(m=>m.Id==Guid.Empty)||members.Select(m=>m.Id).Distinct().Count()!=members.Count)throw new InvalidDataException("Üye kimlikleri eksik veya tekrarlı.");
        var ids=members.Select(m=>m.Id).ToHashSet();
        if(data.Profiles.Any(p=>!ids.Contains(p.MemberId))||data.Entries.Any(p=>!ids.Contains(p.MemberId))||data.Corrections.Any(p=>!ids.Contains(p.MemberId))||data.WorkdayChanges.Any(p=>!ids.Contains(p.MemberId))||data.Changes.Any(p=>p.MemberId!=null&&!ids.Contains(p.MemberId.Value)))throw new InvalidDataException("Puantajda kaynak üyesi bulunmayan kayıt var; aktarım yapılmadı.");
        var fingerprint=Convert.ToHexString(SHA256.HashData(memberBytes.Concat(attendanceBytes).ToArray()));
        var counts=new{Members=members.Count,Profiles=data.Profiles.Count,Entries=data.Entries.Count,Months=data.Months.Count,SnapshotRows=data.Months.Sum(m=>m.Rows.Count),Cells=data.Months.Sum(m=>m.Rows.Sum(r=>r.Cells.Count)),Changes=data.Changes.Count,Trainings=data.Trainings.Count,Corrections=data.Corrections.Count,WorkdayChanges=data.WorkdayChanges.Count};
        if(!apply)return new{Applied=false,Counts=counts,SourceFingerprint=fingerprint};
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);await RelationalAttendanceStore.Lock(db);
        var state=await db.States.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==1);
        if(state?.ImportedAt!=null){if(state.SourceFingerprint!=fingerprint)throw new InvalidDataException("Kaynak önceki aktarımdan farklı; SQL kayıtlarının üzerine yazılmadı.");return new{Applied=false,AlreadyImported=true,Counts=counts};}
        if(await db.Members.AnyAsync()||await db.Profiles.AnyAsync()||await db.Entries.AnyAsync()||await db.Months.AnyAsync()||await db.Trainings.AnyAsync()||await db.Changes.AnyAsync())throw new InvalidDataException("Hedef boş değil; ilk aktarım üzerine yazmaz.");
        db.Members.AddRange(members);await db.SaveChangesAsync();await RelationalAttendanceStore.Replace(db,data);db.ChangeTracker.Clear();
        var readMembers=await db.Members.AsNoTracking().ToListAsync();var readData=await RelationalAttendanceStore.Read(db);
        if(Canonical(members)!=Canonical(readMembers)||Canonical(data)!=Canonical(readData))throw new InvalidDataException("Kaynak/hedef alan karşılaştırması başarısız; işlem geri alındı.");
        var imported=await db.States.SingleAsync(s=>s.Id==1);imported.SourceFingerprint=fingerprint;imported.ImportedAt=DateTime.UtcNow;await db.SaveChangesAsync();await tx.CommitAsync();
        return new{Applied=true,Counts=counts,SourceFingerprint=fingerprint,AllFieldsMatch=true};
    }
}
