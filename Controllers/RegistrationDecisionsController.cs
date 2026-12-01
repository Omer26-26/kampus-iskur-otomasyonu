using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Controllers;

public class RegistrationDecisionsController(ProgramDbContext db, ProgramAccess access, ISupabaseService storage, RegistrationService registration, TimeProvider clock) : Controller
{
    private async Task<bool> Authorized() => await access.Load(HttpContext.Session) && (access.Role == "SUPER" || access.Role == "FACULTY" && access.Title is "Dekan" or "Fakülte sekreteri");
    private void Audit(string action, object id, string faculty, object detail) => db.Audits.Add(new() { At=clock.GetUtcNow().UtcDateTime, Actor=access.ActorId.ToString(), Faculty=faculty, Action=action, Record=id.ToString()!, RequestId=HttpContext.TraceIdentifier, Detail=JsonSerializer.Serialize(detail) });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectDocument(Guid applicationId, Guid documentId, string reason)
    {
        if(!await Authorized())return StatusCode(403);
        if(!ModelState.IsValid || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length>2000)return BadRequest("Belge ret gerekçesi zorunludur (en fazla 2000 karakter).");
        var app=await storage.GetApplicationByIdAsync(applicationId);
        if(app==null)return NotFound();
        if(access.Role!="SUPER" && app.Faculty!=access.Faculty)return StatusCode(403);
        using var gate=await registration.LockAsync(app.TcNo);
        var document=(await storage.GetApplicationDocumentsAsync(app.Id)).SingleOrDefault(d=>d.Id==documentId);
        if(document==null)return NotFound();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var review=await db.DocumentReviews.SingleOrDefaultAsync(r=>r.DocumentId==documentId);
        if(review!=null)return Conflict("Bu belge zaten reddedildi. Yeni yüklenen belgeyi inceleyiniz.");
        review=new(){DocumentId=documentId,ApplicationId=app.Id,Reason=reason.Trim(),ActorId=access.ActorId,At=clock.GetUtcNow().UtcDateTime};
        db.DocumentReviews.Add(review);
        // Başvuru durumu ve belge kararı aynı SQL işlemiyle kaydedilir.
        var changed=await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE Basvurular SET DurumKodu=N'EKSIK_BELGE', GuncellendiZaman={review.At} WHERE Id={app.Id}");
        if(changed!=1){db.Entry(review).State=EntityState.Detached;return Conflict("Başvuru SQL kaydı bulunamadı; belge kararı kaydedilmedi.");}
        Audit("Belge reddi",documentId,app.Faculty,new{ApplicationId=app.Id,Before="Yüklendi",After="Reddedildi",review.Reason});
        await db.SaveChangesAsync();await tx.CommitAsync();
        TempData["SuccessMessage"]="Belge reddedildi. Öğrenci gerekçeyi görerek yeniden yükleyebilir.";
        return RedirectToAction("Detail","Admin",new{id=app.Id});
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> StartWithoutDocuments(Guid memberId, DateOnly start, string reason)
    {
        if(!await Authorized())return StatusCode(403);
        if(!ModelState.IsValid || start==default || start.Year is <2000 or >2100 || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length>2000)return BadRequest("Başlangıç tarihi ve en fazla 2000 karakterlik gerekçe zorunludur.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var member=await db.LegacyMembers.SingleOrDefaultAsync(m=>m.Id==memberId);
        if(member==null)return NotFound();
        if(PilotCohortProvisioningService.IsPilotLogin(member.StudentNo))
            return Conflict("Geçici pilot kaydı standart katılım akışında başlatılamaz.");
        if(access.Role!="SUPER" && member.Faculty!=access.Faculty)return StatusCode(403);
        if(!member.IsActive)return Conflict("Yalnız aktif kazanan öğrenci başlatılabilir.");
        if(await db.EnrollmentOverrides.AnyAsync(o=>o.MemberId==memberId))return Conflict("Öğrenci zaten belge beklemeden başlatılmış.");
        var person=await db.Students.SingleOrDefaultAsync(s=>s.TcNo==member.TcNo || s.StudentNo==member.StudentNo);
        if(person!=null && (person.TcNo!=member.TcNo || person.StudentNo!=member.StudentNo || person.Faculty!=member.Faculty))return Conflict("Öğrenci kimliği ile kazanan kaydı uyuşmuyor.");
        if(person==null){person=new(){TcNo=member.TcNo,StudentNo=member.StudentNo,Name=member.FirstName+" "+member.LastName,Faculty=member.Faculty,Department=member.Department,Email=member.Email,Phone=member.Phone,RegistrationYear=start.Year};db.Students.Add(person);}
        if(await db.Participations.AnyAsync(p=>p.StudentId==person.Id))return Conflict("Öğrencinin katılımı zaten var. Mevcut katılım kaydını kullanınız.");
        person.Active=true;
        var participation=new Participation{Student=person,Start=start,Decision="Belge beklemeden başlangıç: "+reason.Trim()};db.Participations.Add(participation);
        var decision=new EnrollmentOverride{MemberId=memberId,ParticipationId=participation.Id,Start=start,Reason=reason.Trim(),ActorId=access.ActorId,At=clock.GetUtcNow().UtcDateTime};db.EnrollmentOverrides.Add(decision);
        Audit("Belge beklemeden katılım",memberId,member.Faculty,new{Before="Başlangıç bekliyor",After="Asil katılımcı",decision.Start,decision.Reason,decision.ParticipationId});
        await db.SaveChangesAsync();await tx.CommitAsync();
        TempData["SuccessMessage"]="Öğrenci belge beklemeden asil katılımcı olarak başlatıldı. Çalışma planı oluşturabilir.";
        return RedirectToAction("Index","Uyeler");
    }
}
