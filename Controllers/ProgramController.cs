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
            context.Result=StatusCode(410,"Sabit QR ile yoklama kapatıldı. Yetkilinin ekranındaki 20 saniyede yenilenen dinamik QR kodunu okutunuz.");return;
        }
        if (!await access.Load(HttpContext.Session)) { context.Result = HttpMethods.IsGet(Request.Method) ? RedirectToAction("Index","Iskur",new { tab="login",redirect=Request.Path+Request.QueryString }) : StatusCode(401); return; }
        if(!ModelState.IsValid){ context.Result=BadRequest("İstek alanlarının biçimi geçersiz.");return; }
        await next();
    }
    private IQueryable<Participation> Scoped => access.Scope(db.Participations.Include(p => p.Student));
    private const string ProgramFaculty = "Teknoloji Fakültesi";
    private bool CanOperateQr => access.Role is "SECRETARY" or "UNIT_RESPONSIBLE" or "RESPONSIBLE_STAFF";
    private async Task<bool> CanUseQrUnit(Guid unitId)
    {
        if (!CanOperateQr) return false;
        var unit = await db.Units.AsNoTracking().SingleOrDefaultAsync(u => u.Id == unitId && u.Active && u.Faculty == ProgramFaculty);
        if (unit == null || unit.OutsideFaculty || unit.AttendanceMethod != "QR") return false;
        if(access.Role=="SECRETARY")return true;
        var today=ProgramRules.Today(clock.GetUtcNow());
        return await Scoped.AnyAsync(p=>p.Student.Active&&p.Start<=today&&(p.End==null||p.End>=today)&&
            (db.StudentUnitAssignments.Any(a=>a.ParticipationId==p.Id&&a.Kind=="Actual"&&a.UnitId==unitId&&a.From<=today&&(a.Until==null||a.Until>=today))
             || p.UnitId==unitId&&!db.StudentUnitAssignments.Any(a=>a.ParticipationId==p.Id&&a.Kind=="Actual"&&a.From<=today&&(a.Until==null||a.Until>=today))));
    }
    private void Audit(string action, object record, string detail = "", string? faculty = null) => db.Audits.Add(new() { At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(), Faculty = faculty ?? (access.Role == "SUPER" ? null : access.Faculty), RequestId = HttpContext.TraceIdentifier, Action = action, Record = record.ToString() ?? "", Detail = detail });
    private void RecordPlanRevision(MonthlyPlan plan, string action, string reason = "")
    {
        var snapshot=JsonSerializer.Serialize(new {
            plan.Year,plan.Month,plan.State,plan.Explanation,plan.ProfileSnapshot,
            Days=plan.Days.OrderBy(d=>d.Date).Select(d=>new{d.Date,d.Slot,d.Hours,d.HasClass,d.StartTime,d.EndTime}),
            Exclusions=plan.Exclusions.OrderBy(e=>e.Date).Select(e=>new{e.Date,e.Reason})
        });
        db.PlanRevisions.Add(new(){PlanId=plan.Id,Version=plan.Version,Action=action,State=plan.State,SnapshotJson=snapshot,Reason=reason,ActorId=access.ActorId,At=clock.GetUtcNow()});
    }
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
        if(access.Role!="SECRETARY"||faculty!=ProgramFaculty||!Text(name,150))return StatusCode(403);
        if(kind=="department"){var item=await DepartmentFor(faculty,name);item.Active=active;}
        else return BadRequest("Birimler tarihli sorumluluk ekranından oluşturulur.");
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
        if(access.Role is not ("STUDENT" or "SECRETARY"))return StatusCode(403);
        var leave=await db.Leaves.SingleOrDefaultAsync(l=>l.Id==id&&Scoped.Select(p=>p.Id).Contains(l.ParticipationId));
        if(leave?.DocumentPath==null||Path.GetFileName(leave.DocumentPath)!=leave.DocumentPath)return NotFound();
        var path=Path.Combine(env.ContentRootPath,"App_Data","leave-documents",leave.DocumentPath);if(!System.IO.File.Exists(path))return NotFound();
        Audit("İzin belgesi indirme",id);await db.SaveChangesAsync();return PhysicalFile(path,"application/octet-stream",leave.DocumentName??"belge");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> SaveStaff(string username,string fullName,string role,string faculty,string? department,string? password,bool active=true)
        => System.Threading.Tasks.Task.FromResult<IActionResult>(access.Role=="SUPER"
            ? StatusCode(410,"Eski personel yetkilendirme ekranı kapatıldı. Birim ve sorumlu yönetimindeki tarihli rol atamalarını kullanınız.")
            : StatusCode(403));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportLegacy([FromServices] ProgramLegacyBridge bridge)
    {
        if(access.Role!="SECRETARY")return StatusCode(403);
        var result=await bridge.ImportAsync(ProgramFaculty);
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
        ViewBag.Staff=await accounts.Staff.Where(s=>s.IsActive&&s.Faculty==ProgramFaculty&&(access.Role=="SUPER"||access.Role=="SECRETARY"||s.Id==access.ActorId)).Select(s=>new StaffOption(s.Id,s.FullName,s.Role,s.Department,s.Faculty)).ToListAsync();
        var monthStart = new DateOnly(y, m, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var datedStaff=access.Role is "UNIT_RESPONSIBLE" or "RESPONSIBLE_STAFF";
        var accessByDate=new Dictionary<DateOnly,HashSet<Guid>>();
        if(datedStaff)
            foreach(var offset in Enumerable.Range(-7,monthEnd.DayNumber-monthStart.DayNumber+15))
            {
                var date=monthStart.AddDays(offset);
                accessByDate[date]=(await access.Scope(db.Participations,date).Select(p=>p.Id).ToListAsync()).ToHashSet();
            }
        bool VisibleOn(Guid participantId,DateOnly date)=>!datedStaff||accessByDate.TryGetValue(date,out var allowed)&&allowed.Contains(participantId);
        var q = datedStaff
            ? db.Participations.Include(p=>p.Student).Where(p=>p.Student.Faculty==ProgramFaculty)
            : Scoped;
        if (student != null) q = q.Where(p => p.StudentId == student);
        if (!string.IsNullOrWhiteSpace(department)) { var selectedDepartment=department.Trim(); q = q.Where(p => p.Student.Department == selectedDepartment); }
        if (advisor != null) q = q.Where(p => p.AdvisorId == advisor);
        if (active != null) q = q.Where(p => p.Student.Active == active);
        if(completed!=null)q=q.Where(p=>db.Tasks.Any(t=>t.ParticipationId==p.Id&&t.Completed==completed));
        if(programStart!=null)q=q.Where(p=>p.Start>=programStart);
        if(programEnd!=null)q=q.Where(p=>p.End!=null&&p.End<=programEnd);
        if(workDate!=null)q=q.Where(p=>db.Days.Any(d=>d.Plan.ParticipationId==p.Id&&d.Date==workDate));
        if(!string.IsNullOrWhiteSpace(leaveState))q=q.Where(p=>db.Leaves.Any(l=>l.ParticipationId==p.Id&&l.State==leaveState));
        var people = await q.AsNoTracking().ToListAsync();
        if(datedStaff)
        {
            people=people.Where(p=>Enumerable.Range(0,monthEnd.DayNumber-monthStart.DayNumber+1)
                .Any(offset=>VisibleOn(p.Id,monthStart.AddDays(offset)))).ToList();
            foreach(var person in people){person.Unit="Tarihsel yetki kapsamı";person.AdvisorId=null;}
        }
        ViewBag.FilterDepartments=people.Select(p=>p.Student.Department).Distinct().OrderBy(d=>d).ToList();
        ViewBag.FilterStudents=people.Select(p=>new StudentFilterOption(p.StudentId,p.Student.Name,p.Student.StudentNo)).Distinct().ToList();
        var ids = people.Select(p => p.Id).ToList();
        var studentIds = people.Select(p => p.StudentId).Distinct().ToList();
        var plans = await db.Plans.Include(p => p.Days).Include(p=>p.Exclusions).Where(p => ids.Contains(p.ParticipationId) && p.Year == y && p.Month == m).AsNoTracking().ToListAsync();
        if(datedStaff)
        {
            foreach(var plan in plans)
            {
                var allDaysVisible=plan.Days.All(d=>VisibleOn(plan.ParticipationId,d.Date));
                plan.Days=plan.Days.Where(d=>VisibleOn(plan.ParticipationId,d.Date)).ToList();
                plan.Exclusions=plan.Exclusions.Where(e=>VisibleOn(plan.ParticipationId,e.Date)).ToList();
                if(!allDaysVisible)plan.Explanation="";
            }
            plans=plans.Where(p=>p.Days.Count>0).ToList();
        }
        var visiblePlanIds = plans.Select(p => p.Id).ToList();
        var planReviewNotes = access.Role is "SECRETARY" or "STUDENT"
            ? await db.PlanRevisions.AsNoTracking()
                .Where(r => visiblePlanIds.Contains(r.PlanId) && r.Action == "RevisionRequested")
                .Select(r => new ProgramPlanReviewNote(r.PlanId, r.Version, r.Reason, r.At))
                .ToListAsync()
            : [];
        var adjacentDays = await db.Days.Where(d => ids.Contains(d.Plan.ParticipationId) && (d.Date >= monthStart.AddDays(-7) && d.Date < monthStart || d.Date > monthEnd && d.Date <= monthEnd.AddDays(7)))
            .Select(d => new AdjacentWorkDay(d.Plan.ParticipationId, d.Date)).AsNoTracking().ToListAsync();
        var academicEvents = await db.AcademicEvents.Where(e => ids.Contains(e.ParticipationId) && e.Date.Year == y && e.Date.Month == m).AsNoTracking().OrderBy(e => e.Date).ThenBy(e => e.StartTime).ToListAsync();
        var tasks = db.Tasks.Include(t => t.Evaluations).Where(t => ids.Contains(t.ParticipationId));
        if (completed != null) tasks = tasks.Where(t => t.Completed == completed);
        var taskRows=await tasks.AsNoTracking().ToListAsync();
        var leaveRows=await db.Leaves.Where(l=>ids.Contains(l.ParticipationId)).AsNoTracking().ToListAsync();
        var noticeRows=await db.Notices.Where(n=>ids.Contains(n.ParticipationId)).AsNoTracking().ToListAsync();
        var attendanceRows=await db.Attendance.Include(a=>a.PlannedDay).ThenInclude(d=>d.Plan).Where(a=>ids.Contains(a.PlannedDay.Plan.ParticipationId)).AsNoTracking().ToListAsync();
        DateOnly LocalDate(DateTime utc)=>DateOnly.FromDateTime(DateTime.SpecifyKind(utc,DateTimeKind.Utc).AddHours(3));
        if(datedStaff)
        {
            adjacentDays=adjacentDays.Where(d=>VisibleOn(d.ParticipationId,d.Date)).ToList();
            academicEvents=academicEvents.Where(e=>VisibleOn(e.ParticipationId,e.Date)).ToList();
            leaveRows=leaveRows.Where(l=>l.End>=l.Start&&l.End.DayNumber-l.Start.DayNumber<=45&&
                Enumerable.Range(0,l.End.DayNumber-l.Start.DayNumber+1).All(offset=>VisibleOn(l.ParticipationId,l.Start.AddDays(offset)))).ToList();
            noticeRows=noticeRows.Where(n=>VisibleOn(n.ParticipationId,n.Date)).ToList();
            attendanceRows=attendanceRows.Where(a=>VisibleOn(a.PlannedDay.Plan.ParticipationId,a.PlannedDay.Date)).ToList();
            taskRows=taskRows.Where(t=>VisibleOn(t.ParticipationId,LocalDate(t.AssignedAt))&&VisibleOn(t.ParticipationId,t.Due)).ToList();
            foreach(var task in taskRows)task.Evaluations=task.Evaluations.Where(e=>VisibleOn(task.ParticipationId,LocalDate(e.At))).ToList();
        }
        var assignedUnitIds = people.Where(p => p.UnitId != null).Select(p => p.UnitId!.Value).ToList();
        if(datedStaff)assignedUnitIds=await db.UnitStaffAssignments.AsNoTracking().Where(a=>a.StaffId==access.ActorId&&a.From<=today&&(a.Until==null||a.Until>=today)).Select(a=>a.UnitId).Distinct().ToListAsync();
        var units = await db.Units.Where(u => u.Faculty == ProgramFaculty && (access.Role=="SUPER"||access.Role=="SECRETARY"||assignedUnitIds.Contains(u.Id))).AsNoTracking().OrderBy(u => u.Name).ToListAsync();
        var result = new ProgramDashboard { QrToday=today, WorkUnits = units, SelectedView=ProgramWorkspace.Normalize(Request.Query["view"].ToString()), Role = access.Role, StaffTitle = access.Title, Year = y, Month = m, Students = people, Plans = plans, PlanReviewNotes = planReviewNotes, AcademicEvents = academicEvents,
            PlanChangeRequests = datedStaff?[]:(await db.PlanChangeRequests.AsNoTracking().Where(r=>ids.Contains(r.Plan.ParticipationId)&&r.Plan.Year==y&&r.Plan.Month==m&&r.State=="Bekliyor").ToListAsync()).OrderByDescending(r=>r.SubmittedAt).ToList(),
            Trainings = await db.Trainings.AsNoTracking().Where(t=>t.Faculty==ProgramFaculty&&t.Date.Year==y&&t.Date.Month==m).OrderBy(t=>t.Date).ToListAsync(),
            CourseDeclarations = datedStaff?[]:await db.CourseDeclarations.AsNoTracking().Where(d=>ids.Contains(d.ParticipationId)&&d.WithdrawnAt==null).ToListAsync(),
            WeeklyClasses = datedStaff?[]:await db.WeeklyClasses.AsNoTracking().Where(c => studentIds.Contains(c.StudentId)).ToListAsync(),
            AdjacentWorkDays = adjacentDays,
            Campuses = await db.Campuses.AsNoTracking().Where(c => db.FacultyCampuses.Any(f => f.CampusId == c.Id && (access.Role == "SUPER" || f.Faculty == access.Faculty))).OrderBy(c => c.Name).ToListAsync(),
            FacultyCampuses = await db.FacultyCampuses.AsNoTracking().Where(f => access.Role == "SUPER" || f.Faculty == access.Faculty).OrderBy(f => f.Faculty).ToListAsync(),
            AttendanceAudits = access.Manager ? await db.Audits.AsNoTracking().Where(a => (access.Role == "SUPER" || a.Faculty == access.Faculty) && (a.Action.StartsWith("QR ") || a.Action.StartsWith("Devam ") || a.Action.StartsWith("Yerleşke "))).OrderByDescending(a => a.Id).Take(100).ToListAsync() : [],
            Assignments=datedStaff?[]:await db.Assignments.Where(a=>ids.Contains(a.ParticipationId)).AsNoTracking().ToListAsync(),
            AccountProfile=access.Role=="STUDENT"?await db.Students.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==access.ProgramStudentId):null,
            AwaitingParticipation=access.Manager?await db.Students.AsNoTracking().Where(s=>s.Faculty==ProgramFaculty&&!db.Participations.Any(p=>p.StudentId==s.Id)).ToListAsync():[],
            Leaves = leaveRows,
            Tasks = taskRows, Notices = noticeRows,
            Attendance = attendanceRows,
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
        if(access.Role!="SECRETARY"||start==default)return StatusCode(403);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var person=await db.Students.SingleOrDefaultAsync(s=>s.Id==studentId&&s.Faculty==ProgramFaculty);
        if(person==null)return NotFound();
        if(await db.Participations.AnyAsync(p=>p.StudentId==studentId))return Conflict("Bu öğrenci için katılım zaten var. Yeni dönem işlemini kullanınız.");
        db.Participations.Add(new(){Student=person,Start=start,IsReserve=isReserve,Decision="Yetkili tarafından başlangıç tarihi doğrulanarak açıldı."});
        Audit("İlk katılım",studentId,start.ToString("yyyy-MM-dd"));await db.SaveChangesAsync();await tx.CommitAsync();return Done("Hesaba bağlı ilk katılım açıldı.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(string tcNo, string studentNo, string name, string faculty, string department, string email, string phone, string iban, DateOnly start, bool isReserve=false)
    {
        if (access.Role != "SECRETARY" || faculty != ProgramFaculty) return StatusCode(403);
        var person = new ProgramStudent { TcNo = tcNo, StudentNo = studentNo, Name = name, Faculty = faculty, Department = department, Email = email?.Trim().ToLowerInvariant() ?? "", Phone = phone, Iban = TurkishIban.Normalize(iban), RegistrationYear = start.Year };
        var validation = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(person, new(person), validation, true) || !System.Text.RegularExpressions.Regex.IsMatch(tcNo ?? "", @"^[1-9][0-9]{10}$") || !TurkishIban.IsValid(person.Iban) || start == default) return BadRequest("Profil alanları geçersiz.");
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
        if (access.Role != "SECRETARY" || start == default) return StatusCode(403);
        var p = await Scoped.SingleOrDefaultAsync(p => p.Id == id); if (p == null) return StatusCode(403);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (await db.Participations.AnyAsync(x => x.StudentId == p.StudentId && (x.End == null || x.End >= start))) return BadRequest("Önce önceki katılımı bitiriniz; dönemler çakışamaz.");
        db.Participations.Add(new() { StudentId = p.StudentId, Start = start, IsReserve = isReserve }); p.Student.Active = true; Audit("Yeni katılım", p.StudentId);
        await db.SaveChangesAsync(); await tx.CommitAsync(); return Done("Önceki kayıtlar korunarak yeni dönem açıldı.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(Guid id, string email, string phone)
    {
        if (access.Role is not ("STUDENT" or "SECRETARY")) return StatusCode(403);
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
    public Task<IActionResult> AssignUnit(Guid id, Guid unitId)
        => System.Threading.Tasks.Task.FromResult<IActionResult>(StatusCode(410,"Eski birim atama işlemi kapatıldı. Tarihli birim ataması ekranını kullanınız."));

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Assign(Guid id, string? unit, Guid? advisor)
        => System.Threading.Tasks.Task.FromResult<IActionResult>(StatusCode(410,"Eski danışman/birim ataması kapatıldı. Tarihli sorumluluk atamalarını kullanınız."));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EndPeriod(Guid id, DateOnly end, string decision)
    {
        if (access.Role != "SECRETARY" || !Text(decision)) return StatusCode(403);
        var p = await Scoped.SingleOrDefaultAsync(p => p.Id == id); if (p == null) return StatusCode(403);
        if (end < p.Start || p.End != null) return BadRequest("Dönem kapanmış veya tarih geçersiz.");
        if (await db.Attendance.AnyAsync(a => a.PlannedDay.Plan.ParticipationId == id && a.PlannedDay.Date > end)) return BadRequest("Bitiş tarihinden sonra gerçekleşmiş devam kaydı var.");
        p.End = end; p.PlannedEnd ??= end; p.Decision = decision; p.Student.Active = false; Audit("Yetkili dönem bitirme kararı", id, decision);
        await db.SaveChangesAsync(); return Done("Yetkili kararı kaydedildi; geçmiş silinmedi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPlannedEnd(Guid id, DateOnly plannedEnd, string reason)
    {
        if(access.Role!="SECRETARY")return StatusCode(403);
        if(!Text(reason)||plannedEnd.Year is < 2000 or > 2100)return BadRequest("Planlanan bitiş tarihi ve gerekçe zorunludur.");
        var p=await Scoped.SingleOrDefaultAsync(p=>p.Id==id);
        if(p==null)return StatusCode(403);
        if(plannedEnd<p.Start||p.End!=null&&plannedEnd<p.End)return BadRequest("Planlanan bitiş katılım başlangıcından veya gerçekleşmiş bitişten önce olamaz.");
        if(await db.Days.AnyAsync(d=>d.Plan.ParticipationId==id&&d.Plan.State=="Onaylandı"&&d.Date>plannedEnd))
            return Conflict("Yeni bitiş tarihinden sonra onaylı çalışma planı var; önce yetkili plan düzeltmesi gerekir.");
        var before=p.PlannedEnd;p.PlannedEnd=plannedEnd;
        Audit("Planlanan dönem bitişi",id,JsonSerializer.Serialize(new{Previous=before,Current=plannedEnd,Reason=reason.Trim()}));
        await db.SaveChangesAsync();return Done("Planlanan bitiş kaydedildi; son ay izin kuralı bu tarihe göre uygulanır.");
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
        if(await db.AcademicEvents.AnyAsync(e=>e.ParticipationId==participationId&&e.Date==date&&e.Id!=eventId&&e.StartTime<endTime&&e.EndTime>startTime))
            return Conflict("Bu saatlerde başka bir ders veya sınav kaydı var.");
        var conflictingPlan=await db.Days.AsNoTracking().Where(d=>d.Plan.ParticipationId==participationId&&d.Plan.State=="Onaylandı"&&d.Date==date).ToListAsync();
        if(kind=="Exam"&&conflictingPlan.Count>0)return Conflict("Sınav tarihinde onaylı çalışma planı var; önce plan düzeltmesi gerekir.");
        if(kind=="Class"&&conflictingPlan.Any(d=>d.StartTime==null||d.EndTime==null?d.Slot=="Tam":d.StartTime<endTime&&d.EndTime>startTime))
            return Conflict("Ders saati onaylı çalışma planıyla çakışıyor; önce plan düzeltmesi gerekir.");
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
        if (!await db.Participations.AnyAsync(p => p.Id == item.ParticipationId && p.Student.Active
            && item.Date >= p.Start && (p.End == null || item.Date <= p.End)))
            return Conflict("Pasif veya bitmiş katılımın ders ve sınav kaydı değiştirilemez.");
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
        if (access.Role is not ("STUDENT" or "SECRETARY")) return StatusCode(403);
        var p = await Scoped.SingleOrDefaultAsync(p => p.Id == id); if (p == null || !p.Student.Active) return StatusCode(403);
        if (dates.Length != slots.Length || dates.Length != classes.Length || dates.Length > 31 || (explanation?.Length ?? 0) > 2000) return BadRequest();
        var hasCatalog=await db.CourseDeclarations.AnyAsync(d=>d.ParticipationId==id&&d.WithdrawnAt==null);
        var weekly = await db.WeeklyClasses.AsNoTracking().Where(c => c.StudentId == p.StudentId).ToDictionaryAsync(c => c.Weekday);
        if (!hasCatalog&&weekly.Count != 5) return BadRequest("Önce ders/şube beyanını veya profilinizdeki haftalık ders formunu tamamlayınız.");
        var academicEvents=await db.AcademicEvents.AsNoTracking()
            .Where(e=>e.ParticipationId==id&&e.Date.Year==year&&e.Date.Month==month).ToListAsync();
        var classesByDate=academicEvents.Where(e=>e.Kind=="Class").GroupBy(e=>e.Date).ToDictionary(g=>g.Key,g=>g.ToList());
        var occupiedClassDates=classesByDate.Where(g=>g.Value.Any(e=>e.StartTime<new TimeOnly(12,0)&&e.EndTime>new TimeOnly(8,0))&&g.Value.Any(e=>e.StartTime<new TimeOnly(17,0)&&e.EndTime>new TimeOnly(13,0))).Select(g=>g.Key).ToHashSet();
        var selections = dates.Select((d,i) => new PlanSelection(d, slots[i], hasCatalog?classesByDate.ContainsKey(d):weekly.TryGetValue((int)d.DayOfWeek, out var c) && (c.MorningClass || c.AfternoonClass))).ToList(); var policy = await Policy();
        var now = clock.GetUtcNow();
        var monthAccessError = ProgramRules.ValidatePlanMonthAccess(year, month, policy, now,
            access.Role == "SECRETARY");
        var todayForMonth = ProgramRules.Today(now);
        // A secretary's explicit request permits only that student's response to the
        // existing plan. It never reopens a past month or an unrelated plan.
        var requestedEditWindow = access.Role == "STUDENT" && monthAccessError is not null &&
            year is >= 2000 and <= 2100 && month is >= 1 and <= 12 &&
            new DateOnly(year, month, 1) >= new DateOnly(todayForMonth.Year, todayForMonth.Month, 1) &&
            await db.Plans.AsNoTracking().AnyAsync(x => x.ParticipationId == id &&
                x.Year == year && x.Month == month && x.State == "Düzenleme İstendi");
        var holidays=await db.Holidays.ToListAsync();
        var error = ProgramRules.ValidatePlan(p,year,month,selections,holidays,policy,now,
            access.Role=="SECRETARY"||requestedEditWindow,declaration,explanation,exams,
            hasCatalog?null:weekly,hasCatalog?occupiedClassDates:null);
        if (error != null) return BadRequest(error);
        if(hasCatalog)
        {
            var blocked=holidays.Select(h=>h.Date).Concat(exams??[]).Concat(occupiedClassDates).ToHashSet();
            foreach(var selected in selections.Where(s=>s.HasClass))
            {
                var monday=AttendanceService.Monday(selected.Date);
                var emptyDates=Enumerable.Range(0,5).Select(offset=>monday.AddDays(offset))
                    .Where(d=>d.Year==year&&d.Month==month&&d>=p.Start&&(p.End==null||d<=p.End)&&!blocked.Contains(d)&&!classesByDate.ContainsKey(d)).ToHashSet();
                if(emptyDates.Count>0&&!dates.Any(emptyDates.Contains))return BadRequest("Bu haftada derssiz gün varken önce en az bir derssiz çalışma tarihi seçiniz.");
            }
        }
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
        for(var i=0;i<dates.Length;i++)
        {
            if(academicEvents.Any(e=>e.Date==dates[i]&&e.Kind=="Exam"))return BadRequest($"{dates[i]:dd.MM.yyyy} sınav tarihi olarak beyan edildi; çalışma seçilemez.");
            if(academicEvents.Any(e=>e.Date==dates[i]&&e.Kind=="Class"&&times[i].Start<e.EndTime&&times[i].End>e.StartTime))
                return BadRequest($"{dates[i]:dd.MM.yyyy} çalışma saatleri beyan edilen dersle çakışıyor.");
        }
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var plan = await db.Plans.Include(x => x.Days).Include(x=>x.Exclusions).SingleOrDefaultAsync(x => x.ParticipationId == id && x.Year == year && x.Month == month);
        var resubmission = plan?.State == "Düzenleme İstendi";
        if (requestedEditWindow && !resubmission)
            return Conflict("Düzenleme isteği değişti; planı yenileyerek tekrar deneyiniz.");
        if (resubmission && access.Role != "STUDENT") return StatusCode(403);
        if(await db.MonthlyCloses.AnyAsync(c=>c.Faculty==ProgramFaculty&&c.Year==year&&c.Month==month&&c.State=="Locked"))
            return Conflict("Kapanmış ayın çalışma planı değiştirilemez.");
        if (plan != null && plan.State!="Onaylandı" && await db.Attendance.AnyAsync(a => a.PlannedDay.PlanId == plan.Id)) return BadRequest("Devam kaydı bulunan plan değiştirilemez.");
        if (plan != null && plan.State!="Onaylandı" && await db.Leaves.AnyAsync(l => l.ParticipationId == id && (l.State == "Bekliyor" || l.State == "Onaylandı") && l.Start <= new DateOnly(year,month,1).AddMonths(1).AddDays(-1) && l.End >= new DateOnly(year,month,1))) return BadRequest("Bu ayın izin talepleri varken plan değiştirilemez.");
        var other = await db.Days.AsNoTracking()
            .Where(d => d.Plan.ParticipationId == id && (d.Plan.Year != year || d.Plan.Month != month) && d.Plan.State != "Reddedildi")
            .Select(d => new { d.Date, d.Hours }).ToListAsync();
        var allWork = other.Select(d => new ProgramRules.WorkAllocation(d.Date, d.Hours))
            .Concat(selections.Select((d, i) => new ProgramRules.WorkAllocation(d.Date, ProgramRules.Hours(d.Slot, policy.DailyHours))))
            .ToList();
        if (ProgramRules.ValidateWeeklyCapacity(allWork) is string capacityError) return BadRequest(capacityError);
        var approvedLeaveDates = await db.Leaves.AsNoTracking()
            .Where(l => l.ParticipationId == id && l.State == "Onaylandı" && l.Type == "İzin")
            .Select(l => new { l.Start, l.End }).ToListAsync();
        var leaveDates = approvedLeaveDates.SelectMany(l => Enumerable.Range(0, l.End.DayNumber - l.Start.DayNumber + 1)
            .Select(offset => l.Start.AddDays(offset)));
        var trainingDates = await db.Set<TrainingAttendance>().AsNoTracking()
            .Where(a => a.ParticipationId == id).Select(a => a.Training.Date).ToListAsync();
        if (ProgramRules.ValidateProgramDateLimit(allWork.Select(d => d.Date), trainingDates, leaveDates) is string limitError) return BadRequest(limitError);
        if(plan?.State=="Onaylandı")
        {
            var protectedIds=await db.Attendance.AsNoTracking().Where(a=>a.PlannedDay.PlanId==plan.Id).Select(a=>a.PlannedDayId).ToListAsync();
            var protectedLeaveDates=await db.Leaves.AsNoTracking()
                .Where(l=>l.ParticipationId==id&&l.State=="Onaylandı"&&l.Start<=new DateOnly(year,month,1).AddMonths(1).AddDays(-1)&&l.End>=new DateOnly(year,month,1))
                .Select(l=>new{l.Start,l.End}).ToListAsync();
            var today=ProgramRules.Today(clock.GetUtcNow());
            bool Protected(DateOnly date)=>date<=today||protectedLeaveDates.Any(l=>l.Start<=date&&l.End>=date);
            foreach(var old in plan.Days.Where(d=>Protected(d.Date)||protectedIds.Contains(d.Id)))
            {
                var index=selections.FindIndex(s=>s.Date==old.Date);
                if(index<0||selections[index].Slot!=old.Slot||times[index].Start!=old.StartTime||times[index].End!=old.EndTime)
                    return Conflict("Geçmiş, izinli veya devam kanıtı olan plan günü değiştirilemez.");
            }
            if(selections.Any(s=>s.Date<=today&&!plan.Days.Any(d=>d.Date==s.Date)))
                return Conflict("Geçmiş tarihe yeni çalışma günü eklenemez.");
            if(await db.PlanChangeRequests.AnyAsync(r=>r.PlanId==plan.Id&&r.State=="Bekliyor"))
                return Conflict("Bu plan için bekleyen düzeltme talebi var; önce karar verilmelidir.");
            var proposal=new ProgramPlanChangeSnapshot(
                selections.Select((d,i)=>new ProgramPlanChangeDay(d.Date,d.Slot,d.HasClass,ProgramRules.Hours(d.Slot,policy.DailyHours),times[i].Start,times[i].End)).ToList(),
                (exams??[]).Distinct().ToList(),explanation?.Trim()??"");
            var request=new ProgramPlanChangeRequest{PlanId=plan.Id,BaseVersion=plan.Version,SnapshotJson=JsonSerializer.Serialize(proposal),Reason=proposal.Explanation,SubmittedBy=access.ActorId,SubmittedAt=clock.GetUtcNow()};
            db.PlanChangeRequests.Add(request);
            Audit("Plan düzeltme talebi",request.Id,JsonSerializer.Serialize(new{request.PlanId,request.BaseVersion,request.Reason}));
            await db.SaveChangesAsync();await tx.CommitAsync();
            return Done("Düzeltme talebi gönderildi; onaylı plan karar verilene kadar geçerlidir.");
        }
        if (plan == null) { plan = new() { ParticipationId = id, Year = year, Month = month }; db.Plans.Add(plan); }
        else {
            if(!await db.PlanRevisions.AnyAsync(r=>r.PlanId==plan.Id&&r.Version==plan.Version))RecordPlanRevision(plan,"LegacyBaseline","İlk sürüm kaydı; mevcut plan korunarak düzenlendi");
            Audit("Önceki plan", plan.Id, JsonSerializer.Serialize(plan.Days.Select(d => new { d.Date,d.Slot,d.Hours,d.StartTime,d.EndTime })));
            db.Days.RemoveRange(plan.Days);db.Exclusions.RemoveRange(plan.Exclusions);plan.Version++;
        }
        plan.Exclusions=(exams??[]).Distinct().Select(d=>new PlanExcludedDay{Date=d}).ToList();
        plan.Days = selections.Select((d, i) => new PlannedDay { Date = d.Date, Slot = d.Slot, HasClass = d.HasClass, Hours = ProgramRules.Hours(d.Slot,policy.DailyHours), StartTime = times[i].Start, EndTime = times[i].End }).ToList();
        // Replacement rows already have GUID keys; explicitly mark them as new.
        db.Days.AddRange(plan.Days);
        db.Exclusions.AddRange(plan.Exclusions);
        plan.State = "Bekliyor"; plan.ApprovedBy = null; plan.Explanation = explanation ?? ""; plan.ChangedAt = clock.GetUtcNow().UtcDateTime;
        plan.ProfileSnapshot = JsonSerializer.Serialize(new { p.Student.Name,p.Student.TcNo,p.Student.Iban,p.Student.Department,p.Unit,p.AdvisorId });
        RecordPlanRevision(plan,resubmission?"Resubmitted":"Submitted",explanation??"");
        Audit(resubmission?"Plan yeniden gönderildi":"Aylık plan kaydı",plan.Id);
        await db.SaveChangesAsync(); await tx.CommitAsync();
        return Done(resubmission?"Düzenlenen plan yeniden onaya gönderildi.":"Aylık plan onay için kaydedildi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestPlanEdit(Guid id, string? note)
    {
        if (access.Role != "SECRETARY") return StatusCode(403);
        if (!Text(note)) return BadRequest("Düzenleme isteği için 1–2000 karakterlik gerekçe giriniz.");
        var reason = note!.Trim();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var plan = await db.Plans.Include(p => p.Days).Include(p => p.Exclusions)
            .Include(p => p.Participation).ThenInclude(p => p.Student)
            .SingleOrDefaultAsync(p => p.Id == id && Scoped.Select(s => s.Id).Contains(p.ParticipationId));
        if (plan is null) return StatusCode(403);
        if (plan.State != "Bekliyor") return Conflict("Yalnız bekleyen ilk plan için düzenleme istenebilir.");
        if (!plan.Participation.Student.Active || plan.Participation.End is not null)
            return Conflict("Pasif katılımın planı düzenlemeye gönderilemez.");
        if (await db.MonthlyCloses.AnyAsync(c => c.Faculty == ProgramFaculty &&
                c.Year == plan.Year && c.Month == plan.Month && c.State == "Locked"))
            return Conflict("Kapanmış ayın planı değiştirilemez.");
        if (await db.Attendance.AnyAsync(a => a.PlannedDay.PlanId == plan.Id))
            return Conflict("Devam kanıtı bulunan plan düzenlemeye gönderilemez.");
        if (!await db.PlanRevisions.AnyAsync(r => r.PlanId == plan.Id && r.Version == plan.Version))
            RecordPlanRevision(plan, "LegacyBaseline", "İlk değerlendirme öncesi mevcut plan");
        plan.Version++;
        plan.State = "Düzenleme İstendi";
        plan.ApprovedBy = null;
        plan.ChangedAt = clock.GetUtcNow().UtcDateTime;
        RecordPlanRevision(plan, "RevisionRequested", reason);
        Audit("Plan düzenleme istendi", plan.Id,
            JsonSerializer.Serialize(new { plan.Version, Reason = reason }));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Done("Düzenleme gerekçesi öğrenciye iletildi; güncel plan yeniden gönderilene kadar onay beklemez.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApprovePlan(Guid id, bool approve, string? note)
    {
        if (access.Role != "SECRETARY") return StatusCode(403);
        if ((note?.Length ?? 0) > 2000) return BadRequest("Değerlendirme notu en fazla 2000 karakter olabilir.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var plan = await db.Plans.Include(p=>p.Participation).ThenInclude(p=>p.Student).Include(p=>p.Days).Include(p=>p.Exclusions).SingleOrDefaultAsync(p => p.Id == id && Scoped.Select(s => s.Id).Contains(p.ParticipationId));
        if (plan == null) return StatusCode(403);
        if (!plan.Participation.Student.Active)
            return Conflict("Pasif katılımın planı değerlendirilemez.");
        var proposed=await db.PlanChangeRequests.SingleOrDefaultAsync(r=>r.PlanId==id&&r.State=="Bekliyor");
        if(plan.State=="Onaylandı"&&proposed!=null)
        {
            if(proposed.BaseVersion!=plan.Version)
            {
                proposed.State="Geçersiz";proposed.ReviewedBy=access.ActorId;proposed.ReviewedAt=clock.GetUtcNow();
                proposed.ReviewNote="Etkin plan sürümü değişti; yeni düzeltme talebi gerekir.";
                Audit("Plan düzeltme talebi geçersiz",proposed.Id,proposed.ReviewNote);
                await db.SaveChangesAsync();await tx.CommitAsync();
                return Conflict(proposed.ReviewNote);
            }
            if(await db.MonthlyCloses.AnyAsync(c=>c.Faculty==ProgramFaculty&&c.Year==plan.Year&&c.Month==plan.Month&&c.State=="Locked"))
                return Conflict("Kapanmış ayın çalışma planı değiştirilemez.");
            if(!approve)
            {
                if(!Text(note))return BadRequest("Düzeltme talebini reddederken gerekçe giriniz.");
                proposed.State="Reddedildi";proposed.ReviewedBy=access.ActorId;proposed.ReviewedAt=clock.GetUtcNow();proposed.ReviewNote=note!.Trim();
                Audit("Plan düzeltme talebi reddi",proposed.Id,note.Trim());
                await db.SaveChangesAsync();await tx.CommitAsync();return Done("Düzeltme talebi reddedildi; eski onaylı plan geçerlidir.");
            }
            ProgramPlanChangeSnapshot? candidate;
            try{candidate=JsonSerializer.Deserialize<ProgramPlanChangeSnapshot>(proposed.SnapshotJson);}
            catch(JsonException){return Conflict("Düzeltme talebinin günleri okunamıyor; yetkili incelemesi gerekir.");}
            if(candidate==null||candidate.Days.Count is < 1 or > 31||candidate.Days.Select(d=>d.Date).Distinct().Count()!=candidate.Days.Count)
                return Conflict("Düzeltme talebinin günleri geçersiz.");
            if(!plan.Participation.Student.Active)return Conflict("Pasif katılımcının planı değiştirilemez.");
            var policy=await Policy();
            var selections=candidate.Days.Select(d=>new PlanSelection(d.Date,d.Slot,d.HasClass)).ToList();
            var holidays=await db.Holidays.AsNoTracking().ToListAsync();
            var hasCatalog=await db.CourseDeclarations.AnyAsync(d=>d.ParticipationId==plan.ParticipationId&&d.WithdrawnAt==null);
            var weekly=await db.WeeklyClasses.AsNoTracking().Where(c=>c.StudentId==plan.Participation.StudentId).ToDictionaryAsync(c=>c.Weekday);
            if(!hasCatalog&&weekly.Count!=5)return Conflict("Ders/şube beyanı veya haftalık ders formu artık eksik.");
            var first=new DateOnly(plan.Year,plan.Month,1);var last=first.AddMonths(1).AddDays(-1);
            var events=await db.AcademicEvents.AsNoTracking().Where(e=>e.ParticipationId==plan.ParticipationId&&e.Date>=first&&e.Date<=last).ToListAsync();
            var classesByDate=events.Where(e=>e.Kind=="Class").GroupBy(e=>e.Date).ToDictionary(g=>g.Key,g=>g.ToList());
            var occupied=classesByDate.Where(g=>g.Value.Any(e=>e.StartTime<new TimeOnly(12,0)&&e.EndTime>new TimeOnly(8,0))&&g.Value.Any(e=>e.StartTime<new TimeOnly(17,0)&&e.EndTime>new TimeOnly(13,0))).Select(g=>g.Key).ToHashSet();
            var validation=ProgramRules.ValidatePlan(plan.Participation,plan.Year,plan.Month,selections,holidays,policy,clock.GetUtcNow(),true,true,candidate.Explanation,candidate.Exams,hasCatalog?null:weekly,hasCatalog?occupied:null);
            if(validation!=null)return Conflict(validation);
            foreach(var day in candidate.Days)
            {
                var timeError=ProgramRules.ValidateWorkTime(day.StartTime,day.EndTime,ProgramRules.Hours(day.Slot,policy.DailyHours),day.Slot);
                if(timeError!=null||day.Hours!=ProgramRules.Hours(day.Slot,policy.DailyHours))return Conflict($"{day.Date:dd.MM.yyyy} çalışma süresi geçersiz: {timeError}");
                if(events.Any(e=>e.Date==day.Date&&e.Kind=="Exam"))return Conflict($"{day.Date:dd.MM.yyyy} sınav tarihi; çalışma onaylanamaz.");
                if(events.Any(e=>e.Date==day.Date&&e.Kind=="Class"&&CourseScheduleRules.Overlaps(day.StartTime,day.EndTime,e.StartTime,e.EndTime)))
                    return Conflict($"{day.Date:dd.MM.yyyy} çalışma ve ders saati çakışıyor.");
            }
            var evidenceIds=await db.Attendance.AsNoTracking().Where(a=>a.PlannedDay.PlanId==plan.Id).Select(a=>a.PlannedDayId).ToListAsync();
            var approvedLeaves=await db.Leaves.AsNoTracking().Where(l=>l.ParticipationId==plan.ParticipationId&&l.State=="Onaylandı").Select(l=>new{l.Start,l.End,l.Type}).ToListAsync();
            var today=ProgramRules.Today(clock.GetUtcNow());
            bool Protected(DateOnly date)=>date<=today||approvedLeaves.Any(l=>l.Start<=date&&l.End>=date);
            foreach(var old in plan.Days.Where(d=>Protected(d.Date)||evidenceIds.Contains(d.Id)))
            {
                var newer=candidate.Days.FirstOrDefault(d=>d.Date==old.Date);
                if(newer==null||newer.Slot!=old.Slot||newer.StartTime!=old.StartTime||newer.EndTime!=old.EndTime||newer.Hours!=old.Hours)
                    return Conflict("Geçmiş, izinli veya devam kanıtı olan plan günü değiştirilemez.");
            }
            if(candidate.Days.Any(d=>d.Date<=today&&!plan.Days.Any(old=>old.Date==d.Date)))return Conflict("Geçmiş tarihe çalışma günü eklenemez.");
            var other=await db.Days.AsNoTracking().Where(d=>d.Plan.ParticipationId==plan.ParticipationId&&d.PlanId!=plan.Id&&d.Plan.State!="Reddedildi")
                .Select(d=>new{d.Date,d.Hours}).ToListAsync();
            var allWork=other.Select(d=>new ProgramRules.WorkAllocation(d.Date,d.Hours)).Concat(candidate.Days.Select(d=>new ProgramRules.WorkAllocation(d.Date,d.Hours))).ToList();
            if(ProgramRules.ValidateWeeklyCapacity(allWork) is string weeklyError)return Conflict(weeklyError);
            var trainingDates=await db.TrainingAttendance.AsNoTracking().Where(a=>a.ParticipationId==plan.ParticipationId).Select(a=>a.Training.Date).ToListAsync();
            var leaveDates=approvedLeaves.Where(l=>l.Type=="İzin").SelectMany(l=>Enumerable.Range(0,l.End.DayNumber-l.Start.DayNumber+1).Select(offset=>l.Start.AddDays(offset)));
            if(ProgramRules.ValidateProgramDateLimit(allWork.Select(d=>d.Date),trainingDates,leaveDates) is string limitError)return Conflict(limitError);
            if(!await db.PlanRevisions.AnyAsync(r=>r.PlanId==plan.Id&&r.Version==plan.Version))RecordPlanRevision(plan,"LegacyBaseline","Düzeltme öncesi onaylı plan");
            foreach(var old in plan.Days.ToList())
            {
                var newer=candidate.Days.FirstOrDefault(d=>d.Date==old.Date);
                if(newer!=null&&newer.Slot==old.Slot&&newer.StartTime==old.StartTime&&newer.EndTime==old.EndTime&&newer.Hours==old.Hours)continue;
                db.Days.Remove(old);plan.Days.Remove(old);
            }
            db.Exclusions.RemoveRange(plan.Exclusions);plan.Exclusions.Clear();
            // Release unique date keys before inserting replacement rows within the same transaction.
            await db.SaveChangesAsync();
            foreach(var day in candidate.Days.Where(d=>!plan.Days.Any(old=>old.Date==d.Date)))
            {
                var added=new PlannedDay{PlanId=plan.Id,Date=day.Date,Slot=day.Slot,HasClass=day.HasClass,Hours=day.Hours,StartTime=day.StartTime,EndTime=day.EndTime};
                plan.Days.Add(added);db.Days.Add(added);
            }
            foreach(var date in candidate.Exams.Distinct()){var excluded=new PlanExcludedDay{PlanId=plan.Id,Date=date};plan.Exclusions.Add(excluded);db.Exclusions.Add(excluded);}
            plan.Version++;plan.Explanation=candidate.Explanation;plan.ApprovedBy=access.ActorId;plan.ChangedAt=clock.GetUtcNow().UtcDateTime;
            var participant=plan.Participation;
            plan.ProfileSnapshot=JsonSerializer.Serialize(new{participant.Student.Name,participant.Student.TcNo,participant.Student.Iban,participant.Student.Department,participant.Unit,participant.AdvisorId});
            proposed.State="Onaylandı";proposed.ReviewedBy=access.ActorId;proposed.ReviewedAt=clock.GetUtcNow();proposed.ReviewNote=note?.Trim()??"";
            RecordPlanRevision(plan,"ApprovedCorrection",note??"");
            Audit("Plan düzeltmesi onaylandı",proposed.Id,JsonSerializer.Serialize(new{plan.Id,plan.Version,ReviewNote=note??""}));
            await db.SaveChangesAsync();await tx.CommitAsync();return Done("Düzeltme onaylandı; yeni sürüm yürürlüğe girdi.");
        }
        if (plan.State != "Bekliyor") return Conflict("Bu plan daha önce değerlendirildi. Güncel kayıtları yenileyiniz.");
        if (approve && (plan.Days.Count == 0 || plan.Days.Any(day => day.Date < plan.Participation.Start
            || plan.Participation.End is DateOnly end && day.Date > end
            || plan.Participation.PlannedEnd is DateOnly plannedEnd && day.Date > plannedEnd)))
            return Conflict("Plan günleri katılımın geçerli tarihleri dışında; plan değerlendirilemez.");
        if (await db.Attendance.AnyAsync(a => a.PlannedDay.PlanId == id)) return Conflict("Devam kaydı bulunan planın kararı değiştirilemez.");
        if (approve)
        {
            var hasCatalog=await db.CourseDeclarations.AnyAsync(d=>d.ParticipationId==plan.ParticipationId&&d.WithdrawnAt==null);
            var weekly = await db.WeeklyClasses.AsNoTracking().Where(c => c.StudentId == plan.Participation.StudentId).ToDictionaryAsync(c => c.Weekday);
            if (!hasCatalog && weekly.Count != 5) return Conflict("Öğrencinin ders/şube beyanı veya haftalık ders formu eksik.");
            if (hasCatalog)
            {
                var first=new DateOnly(plan.Year,plan.Month,1);
                var last=first.AddMonths(1).AddDays(-1);
                var events=await db.AcademicEvents.AsNoTracking()
                    .Where(e=>e.ParticipationId==plan.ParticipationId&&e.Date>=first&&e.Date<=last).ToListAsync();
                foreach(var day in plan.Days)
                {
                    if(events.Any(e=>e.Date==day.Date&&e.Kind=="Exam"))return Conflict($"{day.Date:dd.MM.yyyy} sınav günüdür; plan onaylanamaz.");
                    var classes=events.Where(e=>e.Date==day.Date&&e.Kind=="Class");
                    if(classes.Any(e=>day.StartTime.HasValue&&day.EndTime.HasValue
                        ? CourseScheduleRules.Overlaps(day.StartTime.Value,day.EndTime.Value,e.StartTime,e.EndTime)
                        : day.Slot=="Tam" || day.Slot=="Öğleden önce"&&e.StartTime<new TimeOnly(12,0)
                            || day.Slot=="Öğleden sonra"&&e.EndTime>new TimeOnly(12,0)))
                        return Conflict($"{day.Date:dd.MM.yyyy} çalışma saati dersle çakışıyor; plan onaylanamaz.");
                }
            }
            else if (plan.Days.Select(d => ProgramRules.ValidateClassSlot(new PlanSelection(d.Date, d.Slot, d.HasClass), weekly)).FirstOrDefault(error => error != null) is string classError)
                return Conflict(classError);
        }
        if(!await db.PlanRevisions.AnyAsync(r=>r.PlanId==plan.Id&&r.Version==plan.Version))RecordPlanRevision(plan,"LegacyBaseline","Değerlendirme öncesi mevcut plan");
        plan.Version++;
        plan.State = approve ? "Onaylandı" : "Reddedildi"; plan.ApprovedBy = access.ActorId; plan.ChangedAt = clock.GetUtcNow().UtcDateTime;
        if(approve){var p=plan.Participation;plan.ProfileSnapshot=JsonSerializer.Serialize(new{p.Student.Name,p.Student.TcNo,p.Student.Iban,p.Student.Department,p.Unit,p.AdvisorId});}
        RecordPlanRevision(plan,approve?"Approved":"Rejected",note??"");
        Audit("Plan değerlendirmesi",id,note ?? ""); await db.SaveChangesAsync(); await tx.CommitAsync(); return Done("Plan değerlendirildi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> WithdrawPlanChange(Guid id)
    {
        if(access.Role is not ("STUDENT" or "SECRETARY"))return StatusCode(403);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var request=await db.PlanChangeRequests.Include(r=>r.Plan).SingleOrDefaultAsync(r=>r.Id==id&&r.State=="Bekliyor"&&Scoped.Select(p=>p.Id).Contains(r.Plan.ParticipationId));
        if(request==null)return StatusCode(403);
        if(access.Role=="STUDENT"&&request.SubmittedBy!=access.ActorId)return StatusCode(403);
        request.State="İptal edildi";request.ReviewedBy=access.ActorId;request.ReviewedAt=clock.GetUtcNow();request.ReviewNote="Talep geri çekildi";
        Audit("Plan düzeltme talebi geri çekildi",request.Id);
        await db.SaveChangesAsync();await tx.CommitAsync();return Done("Düzeltme talebi geri çekildi; onaylı plan korunuyor.");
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
        if (!await db.Participations.AnyAsync(p => p.Id == leave.ParticipationId && p.Student.Active
            && leave.Start >= p.Start && (p.End == null || leave.End <= p.End)))
            return Conflict("Pasif veya bitmiş katılımın izni bu işlemle değiştirilemez.");
        if (leave.State != "Bekliyor" && !(leave.State == "Onaylandı" && leave.Start >= ProgramRules.Today(clock.GetUtcNow()))) return Conflict("Yalnızca bekleyen veya henüz başlamamış izinler geri çekilebilir.");
        leave.State = "İptal edildi";
        if(leave.Type=="İzin")db.Set<ProgramLeaveMovement>().Add(new(){ParticipationId=leave.ParticipationId,LeaveId=leave.Id,Delta=leave.Days,Kind="Refund",Reason="Öğrenci izni başlamadan iptal etti",ActorId=access.ActorId,At=clock.GetUtcNow()});
        Audit("İzin talebi geri çekildi", id);
        await db.SaveChangesAsync(); await tx.CommitAsync();
        return Done("İzin iptal edildi; kullanılan hak iade edildi.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Leave(Guid id, DateOnly start, DateOnly end, string type, string reason)
    {
        try
        {
            await new ProgramDirectLeaveService(db, accounts, access, clock).TakeAsync(
                id, start, end, type, reason, HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            return Done("İzin kaydedildi; onay beklemiyor.");
        }
        catch (DirectLeaveFailure error)
        {
            return error.StatusCode switch
            {
                403 => StatusCode(403),
                409 => Conflict(error.Message),
                _ => BadRequest(error.Message)
            };
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> TakeLeave(Guid id, DateOnly date, string reason)
        => Leave(id,date,date,"İzin",reason);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetLeaveEntitlement(Guid id, decimal days, string reason)
    {
        if(access.Role!="SECRETARY")return StatusCode(403);
        if(days<0||days>140||days!=decimal.Truncate(days))return BadRequest("İzin hakkı 0–140 arasında tam gün olmalıdır.");
        if(ProgramLeaveRules.ValidateReason(reason) is string error)return BadRequest(error);
        var p=await Scoped.SingleOrDefaultAsync(p=>p.Id==id);
        if(p==null)return StatusCode(403);
        var previous=ProgramLeaveRules.Entitlement(p);
        p.LeaveEntitlement=days;
        Audit("Öğrenci izin kotası",id,JsonSerializer.Serialize(new{Previous=previous,Current=days,Reason=reason.Trim()}));
        await db.SaveChangesAsync();
        return Done("Öğrencinin izin kotası gerekçeyle güncellendi.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResolveThreeLeaveWeek(Guid participationId, DateOnly keepDate, string reason)
    {
        if(access.Role is not ("SECRETARY" or "UNIT_RESPONSIBLE"))return StatusCode(403);
        if(ProgramLeaveRules.ValidateReason(reason) is string error)return BadRequest(error);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var participant=await Scoped.SingleOrDefaultAsync(p=>p.Id==participationId);
        if(participant==null||!participant.Student.Active)return StatusCode(403);
        var weekStart=AttendanceService.Monday(keepDate);
        var weekEnd=weekStart.AddDays(7);
        var plans=await db.Plans.Include(p=>p.Days).Include(p=>p.Exclusions)
            .Where(p=>p.ParticipationId==participationId&&p.State=="Onaylandı"&&p.Days.Any(d=>d.Date>=weekStart&&d.Date<weekEnd)).ToListAsync();
        var weekDays=plans.SelectMany(p=>p.Days).Where(d=>d.Date>=weekStart&&d.Date<weekEnd).ToList();
        if (weekDays.Any(day => day.Date < participant.Start
            || participant.End is DateOnly end && day.Date > end
            || participant.PlannedEnd is DateOnly plannedEnd && day.Date > plannedEnd))
            return StatusCode(403);
        if (access.Role == "UNIT_RESPONSIBLE")
            foreach (var date in weekDays.Select(day => day.Date).Distinct())
                if (!await access.Scope(db.Participations, date).AnyAsync(p => p.Id == participationId))
                    return StatusCode(403);
        var weekLeaves=await db.Leaves.Where(l=>l.ParticipationId==participationId&&l.Type=="İzin"&&l.State=="Onaylandı"&&l.Start>=weekStart&&l.Start<weekEnd&&l.End==l.Start).ToListAsync();
        var resolution=ProgramLeaveRules.ResolveThreeLeaveWeek(weekDays.Select(d=>d.Date),weekLeaves.Select(l=>l.Start),keepDate);
        if(resolution==null)return Conflict("Aynı haftada tam üç planlı ve üç izinli tarih bulunmalıdır; korunacak tarih bunlardan biri olmalıdır.");
        if(resolution.RemovedDates.Any(d=>d<ProgramRules.Today(clock.GetUtcNow())))return Conflict("Geçmiş çalışma haftası bu işlemle değiştirilemez.");
        var removedDays=weekDays.Where(d=>resolution.RemovedDates.Contains(d.Date)).ToList();
        if(removedDays.Count!=2||await db.Attendance.AnyAsync(a=>removedDays.Select(d=>d.Id).Contains(a.PlannedDayId)))
            return Conflict("Çıkarılacak tarihte devam kaydı var veya plan verisi eksik.");
        var before=ProgramLeaveRules.Available(ProgramLeaveRules.Entitlement(participant),await db.Leaves.Where(l=>l.ParticipationId==participationId).ToListAsync());
        foreach(var plan in plans.Where(p=>removedDays.Any(d=>d.PlanId==p.Id)))
        {
            if(!await db.PlanRevisions.AnyAsync(r=>r.PlanId==plan.Id&&r.Version==plan.Version))RecordPlanRevision(plan,"LegacyBaseline","Üç izinli gün düzeltmesi öncesi plan");
            foreach(var day in removedDays.Where(d=>d.PlanId==plan.Id)){plan.Days.Remove(day);db.Days.Remove(day);}
            plan.Version++;plan.ChangedAt=clock.GetUtcNow().UtcDateTime;
            RecordPlanRevision(plan,"LeaveWeekCorrection",reason.Trim());
        }
        foreach(var date in resolution.RemovedDates)
        {
            var leave=weekLeaves.Single(l=>l.Start==date);
            leave.State="İade edildi";leave.ReviewNote=reason.Trim();leave.ReviewedBy=access.ActorId;leave.ReviewedAt=clock.GetUtcNow().UtcDateTime;
            db.LeaveMovements.Add(new(){ParticipationId=participationId,LeaveId=leave.Id,Delta=leave.Days,Kind="Refund",Reason=reason.Trim(),ActorId=access.ActorId,At=clock.GetUtcNow()});
        }
        Audit("Üç izinli gün düzeltmesi",participationId,JsonSerializer.Serialize(new{Week=weekStart,Kept=keepDate,Removed=resolution.RemovedDates,PreviousBalance=before,NewBalance=before+2,Reason=reason.Trim()}));
        await db.SaveChangesAsync();await tx.CommitAsync();
        return Done("Bir izinli gün korundu; iki plan tarihi çıkarılıp izin hakkı iade edildi.");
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
    public Task<IActionResult> SaveQrSchedule(TimeOnly entryTime, TimeOnly exitTime, int windowMinutes, DateOnly? date=null)
    {
        return System.Threading.Tasks.Task.FromResult<IActionResult>(access.Role!="SECRETARY"?StatusCode(403):StatusCode(410,"Eski QR saat ayarı kapatıldı; programın sabit giriş/çıkış pencereleri kullanılıyor."));
    }
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteQrDayOverride(DateOnly date)
    {
        return System.Threading.Tasks.Task.FromResult<IActionResult>(access.Role!="SECRETARY"?StatusCode(403):StatusCode(410,"Eski güne özel QR saat ayarı kapatıldı."));
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> StartDailyQr(TimeOnly entryTime, TimeOnly exitTime, Guid unitId = default)
    {
        if(!await CanUseQrUnit(unitId))return StatusCode(403);
        if(entryTime!=new TimeOnly(8,30)||exitTime!=new TimeOnly(16,30))return BadRequest("QR giriş aralığı 08.30–09.00, çıkış aralığı 16.30–17.00 olmalıdır.");
        var today=ProgramRules.Today(clock.GetUtcNow());var scope=ProgramFaculty;
        DateTimeOffset At(TimeOnly time)=>new(today.ToDateTime(time),TimeSpan.FromHours(3));
        var starts=At(entryTime);var ends=starts.AddMinutes(30);var exitStarts=At(exitTime);var exitEnds=exitStarts.AddMinutes(30);
        if(exitEnds<=clock.GetUtcNow())return BadRequest("Bugünün çıkış okutma süresi sona erdi. Saatleri kontrol ediniz.");
        var existing=await db.Windows.AsNoTracking().FirstOrDefaultAsync(w=>w.Faculty==scope&&w.UnitId==unitId&&w.Operation=="Entry"&&w.Start==starts&&w.End==ends&&w.GroupId!=null&&db.Windows.Any(x=>x.GroupId==w.GroupId&&x.Operation=="Exit"&&x.Start==exitStarts&&x.End==exitEnds));
        if(existing!=null){Audit("QR günlük ekran açıldı",existing.Id,"Aynı saatlerdeki mevcut giriş/çıkış oturumu kullanıldı.");await db.SaveChangesAsync();return RedirectToAction(nameof(Qr),new{id=existing.Id});}
        string Stamp(TimeOnly time)=>today.ToString("yyyy-MM-dd")+"T"+time.ToString("HH:mm");
        return await CreateAttendanceWindows(Stamp(entryTime),Stamp(entryTime.AddMinutes(30)),Stamp(exitTime),Stamp(exitTime.AddMinutes(30)),unitId);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult CreateWindow(string start, string end, string operation = "Entry")
    {
        return StatusCode(410,"Tekil eski QR oturumu kapatıldı. Birime bağlı giriş ve çıkış oturumunu açınız.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateAttendanceWindows(string entryStart, string entryEnd, string exitStart, string exitEnd, Guid unitId = default)
    {
        if (!await CanUseQrUnit(unitId)) return StatusCode(403);
        DateTimeOffset? Parse(string value) => DateTime.TryParseExact(value,["yyyy-MM-ddTHH:mm","yyyy-MM-ddTHH:mm:ss"],System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var parsed) ? new DateTimeOffset(DateTime.SpecifyKind(parsed,DateTimeKind.Unspecified),TimeSpan.FromHours(3)) : null;
        var a=Parse(entryStart);var b=Parse(entryEnd);var c=Parse(exitStart);var d=Parse(exitEnd);
        if(a==null||b==null||c==null||d==null||a>=b||b>c||c>=d||d<=clock.GetUtcNow()||b-a>TimeSpan.FromHours(12)||d-c>TimeSpan.FromHours(12)||ProgramRules.Today(a.Value)!=ProgramRules.Today(d.Value.AddTicks(-1)))
            return BadRequest("Aynı çalışma günü için sıralı ve çakışmayan giriş/çıkış aralıkları giriniz. Bitiş saatleri aralığa dahil değildir.");
        TimeOnly LocalTime(DateTimeOffset value)=>TimeOnly.FromDateTime(value.ToOffset(TimeSpan.FromHours(3)).DateTime);
        if(LocalTime(a.Value)!=new TimeOnly(8,30)||LocalTime(b.Value)!=new TimeOnly(9,0)||LocalTime(c.Value)!=new TimeOnly(16,30)||LocalTime(d.Value)!=new TimeOnly(17,0))
            return BadRequest("QR aralıkları giriş için 08.30–09.00, çıkış için 16.30–17.00 olmalıdır.");
        var group=Guid.NewGuid();
        QrWindow Window(string operation,DateTimeOffset start,DateTimeOffset end) => new() { GroupId=group,UnitId=unitId,Operation=operation,CreatedBy=access.ActorId,Faculty=ProgramFaculty,Start=start,End=end,Secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) };
        var entry=Window("Entry",a.Value,b.Value);var exit=Window("Exit",c.Value,d.Value);
        db.Windows.AddRange(entry,exit);
        Audit("QR giriş/çıkış aralıkları",group,JsonSerializer.Serialize(new { entry.Faculty,Entry=new{entry.Id,entry.Start,entry.End},Exit=new{exit.Id,exit.Start,exit.End} }));
        await db.SaveChangesAsync();return RedirectToAction(nameof(Qr),new{id=entry.Id});
    }
    [HttpGet]
    public async Task<IActionResult> Qr(Guid id)
    {
        var w = await db.Windows.AsNoTracking().SingleOrDefaultAsync(w => w.Id == id && w.Faculty == ProgramFaculty);
        if (w?.UnitId == null || !await CanUseQrUnit(w.UnitId.Value)) return StatusCode(403);
        ViewBag.WindowId = id; ViewBag.Window = w;
        ViewBag.PairedWindows = w.GroupId == null ? new List<QrWindow>() : await db.Windows.AsNoTracking().Where(x => x.GroupId == w.GroupId && x.UnitId == w.UnitId).OrderBy(x => x.Start).ToListAsync();
        return View();
    }
    [HttpGet]
    public async Task<IActionResult> Token(Guid id)
    {
        Response.Headers.CacheControl = "no-store, private";
        var w = await db.Windows.AsNoTracking().SingleOrDefaultAsync(w => w.Id == id && w.Faculty == ProgramFaculty);
        if (w?.UnitId == null || !await CanUseQrUnit(w.UnitId.Value)) return StatusCode(403); var now = clock.GetUtcNow();
        if (now < w.Start || now >= w.End) return BadRequest("QR zaman aralığı kapalı.");
        var token = ProgramRules.Token(w,now);
        var url = Url.Action(nameof(Index),"Program",new { token, view = "attendance" },Request.Scheme)!;
        using var generator = new QRCoder.QRCodeGenerator();
        using var data = generator.CreateQrCode(url,QRCoder.QRCodeGenerator.ECCLevel.Q);
        using var qr = new QRCoder.SvgQRCode(data);
        return Json(new { token, url, svg = qr.GetGraphic(6), expires = Math.Min(w.End.ToUnixTimeSeconds(), (now.ToUnixTimeSeconds()/ProgramRules.QrTokenLifetimeSeconds+1)*ProgramRules.QrTokenLifetimeSeconds) });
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
        if (w == null || w.UnitId == null || w.Faculty != ProgramFaculty || !ProgramRules.ValidToken(w,token,now) || w.Operation is not ("Entry" or "Exit")) return await Reject("QR geçersiz veya süresi dolmuş.");
        var today = ProgramRules.Today(now);
        var days = await db.Days.Include(d => d.Plan).ThenInclude(p => p.Participation).ThenInclude(p => p.Student)
            .Where(d => d.Date == today && d.Plan.State == "Onaylandı" && d.Plan.Participation.Student.Faculty == ProgramFaculty && Scoped.Select(p => p.Id).Contains(d.Plan.ParticipationId)).ToListAsync();
        var participantIds=days.Select(d=>d.Plan.ParticipationId).Distinct().ToArray();
        var datedUnits=await db.StudentUnitAssignments.AsNoTracking()
            .Where(a=>participantIds.Contains(a.ParticipationId)&&a.Kind=="Actual"&&a.From<=today&&(a.Until==null||a.Until>=today))
            .OrderByDescending(a=>a.From).ToListAsync();
        var eligibleDays = days.Where(d => d.Plan.Participation.Student.Active &&
            (datedUnits.FirstOrDefault(a=>a.ParticipationId==d.Plan.ParticipationId)?.UnitId??d.Plan.Participation.UnitId)==w.UnitId &&
            d.Date >= d.Plan.Participation.Start && (d.Plan.Participation.End == null || d.Date <= d.Plan.Participation.End)).ToList();
        if(eligibleDays.Count>1)return await Reject("Bugün için birden fazla uygun plan kaydı var. Yetkili birimle iletişime geçiniz.");
        var day = eligibleDays.SingleOrDefault();
        if (day == null) return await Reject("Bugün onaylı planınız veya uygun katılımınız yok.");
        var unit=await db.Units.AsNoTracking().SingleOrDefaultAsync(u=>u.Id==w.UnitId&&u.Active&&u.Faculty==ProgramFaculty);
        if(unit==null||unit.OutsideFaculty||unit.AttendanceMethod!="QR")return await Reject("Bu çalışma biriminde QR ile devam kullanılmıyor.");
        // The fixed daily QR windows prove presence on a planned date; half-day work hours are reviewed separately.
        if (await db.Leaves.AnyAsync(l => l.ParticipationId == day.Plan.ParticipationId && l.State == "Onaylandı" && l.Start <= today && l.End >= today)) return await Reject("Onaylı izin var.",true);
        var row=await db.Attendance.SingleOrDefaultAsync(a=>a.PlannedDayId==day.Id);
        if(w.Operation=="Entry") {
            if(row!=null)return await Reject("Bu gün için giriş veya yetkili devam kararı zaten var.",true);
            row=new(){PlannedDayId=day.Id,WindowId=id,At=now,Hours=0,State="Open",Reason="QR girişi alındı; yetkili değerlendirmesi bekleniyor"};db.Attendance.Add(row);
        } else {
            if(row==null)return await Reject("Çıkıştan önce geçerli bir giriş kaydı gerekir.",true);
            if(row.State!="Open"||row.CheckoutAt!=null)return await Reject("Çıkış zaten kaydedildi veya yetkili devam kararı var.",true);
            if(now<=row.At)return await Reject("Çıkış zamanı girişten sonra olmalıdır.");
            var entryWindow=await db.Windows.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==row.WindowId);
            if(w.GroupId==null||entryWindow?.GroupId!=w.GroupId||entryWindow.UnitId!=w.UnitId)return await Reject("Giriş kaydı bu birimin giriş/çıkış oturumuna ait değil. Yetkili düzeltmesi gerekir.",true);
            row.CheckoutAt=now;row.CheckoutWindowId=id;row.State="Evidence";row.Hours=0;row.Reason="QR giriş ve çıkış kanıtı alındı; yetkili günlük kararı bekleniyor";
        }
        Audit(w.Operation=="Entry"?"QR giriş":"QR çıkış",day.Id,JsonSerializer.Serialize(new{AttendanceId=row.Id,WindowId=id,UnitId=w.UnitId,State=row.State,row.Hours}));
        try { await db.SaveChangesAsync(); await tx.CommitAsync(); } catch (DbUpdateException) {
            await tx.RollbackAsync();await tx.DisposeAsync();db.ChangeTracker.Clear();Audit("QR kayıt çakışması",day.Id,"Eşzamanlı veya mükerrer işlem; kayıt tamamlanmadı.");await db.SaveChangesAsync();return Conflict("Devam zaten kayıtlı veya veri bütünlüğü hatası.");
        }
        return Done(w.Operation=="Entry"?"Giriş kanıtı kaydedildi. Çıkış QR'ını da okutunuz.":"Çıkış kanıtı kaydedildi. Günlük çalışma kaydı yetkili tarafından değerlendirilecek.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAttendance(Guid dayId, bool present, string reason, [ModelBinder(BinderType=typeof(InvariantDecimalBinder))] decimal? actualHours = null)
    {
        if(access.Role is not ("SECRETARY" or "UNIT_RESPONSIBLE" or "RESPONSIBLE_STAFF"))return StatusCode(403);
        if(!Text(reason))return BadRequest("Var/yok kararı için gerekçe zorunludur.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var day=await db.Days.Include(d=>d.Plan).ThenInclude(p=>p.Participation).ThenInclude(p=>p.Student).SingleOrDefaultAsync(d=>d.Id==dayId&&d.Plan.Participation.Student.Faculty==ProgramFaculty);
        if(day==null||!await access.Scope(db.Participations,day.Date).AnyAsync(p=>p.Id==day.Plan.ParticipationId))return StatusCode(403);
        if (!day.Plan.Participation.Student.Active || day.Date < day.Plan.Participation.Start
            || day.Plan.Participation.End is DateOnly end && day.Date > end)
            return Conflict("Pasif veya bitmiş katılımın devamı bu işlemle değiştirilemez.");
        if(day.Plan.Participation.Student.Faculty!=ProgramFaculty||day.Plan.State!="Onaylandı"||day.Date>ProgramRules.Today(clock.GetUtcNow()))return BadRequest("Yalnız Teknoloji Fakültesi katılımcısının bugünkü veya geçmiş onaylı plan günü değerlendirilebilir.");
        if(present&&(actualHours==null||actualHours<=0||actualHours>day.Hours))return BadRequest("Gerçekleşen süreyi sıfırdan büyük ve plan saatini aşmayacak şekilde giriniz.");
        if(present && await db.Leaves.AnyAsync(l=>l.ParticipationId==day.Plan.ParticipationId&&l.State=="Onaylandı"&&l.Start<=day.Date&&l.End>=day.Date))return Conflict("Onaylı izinli güne var yazılamaz. Önce izin kaydı değerlendirilmelidir.");
        var row=await db.Attendance.SingleOrDefaultAsync(a=>a.PlannedDayId==day.Id);
        if(present)
        {
            var datedUnitId=await db.StudentUnitAssignments.AsNoTracking()
                .Where(a=>a.ParticipationId==day.Plan.ParticipationId&&a.Kind=="Actual"&&a.From<=day.Date&&(a.Until==null||a.Until>=day.Date))
                .OrderByDescending(a=>a.From).Select(a=>(Guid?)a.UnitId).FirstOrDefaultAsync();
            var unitId=datedUnitId??day.Plan.Participation.UnitId;
            var unit=unitId==null?null:await db.Units.AsNoTracking().SingleOrDefaultAsync(u=>u.Id==unitId);
            if(unit==null)return Conflict("Çalışma birimi bulunamadı; devam kararı için birim atamasını düzeltiniz.");
            var hasEvidence=unit.OutsideFaculty || unit.AttendanceMethod=="Signature"
                ? await db.SignatureEvents.CountAsync(e=>e.PlannedDayId==day.Id&&e.UnitId==unit.Id)==2
                : row is {CheckoutAt:not null,WindowId:not null} && row.State is "Evidence" or "Complete";
            if(!hasEvidence&&access.Role!="SECRETARY")return Conflict("Giriş ve çıkış kanıtları tamamlanmadan var kararı verilemez.");
            if(!hasEvidence&&reason.Trim().Length<10)return BadRequest("Kanıt eksikliğine yönelik sekreterlik düzeltmesinde gerekçe en az 10 karakter olmalıdır.");
        }
        var previous=row==null?null:new{row.State,row.Hours,row.At,row.CheckoutAt,row.Reason};
        if(row==null){row=new(){PlannedDayId=day.Id,At=clock.GetUtcNow()};db.Attendance.Add(row);}
        row.State="Corrected";row.Hours=present?actualHours!.Value:0;row.Reason=reason.Trim();row.CorrectedBy=access.ActorId;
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
        var dayId=await db.Attendance.AsNoTracking().Where(a=>a.Id==id).Select(a=>(Guid?)a.PlannedDayId).SingleOrDefaultAsync();
        if(dayId==null)return StatusCode(403);
        return await MarkAttendance(dayId.Value,hours>0,reason,hours>0?hours:null);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Task(Guid id, string description, DateOnly due)
    {
        if (!ProgramWorkspace.CanAssignTask(access.Role)) return StatusCode(403);
        if (!Text(description) || due < ProgramRules.Today(clock.GetUtcNow())) return BadRequest();
        var participation = await Scoped.SingleOrDefaultAsync(p => p.Id == id);
        if (participation == null || !participation.Student.Active || due < participation.Start
            || participation.End is DateOnly end && due > end
            || participation.PlannedEnd is DateOnly plannedEnd && due > plannedEnd
            || !await access.Scope(db.Participations, due).AnyAsync(p => p.Id == id))
            return StatusCode(403);
        var task = new ProgramTask { ParticipationId = id, Description = description, Due = due, AssignedBy = access.ActorId };
        db.Tasks.Add(task); Audit("Görev atama",task.Id); await db.SaveChangesAsync(); return Done("Görev atandı.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Evaluate(Guid id, string note, bool completed)
    {
        if (access.Role is not ("UNIT_RESPONSIBLE" or "RESPONSIBLE_STAFF") || !Text(note)) return StatusCode(403);
        var task = await db.Tasks.SingleOrDefaultAsync(t => t.Id == id && Scoped.Select(p => p.Id).Contains(t.ParticipationId));
        if (task == null) return StatusCode(403);
        if (!await access.Scope(db.Participations, task.Due).AnyAsync(p => p.Id == task.ParticipationId && p.Student.Active
            && task.Due >= p.Start && (p.End == null || task.Due <= p.End))) return StatusCode(403);
        db.Evaluations.Add(new() { TaskId = id, By = access.ActorId, Note = note, Completed = completed });
        task.Completed = completed; task.CompletedAt = completed ? clock.GetUtcNow().UtcDateTime : null;
        Audit("Görev değerlendirmesi",id); await db.SaveChangesAsync(); return Done("Yeni değerlendirme eklendi; önceki değerlendirmeler korundu.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Notify(Guid id, DateOnly date, string message)
    {
        if (access.Role != "RESPONSIBLE_STAFF" || !Text(message) || date == default
            || date > ProgramRules.Today(clock.GetUtcNow())) return BadRequest();
        if (!await Scoped.AnyAsync(p => p.Id == id && p.Student.Active && date >= p.Start
            && (p.End == null || date <= p.End))
            || !await access.Scope(db.Participations, date).AnyAsync(p => p.Id == id)) return StatusCode(403);
        if (!await db.Days.AnyAsync(d => d.Plan.ParticipationId == id && d.Plan.State == "Onaylandı" && d.Date == date)
            || await db.Leaves.AnyAsync(l => l.ParticipationId == id && l.State == "Onaylandı"
                && l.Type == "İzin" && l.Start <= date && l.End >= date))
            return Conflict("Devamsızlık bildirimi yalnız izinli olmayan onaylı çalışma günü için yapılabilir.");
        db.Notices.Add(new() { ParticipationId = id, Date = date, Message = message, By = access.ActorId, State="Birimde" }); Audit("Birime devamsızlık bildirimi",id);
        await db.SaveChangesAsync(); return Done("Bildirim birim sorumlusuna iletildi.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Escalate(Guid id, string note)
    {
        if (access.Role != "UNIT_RESPONSIBLE" || !Text(note)) return StatusCode(403);
        var notice = await db.Notices.SingleOrDefaultAsync(n => n.Id == id && Scoped.Select(p => p.Id).Contains(n.ParticipationId)); if (notice == null) return StatusCode(403);
        if (!await access.Scope(db.Participations, notice.Date).AnyAsync(p => p.Id == notice.ParticipationId && p.Student.Active
            && notice.Date >= p.Start && (p.End == null || notice.Date <= p.End))) return StatusCode(403);
        notice.State = "Sekreterlikte"; Audit("Sekreterliğe bildirim",id,note); await db.SaveChangesAsync(); return Done("Fakülte sekreterliğine iletildi.");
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

        var participation = await db.Participations.AsNoTracking().Include(p=>p.Student)
            .SingleOrDefaultAsync(p => p.Id == id && p.Student.Faculty == ProgramFaculty);
        if (participation == null) return StatusCode(403);

        var plan = await db.Plans.AsNoTracking().Include(p => p.Days).Include(p => p.Exclusions)
            .SingleOrDefaultAsync(p => p.ParticipationId == id && p.Year == year && p.Month == month);
        if (plan == null) return NotFound("Seçilen dönemde çalışma planı bulunamadı.");
        if (plan.State != "Onaylandı") return Conflict("Yalnız onaylı çalışma planı yazdırılabilir.");
        if (plan.Days.Count==0) return StatusCode(403);
        foreach(var day in plan.Days)
            if(!await access.Scope(db.Participations,day.Date).AnyAsync(p=>p.Id==id))return StatusCode(403);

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
                : row?.State == "Evidence" ? "Yetkili karar bekleniyor"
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
        var datedStaff=access.Role is "UNIT_RESPONSIBLE" or "RESPONSIBLE_STAFF";
        var q = datedStaff
            ? db.Participations.Include(p=>p.Student).Where(p=>p.Student.Faculty==ProgramFaculty)
            : Scoped;
        if (student != null) q=q.Where(p=>p.StudentId==student); if(department!=null) q=q.Where(p=>p.Student.Department==department); if(advisor!=null) q=q.Where(p=>p.AdvisorId==advisor); if(active!=null) q=q.Where(p=>p.Student.Active==active);
        if(programStart!=null)q=q.Where(p=>p.Start>=programStart);if(programEnd!=null)q=q.Where(p=>p.End!=null&&p.End<=programEnd);
        if(workDate!=null)q=q.Where(p=>db.Days.Any(d=>d.Plan.ParticipationId==p.Id&&d.Date==workDate));
        if(!string.IsNullOrWhiteSpace(leaveState))q=q.Where(p=>db.Leaves.Any(l=>l.ParticipationId==p.Id&&l.State==leaveState));
        if(completed!=null)q=q.Where(p=>db.Tasks.Any(t=>t.ParticipationId==p.Id&&t.Completed==completed));
        var people = await q.AsNoTracking().ToListAsync(); var ids=people.Select(p=>p.Id).ToList();
        var plans=await db.Plans.Include(p=>p.Days).Where(p=>ids.Contains(p.ParticipationId)&&p.Year==year&&(month==null||p.Month==month)).AsNoTracking().ToListAsync();
        var authorizedByDate=new Dictionary<DateOnly,HashSet<Guid>>();
        if(datedStaff)
            foreach(var date in plans.SelectMany(p=>p.Days).Select(d=>d.Date).Distinct())
                authorizedByDate[date]=(await access.Scope(db.Participations,date).Where(p=>ids.Contains(p.Id)).Select(p=>p.Id).ToListAsync()).ToHashSet();
        var attendanceRows=await db.Attendance.Include(a=>a.PlannedDay).Where(a=>ids.Contains(a.PlannedDay.Plan.ParticipationId)&&a.PlannedDay.Date.Year==year&&(month==null||a.PlannedDay.Date.Month==month)).AsNoTracking().ToListAsync();
        var leaves=await db.Leaves.Where(l=>ids.Contains(l.ParticipationId)).AsNoTracking().ToListAsync(); var policy=await Policy();
        var tasks=await db.Tasks.Where(t=>ids.Contains(t.ParticipationId)).AsNoTracking().ToListAsync();
        var rows=new List<string[]>();
        var visiblePlanIds=new HashSet<Guid>();
        foreach(var plan in plans) {
            if(datedStaff&&(plan.Days.Count==0||plan.Days.Any(d=>!authorizedByDate[d.Date].Contains(plan.ParticipationId))))continue;
            visiblePlanIds.Add(plan.Id);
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
        string[] headers=["T.C.","Ad soyad","IBAN","Bölüm","Birim","Ay/Yıl","Planlanan günler","Gerçekleşen günler","Saat","İzinli gün","Devamsızlık","Kullanılan izin","Bekleyen izin","Kalan izin","Uyarı","Önceki danışman kimliği","Tamamlanmamış görev","Tamamlanan görev","Öğrenci durumu","Plan durumu","Çıkış bekleyen günler","Giriş/çıkış kayıtları (Türkiye saati)"];
        if(export) { var csv=string.Join(";",headers.Select(ProgramRules.Csv))+"\r\n"+string.Join("\r\n",rows.Select(r=>string.Join(";",r.Select(ProgramRules.Csv)))); return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(),"text/csv; charset=utf-8","Iskur_rapor.csv"); }
        ViewBag.PendingExitCount=attendanceRows.Count(a=>a.State=="Open"&&visiblePlanIds.Contains(a.PlannedDay.PlanId));ViewBag.Headers=headers; return View(rows);
    }
}

