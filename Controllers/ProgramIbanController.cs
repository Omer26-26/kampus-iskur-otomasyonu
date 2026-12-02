using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

// The IBAN page and its HTTP actions are retired; keep the underlying rules for accounting history.
[NonController]
public sealed class ProgramIbanController(ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl="no-store, private";
        if(!await access.Load(HttpContext.Session))
        {
            context.Result=HttpMethods.IsGet(Request.Method)
                ? RedirectToAction("Index","Iskur",new{tab="login",redirect=Request.Path+Request.QueryString})
                : StatusCode(401);
            return;
        }
        if(access.Role is not ("STUDENT" or "SECRETARY")){context.Result=StatusCode(403);return;}
        if(!ModelState.IsValid){context.Result=BadRequest("İstek alanları geçersiz.");return;}
        await next();
    }

    private void Audit(string action,Guid studentId,object detail)=>db.Audits.Add(new(){At=clock.GetUtcNow().UtcDateTime,Actor=access.ActorId.ToString(),Faculty=ProgramRoles.ProgramFaculty,RequestId=HttpContext.TraceIdentifier,Action=action,Record=studentId.ToString(),Detail=JsonSerializer.Serialize(detail)});

    [HttpGet]
    public async Task<IActionResult> Index(Guid? studentId)
    {
        ViewBag.IsSecretary=access.Role=="SECRETARY";
        var scoped=access.Scope(db.Participations.Include(p=>p.Student)).Where(p=>p.Student.Faculty==ProgramRoles.ProgramFaculty);
        var today=ProgramRules.Today(clock.GetUtcNow());
        if(access.Role=="STUDENT")studentId=access.ProgramStudentId;
        if(studentId==null && access.Role=="SECRETARY")
        {
            var people=await scoped.AsNoTracking().Where(p=>p.Start<=today&&(p.End==null||p.End>=today)&&p.Student.Active)
                .Select(p=>new IbanRow(p.Student.Id,p.Student.Name,p.Student.StudentNo,p.Student.Iban,p.Student.IbanOwnerName,p.Student.IbanVerificationStatus,p.Student.IbanVerificationSource,true))
                .OrderBy(p=>p.Name).Take(500).ToListAsync();
            return View(people);
        }
        var row=await scoped.AsNoTracking().Where(p=>p.StudentId==studentId)
            .OrderByDescending(p=>p.Start)
            .Select(p=>new IbanRow(p.Student.Id,p.Student.Name,p.Student.StudentNo,p.Student.Iban,p.Student.IbanOwnerName,p.Student.IbanVerificationStatus,p.Student.IbanVerificationSource,p.Student.Active&&p.Start<=today&&(p.End==null||p.End>=today)))
            .FirstOrDefaultAsync();
        return row==null?NotFound():View(new List<IbanRow>{row});
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(string iban,string ownerName)
    {
        if(access.Role!="STUDENT"||access.ProgramStudentId==null)return StatusCode(403);
        iban=TurkishIban.Normalize(iban);ownerName=(ownerName??"").Trim();
        if(!TurkishIban.IsValid(iban)||ownerName.Length is <3 or >200)return BadRequest("IBAN kontrol basamakları veya hesap sahibi adı geçersiz.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var participation=await access.Scope(db.Participations.Include(p=>p.Student))
            .SingleOrDefaultAsync(p=>p.StudentId==access.ProgramStudentId&&p.Start<=ProgramRules.Today(clock.GetUtcNow())
                &&(p.End==null||p.End>=ProgramRules.Today(clock.GetUtcNow()))&&p.Student.Active);
        if(participation==null)return StatusCode(403);
        var student=participation.Student;
        if(SyntheticAccountCatalog.IsSyntheticStudentNo(student.StudentNo))
            return StatusCode(403,"Test hesabında gerçek IBAN beyanı değiştirilemez.");
        if(student.Iban==iban&&string.Equals(student.IbanOwnerName,ownerName,StringComparison.Ordinal))
        {
            TempData["IbanMessage"]="Hesap bilgileri değişmedi; mevcut doğrulama durumu korundu.";
            return RedirectToAction(nameof(Index));
        }
        var previous=student.Iban;
        student.Iban=iban;student.IbanOwnerName=ownerName;student.IbanVerificationStatus="Unverified";
        student.IbanVerificationSource="";student.IbanVerifiedAt=null;student.IbanVerifiedBy=null;
        db.IbanChanges.Add(new(){StudentId=student.Id,PreviousIban=previous,CurrentIban=iban,OwnerName=ownerName,Status="Unverified",Reason="Öğrenci IBAN beyanını değiştirdi",ActorId=access.ActorId,At=clock.GetUtcNow()});
        Audit("IBAN beyanı",student.Id,new{Previous=previous,Current=iban,OwnerName=ownerName,Status="Unverified"});
        await db.SaveChangesAsync();await tx.CommitAsync();
        TempData["IbanMessage"]="IBAN kaydedildi. Hesap sahipliği ve hesap türü yetkili tarafından doğrulanana kadar ödeme hazır sayılmaz.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify(Guid studentId,string source,string reason,bool ownerMatches,bool nonVirtual)
    {
        if(access.Role!="SECRETARY")return StatusCode(403);
        source=(source??"").Trim();reason=(reason??"").Trim();
        if(source.Length is <3 or >300||reason.Length is <10 or >500)return BadRequest("Doğrulama kaynağı ve gerekçe zorunludur.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var student=await db.Students.SingleOrDefaultAsync(s=>s.Id==studentId&&s.Faculty==ProgramRoles.ProgramFaculty);
        if(student==null)return NotFound();
        if(SyntheticAccountCatalog.IsSyntheticStudentNo(student.StudentNo))
            return StatusCode(403,"Sentetik pilot hesabı için hesap sahipliği doğrulanamaz.");
        if(string.IsNullOrWhiteSpace(student.IbanOwnerName))return Conflict("Öğrencinin hesap sahibi beyanı olmadan doğrulama yapılamaz.");
        if(!TurkishIban.IsValid(student.Iban))return Conflict("IBAN biçimi veya kontrol basamakları geçersiz; öğrenci yeni hesap bilgisi girmelidir.");
        var previous=student.IbanVerificationStatus;
        var status=ownerMatches&&nonVirtual?"Verified":"Rejected";
        student.IbanVerificationStatus=status;student.IbanVerificationSource=source;
        student.IbanVerifiedAt=status=="Verified"?clock.GetUtcNow():null;
        student.IbanVerifiedBy=status=="Verified"?access.ActorId:null;
        db.IbanChanges.Add(new(){StudentId=student.Id,PreviousIban=student.Iban,CurrentIban=student.Iban,OwnerName=student.IbanOwnerName,Status=status,Source=source,Reason=reason,ActorId=access.ActorId,At=clock.GetUtcNow()});
        Audit("IBAN doğrulama",student.Id,new{Previous=previous,Current=status,Source=source,OwnerMatches=ownerMatches,NonVirtual=nonVirtual,Reason=reason});
        await db.SaveChangesAsync();await tx.CommitAsync();
        TempData["IbanMessage"]=status=="Verified"?"IBAN hesap sahipliği ve hesap türü doğrulandı.":"IBAN reddedildi; öğrenci yeni hesap bilgisi girmeli.";
        return RedirectToAction(nameof(Index),new{studentId});
    }
}

public sealed record IbanRow(Guid StudentId,string Name,string StudentNo,string Iban,string OwnerName,string Status,string Source,bool CanEdit);
