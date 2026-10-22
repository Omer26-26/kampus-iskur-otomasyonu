using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Services;
public record ImportSummary(int StudentsRead,int UnitsRead,int ApplicationsRead,int DocumentsRead,int StudentsAdded,int UnitsAdded,int ApplicationsAdded,int DocumentsAdded,bool Applied);
public class LegacySqlImporter(ApplicationDbContext db)
{
    private static async Task<List<T>> Read<T>(string folder,string name)
    {
        var path=Path.Combine(folder,name);if(!File.Exists(path))return [];
        var text=await File.ReadAllTextAsync(path);using var document=JsonDocument.Parse(text);
        if(document.RootElement.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("Kaynak JSON listesi geçersiz.");
        var ids=new HashSet<Guid>();
        foreach(var record in document.RootElement.EnumerateArray()){
            if(record.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Kaynak kayıt geçersiz.");
            var key=record.EnumerateObject().FirstOrDefault(p=>p.Name.Equals("Id",StringComparison.OrdinalIgnoreCase));
            if(key.Value.ValueKind!=JsonValueKind.String||!Guid.TryParse(key.Value.GetString(),out var id)||id==Guid.Empty||!ids.Add(id))throw new InvalidDataException("Kaynak kimliği eksik veya tekrarlı; yeni kimlik üretilmedi.");
        }
        return JsonSerializer.Deserialize<List<T>>(text,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Kaynak JSON listesi geçersiz.");
    }
    private static void Validate(object value)
    {
        if(!Validator.TryValidateObject(value,new(value),new List<ValidationResult>(),true))throw new InvalidDataException("Kaynak kayıt alanları doğrulanamadı; aktarım durduruldu.");
    }
    public async Task<ImportSummary> ImportAsync(string folder,bool apply)
    {
        if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Kaynak App_Data klasörü bulunamadı.");
        var students=await Read<StudentEntity>(folder,"students.json");var units=await Read<UnitEntity>(folder,"units.json");var apps=await Read<ApplicationEntity>(folder,"applications.json");var docs=await Read<ApplicationDocumentEntity>(folder,"documents.json");
        var sa=0;var ua=0;var aa=0;var da=0;
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        foreach(var source in students){var row=SqlApplicationStore.ConvertTo<SqlStudentEntity>(source);if(row.Id==Guid.Empty)throw new InvalidDataException("Kaynak öğrenci kimliği eksik.");row.StudentEmail=row.StudentEmail.Trim().ToLowerInvariant();if(!StudentPassword.IsHash(row.Password))row.Password=StudentPassword.Hash(row.Password);Validate(row);
            var existing=await db.Students.FindAsync(row.Id);if(existing!=null){if(existing.TcNo!=row.TcNo||existing.StudentNo!=row.StudentNo)throw new InvalidDataException("Kimlik çakışması; kayıtların üzerine yazılmadı.");continue;}
            if(db.Students.Local.Any(s=>s.Id==row.Id||s.TcNo==row.TcNo||s.StudentNo==row.StudentNo||s.StudentEmail==row.StudentEmail)||await db.Students.AnyAsync(s=>s.TcNo==row.TcNo||s.StudentNo==row.StudentNo||s.StudentEmail==row.StudentEmail))throw new InvalidDataException("Kaynak/hedef öğrenci benzersizlik çakışması.");
            db.Students.Add(row);sa++;
        }
        foreach(var source in units){var row=SqlApplicationStore.ConvertTo<SqlUnitEntity>(source);Validate(row);if(row.Id==Guid.Empty)throw new InvalidDataException("Kaynak birim kimliği eksik.");
            var existing=await db.Units.FindAsync(row.Id);if(existing!=null){if(existing.Code!=row.Code)throw new InvalidDataException("Birim kimliği çakışması.");continue;}
            if(db.Units.Local.Any(u=>u.Id==row.Id||u.Code==row.Code)||await db.Units.AnyAsync(u=>u.Code==row.Code))throw new InvalidDataException("Birim kodu çakışması.");db.Units.Add(row);ua++;
        }
        foreach(var source in apps){var row=SqlApplicationStore.ConvertTo<SqlApplicationEntity>(source);Validate(row);if(row.Id==Guid.Empty)throw new InvalidDataException("Kaynak başvuru kimliği eksik.");
            if(row.AssignedUnitId!=null&&!db.Units.Local.Any(u=>u.Id==row.AssignedUnitId)&&!await db.Units.AnyAsync(u=>u.Id==row.AssignedUnitId))throw new InvalidDataException("Kaynak başvurunun birimi eksik; aktarım durduruldu.");
            var existing=await db.Applications.FindAsync(row.Id);if(existing!=null){if(existing.TcNo!=row.TcNo||existing.TrackingCode!=row.TrackingCode)throw new InvalidDataException("Başvuru kimliği çakışması.");continue;}
            if(db.Applications.Local.Any(a=>a.Id==row.Id||a.TrackingCode==row.TrackingCode)||await db.Applications.AnyAsync(a=>a.TrackingCode==row.TrackingCode))throw new InvalidDataException("Başvuru takip kodu çakışması.");db.Applications.Add(row);aa++;
        }
        foreach(var source in docs){var row=SqlApplicationStore.ConvertTo<SqlApplicationDocumentEntity>(source);Validate(row);if(row.Id==Guid.Empty)throw new InvalidDataException("Kaynak belge kimliği eksik.");
            if(!db.Applications.Local.Any(a=>a.Id==row.ApplicationId)&&!await db.Applications.AnyAsync(a=>a.Id==row.ApplicationId))throw new InvalidDataException("Kaynak belgenin başvurusu eksik.");
            var existing=await db.ApplicationDocuments.FindAsync(row.Id);if(existing!=null){if(existing.ApplicationId!=row.ApplicationId)throw new InvalidDataException("Belge kimliği çakışması.");continue;}db.ApplicationDocuments.Add(row);da++;
        }
        if(apply){await db.SaveChangesAsync();await tx.CommitAsync();}else {await tx.RollbackAsync();db.ChangeTracker.Clear();}
        return new(students.Count,units.Count,apps.Count,docs.Count,sa,ua,aa,da,apply);
    }
}
