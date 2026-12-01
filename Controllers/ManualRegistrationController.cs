using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Controllers;

public class ManualRegistrationController(ProgramDbContext db, ProgramAccess access, RegistrationModeService mode, TimeProvider clock) : Controller
{
    private async Task<bool> Authorized() => await access.Load(HttpContext.Session) &&
        (access.Role == "SUPER" || access.Role == "FACULTY" && access.Title is "Dekan" or "Fakülte sekreteri");

    private void Audit(string action, string record, string faculty, object detail) => db.Audits.Add(new()
    {
        At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(), Faculty = faculty,
        Action = action, Record = record, RequestId = HttpContext.TraceIdentifier, Detail = JsonSerializer.Serialize(detail)
    });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetMode(string period, string documentMode)
    {
        if (!await access.Load(HttpContext.Session) || access.Role != "SUPER") return StatusCode(403);
        var current = await mode.CurrentAsync();
        if (!ModelState.IsValid || period != current.Period || documentMode is not ("Manual" or "Digital")) return BadRequest("Dönem veya kontrol yöntemi geçersiz. Sayfayı yenileyiniz.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var setting = await db.RegistrationPeriods.SingleOrDefaultAsync(p => p.Period == period);
        if (setting == null) { setting = new() { Period = period }; db.RegistrationPeriods.Add(setting); }
        setting.Manual = documentMode == "Manual";
        Audit("Belge kontrol yöntemi", period, "", new { Before = current.Manual, After = setting.Manual });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["SuccessMessage"] = $"{period} dönemi belge kontrolü {(setting.Manual ? "manuel" : "dijital")} olarak kaydedildi.";
        return RedirectToAction("Index", "Ayarlar");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(Guid[] memberIds, string period)
    {
        if (!await Authorized()) return StatusCode(403);
        var current = await mode.CurrentAsync();
        if (!current.Manual || period != current.Period) return Conflict("Dönem veya kontrol yöntemi değişti. Sayfayı yenileyiniz.");
        var ids = (memberIds ?? []).Distinct().ToArray();
        if (!ModelState.IsValid || ids.Length is < 1 or > 500) return BadRequest("1–500 öğrenci seçiniz.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var members = await db.LegacyMembers.Where(m => ids.Contains(m.Id)).ToListAsync();
        if (members.Count != ids.Length || members.Any(m => access.Role != "SUPER" && m.Faculty != access.Faculty)) return StatusCode(403);
        if (members.Any(m => !m.IsActive)) return Conflict("Kapatılmış kayıtlar onaylanamaz. Sayfayı yenileyiniz.");
        var existing = await db.ManualRegistrationReviews.Where(r => ids.Contains(r.MemberId) && r.Period == period).Select(r => r.MemberId).ToListAsync();
        foreach (var member in members.Where(m => !existing.Contains(m.Id)))
        {
            db.ManualRegistrationReviews.Add(new() { MemberId = member.Id, Period = period, ActorId = access.ActorId, At = clock.GetUtcNow().UtcDateTime });
            Audit("Manuel belge kontrolü tamamlandı", member.Id.ToString(), member.Faculty, new { Period = period });
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["SuccessMessage"] = $"{members.Count - existing.Count} öğrencinin manuel kontrolü tamamlandı. Katılım başlangıcı ayrıca onaylanır.";
        return RedirectToAction("Index", "Uyeler");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(Guid memberId, string period, DateOnly start)
    {
        if (!await Authorized()) return StatusCode(403);
        var current = await mode.CurrentAsync();
        if (!current.Manual || current.Period != period) return Conflict("Dönem veya kontrol yöntemi değişti. Sayfayı yenileyiniz.");
        if (!ModelState.IsValid || start == default || start.Year is < 2000 or > 2100) return BadRequest("Geçerli başlangıç tarihi giriniz.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var member = await db.LegacyMembers.SingleOrDefaultAsync(m => m.Id == memberId);
        if (member == null) return NotFound();
        if (PilotCohortProvisioningService.IsPilotLogin(member.StudentNo))
            return Conflict("Geçici pilot kaydı standart katılım akışında başlatılamaz.");
        if (access.Role != "SUPER" && member.Faculty != access.Faculty) return StatusCode(403);
        if (!member.IsActive || !await db.ManualRegistrationReviews.AnyAsync(r => r.MemberId == memberId && r.Period == period)) return Conflict("Önce aktif kaydın manuel kontrolünü tamamlayınız.");
        var person = await db.Students.SingleOrDefaultAsync(s => s.TcNo == member.TcNo || s.StudentNo == member.StudentNo);
        if (person != null && (person.TcNo != member.TcNo || person.StudentNo != member.StudentNo || person.Faculty != member.Faculty)) return Conflict("Öğrenci bilgileri kazanan kaydıyla uyuşmuyor.");
        if (person == null)
        {
            person = new() { TcNo = member.TcNo, StudentNo = member.StudentNo, Name = member.FirstName + " " + member.LastName, Faculty = member.Faculty, Department = member.Department, Email = member.Email, Phone = member.Phone, RegistrationYear = start.Year };
            db.Students.Add(person);
        }
        if (await db.Participations.AnyAsync(p => p.StudentId == person.Id)) return Conflict("Katılım kaydı zaten var. Mevcut katılım kaydını kullanınız.");
        person.Active = true;
        db.Participations.Add(new() { Student = person, Start = start, Decision = $"{period} manuel belge kontrolü sonrası yetkili başlangıç onayı." });
        Audit("Manuel kontrol sonrası katılım", memberId.ToString(), member.Faculty, new { Period = period, Start = start });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["SuccessMessage"] = "Katılım başlangıcı onaylandı. Çalışma işlemleri açıldı.";
        return RedirectToAction("Index", "Uyeler");
    }
}
