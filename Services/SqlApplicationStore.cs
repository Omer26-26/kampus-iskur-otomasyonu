using System.Data;
using System.Reflection;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Services;

// Eski controller sözleşmesi korunur. SQL modunda Supabase istemcisi veya JSON fallback yoktur.
public class SqlApplicationStore(ApplicationDbContext db,IWebHostEnvironment env,ProgramIdentityService? identity=null) : ISupabaseService
{
    public bool IsConfigured => true;
    public string CurrentUrl => "Yerel SQL Server";
    public Task<bool> TestConnectionAsync(string? url=null,string? key=null)=>db.Database.CanConnectAsync();
    public Task UpdateCredentialsAsync(string url,string key)=>throw new InvalidOperationException("SQL Server modunda bulut anahtarı kaydedilemez. Ortam seçimi yapılandırma ile yapılır.");
    public static T ConvertTo<T>(object source) where T:new()
    {
        var result=new T();Copy(source,result!);return result;
    }
    private static void Copy(object source,object target)
    {
        var fields=source.GetType().GetProperties(BindingFlags.Instance|BindingFlags.Public).Where(p=>p.CanRead).ToDictionary(p=>p.Name);
        foreach(var field in target.GetType().GetProperties(BindingFlags.Instance|BindingFlags.Public).Where(p=>p.CanWrite))
            if(fields.TryGetValue(field.Name,out var from)&&from.PropertyType==field.PropertyType)field.SetValue(target,from.GetValue(source));
    }
    public async Task<string> UploadFileAsync(IFormFile file,string subFolder)
    {
        var error=RegistrationService.ValidateFile(file);if(error!=null)throw new InvalidDataException(error);
        if(!Guid.TryParse(subFolder,out var id))throw new InvalidDataException("Geçersiz belge klasörü.");
        var folder=Path.Combine(env.ContentRootPath,"App_Data","uploads",id.ToString());Directory.CreateDirectory(folder);
        var name=Guid.NewGuid().ToString("N")+Path.GetExtension(file.FileName).ToLowerInvariant();
        await using(var stream=new FileStream(Path.Combine(folder,name),FileMode.CreateNew)){await file.CopyToAsync(stream);}
        return $"/uploads/{id}/{name}";
    }
    public async Task<ApplicationEntity> SaveApplicationAsync(ApplicationEntity application,List<ApplicationDocumentEntity> documents)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var existing=await db.Applications.SingleOrDefaultAsync(a=>a.Id==application.Id);
        var row=existing??ConvertTo<SqlApplicationEntity>(application);if(existing==null)db.Applications.Add(row);else Copy(application,row);
        foreach(var doc in documents){doc.ApplicationId=row.Id;if(!await db.ApplicationDocuments.AnyAsync(d=>d.Id==doc.Id))db.ApplicationDocuments.Add(ConvertTo<SqlApplicationDocumentEntity>(doc));}
        await db.SaveChangesAsync();await tx.CommitAsync();return ConvertTo<ApplicationEntity>(row);
    }
    public async Task<ApplicationEntity?> GetApplicationByTrackingAsync(string tcNo,string trackingCode)
    {
        var code=trackingCode.Trim().ToUpperInvariant();var row=await db.Applications.AsNoTracking().SingleOrDefaultAsync(a=>a.TcNo==tcNo.Trim()&&a.TrackingCode==code);return row==null?null:ConvertTo<ApplicationEntity>(row);
    }
    public async Task<List<ApplicationDocumentEntity>> GetApplicationDocumentsAsync(Guid id)=>(await db.ApplicationDocuments.AsNoTracking().Where(d=>d.ApplicationId==id).ToListAsync()).Select(ConvertTo<ApplicationDocumentEntity>).ToList();
    public async Task<List<ApplicationEntity>> GetAllApplicationsAsync(string? statusFilter=null,string? typeFilter=null,string? searchTerm=null)
    {
        var query=db.Applications.AsNoTracking();if(!string.IsNullOrWhiteSpace(statusFilter))query=query.Where(a=>a.Status==statusFilter);if(!string.IsNullOrWhiteSpace(typeFilter))query=query.Where(a=>a.ApplicationType==typeFilter);
        if(!string.IsNullOrWhiteSpace(searchTerm)){var s=searchTerm.Trim();query=query.Where(a=>a.FirstName.Contains(s)||a.LastName.Contains(s)||a.StudentNo.Contains(s)||a.TcNo.Contains(s)||a.TrackingCode.Contains(s));}
        return (await query.OrderByDescending(a=>a.CreatedAt).ToListAsync()).Select(ConvertTo<ApplicationEntity>).ToList();
    }
    public async Task<ApplicationEntity?> GetApplicationByIdAsync(Guid id){var row=await db.Applications.AsNoTracking().SingleOrDefaultAsync(a=>a.Id==id);return row==null?null:ConvertTo<ApplicationEntity>(row);}
    public async Task<bool> UpdateApplicationStatusAsync(Guid id,string newStatus,string? adminNotes)
    {
        if(newStatus is not ("BEKLEMEDE" or "ONAYLANDI" or "REDDEDILDI" or "EKSIK_BELGE" or "BIRIM_ATANDI" or "TAMAMLANDI"))return false;
        var row=await db.Applications.SingleOrDefaultAsync(a=>a.Id==id);if(row==null)return false;row.Status=newStatus;row.AdminNotes=adminNotes;row.UpdatedAt=DateTime.UtcNow;await db.SaveChangesAsync();return true;
    }
    public async Task<bool> AddAdditionalDocumentAsync(Guid id,ApplicationDocumentEntity document)
    {
        if(!await db.Applications.AnyAsync(a=>a.Id==id))return false;document.ApplicationId=id;db.ApplicationDocuments.Add(ConvertTo<SqlApplicationDocumentEntity>(document));await db.SaveChangesAsync();return true;
    }
    public async Task<List<UnitEntity>> GetAllUnitsAsync(string? facultyScope=null)
    {
        var q=db.Units.AsNoTracking();if(!string.IsNullOrWhiteSpace(facultyScope)&&facultyScope!="ALL")q=q.Where(u=>u.FacultyScope=="GENEL"||u.FacultyScope==facultyScope);
        var units=(await q.OrderBy(u=>u.Name).ToListAsync()).Select(ConvertTo<UnitEntity>).ToList();
        var counts=await db.Applications.Where(a=>a.AssignedUnitId!=null&&a.Status=="ONAYLANDI").GroupBy(a=>a.AssignedUnitId).Select(g=>new{Id=g.Key,Count=g.Count()}).ToListAsync();
        foreach(var unit in units)unit.AssignedCount=counts.FirstOrDefault(c=>c.Id==unit.Id)?.Count??0;return units;
    }
    public async Task<UnitEntity?> GetUnitByIdAsync(Guid id)=>(await GetAllUnitsAsync()).SingleOrDefault(u=>u.Id==id);
    public async Task<bool> SaveUnitAsync(UnitEntity unit)
    {
        if(unit.TotalQuota<0||string.IsNullOrWhiteSpace(unit.Name)||string.IsNullOrWhiteSpace(unit.Code))return false;
        var count=await db.Applications.CountAsync(a=>a.AssignedUnitId==unit.Id&&a.Status=="ONAYLANDI");if(count>unit.TotalQuota)return false;
        var row=await db.Units.SingleOrDefaultAsync(u=>u.Id==unit.Id);if(row==null){row=ConvertTo<SqlUnitEntity>(unit);db.Units.Add(row);}else Copy(unit,row);row.AssignedCount=count;
        try{await db.SaveChangesAsync();return true;}catch(DbUpdateException){db.ChangeTracker.Clear();return false;}
    }
    public async Task<bool> DeleteUnitAsync(Guid id)
    {
        var row=await db.Units.SingleOrDefaultAsync(u=>u.Id==id);if(row==null)return false;row.IsActive=false;await db.SaveChangesAsync();return true;
    }
    public async Task<bool> AssignStudentToUnitAsync(Guid applicationId,Guid unitId,string? notes,DateTime? startDate)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var unit=await db.Units.SingleOrDefaultAsync(u=>u.Id==unitId&&u.IsActive);var app=await db.Applications.SingleOrDefaultAsync(a=>a.Id==applicationId&&a.Status=="ONAYLANDI");
        if(unit==null||app==null||(unit.FacultyScope!="GENEL"&&unit.FacultyScope!=app.Faculty))return false;
        if(await db.Applications.CountAsync(a=>a.AssignedUnitId==unitId&&a.Status=="ONAYLANDI"&&a.Id!=applicationId)>=unit.TotalQuota)return false;
        app.AssignedUnitId=unit.Id;app.AssignedUnitName=unit.Name;app.AssignmentDate=DateTime.UtcNow;app.AssignmentNotes=notes;app.WorkStartDate=startDate??DateTime.UtcNow.Date.AddDays(7);app.UpdatedAt=DateTime.UtcNow;
        await db.SaveChangesAsync();await tx.CommitAsync();return true;
    }
    public async Task<bool> RemoveStudentAssignmentAsync(Guid id)
    {
        var row=await db.Applications.SingleOrDefaultAsync(a=>a.Id==id);if(row==null)return false;row.AssignedUnitId=null;row.AssignedUnitName=null;row.AssignmentDate=null;row.AssignmentNotes=null;row.WorkStartDate=null;row.UpdatedAt=DateTime.UtcNow;await db.SaveChangesAsync();return true;
    }
    public async Task<int> AutoAssignApprovedStudentsAsync(string? facultyScope=null)
    {
        var apps=(await GetAllApplicationsAsync("ONAYLANDI")).Where(a=>a.AssignedUnitId==null&&(facultyScope==null||facultyScope=="ALL"||a.Faculty==facultyScope));var count=0;
        foreach(var app in apps){var unit=(await GetAllUnitsAsync(app.Faculty)).Where(u=>u.IsActive&&u.AssignedCount<u.TotalQuota).OrderBy(u=>u.FacultyScope==app.Faculty?0:1).ThenBy(u=>u.AssignedCount).FirstOrDefault();if(unit!=null&&await AssignStudentToUnitAsync(app.Id,unit.Id,"Otomatik atama",null))count++;}return count;
    }
    public async Task<StudentEntity?> AuthenticateStudentAsync(string email,string password)
    {
        if(string.IsNullOrEmpty(password)||!AccountConventions.ValidStudentPassword(password.Trim()))return null;
        var normalized=email.Trim().ToLowerInvariant();var q=db.Students.AsQueryable();var row=Regex.IsMatch(normalized,@"^[0-9]{9}$")?await q.SingleOrDefaultAsync(s=>s.StudentNo==normalized):await q.SingleOrDefaultAsync(s=>s.StudentEmail==normalized);
        if(row==null||!StudentPassword.Verify(row.Password,password.Trim()))return null;
        if(identity!=null)await identity.EnsureAsync(row);
        if(!StudentPassword.IsHash(row.Password))row.Password=StudentPassword.Hash(password.Trim());row.LastLogin=DateTime.UtcNow;await db.SaveChangesAsync();return ConvertTo<StudentEntity>(row);
    }
    public async Task<StudentEntity?> GetStudentByEmailAsync(string email){var normalized=email.Trim().ToLowerInvariant();var row=await db.Students.AsNoTracking().SingleOrDefaultAsync(s=>s.StudentEmail==normalized);return row==null?null:ConvertTo<StudentEntity>(row);}
    public async Task<bool> RegisterStudentAsync(StudentEntity student)
    {
        var row=ConvertTo<SqlStudentEntity>(student);row.StudentEmail=row.StudentEmail.Trim().ToLowerInvariant();
        if (PilotCohortProvisioningService.IsPilotLogin(row.StudentNo)) return false;
        if(!AccountConventions.ValidStudentPassword(row.Password)||!Regex.IsMatch(row.TcNo,@"^[1-9][0-9]{10}$")||!AccountConventions.TryParseStudentNumber(row.StudentNo,out _)||!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(row.StudentEmail))return false;
        if(await db.Students.AnyAsync(s=>s.TcNo==row.TcNo||s.StudentNo==row.StudentNo||s.StudentEmail==row.StudentEmail))return false;
        if(!StudentPassword.IsHash(row.Password))row.Password=StudentPassword.Hash(row.Password);db.Students.Add(row);
        try{await db.SaveChangesAsync();if(identity!=null)await identity.EnsureAsync(row);student.Id=row.Id;return true;}catch(DbUpdateException){db.ChangeTracker.Clear();return false;}
    }
    public async Task<List<StudentEntity>> GetAllStudentsAsync()=>(await db.Students.AsNoTracking().OrderBy(s=>s.LastName).ToListAsync()).Select(ConvertTo<StudentEntity>).ToList();
}
