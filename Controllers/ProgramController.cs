using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Controllers;

// Her okuma ve yazma aynı kayıt kapsamı sorgusunu kullanır. Model binding entity kabul etmez.
public class ProgramController(ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access, TimeProvider clock) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if(context.ActionDescriptor.RouteValues.TryGetValue("action",out var legacyAction)&&legacyAction==nameof(StaticScan)){
            context.Result=StatusCode(410,"Sabit QR ile yoklama kapatıldı. Yetkilinin ekranındaki 30 saniyede yenilenen dinamik QR kodunu okutunuz.");return;
        }
        if (!await access.Load(HttpContext.Session)) { context.Result = HttpMethods.IsGet(Request.Method) ? RedirectToAction("Index","Iskur",new { tab="login",redirect=Request.Path+Request.QueryString }) : StatusCode(401); return; }
        if(!ModelState.IsValid){ context.Result=BadRequest("İstek alanlarının biçimi geçersiz.");return; }
        await next();
    }
    private IQueryable<Participation> Scoped => access.Scope(db.Participations.Include(p => p.Student));
    private void Audit(string action, object record, string detail = "", string? faculty = null) => db.Audits.Add(new() { At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(), Faculty = faculty ?? (access.Role == "SUPER" ? null : access.Faculty), RequestId = HttpContext.TraceIdentifier, Action = action, Record = record.ToString() ?? "", Detail = detail });
    private async Task<ProgramPolicy> Policy() => await db.Policies.SingleOrDefaultAsync(p => p.Id == 1) ?? new();
    private IActionResult Done(string message)
    {
        TempData["ProgramMessage"] = message;
        // Fetch must not consume the flash message by following a redirect before navigation.
        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest") return Json(new { saved = true });
        return RedirectToAction(nameof(Index));
    }
    private IActionResult CalendarDone(DateOnly date, string message)
    {
        TempData["ProgramMessage"] = message;
        return RedirectToAction(nameof(Index), new { view = "calendar", year = date.Year, month = date.Month, day = date.ToString("yyyy-MM-dd") });
    }
    private static bool Text(string? value, int max = 2000) => !string.IsNullOrWhiteSpace(value) && value.Length <= max;
    private async Task<ProgramDepartment> DepartmentFor(string faculty,string name)
    {
        var value=db.Departments.Local.FirstOrDefault(d=>d.Faculty==faculty&&d.Name==name)??await db.Departments.SingleOrDefaultAsync(d=>d.Faculty==faculty&&d.Name==name);
        if(value==null){value=new(){Faculty=faculty,Name=name};db.Departments.Add(value);}return value;
    }
    private async Task<ProgramWorkUnit> UnitFor(string faculty,string name)
    {
        var value=db.Units.Local.FirstOrDefault(d=>d.Faculty==faculty&&d.Name==name)??await db.Units.SingleOrDefaultAsync(d=>d.Faculty==faculty&&d.Name==name);
        if(value==null){value=new(){Faculty=faculty,Name=name};db.Units.Add(value);}return value;
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Catalog(string kind,string faculty,string name,bool active)
    {
        if(!access.Manager||(access.Role!="SUPER"&&faculty!=access.Faculty)||!Text(faculty,200)||!FacultyConstants.Faculties.Contains(faculty)||!Text(name,150))return StatusCode(403);
        if(kind=="department"){var item=await DepartmentFor(faculty,name);item.Active=active;}
        else if(kind=="unit"){var item=await UnitFor(faculty,name);item.Active=active;}
        else return BadRequest();
        Audit("Bölüm/birim yönetimi",kind,$"{name}; Aktif={active}");await db.SaveChangesAsync();return Done("Bölüm/birim kaydı güncellendi. Geçmiş atamalar korundu.");
    }
    [HttpPost, ValidateAntiForgeryToken,RequestSizeLimit(11*1024*1024)]
    public async Task<IActionResult> AttachLeaveDocument(Guid id,IFormFile document,[FromServices] IWebHostEnvironment env)
    {
        if(access.Role!="STUDENT"||document==null)return StatusCode(403);
        var scoped=db.Leaves.Where(l=>l.Id==id&&Scoped.Select(p=>p.Id).Contains(l.ParticipationId));
        if(!await scoped.AnyAsync())return StatusCode(403);
        var error=RegistrationService.ValidateFile(document);if(error!=null)return BadRequest(error);
        var folder=Path.Combine(env.ContentRootPath,"App_Data","leave-documents");Directory.CreateDirectory(folder);
        var file=Guid.NewGuid().ToString("N")+Path.GetExtension(document.FileName).ToLowerInvariant();
        var path=Path.Combine(folder,file);var committed=false;var created=false;
        await using var tx=await db.Database.BeginTransactionAsync();
        try
        {
            // One atomic conditional update reserves the slot even for concurrent requests.
            var changed=await scoped.Where(l=>l.State=="Bekliyor"&&l.DocumentPath==null)
                .ExecuteUpdateAsync(update=>update.SetProperty(l=>l.DocumentPath,file).SetProperty(l=>l.DocumentName,Path.GetFileName(document.FileName)));
            if(changed==0)return Conflict("Yalnızca bekleyen talebe bir belge eklenebilir.");
            await using(var stream=new FileStream(path,FileMode.CreateNew)){created=true;await document.CopyToAsync(stream);}
            Audit("İzin belgesi ekleme",id);await db.SaveChangesAsync();await tx.CommitAsync();committed=true;
            return Done("Belge özel depoya kaydedildi.");
        }
        finally { if(!committed&&created)System.IO.File.Delete(path); }
    }
    [HttpGet]
    public async Task<IActionResult> LeaveDocument(Guid id,[FromServices] IWebHostEnvironment env)
    {
        if(access.Role!="STUDENT"&&!access.Manager)return StatusCode(403);
        var leave=await db.Leaves.SingleOrDefaultAsync(l=>l.Id==id&&Scoped.Select(p=>p.Id).Contains(l.ParticipationId));
        if(leave?.DocumentPath==null||Path.GetFileName(leave.DocumentPath)!=leave.DocumentPath)return NotFound();
        var path=Path.Combine(env.ContentRootPath,"App_Data","leave-documents",leave.DocumentPath);if(!System.IO.File.Exists(path))return NotFound();
        Audit("İzin belgesi indirme",id);await db.SaveChangesAsync();return PhysicalFile(path,"application/octet-stream",leave.DocumentName??"belge");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveStaff(string username,string fullName,string role,string faculty,string? department,string? password,bool active=true)
    {
        if(access.Role!="SUPER") return StatusCode(403);
        var title=role switch{"DEAN"=>"Dekan","SECRETARY"=>"Fakülte sekreteri",_=>""};
        if(title!="")role="FACULTY";
        if(role is not ("SUPER" or "FACULTY" or "HEAD" or "ADVISOR") || !Text(username,150) || !Text(fullName,200) || !FacultyConstants.Faculties.Contains(faculty) || role is "HEAD" or "ADVISOR" && !Text(department,150)) return BadRequest();
        var normalizedUsername=AccountConventions.NormalizeStaffUsername(username);if(normalizedUsername==null)return BadRequest("Kullanıcı adı isim_soyisim@selcuk.edu.tr biçiminde olmalıdır.");username=normalizedUsername;
        var staff=await accounts.Staff.SingleOrDefaultAsync(s=>s.Username==username);
        if(staff?.Id==access.ActorId && (!active || role!="SUPER")) return BadRequest("Kendi yönetici erişiminizi kapatamazsınız.");
        if(staff==null&&!AccountConventions.ValidStaffPassword(password))return BadRequest("Yeni personel parolası tam 6 küçük harften oluşmalıdır.");
        if(!string.IsNullOrEmpty(password)&&!AccountConventions.ValidStaffPassword(password))return BadRequest("Personel parolası tam 6 küçük harften oluşmalıdır.");
        if(staff==null){staff=new(){Id=Guid.NewGuid(),Username=username};accounts.Staff.Add(staff);}
        if(!string.IsNullOrEmpty(password)){var salt=RandomNumberGenerator.GetBytes(16);staff.PasswordSalt=Convert.ToBase64String(salt);staff.PasswordHash=Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password,salt,100_000,HashAlgorithmName.SHA256,32));}
        staff.FullName=fullName;staff.Role=role;staff.Title=title!=""?title:role=="FACULTY"?staff.Title:"";staff.Faculty=faculty;staff.Department=department??"";staff.IsActive=active;
        await accounts.SaveChangesAsync();Audit("Personel yetkisi güncelleme",staff.Id,JsonSerializer.Serialize(new{staff.Username,staff.Role,staff.Title,staff.Faculty,staff.IsActive}));await db.SaveChangesAsync();return Done("Personel yetkileri güncellendi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportLegacy([FromServices] ProgramLegacyBridge bridge)
    {
        if(!access.Manager)return StatusCode(403);
        var result=await bridge.ImportAsync(access.Role=="SUPER"?null:access.Faculty);
        Audit("SQL arşivinden profil aktarımı","LegacyMember",$"{result.Profiles} profil; {result.Periods} dönem; {result.AwaitingStart} başlangıç bekliyor.");await db.SaveChangesAsync();
        return Done($"{result.Profiles} profil ve {result.Periods} kayıtlı katılım dönemi eklendi. {result.AwaitingStart} öğrenci başlangıç tarihi bekliyor. Geçmiş puantaj SQL arşivinden görüntülenir.");
    }
    [HttpGet]
    public async Task<IActionResult> Index(int? year, int? month, Guid? student, string? department, Guid? advisor, bool? active, bool? completed,DateOnly? programStart,DateOnly? programEnd,DateOnly? workDate,string? leaveState)
    {
        var today = ProgramRules.Today(clock.GetUtcNow()); var y = year ?? today.Year; var m = month ?? today.Month;
        if (y is < 2000 or > 2100 || m is < 1 or > 12) return BadRequest();
        var requestedView = ProgramWorkspace.Normalize(Request.Query["view"].ToString());
        if (!ProgramWorkspace.Allows(access.Role, requestedView)) return StatusCode(403);
        ViewBag.Staff=await accounts.Staff.Where(s=>s.IsActive&&(access.Role=="SUPER"||s.Faculty==access.Faculty)&&(access.Role!="HEAD"||s.Department==access.Department)&&(access.Role!="ADVISOR"&&access.Role!="STUDENT"||s.Id==access.ActorId)).Select(s=>new StaffOption(s.Id,s.FullName,s.Role,s.Department,s.Faculty)).ToListAsync();
        var q = Scoped;
        ViewBag.FilterDepartments=await Scoped.Select(p=>p.Student.Department).Distinct().OrderBy(d=>d).ToListAsync();
        ViewBag.FilterStudents=await Scoped.Select(p=>new StudentFilterOption(p.StudentId,p.Student.Name,p.Student.StudentNo)).Distinct().ToListAsync();
        if (student != null) q = q.Where(p => p.StudentId == student);
        if (!string.IsNullOrWhiteSpace(department)) { var selectedDepartment=department.Trim(); q = q.Where(p => p.Student.Department == selectedDepartment); }
        if (advisor != null) q = q.Where(p => p.AdvisorId == advisor);
        if (active != null) q = q.Where(p => p.Student.Active == active);
        if(completed!=null)q=q.Where(p=>db.Tasks.Any(t=>t.ParticipationId==p.Id&&t.Completed==completed));
        if(programStart!=null)q=q.Where(p=>p.Start>=programStart);
        if(programEnd!=null)q=q.Where(p=>p.End!=null&&p.End<=programEnd);
        if(workDate!=null)q=q.Where(p=>db.Days.Any(d=>d.Plan.ParticipationId==p.Id&&d.Date==workDate));
        if(!string.IsNullOrWhiteSpace(leaveState))q=q.Where(p=>db.Leaves.Any(l=>l.ParticipationId==p.Id&&l.State==leaveState));
        var people = await q.AsNoTracking().ToListAsync(); var ids = people.Select(p => p.Id).ToList();
        var studentIds = people.Select(p => p.StudentId).Distinct().ToList();
        var plans = await db.Plans.Include(p => p.Days).Include(p=>p.Exclusions).Where(p => ids.Contains(p.ParticipationId) && p.Year == y && p.Month == m).AsNoTracking().ToListAsync();
        var monthStart = new DateOnly(y, m, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var adjacentDays = await db.Days.Where(d => ids.Contains(d.Plan.ParticipationId) && (d.Date >= monthStart.AddDays(-7) && d.Date < monthStart || d.Date > monthEnd && d.Date <= monthEnd.AddDays(7)))
            .Select(d => new AdjacentWorkDay(d.Plan.ParticipationId, d.Date)).AsNoTracking().ToListAsync();
        var academicEvents = await db.AcademicEvents.Where(e => ids.Contains(e.ParticipationId) && e.Date.Year == y && e.Date.Month == m).AsNoTracking().OrderBy(e => e.Date).ThenBy(e => e.StartTime).ToListAsync();
        var tasks = db.Tasks.Include(t => t.Evaluations).Where(t => ids.Contains(t.ParticipationId));
        if (completed != null) tasks = tasks.Where(t => t.Completed == completed);
        var assignedUnitIds = people.Where(p => p.UnitId != null).Select(p => p.UnitId!.Value).ToList();
        var units = await db.Units.Where(u => access.Role == "SUPER" || access.Manager && u.Faculty == access.Faculty || !access.Manager && assignedUnitIds.Contains(u.Id)).AsNoTracking().OrderBy(u => u.Name).ToListAsync();
        var qrScope=access.Role=="SUPER"?"ALL":access.Faculty;
        var qrSchedules=access.Manager?await db.QrSchedules.AsNoTracking().Where(s=>s.Scope==qrScope||s.Scope=="ALL").ToListAsync():[];
        var result = new ProgramDashboard { QrToday=today, EffectiveQrSchedule=QrScheduleRules.Resolve(qrSchedules,qrScope,today), DefaultQrSchedule=QrScheduleRules.Resolve(qrSchedules.Where(s=>s.DayKey=="default"),qrScope,today), QrDayOverrides=qrSchedules.Where(s=>s.Scope==qrScope&&s.DayKey!="default").OrderBy(s=>s.DayKey).ToList(), WorkUnits = units, SelectedView=ProgramWorkspace.Normalize(Request.Query["view"].ToString()), Role = access.Role, StaffTitle = access.Title, Year = y, Month = m, Students = people, Plans = plans, AcademicEvents = academicEvents,
            WeeklyClasses = await db.WeeklyClasses.AsNoTracking().Where(c => studentIds.Contains(c.StudentId)).ToListAsync(),
            AdjacentWorkDays = adjacentDays,
            Campuses = await db.Campuses.AsNoTracking().Where(c => db.FacultyCampuses.Any(f => f.CampusId == c.Id && (access.Role == "SUPER" || f.Faculty == access.Faculty))).OrderBy(c => c.Name).ToListAsync(),
            FacultyCampuses = await db.FacultyCampuses.AsNoTracking().Where(f => access.Role == "SUPER" || f.Faculty == access.Faculty).OrderBy(f => f.Faculty).ToListAsync(),
            AttendanceAudits = access.Manager ? await db.Audits.AsNoTracking().Where(a => (access.Role == "SUPER" || a.Faculty == access.Faculty) && (a.Action.StartsWith("QR ") || a.Action.StartsWith("Devam ") || a.Action.StartsWith("Yerleşke "))).OrderByDescending(a => a.Id).Take(100).ToListAsync() : [],
            Assignments=await db.Assignments.Where(a=>ids.Contains(a.ParticipationId)).AsNoTracking().ToListAsync(),
            AccountProfile=access.Role=="STUDENT"?await db.Students.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==access.ProgramStudentId):null,
            AwaitingParticipation=access.Manager?await db.Students.AsNoTracking().Where(s=>(access.Role=="SUPER"||s.Faculty==access.Faculty)&&!db.Participations.Any(p=>p.StudentId==s.Id)).ToListAsync():[],
            Leaves = await db.Leaves.Where(l => ids.Contains(l.ParticipationId)).AsNoTracking().ToListAsync(),
            Tasks = await tasks.AsNoTracking().ToListAsync(), Notices = await db.Notices.Where(n => ids.Contains(n.ParticipationId)).AsNoTracking().ToListAsync(),
            Attendance = await db.Attendance.Include(a => a.PlannedDay).ThenInclude(d => d.Plan).Where(a => ids.Contains(a.PlannedDay.Plan.ParticipationId)).AsNoTracking().ToListAsync(),
            Holidays = await db.Holidays.Where(h => h.Date.Year == y).AsNoTracking().ToListAsync(), Policy = await Policy() };
        Audit("Kayıt görüntüleme", "Program", $"{y}-{m:00}; {people.Count} katılım"); await db.SaveChangesAsync();
        var visibleAdvisorIds=people.Where(p=>p.AdvisorId!=null).Select(p=>p.AdvisorId!.Value)
            .Concat(result.Assignments.Select(a=>a.AdvisorId))
            .Concat(plans.Where(p=>p.ApprovedBy!=null).Select(p=>p.ApprovedBy!.Value))
            .Concat(result.Leaves.Where(l=>l.ReviewedBy!=null).Select(l=>l.ReviewedBy!.Value)).Distinct().ToList();
        var staffOptions=(List<StaffOption>)ViewBag.Staff;
        ViewBag.ActiveAdvisorIds=staffOptions.Where(s=>s.Role=="ADVISOR").Select(s=>s.Id).ToHashSet();
        staffOptions.AddRange(await accounts.Staff.Where(s=>visibleAdvisorIds.Contains(s.Id)&&!staffOptions.Select(o=>o.Id).Contains(s.Id)).Select(s=>new StaffOption(s.Id,s.FullName,s.Role,s.Department,s.Faculty)).ToListAsync());
        return View(result);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> StartParticipation(Guid studentId,DateOnly start,bool isReserve=false)
    {
        if(!access.Manager||start==default)return StatusCode(403);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var person=await db.Students.SingleOrDefaultAsync(s=>s.Id==studentId&&(access.Role=="SUPER"||s.Faculty==access.Faculty));
        if(person==null)return NotFound();
        if(await db.Participations.AnyAsync(p=>p.StudentId==studentId))return Conflict("Bu öğrenci için katılım zaten var. Yeni dönem işlemini kullanınız.");
        db.Participations.Add(new(){Student=person,Start=start,IsReserve=isReserve,Decision="Yetkili tarafından başlangıç tarihi doğrulanarak açıldı."});
        Audit("İlk katılım",studentId,start.ToString("yyyy-MM-dd"));await db.SaveChangesAsync();await tx.CommitAsync();return Done("Hesaba bağlı ilk katılım açıldı.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(string tcNo, string studentNo, string name, string faculty, string department, string email, string phone, string iban, DateOnly start, bool isReserve=false)
    {
        if (!access.Manager || access.Role != "SUPER" && faculty != access.Faculty) return StatusCode(403);
        var person = new ProgramStudent { TcNo = tcNo, StudentNo = studentNo, Name = name, Faculty = faculty, Department = department, Email = email?.Trim().ToLowerInvariant() ?? "", Phone = phone, Iban = iban?.Replace(" ", "").ToUpperInvariant() ?? "", RegistrationYear = start.Year };
        var validation = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(person, new(person), validation, true) || !System.Text.RegularExpressions.Regex.IsMatch(tcNo ?? "", @"^[1-9][0-9]{10}$") || start == default) return BadRequest("Profil alanları geçersiz.");
        var existing = await db.Students.SingleOrDefaultAsync(p => p.TcNo == tcNo);
        if (existing != null) return BadRequest("Öğrenci zaten kayıtlı. Yeni katılım dönemi kullanınız.");
        if (await db.Students.AnyAsync(p => p.StudentNo == studentNo || p.Email == person.Email)) return Conflict("Mükerrer numara/e-posta.");
        person.AcademicDepartment=await DepartmentFor(faculty,department);
        if(!person.AcademicDepartment.Active)return BadRequest("Bölüm pasif.");
        db.Students.Add(person); db.Participations.Add(new() { Student = person, Start = start, IsReserve = isReserve }); Audit("Öğrenci kaydı", person.Id);
        try { await db.SaveChangesAsync(); } catch (DbUpdateException) { return Conflict("Kayıt veri bütünlüğü kuralına uymuyor."); }
        return Done("Öğrenci ve ilk katılım dönemi kaydedildi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> NewPeriod(Guid id, DateOnly start, bool isReserve=false)
    {
        if (!access.Manager || start == default) return StatusCode(403);
        var p = await Scoped.SingleOrDefaultAsync(p => p.Id == id); if (p == null) return StatusCode(403);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (await db.Participations.AnyAsync(x => x.StudentId == p.StudentId && (x.End == null || x.End >= start))) return BadRequest("Önce önceki katılımı bitiriniz; dönemler çakışamaz.");
        db.Participations.Add(new() { StudentId = p.StudentId, Start = start, IsReserve = isReserve }); p.Student.Active = true; Audit("Yeni katılım", p.StudentId);
        await db.SaveChangesAsync(); await tx.CommitAsync(); return Done("Önceki kayıtlar korunarak yeni dönem açıldı.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(Guid id, string email, string phone)
    {
        if (access.Role != "STUDENT" && !access.Manager) return StatusCode(403);
        var p = await Scoped.SingleOrDefaultAsync(p => p.Id == id); if (p == null) return StatusCode(403);
        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email) || !Text(email,150) || !new System.ComponentModel.DataAnnotations.PhoneAttribute().IsValid(phone) || !Text(phone,30)) return BadRequest();
        p.Student.Email = email.Trim().ToLowerInvariant(); p.Student.Phone = phone; Audit("İletişim değişikliği", p.StudentId);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var linked=await db.AccountLinks.AsNoTracking().SingleOrDefaultAsync(l=>l.ProgramStudentId==p.StudentId);
        if(linked!=null&&db.Database.IsSqlServer()){
            if(await accounts.Students.AnyAsync(s=>s.Id!=linked.AccountId&&s.StudentEmail==p.Student.Email))return Conflict("E-posta başka bir hesaba ait.");
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE Students SET StudentEmail={p.Student.Email},Phone={phone} WHERE Id={linked.AccountId}; UPDATE LegacyMember SET Email={p.Student.Email},Phone={phone} WHERE Id={linked.MemberId};");
        }
        try { await db.SaveChangesAsync();await tx.CommitAsync(); } catch (DbUpdateException) { return Conflict(); }
        return Done("İletişim bilgileri güncellendi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignUnit(Guid id, Guid unitId)
    {
        if (!access.Manager) return StatusCode(403);
        var period = await Scoped.SingleOrDefaultAsync(p => p.Id == id);
        if (period == null) return StatusCode(403);
        if (period.End != null || !period.Student.Active) return BadRequest("Yalnızca aktif öğrencinin açık katılım dönemi için birim ataması yapılabilir.");
        var workUnit = await db.Units.SingleOrDefaultAsync(u => u.Id == unitId && u.Faculty == period.Student.Faculty && u.Active);
        if (workUnit == null) return BadRequest("Seçilen çalışma birimi öğrencinin fakültesinde aktif değil.");
        if (period.UnitId != workUnit.Id)
        {
            var previousUnit = period.Unit;
            period.UnitId = workUnit.Id;
            period.Unit = workUnit.Name;
            Audit("Çalışma birimi ataması", period.Id, $"{previousUnit} → {workUnit.Name}", period.Student.Faculty);
            await db.SaveChangesAsync();
        }
        TempData["ProgramMessage"] = $"{period.Student.Name} öğrencisinin çalışma birimi {workUnit.Name} olarak kaydedildi.";
        return RedirectToAction(nameof(Index), new { view = "unit-assignment", student = period.StudentId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(Guid id, string? unit, Guid? advisor)
    {
        var p = await Scoped.SingleOrDefaultAsync(p => p.Id == id); if (p == null) return StatusCode(403);
        if (unit != null) { if (!access.Manager || !Text(unit,200)) return StatusCode(403); var workUnit=await UnitFor(p.Student.Faculty,unit.Trim());if(!workUnit.Active)return BadRequest("Çalışma birimi pasif.");p.WorkUnit=workUnit;p.Unit = unit.Trim(); }
        if (advisor != null)
        {
            if (access.Role != "HEAD") return StatusCode(403);
            if (!await accounts.Staff.AnyAsync(s => s.Id == advisor && s.Role == "ADVISOR" && s.IsActive && s.Faculty == p.Student.Faculty && s.Department == p.Student.Department)) return BadRequest("Danışman aynı bölümde aktif olmalıdır.");
            var previous = await db.Assignments.Where(a => a.ParticipationId == id && a.Until == null).ToListAsync();
            foreach (var a in previous) a.Until = clock.GetUtcNow().UtcDateTime;
            p.AdvisorId = advisor; db.Assignments.Add(new() { ParticipationId = id, AdvisorId = advisor.Value });
        }
        Audit("Atama değişikliği", id); await db.SaveChangesAsync(); return Done("Atama geçmişi korunarak güncellendi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EndPeriod(Guid id, DateOnly end, string decision)
    {
        if (!access.Manager || !Text(decision)) return StatusCode(403);
        var p = await Scoped.SingleOrDefaultAsync(p => p.Id == id); if (p == null) return StatusCode(403);
        if (end < p.Start || p.End != null) return BadRequest("Dönem kapanmış veya tarih geçersiz.");
        if (await db.Attendance.AnyAsync(a => a.PlannedDay.Plan.ParticipationId == id && a.PlannedDay.Date > end)) return BadRequest("Bitiş tarihinden sonra gerçekleşmiş devam kaydı var.");
        p.End = end; p.Decision = decision; p.Student.Active = false; Audit("Yetkili dönem bitirme kararı", id, decision);
        await db.SaveChangesAsync(); return Done("Yetkili kararı kaydedildi; geçmiş silinmedi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAcademicEvent(Guid participationId, Guid? eventId, DateOnly date, string kind, string title, TimeOnly startTime, TimeOnly endTime)
    {
        if (access.Role != "STUDENT") return StatusCode(403);
        var participation = await Scoped.SingleOrDefaultAsync(p => p.Id == participationId);
        if (participation == null || !participation.Student.Active) return StatusCode(403);
        title = title?.Trim() ?? "";
        if (kind is not ("Class" or "Exam") || !Text(title, 150) || startTime >= endTime || date.Year is < 2000 or > 2100
            || date < participation.Start || participation.End is { } end && date > end)
            return BadRequest("Ders/sınav adı, katılım dönemi ve sıralı saatleri kontrol ediniz.");
        var item = eventId == null ? null : await db.AcademicEvents.SingleOrDefaultAsync(e => e.Id == eventId && e.ParticipationId == participationId);
        if (eventId != null && (item == null || item.Source != "Declared")) return StatusCode(403);
        if (await db.AcademicEvents.AnyAsync(e => e.ParticipationId == participationId && e.Date == date && e.Kind == kind && e.Title == title && e.StartTime == startTime && e.Id != eventId))
            return Conflict("Bu ders veya sınav aynı saatte zaten kayıtlı.");
        if (item == null) { item = new AcademicEvent { ParticipationId = participationId }; db.AcademicEvents.Add(item); }
        item.Date = date; item.Kind = kind; item.Title = title; item.StartTime = startTime; item.EndTime = endTime;
        Audit("Akademik etkinlik kaydı", item.Id, JsonSerializer.Serialize(new { item.ParticipationId, item.Date, item.Kind, item.Title, item.StartTime, item.EndTime }));
        await db.SaveChangesAsync();
        return CalendarDone(date, "Ders veya sınav takvime kaydedildi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAcademicEvent(Guid id)
    {
        if (access.Role != "STUDENT") return StatusCode(403);
        var item = await db.AcademicEvents.SingleOrDefaultAsync(e => e.Id == id && Scoped.Select(p => p.Id).Contains(e.ParticipationId));
        if (item == null || item.Source != "Declared") return StatusCode(403);
        var date = item.Date;
        Audit("Akademik etkinlik silindi", item.Id, JsonSerializer.Serialize(new { item.ParticipationId, item.Date, item.Kind, item.Title }));
        db.AcademicEvents.Remove(item);
        await db.SaveChangesAsync();
        return CalendarDone(date, "Ders veya sınav kaydı silindi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveWeeklyClasses(Guid studentId, int[]? morningDays, int[]? afternoonDays)
    {
        if (access.Role != "STUDENT" || access.ProgramStudentId != studentId) return StatusCode(403);
        morningDays ??= []; afternoonDays ??= [];
        if (morningDays.Concat(afternoonDays).Any(day => day is < 1 or > 5)
            || morningDays.Distinct().Count() != morningDays.Length || afternoonDays.Distinct().Count() != afternoonDays.Length)
            return BadRequest("Ders günlerini kontrol ediniz.");
        var student = await db.Students.SingleOrDefaultAsync(s => s.Id == studentId && s.Active);
        if (student == null) return StatusCode(403);
        var proposed = Enumerable.Range(1, 5).Select(day => new WeeklyClassDay
        {
            StudentId = studentId, Weekday = day, MorningClass = morningDays.Contains(day), AfternoonClass = afternoonDays.Contains(day)
        }).ToDictionary(day => day.Weekday);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var approvedFuture = await db.Days.Where(d => d.Plan.Participation.StudentId == studentId && d.Plan.State == "Onaylandı" && d.Date >= ProgramRules.Today(clock.GetUtcNow()))
            .Select(d => new { d.Date, d.Slot }).ToListAsync();
        if (approvedFuture.Any(d => ProgramRules.ValidateClassSlot(new PlanSelection(d.Date, d.Slot, false), proposed) != null))
            return Conflict("Onaylı çalışma planıyla çakışan ders değişikliği yapılamaz. Önce planın yetkili tarafından düzeltilmesi gerekir.");
        var previous = await db.WeeklyClasses.Where(c => c.StudentId == studentId).ToListAsync();
        foreach (var entry in proposed.Values)
        {
            var existing = previous.FirstOrDefault(c => c.Weekday == entry.Weekday);
            if (existing == null) db.WeeklyClasses.Add(entry);
            else { existing.MorningClass = entry.MorningClass; existing.AfternoonClass = entry.AfternoonClass; }
        }
        Audit("Haftalık ders formu", studentId, JsonSerializer.Serialize(proposed.Values.OrderBy(c => c.Weekday).Select(c => new { c.Weekday, c.MorningClass, c.AfternoonClass })));
        await db.SaveChangesAsync(); await tx.CommitAsync();
        TempData["ProgramMessage"] = "Haftalık ders formu kaydedildi.";
        return RedirectToAction(nameof(Index), new { view = "profile" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Plan(Guid id, int year, int month, DateOnly[] dates, string[] slots, bool[] classes, bool declaration, string? explanation,DateOnly[]? exams=null, string[]? startTimes=null, string[]? endTimes=null)
    {
        if (access.Role != "STUDENT" && !access.Manager) return StatusCode(403);
        var p = await Scoped.SingleOrDefaultAsync(p => p.Id == id); if (p == null || !p.Student.Active) return StatusCode(403);
        if (dates.Length != slots.Length || dates.Length != classes.Length || dates.Length > 31 || (explanation?.Length ?? 0) > 2000) return BadRequest();
        var weekly = await db.WeeklyClasses.AsNoTracking().Where(c => c.StudentId == p.StudentId).ToDictionaryAsync(c => c.Weekday);
        if (weekly.Count != 5) return BadRequest("Önce profil sekmesindeki haftalık ders formunu tamamlayınız.");
        var selections = dates.Select((d,i) => new PlanSelection(d, slots[i], weekly.TryGetValue((int)d.DayOfWeek, out var c) && (c.MorningClass || c.AfternoonClass))).ToList(); var policy = await Policy();
        var error = ProgramRules.ValidatePlan(p,year,month,selections,await db.Holidays.ToListAsync(),policy,clock.GetUtcNow(),access.Manager,declaration,explanation,exams,weekly);
        if (error != null) return BadRequest(error);
        if (startTimes?.Length != dates.Length || endTimes?.Length != dates.Length)
            return BadRequest("Seçilen her çalışma günü için başlangıç ve bitiş saati giriniz.");
        var times = new List<(TimeOnly Start, TimeOnly End)>();
        for (var i = 0; i < dates.Length; i++)
        {
            if (!TimeOnly.TryParseExact(startTimes[i], "HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var start)
                || !TimeOnly.TryParseExact(endTimes[i], "HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var end))
                return BadRequest($"{dates[i]:dd.MM.yyyy} için saat biçimi geçersiz.");
            var timeError = ProgramRules.ValidateWorkTime(start, end, ProgramRules.Hours(slots[i], policy.DailyHours), slots[i]);
            if (timeError != null) return BadRequest($"{dates[i]:dd.MM.yyyy}: {timeError}");
            times.Add((start, end));
        }
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var plan = await db.Plans.Include(x => x.Days).Include(x=>x.Exclusions).SingleOrDefaultAsync(x => x.ParticipationId == id && x.Year == year && x.Month == month);
        if (plan != null && await db.Attendance.AnyAsync(a => a.PlannedDay.PlanId == plan.Id)) return BadRequest("Devam kaydı bulunan plan değiştirilemez.");
        if (plan != null && await db.Leaves.AnyAsync(l => l.ParticipationId == id && (l.State == "Bekliyor" || l.State == "Onaylandı") && l.Start <= new DateOnly(year,month,1).AddMonths(1).AddDays(-1) && l.End >= new DateOnly(year,month,1))) return BadRequest("Bu ayın izin talepleri varken plan değiştirilemez.");
        var other = await db.Days.Where(d => d.Plan.ParticipationId == id && (d.Plan.Year != year || d.Plan.Month != month)).Select(d => d.Date).ToListAsync();
        if (other.Concat(dates).GroupBy(AttendanceService.Monday).Any(g => g.Count() > 3)) return BadRequest("Komşu ay dahil haftada en fazla üç gün olabilir.");
        if (plan == null) { plan = new() { ParticipationId = id, Year = year, Month = month }; db.Plans.Add(plan); }
        else { Audit("Önceki plan", plan.Id, JsonSerializer.Serialize(plan.Days.Select(d => new { d.Date,d.Slot,d.Hours,d.StartTime,d.EndTime }))); db.Days.RemoveRange(plan.Days);db.Exclusions.RemoveRange(plan.Exclusions); }
        plan.Exclusions=(exams??[]).Distinct().Select(d=>new PlanExcludedDay{Date=d}).ToList();
        plan.Days = selections.Select((d, i) => new PlannedDay { Date = d.Date, Slot = d.Slot, HasClass = d.HasClass, Hours = ProgramRules.Hours(d.Slot,policy.DailyHours), StartTime = times[i].Start, EndTime = times[i].End }).ToList();
        // Replacement rows already have GUID keys; explicitly mark them as new.
        db.Days.AddRange(plan.Days);
        db.Exclusions.AddRange(plan.Exclusions);
        plan.State = "Bekliyor"; plan.ApprovedBy = null; plan.Explanation = explanation ?? ""; plan.ChangedAt = clock.GetUtcNow().UtcDateTime;
        plan.ProfileSnapshot = JsonSerializer.Serialize(new { p.Student.Name,p.Student.TcNo,p.Student.Iban,p.Student.Department,p.Unit,p.AdvisorId });
        Audit("Aylık plan kaydı",plan.Id); await db.SaveChangesAsync(); await tx.CommitAsync(); return Done("Aylık plan onay için kaydedildi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApprovePlan(Guid id, bool approve, string? note)
    {
        if (!access.Manager) return StatusCode(403);
        if ((note?.Length ?? 0) > 2000) return BadRequest("Değerlendirme notu en fazla 2000 karakter olabilir.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var plan = await db.Plans.Include(p=>p.Participation).ThenInclude(p=>p.Student).SingleOrDefaultAsync(p => p.Id == id && Scoped.Select(s => s.Id).Contains(p.ParticipationId));
        if (plan == null) return StatusCode(403);
        if (plan.State != "Bekliyor") return Conflict("Bu plan daha önce değerlendirildi. Güncel kayıtları yenileyiniz.");
        if (await db.Attendance.AnyAsync(a => a.PlannedDay.PlanId == id)) return Conflict("Devam kaydı bulunan planın kararı değiştirilemez.");
        if (approve)
        {
            var weekly = await db.WeeklyClasses.AsNoTracking().Where(c => c.StudentId == plan.Participation.StudentId).ToDictionaryAsync(c => c.Weekday);
            if (weekly.Count != 5) return Conflict("Öğrencinin haftalık ders formu eksik.");
            var planDays = await db.Days.AsNoTracking().Where(d => d.PlanId == id).ToListAsync();
            if (planDays.Select(d => ProgramRules.ValidateClassSlot(new PlanSelection(d.Date, d.Slot, d.HasClass), weekly)).FirstOrDefault(error => error != null) is string classError)
                return Conflict(classError);
        }
        plan.State = approve ? "Onaylandı" : "Reddedildi"; plan.ApprovedBy = access.ActorId; plan.ChangedAt = clock.GetUtcNow().UtcDateTime;
        if(approve){var p=plan.Participation;plan.ProfileSnapshot=JsonSerializer.Serialize(new{p.Student.Name,p.Student.TcNo,p.Student.Iban,p.Student.Department,p.Unit,p.AdvisorId});}
        Audit("Plan değerlendirmesi",id,note ?? ""); await db.SaveChangesAsync(); await tx.CommitAsync(); return Done("Plan değerlendirildi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ParticipationKind(Guid id, bool isReserve, string reason)
    {
        if (!access.CanReviewLeave) return StatusCode(403);
        if (!Text(reason)) return BadRequest("Değişiklik gerekçesi zorunludur (en fazla 2000 karakter).");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var participation = await Scoped.SingleOrDefaultAsync(p => p.Id == id);
        if (participation == null) return StatusCode(403);
        var leaves = await db.Leaves.Where(l => l.ParticipationId == id).ToListAsync();
        if (ProgramLeaveRules.Available(ProgramLeaveRules.Entitlement(isReserve), leaves) < 0)
            return Conflict("Mevcut izinler yeni hakkı aşıyor. Önce bekleyen talepleri ve izin geçmişini kontrol edin.");
        var before = participation.IsReserve;
        participation.IsReserve = isReserve;
        Audit("Katılım türü", id, $"Yedek: {before} -> {isReserve}; {reason.Trim()}");
        await db.SaveChangesAsync(); await tx.CommitAsync();
        return Done("Katılım türü ve izin hakkı güncellendi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelLeave(Guid id)
    {
        if (access.Role != "STUDENT") return StatusCode(403);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var leave = await db.Leaves.SingleOrDefaultAsync(l => l.Id == id && Scoped.Select(p => p.Id).Contains(l.ParticipationId));
        if (leave == null) return StatusCode(403);
        if (leave.State != "Bekliyor") return Conflict("Yalnızca bekleyen talepler geri çekilebilir.");
        leave.State = "İptal edildi";
        Audit("İzin talebi geri çekildi", id);
        await db.SaveChangesAsync(); await tx.CommitAsync();
        return Done("Talep geri çekildi; ayrılan izin hakkı serbest bırakıldı.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Leave(Guid id, DateOnly start, DateOnly end, string type, string reason)
    {
        if (access.Role != "STUDENT" || type is not ("İzin" or "Sağlık raporu" or "Özel durum") || start == default || end < start || end.DayNumber-start.DayNumber > 365) return BadRequest();
        if (ProgramLeaveRules.ValidateReason(reason) is string reasonError) return BadRequest(reasonError);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var p = await Scoped.SingleOrDefaultAsync(p => p.Id == id); if (p == null || !p.Student.Active || start < p.Start || p.End != null && end > p.End) return StatusCode(403);
        if (await db.Leaves.AnyAsync(l => l.ParticipationId == id && (l.State == "Bekliyor" || l.State == "Onaylandı") && l.Start <= end && l.End >= start)) return Conflict("Çakışan izin talebi var.");
        var days = await db.Days.Where(d => d.Plan.ParticipationId == id && d.Plan.State == "Onaylandı" && d.Date >= start && d.Date <= end).ToListAsync();
        if (days.Count == 0) return BadRequest("Tarihlerde onaylı çalışma günü yok.");
        if (await db.Attendance.AnyAsync(a => days.Select(d => d.Id).Contains(a.PlannedDayId))) return BadRequest("Devam kaydı olan güne izin istenemez.");
        var holidays = (await db.Holidays.Where(h => h.Date >= start && h.Date <= end).Select(h => h.Date).ToListAsync()).ToHashSet();
        var requestedDays = ProgramLeaveRules.CountDays(days, holidays);
        if (requestedDays <= 0) return BadRequest("Tarihlerde izin kullanılabilecek iş günü yok.");
        var existingLeaves = await db.Leaves.Where(l => l.ParticipationId == id).ToListAsync();
        if (type == "İzin" && !ProgramLeaveRules.CanRequest(ProgramLeaveRules.Entitlement(p), existingLeaves, requestedDays))
            return BadRequest("İzin hakkınız yetersiz. Asil katılımcılar 10, yedekten girenler 7 iş günü izin kullanabilir; bekleyen talepler de bakiyeden ayrılır.");

        var leave = new ProgramLeave { ParticipationId = id, Start = start, End = end, Type = type, Reason = reason.Trim(), Days = requestedDays };
        db.Leaves.Add(leave); Audit("İzin başvurusu",leave.Id); await db.SaveChangesAsync(); await tx.CommitAsync(); return Done("Talep değerlendirmeye alındı.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewLeave(Guid id, bool approve, string note)
    {
        if (!access.CanReviewLeave) return StatusCode(403);
        if (!Text(note)) return BadRequest("Karar gerekçesi zorunludur ve en fazla 2000 karakter olabilir.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var leave = await db.Leaves.SingleOrDefaultAsync(l => l.Id == id && Scoped.Select(p => p.Id).Contains(l.ParticipationId));
        if (leave == null) return StatusCode(403); if (leave.State != "Bekliyor") return Conflict();
        if (approve && await db.Attendance.AnyAsync(a => a.PlannedDay.Plan.ParticipationId == leave.ParticipationId && a.PlannedDay.Date >= leave.Start && a.PlannedDay.Date <= leave.End)) return Conflict("Devam kaydıyla çakışıyor.");
        if (approve)
        {
            var participation = await Scoped.SingleAsync(p => p.Id == leave.ParticipationId);
            if (!participation.Student.Active || leave.Start < participation.Start || participation.End != null && leave.End > participation.End)
                return Conflict("Öğrencinin güncel katılım durumu izin tarihleriyle uyuşmuyor.");
            if (leave.Type == "Sağlık raporu" && string.IsNullOrWhiteSpace(leave.DocumentPath)) return BadRequest("Sağlık raporu onaylanmadan önce belge eklenmelidir.");
            var planned = await db.Days.Where(d => d.Plan.ParticipationId == leave.ParticipationId && d.Plan.State == "Onaylandı" && d.Date >= leave.Start && d.Date <= leave.End).ToListAsync();
            var holidays = (await db.Holidays.Where(h => h.Date >= leave.Start && h.Date <= leave.End).Select(h => h.Date).ToListAsync()).ToHashSet();
            var counted = ProgramLeaveRules.CountDays(planned, holidays);
            if (counted <= 0) return Conflict("Talep tarihlerinde onaylı iş günü kalmadı.");
            var others = await db.Leaves.Where(l => l.ParticipationId == leave.ParticipationId && l.Id != id).ToListAsync();
            if (others.Any(l => l.State == "Onaylandı" && l.Start <= leave.End && l.End >= leave.Start)) return Conflict("Onaylı izinle çakışıyor.");
            if (leave.Type == "İzin" && !ProgramLeaveRules.CanRequest(ProgramLeaveRules.Entitlement(participation), others, counted))
                return Conflict("İzin hakkı yetersiz; onaylanan ve bekleyen talepler toplamı dönem hakkını aşamaz.");
            leave.Days = counted;
        }
        leave.State = approve ? "Onaylandı" : "Reddedildi"; leave.ReviewNote = note.Trim(); leave.ReviewedBy = access.ActorId; leave.ReviewedAt = clock.GetUtcNow().UtcDateTime;
        Audit("İzin değerlendirmesi",id,$"{leave.State}: {note}"); await db.SaveChangesAsync(); await tx.CommitAsync(); return Done(approve ? (leave.Type == "İzin" ? "İzin onaylandı; izin bakiyesi güncellendi." : "Talep onaylandı; normal izin bakiyesi değişmedi.") : "İzin talebi gerekçeyle reddedildi.");
    }

    [HttpPost, IgnoreAntiforgeryToken]
    public IActionResult StaticScan() => StatusCode(410, "Sabit QR ile yoklama kapatıldı. Yetkilinin güncel dinamik QR kodunu okutunuz.");
    [HttpGet]
    public IActionResult StaticPoster(Guid id)
    {
        if(!access.Manager)return StatusCode(403);
        return RedirectToAction(nameof(Index),new{view="attendance"});
    }
    [HttpGet]
    public IActionResult StaticPosterSvg(Guid id) => StatusCode(403);
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveQrSchedule(TimeOnly entryTime, TimeOnly exitTime, int windowMinutes, DateOnly? date=null)
    {
        if(!access.Manager)return StatusCode(403);
        if(!QrScheduleRules.Valid(entryTime,exitTime,windowMinutes))return BadRequest("Giriş ve çıkış saatleri sıralı olmalı; okutma süresi 1–120 dakika olmalı ve aralıklar çakışmamalıdır.");
        if(date!=null&&date<ProgramRules.Today(clock.GetUtcNow()))return BadRequest("Geçmiş bir günün saat ayarı değiştirilemez.");
        var scope=access.Role=="SUPER"?"ALL":access.Faculty;var key=date?.ToString("yyyy-MM-dd")??"default";
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var row=await db.QrSchedules.SingleOrDefaultAsync(s=>s.Scope==scope&&s.DayKey==key);
        var previous=row==null?null:new{row.EntryTime,row.ExitTime,row.WindowMinutes};
        if(row==null){row=new(){Scope=scope,DayKey=key};db.QrSchedules.Add(row);}
        row.EntryTime=entryTime;row.ExitTime=exitTime;row.WindowMinutes=windowMinutes;
        Audit("QR saat ayarı",row.Id,JsonSerializer.Serialize(new{Scope=scope,Day=key,Previous=previous,entryTime,exitTime,windowMinutes}));
        await db.SaveChangesAsync();await tx.CommitAsync();return Done(date==null?"Tüm günler için varsayılan QR saatleri kaydedildi. Açılmış QR oturumları değişmedi.":"Seçilen güne özel QR saatleri kaydedildi. Açılmış QR oturumları değişmedi.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteQrDayOverride(DateOnly date)
    {
        if(!access.Manager)return StatusCode(403);
        var scope=access.Role=="SUPER"?"ALL":access.Faculty;var key=date.ToString("yyyy-MM-dd");
        var row=await db.QrSchedules.SingleOrDefaultAsync(s=>s.Scope==scope&&s.DayKey==key);
        if(row==null)return NotFound();
        Audit("QR gün ayarı kaldırıldı",row.Id,JsonSerializer.Serialize(new{row.Scope,row.DayKey,row.EntryTime,row.ExitTime,row.WindowMinutes}));
        db.QrSchedules.Remove(row);await db.SaveChangesAsync();return Done("Güne özel ayar kaldırıldı; varsayılan saatler kullanılacak. Açılmış oturumlar değişmedi.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> StartDailyQr(TimeOnly entryTime, TimeOnly exitTime)
    {
        if(!access.Manager)return StatusCode(403);
        var today=ProgramRules.Today(clock.GetUtcNow());var scope=access.Role=="SUPER"?"ALL":access.Faculty;
        var settings=await db.QrSchedules.AsNoTracking().Where(s=>s.Scope==scope||s.Scope=="ALL").ToListAsync();
        var rule=QrScheduleRules.Resolve(settings,scope,today);
        if(!QrScheduleRules.Valid(entryTime,exitTime,rule.WindowMinutes))return BadRequest("Çıkış saati girişten sonra olmalı; okutma aralıkları çakışmamalıdır.");
        DateTimeOffset At(TimeOnly time)=>new(today.ToDateTime(time),TimeSpan.FromHours(3));
        var starts=At(entryTime);var ends=starts.AddMinutes(rule.WindowMinutes);var exitStarts=At(exitTime);var exitEnds=exitStarts.AddMinutes(rule.WindowMinutes);
        if(exitEnds<=clock.GetUtcNow())return BadRequest("Bugünün çıkış okutma süresi sona erdi. Saatleri kontrol ediniz.");
        var existing=await db.Windows.AsNoTracking().FirstOrDefaultAsync(w=>w.Faculty==scope&&w.Operation=="Entry"&&w.Start==starts&&w.End==ends&&w.GroupId!=null&&db.Windows.Any(x=>x.GroupId==w.GroupId&&x.Operation=="Exit"&&x.Start==exitStarts&&x.End==exitEnds));
        if(existing!=null){Audit("QR günlük ekran açıldı",existing.Id,"Aynı saatlerdeki mevcut giriş/çıkış oturumu kullanıldı.");await db.SaveChangesAsync();return RedirectToAction(nameof(Qr),new{id=existing.Id});}
        string Stamp(TimeOnly time)=>today.ToString("yyyy-MM-dd")+"T"+time.ToString("HH:mm");
        return await CreateAttendanceWindows(Stamp(entryTime),Stamp(entryTime.AddMinutes(rule.WindowMinutes)),Stamp(exitTime),Stamp(exitTime.AddMinutes(rule.WindowMinutes)));
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateWindow(string start, string end, string operation = "Entry")
    {
        if(!DateTime.TryParseExact(start,["yyyy-MM-ddTHH:mm","yyyy-MM-ddTHH:mm:ss"],System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var localStart)||!DateTime.TryParseExact(end,["yyyy-MM-ddTHH:mm","yyyy-MM-ddTHH:mm:ss"],System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var localEnd))return BadRequest("Türkiye saatiyle geçerli aralık giriniz.");
        var starts=new DateTimeOffset(DateTime.SpecifyKind(localStart,DateTimeKind.Unspecified),TimeSpan.FromHours(3));var ends=new DateTimeOffset(DateTime.SpecifyKind(localEnd,DateTimeKind.Unspecified),TimeSpan.FromHours(3));
        if (!access.Manager || operation is not ("Entry" or "Exit") || ends <= starts || ends-starts > TimeSpan.FromHours(12) || ends <= clock.GetUtcNow() || ProgramRules.Today(starts) != ProgramRules.Today(ends.AddTicks(-1))) return BadRequest();
        var w = new QrWindow { Operation = operation, CreatedBy = access.ActorId, Faculty = access.Role == "SUPER" ? "ALL" : access.Faculty, Start = starts, End = ends, Secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) };
        db.Windows.Add(w); Audit("QR oturumu",w.Id,JsonSerializer.Serialize(new { w.Operation, w.Faculty, w.Start, w.End })); await db.SaveChangesAsync(); return RedirectToAction(nameof(Qr),new { id = w.Id });
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateAttendanceWindows(string entryStart, string entryEnd, string exitStart, string exitEnd)
    {
        if (!access.Manager) return StatusCode(403);
        DateTimeOffset? Parse(string value) => DateTime.TryParseExact(value,["yyyy-MM-ddTHH:mm","yyyy-MM-ddTHH:mm:ss"],System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var parsed) ? new DateTimeOffset(DateTime.SpecifyKind(parsed,DateTimeKind.Unspecified),TimeSpan.FromHours(3)) : null;
        var a=Parse(entryStart);var b=Parse(entryEnd);var c=Parse(exitStart);var d=Parse(exitEnd);
        if(a==null||b==null||c==null||d==null||a>=b||b>c||c>=d||d<=clock.GetUtcNow()||b-a>TimeSpan.FromHours(12)||d-c>TimeSpan.FromHours(12)||ProgramRules.Today(a.Value)!=ProgramRules.Today(d.Value.AddTicks(-1)))
            return BadRequest("Aynı çalışma günü için sıralı ve çakışmayan giriş/çıkış aralıkları giriniz. Bitiş saatleri aralığa dahil değildir.");
        var group=Guid.NewGuid();
        QrWindow Window(string operation,DateTimeOffset start,DateTimeOffset end) => new() { GroupId=group,Operation=operation,CreatedBy=access.ActorId,Faculty=access.Role=="SUPER"?"ALL":access.Faculty,Start=start,End=end,Secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) };
        var entry=Window("Entry",a.Value,b.Value);var exit=Window("Exit",c.Value,d.Value);
        db.Windows.AddRange(entry,exit);
        Audit("QR giriş/çıkış aralıkları",group,JsonSerializer.Serialize(new { entry.Faculty,Entry=new{entry.Id,entry.Start,entry.End},Exit=new{exit.Id,exit.Start,exit.End} }));
        await db.SaveChangesAsync();return RedirectToAction(nameof(Qr),new{id=entry.Id});
    }
    [HttpGet]
    public async Task<IActionResult> Qr(Guid id)
    {
        if (!access.Manager) return StatusCode(403);
        var w = await db.Windows.AsNoTracking().SingleOrDefaultAsync(w => w.Id == id && (access.Role == "SUPER" || w.Faculty == access.Faculty));
        if (w == null) return StatusCode(403);
        ViewBag.WindowId = id; ViewBag.Window = w;
        ViewBag.PairedWindows = w.GroupId == null ? new List<QrWindow>() : await db.Windows.AsNoTracking().Where(x => x.GroupId == w.GroupId && (access.Role == "SUPER" || x.Faculty == access.Faculty)).OrderBy(x => x.Start).ToListAsync();
        return View();
    }
    [HttpGet]
    public async Task<IActionResult> Token(Guid id)
    {
        Response.Headers.CacheControl = "no-store, private";
        if (!access.Manager) return StatusCode(403);
        var w = await db.Windows.AsNoTracking().SingleOrDefaultAsync(w => w.Id == id && (access.Role == "SUPER" || w.Faculty == access.Faculty));
        if (w == null) return StatusCode(403); var now = clock.GetUtcNow();
        if (now < w.Start || now >= w.End) return BadRequest("QR zaman aralığı kapalı.");
        var token = ProgramRules.Token(w,now);
        var url = Url.Action(nameof(Index),"Program",new { token, view = "attendance" },Request.Scheme)!;
        using var generator = new QRCoder.QRCodeGenerator();
        using var data = generator.CreateQrCode(url,QRCoder.QRCodeGenerator.ECCLevel.Q);
        using var qr = new QRCoder.SvgQRCode(data);
        return Json(new { token, url, svg = qr.GetGraphic(6), expires = Math.Min(w.End.ToUnixTimeSeconds(), (now.ToUnixTimeSeconds()/30+1)*30) });
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Scan(string token, [ModelBinder(BinderType=typeof(InvariantDoubleBinder))] double? latitude = null, [ModelBinder(BinderType=typeof(InvariantDoubleBinder))] double? longitude = null, [ModelBinder(BinderType=typeof(InvariantDoubleBinder))] double? accuracy = null, long? capturedAt = null)
    {
        if (access.Role != "STUDENT") return StatusCode(403);
        if (token == null || token.Length > 200 || !Guid.TryParseExact(token.Split('.')[0],"N",out var id)) {
            Audit("QR reddi","Geçersiz istek","QR içeriği eksik veya biçimi geçersiz.");await db.SaveChangesAsync();return BadRequest("QR içeriği geçersiz.");
        }
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var w = await db.Windows.SingleOrDefaultAsync(w => w.Id == id); var now = clock.GetUtcNow();
        async Task<IActionResult> Reject(string message, bool conflict=false) {
            await tx.RollbackAsync();await tx.DisposeAsync();
            Audit("QR reddi",id,JsonSerializer.Serialize(new{Reason=message,Operation=w?.Operation}));await db.SaveChangesAsync();
            return conflict ? Conflict(message) : BadRequest(message);
        }
        if (w == null || !ProgramRules.ValidToken(w,token,now) || w.Operation is not ("Entry" or "Exit")) return await Reject("QR geçersiz veya süresi dolmuş.");
        var today = ProgramRules.Today(now);
        var days = await db.Days.Include(d => d.Plan).ThenInclude(p => p.Participation).ThenInclude(p => p.Student)
            .Where(d => d.Date == today && d.Plan.State == "Onaylandı" && Scoped.Select(p => p.Id).Contains(d.Plan.ParticipationId)).ToListAsync();
        var eligibleDays = days.Where(d => d.Plan.Participation.Student.Active && (w.Faculty == "ALL" || w.Faculty == d.Plan.Participation.Student.Faculty) && d.Date >= d.Plan.Participation.Start && (d.Plan.Participation.End == null || d.Date <= d.Plan.Participation.End)).ToList();
        if(eligibleDays.Count>1)return await Reject("Bugün için birden fazla uygun plan kaydı var. Yetkili birimle iletişime geçiniz.");
        var day = eligibleDays.SingleOrDefault();
        if (day == null) return await Reject("Bugün onaylı planınız veya uygun katılımınız yok.");
        var mapping=await db.FacultyCampuses.Include(f=>f.Campus).SingleOrDefaultAsync(f=>f.Faculty==day.Plan.Participation.Student.Faculty);
        if(mapping==null)return await Reject("Fakültenizin/MYO'nuzun yerleşke eşleştirmesi henüz tanımlanmadı.");
        var campus=mapping.Campus;
        var locationError=CampusLocation.Validate(campus,latitude,longitude,accuracy,capturedAt,now);
        if(locationError!=null)return await Reject(locationError);
        if (w.Operation=="Entry" && !ProgramRules.WithinPlannedEntryTime(day, now)) return await Reject("Planlanan çalışma saati dışında.");
        if (await db.Leaves.AnyAsync(l => l.ParticipationId == day.Plan.ParticipationId && l.State == "Onaylandı" && l.Start <= today && l.End >= today)) return await Reject("Onaylı izin var.",true);
        var row=await db.Attendance.SingleOrDefaultAsync(a=>a.PlannedDayId==day.Id);
        if(w.Operation=="Entry") {
            if(row!=null)return await Reject("Bu gün için giriş veya yetkili devam kararı zaten var.",true);
            row=new(){PlannedDayId=day.Id,WindowId=id,At=now,Hours=0,State="Open",CampusId=campus.Id,Reason="QR girişi alındı; çıkış bekleniyor"};db.Attendance.Add(row);
        } else {
            if(row==null)return await Reject("Çıkıştan önce geçerli bir giriş kaydı gerekir.",true);
            if(row.State!="Open"||row.CheckoutAt!=null)return await Reject("Çıkış zaten kaydedildi veya yetkili devam kararı var.",true);
            if(now<=row.At)return await Reject("Çıkış zamanı girişten sonra olmalıdır.");
            if(row.CampusId!=campus.Id)return await Reject("Girişten sonra yerleşke eşleştirmesi değişmiş. Yetkili düzeltmesi gerekir.",true);
            var entryWindow=await db.Windows.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==row.WindowId);
            if(w.GroupId!=null && entryWindow?.GroupId!=w.GroupId)return await Reject("Giriş kaydı bu giriş/çıkış oturumuna ait değil. Yetkili düzeltmesi gerekir.",true);
            row.CheckoutAt=now;row.CheckoutWindowId=id;row.State="Complete";row.Hours=day.Hours;row.Reason="QR giriş ve çıkışı tamamlandı; plan günü var";
        }
        Audit(w.Operation=="Entry"?"QR giriş":"QR çıkış",day.Id,JsonSerializer.Serialize(new{AttendanceId=row.Id,WindowId=id,CampusId=campus.Id,campus.Name,campus.Revision,campus.BoundaryJson,campus.Latitude,campus.Longitude,campus.RadiusMeters,State=row.State,row.Hours,LocationResult="Accepted",AccuracyMeters=accuracy}));
        try { await db.SaveChangesAsync(); await tx.CommitAsync(); } catch (DbUpdateException) {
            await tx.RollbackAsync();await tx.DisposeAsync();db.ChangeTracker.Clear();Audit("QR kayıt çakışması",day.Id,"Eşzamanlı veya mükerrer işlem; kayıt tamamlanmadı.");await db.SaveChangesAsync();return Conflict("Devam zaten kayıtlı veya veri bütünlüğü hatası.");
        }
        return Done(w.Operation=="Entry"?"Giriş kaydedildi. Günün var sayılması için çıkış QR'ını da okutunuz.":"Çıkış kaydedildi. Gününüz onaylı plan saatleriyle var olarak işlendi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAttendance(Guid dayId, bool present, string reason)
    {
        if(!access.Manager)return StatusCode(403);
        if(!Text(reason))return BadRequest("Var/yok kararı için gerekçe zorunludur.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var day=await db.Days.Include(d=>d.Plan).ThenInclude(p=>p.Participation).ThenInclude(p=>p.Student).SingleOrDefaultAsync(d=>d.Id==dayId&&Scoped.Select(p=>p.Id).Contains(d.Plan.ParticipationId));
        if(day==null)return StatusCode(403);
        if(day.Plan.State!="Onaylandı"||day.Date>ProgramRules.Today(clock.GetUtcNow()))return BadRequest("Yalnız bugünün ve geçmişin onaylı plan günleri değiştirilebilir.");
        if(present && await db.Leaves.AnyAsync(l=>l.ParticipationId==day.Plan.ParticipationId&&l.State=="Onaylandı"&&l.Start<=day.Date&&l.End>=day.Date))return Conflict("Onaylı izinli güne var yazılamaz. Önce izin kaydı değerlendirilmelidir.");
        var row=await db.Attendance.SingleOrDefaultAsync(a=>a.PlannedDayId==day.Id);
        var previous=row==null?null:new{row.State,row.Hours,row.At,row.CheckoutAt,row.Reason};
        if(row==null){row=new(){PlannedDayId=day.Id,At=clock.GetUtcNow()};db.Attendance.Add(row);}
        row.State="Corrected";row.Hours=present?day.Hours:0;row.Reason=reason.Trim();row.CorrectedBy=access.ActorId;
        Audit("Devam var/yok düzeltmesi",day.Id,JsonSerializer.Serialize(new{Previous=previous,Present=present,Hours=row.Hours,Reason=row.Reason,Faculty=day.Plan.Participation.Student.Faculty,day.Date}),day.Plan.Participation.Student.Faculty);
        try{await db.SaveChangesAsync();await tx.CommitAsync();}catch(DbUpdateException){return Conflict("Eşzamanlı devam işlemi var. Sayfayı yenileyerek tekrar deneyiniz.");}
        return Done(present?"Gün gerekçeli yetkili kararıyla var olarak kaydedildi.":"Gün gerekçeli yetkili kararıyla yok olarak kaydedildi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CampusLocationSettings(Guid id, [ModelBinder(BinderType=typeof(InvariantDoubleBinder))] double? latitude, [ModelBinder(BinderType=typeof(InvariantDoubleBinder))] double? longitude, [ModelBinder(BinderType=typeof(InvariantDoubleBinder))] double radiusMeters, string? boundaryJson, bool active, string reason)
    {
        if(!access.Manager)return StatusCode(403);
        if(!Text(reason))return BadRequest("Yerleşke alanı değişikliği için gerekçe zorunludur.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var campus=await db.Campuses.SingleOrDefaultAsync(c=>c.Id==id);
        if(campus==null)return NotFound();
        var mappings=await db.FacultyCampuses.Where(f=>f.CampusId==id).ToListAsync();
        if(!mappings.Any(f=>FacultyConstants.Faculties.Contains(f.Faculty)))return BadRequest("Bu yerleşke güncel fakülte kapsamı dışında; geçmiş kayıtlar için saklanıyor.");
        if(access.Role!="SUPER"&&(campus.IsMainCampus||mappings.Count==0||mappings.Any(f=>f.Faculty!=access.Faculty)))return StatusCode(403);
        var candidate=new AttendanceCampus{Active=true,Latitude=latitude,Longitude=longitude,RadiusMeters=radiusMeters,BoundaryJson=boundaryJson?.Trim()??""};
        if(!CampusLocation.Configured(candidate))return BadRequest("Geçerli alan sınırı veya merkez ve 10–2000 metre yarıçap giriniz.");
        var previous=new{campus.Latitude,campus.Longitude,campus.RadiusMeters,campus.BoundaryJson,campus.Active,campus.Revision};
        campus.Latitude=latitude;campus.Longitude=longitude;campus.RadiusMeters=radiusMeters;campus.BoundaryJson=candidate.BoundaryJson;campus.Active=active;campus.Revision++;
        Audit("Yerleşke alanı değişikliği",id,JsonSerializer.Serialize(new{Previous=previous,Current=new{campus.Latitude,campus.Longitude,campus.RadiusMeters,campus.BoundaryJson,campus.Active,campus.Revision},Reason=reason}),access.Role=="SUPER"?null:access.Faculty);
        await db.SaveChangesAsync();await tx.CommitAsync();return Done("Yerleşke sınırı ve değişiklik geçmişi kaydedildi.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignFacultyCampus(string faculty, Guid campusId, string reason)
    {
        if(access.Role!="SUPER")return StatusCode(403);
        if(!Text(faculty,200)||!FacultyConstants.Faculties.Contains(faculty.Trim())||!Text(reason)||!await db.Campuses.AnyAsync(c=>c.Id==campusId&&c.Active))return BadRequest("Kapsamdaki 24 fakülteden birini, aktif yerleşkeyi ve gerekçeyi seçiniz.");
        var mapping=await db.FacultyCampuses.SingleOrDefaultAsync(f=>f.Faculty==faculty.Trim());
        var previous=mapping?.CampusId;
        if(mapping==null){mapping=new(){Faculty=faculty.Trim(),PosterId=AttendanceCampusSeed.Id("poster:"+faculty.Trim())};db.FacultyCampuses.Add(mapping);}
        mapping.CampusId=campusId;
        Audit("Yerleşke okul eşleştirmesi",mapping.Faculty,JsonSerializer.Serialize(new{PreviousCampusId=previous,CampusId=campusId,Reason=reason}),mapping.Faculty);
        await db.SaveChangesAsync();return Done("Fakülte/MYO yerleşke eşleştirmesi kaydedildi.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UnitLocation(Guid id, [ModelBinder(BinderType=typeof(InvariantDoubleBinder))] double latitude, [ModelBinder(BinderType=typeof(InvariantDoubleBinder))] double longitude, [ModelBinder(BinderType=typeof(InvariantDoubleBinder))] double radiusMeters)
    {
        if (!access.Manager) return StatusCode(403);
        var unit = await db.Units.SingleOrDefaultAsync(u => u.Id == id && (access.Role == "SUPER" || u.Faculty == access.Faculty));
        if (unit == null) return StatusCode(403);
        if (!new AttendanceLocation { Latitude = latitude, Longitude = longitude, RadiusMeters = radiusMeters }.Configured)
            return BadRequest("Geçerli bina koordinatları ve 10–100 metre arasında bir sınır giriniz.");
        Audit("Birim yoklama alanı", id, JsonSerializer.Serialize(new { Previous = new { unit.Latitude, unit.Longitude, unit.RadiusMeters }, Latitude = latitude, Longitude = longitude, RadiusMeters = radiusMeters }));
        unit.Latitude = latitude; unit.Longitude = longitude; unit.RadiusMeters = radiusMeters;
        await db.SaveChangesAsync(); return Done("Çalışma biriminin bina konumu ve yoklama sınırı kaydedildi.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CorrectAttendance(Guid id, [ModelBinder(BinderType=typeof(InvariantDecimalBinder))] decimal hours, string reason)
    {
        if (!access.Manager || !Text(reason)) return StatusCode(403);
        var row = await db.Attendance.Include(a => a.PlannedDay).SingleOrDefaultAsync(a => a.Id == id && Scoped.Select(p => p.Id).Contains(a.PlannedDay.Plan.ParticipationId));
        if (row == null) return StatusCode(403); if (hours < 0 || hours > row.PlannedDay.Hours) return BadRequest();
        Audit("Devam düzeltmesi",id,JsonSerializer.Serialize(new{PreviousHours=row.Hours,PreviousState=row.State,Hours=hours,Reason=reason})); row.State="Corrected";row.Hours = hours; row.CorrectedBy = access.ActorId; row.Reason = reason;
        await db.SaveChangesAsync(); return Done("Düzeltme gerekçe, kullanıcı ve zamanıyla kaydedildi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Task(Guid id, string description, DateOnly due)
    {
        if (!ProgramWorkspace.CanAssignTask(access.Role)) return StatusCode(403);
        if (!Text(description) || due < ProgramRules.Today(clock.GetUtcNow())) return BadRequest();
        if (!await Scoped.AnyAsync(p => p.Id == id)) return StatusCode(403);
        var task = new ProgramTask { ParticipationId = id, Description = description, Due = due, AssignedBy = access.ActorId };
        db.Tasks.Add(task); Audit("Görev atama",task.Id); await db.SaveChangesAsync(); return Done("Görev atandı.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Evaluate(Guid id, string note, bool completed)
    {
        if (access.Role != "ADVISOR" || !Text(note)) return StatusCode(403);
        var task = await db.Tasks.SingleOrDefaultAsync(t => t.Id == id && Scoped.Select(p => p.Id).Contains(t.ParticipationId));
        if (task == null) return StatusCode(403);
        db.Evaluations.Add(new() { TaskId = id, By = access.ActorId, Note = note, Completed = completed });
        task.Completed = completed; task.CompletedAt = completed ? clock.GetUtcNow().UtcDateTime : null;
        Audit("Görev değerlendirmesi",id); await db.SaveChangesAsync(); return Done("Yeni değerlendirme eklendi; önceki değerlendirmeler korundu.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Notify(Guid id, DateOnly date, string message)
    {
        if (access.Role != "ADVISOR" || !Text(message) || date == default) return BadRequest();
        if (!await Scoped.AnyAsync(p => p.Id == id)) return StatusCode(403);
        db.Notices.Add(new() { ParticipationId = id, Date = date, Message = message, By = access.ActorId }); Audit("Bölüme devamsızlık bildirimi",id);
        await db.SaveChangesAsync(); return Done("Bildirim bölüm başkanına iletildi.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Escalate(Guid id, string note)
    {
        if (access.Role != "HEAD" || !Text(note)) return StatusCode(403);
        var notice = await db.Notices.SingleOrDefaultAsync(n => n.Id == id && Scoped.Select(p => p.Id).Contains(n.ParticipationId)); if (notice == null) return StatusCode(403);
        notice.State = "Dekanlıkta"; Audit("Dekanlığa bildirim",id,note); await db.SaveChangesAsync(); return Done("Dekanlığa iletildi.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings([ModelBinder(BinderType=typeof(InvariantDecimalBinder))] decimal leaveDays, [ModelBinder(BinderType=typeof(InvariantDecimalBinder))] decimal dailyHours, [ModelBinder(BinderType=typeof(InvariantDecimalBinder))] decimal warningDays, int absenceLimit, int editFromDay, int editUntilDay,int maxPlanningMonthsAhead=1)
    {
        if (access.Role != "SUPER") return StatusCode(403);
        if (leaveDays != 10 || dailyHours <= 0 || dailyHours > 12 || warningDays < 0 || warningDays > leaveDays || absenceLimit < 1 || editFromDay < 1 || editUntilDay > 31 || editUntilDay < editFromDay||maxPlanningMonthsAhead<0||maxPlanningMonthsAhead>12) return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var p = await db.Policies.SingleOrDefaultAsync(p => p.Id == 1); if (p == null) { p = new(){Id=0}; db.Policies.Add(p); }
        Audit("Önceki parametreler",1,JsonSerializer.Serialize(p)); p.LeaveDays=leaveDays; p.DailyHours=dailyHours; p.WarningDays=warningDays; p.AbsenceLimit=absenceLimit; p.EditFromDay=editFromDay; p.EditUntilDay=editUntilDay;
        p.MaxPlanningMonthsAhead=maxPlanningMonthsAhead;
        await db.SaveChangesAsync();await tx.CommitAsync(); return Done("Parametreler güncellendi; kayıtlı plan saatleri korundu.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Holiday(DateOnly date, string name)
    {
        if (access.Role != "SUPER" || date == default || !Text(name,200)) return BadRequest();
        if (await db.Days.AnyAsync(d => d.Date == date)) return Conflict("Bu tarihte plan var; önce yetkili plan düzeltmesi gerekir.");
        var h = await db.Holidays.FindAsync(date); if (h == null) db.Holidays.Add(new() { Date = date, Name = name }); else h.Name = name;
        Audit("Tatil tanımı",date); await db.SaveChangesAsync(); return Done("Tatil kaydedildi.");
    }

    [HttpGet]
    public async Task<IActionResult> PrintDocument(Guid id, int year, int month, string kind)
    {
        if (kind is not ("plan" or "timesheet") || year is < 2000 or > 2100 || month is < 1 or > 12)
            return BadRequest("Çıktı türü veya dönem geçersiz.");

        var participation = await Scoped.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id);
        if (participation == null) return StatusCode(403);

        var plan = await db.Plans.AsNoTracking().Include(p => p.Days).Include(p => p.Exclusions)
            .SingleOrDefaultAsync(p => p.ParticipationId == id && p.Year == year && p.Month == month);
        if (plan == null) return NotFound("Seçilen dönemde çalışma planı bulunamadı.");
        if (plan.State != "Onaylandı") return Conflict("Yalnız onaylı çalışma planı yazdırılabilir.");

        var dayIds = plan.Days.Select(day => day.Id).ToArray();
        var attendance = await db.Attendance.AsNoTracking()
            .Where(row => dayIds.Contains(row.PlannedDayId))
            .ToDictionaryAsync(row => row.PlannedDayId);
        var approvedLeaves = await db.Leaves.AsNoTracking()
            .Where(leave => leave.ParticipationId == id && leave.State == "Onaylandı")
            .ToListAsync();
        string Snapshot(string key, string fallback)
        {
            try
            {
                using var data = JsonDocument.Parse(plan.ProfileSnapshot);
                return data.RootElement.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
                    ? value.GetString()! : fallback;
            }
            catch (JsonException) { return fallback; }
        }
        var advisorKey = Snapshot("AdvisorId", participation.AdvisorId?.ToString() ?? "");
        var advisorId = Guid.TryParse(advisorKey, out var parsedAdvisor) ? parsedAdvisor : Guid.Empty;
        var advisorName = advisorId != Guid.Empty
            ? await accounts.Staff.AsNoTracking().Where(staff => staff.Id == advisorId).Select(staff => staff.FullName).SingleOrDefaultAsync() ?? "Atanmadı"
            : "Atanmadı";
        var approvedByName = plan.ApprovedBy is { } approverId
            ? await accounts.Staff.AsNoTracking().Where(staff => staff.Id == approverId).Select(staff => staff.FullName).SingleOrDefaultAsync() ?? "Yetkili personel"
            : "Yetkili personel";
        var now = clock.GetUtcNow();
        var today = ProgramRules.Today(now);
        var lines = plan.Days.OrderBy(day => day.Date).Select(day =>
        {
            attendance.TryGetValue(day.Id, out var row);
            var onLeave = approvedLeaves.Any(leave => leave.Start <= day.Date && leave.End >= day.Date);
            var status = onLeave ? "Onaylı izin"
                : row?.State == "Open" ? "Çıkış bekleniyor"
                : row?.Hours > 0 ? "Var"
                : row?.State == "Corrected" ? "Yok (düzeltme)"
                : day.Date < today ? "Devam kaydı yok" : "Planlandı";
            return new ProgramPrintDay(day.Date, day.StartTime, day.EndTime, day.Hours,
                row is { State: not "Open" } ? row.Hours : 0, day.Slot, day.HasClass, status,
                row?.WindowId == null ? null : row.At, row?.CheckoutAt);
        }).ToList();

        Audit("Belge çıktısı", plan.Id, $"{kind}; {year}/{month}");
        await db.SaveChangesAsync();
        return View(new ProgramPrintPage
        {
            Kind = kind, Participation = participation, Plan = plan, AdvisorName = advisorName, ApprovedByName = approvedByName,
            StudentName = Snapshot("Name", participation.Student.Name),
            Department = Snapshot("Department", participation.Student.Department),
            Unit = Snapshot("Unit", participation.Unit),
            GeneratedAt = now, Days = lines
        });
    }

    [HttpGet]
    public async Task<IActionResult> Report(int year, int? month, Guid? student, string? department, Guid? advisor, bool? active, bool export = false,DateOnly? programStart=null,DateOnly? programEnd=null,DateOnly? workDate=null,string? leaveState=null,bool? completed=null,decimal? minHours=null,string? attendance=null,bool risk=false)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12) return BadRequest();
        var q = Scoped;
        if (student != null) q=q.Where(p=>p.StudentId==student); if(department!=null) q=q.Where(p=>p.Student.Department==department); if(advisor!=null) q=q.Where(p=>p.AdvisorId==advisor); if(active!=null) q=q.Where(p=>p.Student.Active==active);
        if(programStart!=null)q=q.Where(p=>p.Start>=programStart);if(programEnd!=null)q=q.Where(p=>p.End!=null&&p.End<=programEnd);
        if(workDate!=null)q=q.Where(p=>db.Days.Any(d=>d.Plan.ParticipationId==p.Id&&d.Date==workDate));
        if(!string.IsNullOrWhiteSpace(leaveState))q=q.Where(p=>db.Leaves.Any(l=>l.ParticipationId==p.Id&&l.State==leaveState));
        if(completed!=null)q=q.Where(p=>db.Tasks.Any(t=>t.ParticipationId==p.Id&&t.Completed==completed));
        var people = await q.AsNoTracking().ToListAsync(); var ids=people.Select(p=>p.Id).ToList();
        var plans=await db.Plans.Include(p=>p.Days).Where(p=>ids.Contains(p.ParticipationId)&&p.Year==year&&(month==null||p.Month==month)).AsNoTracking().ToListAsync();
        var attendanceRows=await db.Attendance.Include(a=>a.PlannedDay).Where(a=>ids.Contains(a.PlannedDay.Plan.ParticipationId)&&a.PlannedDay.Date.Year==year&&(month==null||a.PlannedDay.Date.Month==month)).AsNoTracking().ToListAsync();
        var leaves=await db.Leaves.Where(l=>ids.Contains(l.ParticipationId)).AsNoTracking().ToListAsync(); var policy=await Policy();
        var tasks=await db.Tasks.Where(t=>ids.Contains(t.ParticipationId)).AsNoTracking().ToListAsync();
        var rows=new List<string[]>();
        foreach(var plan in plans) {
            var p=people.Single(p=>p.Id==plan.ParticipationId); var days=plan.Days; var done=attendanceRows.Where(a=>a.State!="Open"&&a.Hours>0&&days.Any(d=>d.Id==a.PlannedDayId)).ToList();
            var allowed=leaves.Where(l=>l.ParticipationId==p.Id&&l.State=="Onaylandı").ToList();
            var absent=plan.State != "Onaylandı" ? 0 : days.Count(d=>(d.Date<ProgramRules.Today(clock.GetUtcNow())||attendanceRows.Any(a=>a.PlannedDayId==d.Id&&a.State=="Corrected"&&a.Hours==0))&&!done.Any(a=>a.PlannedDayId==d.Id)&&!allowed.Any(l=>l.Start<=d.Date&&l.End>=d.Date));
            using var snapshot=JsonDocument.Parse(plan.ProfileSnapshot); string Snap(string key,string fallback)=>snapshot.RootElement.TryGetProperty(key,out var value)?value.ToString():fallback;
            var own=leaves.Where(l=>l.ParticipationId==p.Id).ToList(); var used=ProgramRules.Used(own); var pending=own.Where(l=>l.Type=="İzin"&&l.State=="Bekliyor").Sum(l=>l.Days);
            var warning=ProgramRules.Warning(used,pending,policy,absent,ProgramLeaveRules.Entitlement(p));var total=done.Sum(a=>a.Hours);
            if(minHours!=null&&total<minHours||attendance=="Var"&&done.Count==0||attendance=="Yok"&&absent==0||risk&&warning=="")continue;
            rows.Add([access.Manager||access.Role=="STUDENT"?Snap("TcNo",p.Student.TcNo):"Gizli",Snap("Name",p.Student.Name),access.Manager||access.Role=="STUDENT"?Snap("Iban",p.Student.Iban):"Gizli",Snap("Department",p.Student.Department),Snap("Unit",p.Unit),$"{plan.Year}-{plan.Month:00}",string.Join(" ",days.OrderBy(d=>d.Date).Select(d=>$"{d.Date:dd}:{d.Slot}")),string.Join(" ",done.Select(a=>a.PlannedDay.Date.ToString("dd"))),total.ToString(System.Globalization.CultureInfo.InvariantCulture),days.Where(d=>allowed.Any(l=>l.Start<=d.Date&&l.End>=d.Date&&l.Type=="İzin")).Select(d=>d.Date).Distinct().Count().ToString(),absent.ToString(),used.ToString(),pending.ToString(),(ProgramLeaveRules.Entitlement(p)-used).ToString(),warning,Snap("AdvisorId",p.AdvisorId?.ToString()??"Atanmadı"),tasks.Count(t=>t.ParticipationId==p.Id&&!t.Completed).ToString(),tasks.Count(t=>t.ParticipationId==p.Id&&t.Completed).ToString(),p.Student.Active?"Aktif":"Pasif",plan.State]);
            var events=attendanceRows.Where(a=>days.Any(d=>d.Id==a.PlannedDayId)).OrderBy(a=>a.PlannedDay.Date).ToList();
            rows[^1]=[..rows[^1],string.Join(" ",events.Where(a=>a.State=="Open").Select(a=>a.PlannedDay.Date.ToString("dd"))),
                string.Join(" | ",events.Select(a=>$"{a.PlannedDay.Date:dd}: "+(a.WindowId==null?"Yetkili kaydı":$"Giriş {a.At.ToOffset(TimeSpan.FromHours(3)):HH:mm:ss}")+(a.CheckoutAt==null?"":$" Çıkış {a.CheckoutAt.Value.ToOffset(TimeSpan.FromHours(3)):HH:mm:ss}")+(a.State=="Open"?" (çıkış bekleniyor)":a.Hours>0?" (var)":" (yok)")))];
        }
        Audit(export?"CSV dışa aktarma":"Rapor görüntüleme","Program",$"{year}/{month}; {rows.Count} satır"); await db.SaveChangesAsync();
        string[] headers=["T.C.","Ad soyad","IBAN","Bölüm","Birim","Ay/Yıl","Planlanan günler","Gerçekleşen günler","Saat","İzinli gün","Devamsızlık","Kullanılan izin","Bekleyen izin","Kalan izin","Uyarı","Danışman","Tamamlanmamış görev","Tamamlanan görev","Öğrenci durumu","Plan durumu","Çıkış bekleyen günler","Giriş/çıkış kayıtları (Türkiye saati)"];
        if(export) { var csv=string.Join(";",headers.Select(ProgramRules.Csv))+"\r\n"+string.Join("\r\n",rows.Select(r=>string.Join(";",r.Select(ProgramRules.Csv)))); return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(),"text/csv; charset=utf-8","Iskur_rapor.csv"); }
        ViewBag.PendingExitCount=attendanceRows.Count(a=>a.State=="Open");ViewBag.Headers=headers; return View(rows);
    }
}

