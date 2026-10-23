using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers
{
    public class AdminController : Controller
    {
        private readonly ISupabaseService _supabaseService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IWebHostEnvironment _env;
        private readonly RegistrationService _registration;

        public AdminController(ISupabaseService supabaseService, IHttpClientFactory httpClientFactory, IWebHostEnvironment env, RegistrationService registration)
        {
            _supabaseService = supabaseService;
            _httpClientFactory = httpClientFactory;
            _env = env;
            _registration = registration;
        }

        // GET: /Admin
        [HttpGet]
        public async Task<IActionResult> Index(string? status, string? type, string? search, string? faculty)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login", new { returnUrl = "/Admin" });

            var adminRole = LoginController.GetAdminRole(HttpContext.Session);
            var adminFaculty = LoginController.GetAdminFaculty(HttpContext.Session);

            // If faculty admin, force scope to their faculty
            if (adminRole == "FACULTY")
            {
                faculty = adminFaculty;
            }

            var all = await _supabaseService.GetAllApplicationsAsync();

            // Filter for faculty scope
            IEnumerable<ApplicationEntity> scopedAll = all;
            if (adminRole == "FACULTY")
            {
                scopedAll = all.Where(a => string.Equals(a.Faculty?.Trim(), adminFaculty.Trim(), StringComparison.OrdinalIgnoreCase));
            }
            else if (!string.IsNullOrWhiteSpace(faculty) && faculty != "ALL")
            {
                scopedAll = all.Where(a => string.Equals(a.Faculty?.Trim(), faculty.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            var scopedList = scopedAll.ToList();

            // Apply filters (status, type, search)
            var filtered = scopedList.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(status))
                filtered = filtered.Where(a => a.Status == status);

            if (!string.IsNullOrWhiteSpace(type))
                filtered = filtered.Where(a => a.ApplicationType == type);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLowerInvariant();
                filtered = filtered.Where(a =>
                    (a.FirstName != null && a.FirstName.ToLowerInvariant().Contains(term)) ||
                    (a.LastName != null && a.LastName.ToLowerInvariant().Contains(term)) ||
                    (a.TcNo != null && a.TcNo.Contains(term)) ||
                    (a.TrackingCode != null && a.TrackingCode.ToLowerInvariant().Contains(term)) ||
                    (a.StudentNo != null && a.StudentNo.Contains(term)) ||
                    (a.Department != null && a.Department.ToLowerInvariant().Contains(term))
                );
            }

            var result = filtered.OrderByDescending(a => a.CreatedAt).ToList();

            ViewBag.CurrentStatus = status;
            ViewBag.CurrentType = type;
            ViewBag.SearchTerm = search;
            ViewBag.CurrentFaculty = faculty;
            ViewBag.AdminRole = adminRole;
            ViewBag.AdminFaculty = adminFaculty;
            ViewBag.Faculties = FacultyConstants.Faculties;

            // Counters for the current faculty scope
            ViewBag.TotalCount = scopedList.Count;
            ViewBag.PendingCount = scopedList.Count(a => a.Status == "BEKLEMEDE");
            ViewBag.ApprovedCount = scopedList.Count(a => a.Status == "ONAYLANDI");
            ViewBag.MissingDocsCount = scopedList.Count(a => a.Status == "EKSIK_BELGE");
            ViewBag.RejectedCount = scopedList.Count(a => a.Status == "REDDEDILDI");

            return View(result);
        }

        // GET: /Admin/Detail/5
        [HttpGet]
        public async Task<IActionResult> Detail(Guid id)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login", new { returnUrl = $"/Admin/Detail/{id}" });

            var app = await _supabaseService.GetApplicationByIdAsync(id);
            if (app == null)
                return NotFound();

            var adminRole = LoginController.GetAdminRole(HttpContext.Session);
            var adminFaculty = LoginController.GetAdminFaculty(HttpContext.Session);

            // Faculty Admin can only view their own faculty's students
            if (adminRole == "FACULTY" && !string.Equals(app.Faculty?.Trim(), adminFaculty.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "Bu öğrencinin belgelerini görüntüleme yetkiniz bulunmamaktadır.";
                return RedirectToAction("Index");
            }

            var docs = await _supabaseService.GetApplicationDocumentsAsync(id);
            var allUnits = await _supabaseService.GetAllUnitsAsync(adminRole == "FACULTY" ? adminFaculty : null);
            UnitEntity? assignedUnit = null;
            if (app.AssignedUnitId.HasValue)
            {
                assignedUnit = allUnits.FirstOrDefault(u => u.Id == app.AssignedUnitId.Value) 
                               ?? await _supabaseService.GetUnitByIdAsync(app.AssignedUnitId.Value);
            }

            var model = new ApplicationDetailViewModel
            {
                Application = app,
                Documents = docs,
                Reviews = await _registration.ReviewsAsync(id),
                AssignedUnit = assignedUnit,
                AvailableUnits = allUnits.Where(u => u.IsActive).ToList()
            };

            ViewBag.AdminRole = adminRole;
            ViewBag.AdminFaculty = adminFaculty;

            return View(model);
        }

        // POST: /Admin/UpdateStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(AdminStatusUpdateViewModel model)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login");

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Geçersiz durum güncelleme isteği.";
                return RedirectToAction("Detail", new { id = model.Id });
            }

            var app = await _supabaseService.GetApplicationByIdAsync(model.Id);
            if (app == null)
                return NotFound();

            var adminRole = LoginController.GetAdminRole(HttpContext.Session);
            var adminFaculty = LoginController.GetAdminFaculty(HttpContext.Session);

            if (adminRole == "FACULTY" && !string.Equals(app.Faculty?.Trim(), adminFaculty.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "Bu öğrencinin durumunu güncelleme yetkiniz bulunmamaktadır.";
                return RedirectToAction("Index");
            }

            if (!new[] { "BEKLEMEDE", "ONAYLANDI", "EKSIK_BELGE", "REDDEDILDI" }.Contains(model.Status)) return BadRequest();
            using var lease = await _registration.LockAsync(app.TcNo);
            var member = await _registration.FindMemberAsync(app.TcNo, app.StudentNo);
            if (member == null || !member.IsActive || member.Faculty != app.Faculty)
            { TempData["ErrorMessage"] = "Öğrencinin aktif kazanan kaydı bulunmuyor."; return RedirectToAction("Detail", new { id = model.Id }); }
            if (model.Status == "ONAYLANDI" && !await _registration.CompleteAsync(app))
            { TempData["ErrorMessage"] = "Zorunlu evraklar yüklenmeden kayıt onaylanamaz."; return RedirectToAction("Detail", new { id = model.Id }); }
            var success = await _supabaseService.UpdateApplicationStatusAsync(model.Id, model.Status, model.AdminNotes);
            if (success)
            {
                TempData["SuccessMessage"] = $"Başvuru durumu başarıyla güncellendi: {model.Status}";
            }
            else
            {
                TempData["ErrorMessage"] = "Başvuru güncellenirken bir sorun oluştu.";
            }

            return RedirectToAction("Detail", new { id = model.Id });
        }

        // GET: /Admin/DownloadDocument?docId=...
        [HttpGet]
        public async Task<IActionResult> DownloadDocument(Guid docId)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login");

            // Look up doc across applications
            var all = await _supabaseService.GetAllApplicationsAsync();
            ApplicationEntity? targetApp = null;
            ApplicationDocumentEntity? targetDoc = null;

            foreach (var a in all)
            {
                var docs = await _supabaseService.GetApplicationDocumentsAsync(a.Id);
                var found = docs.FirstOrDefault(d => d.Id == docId);
                if (found != null)
                {
                    targetApp = a;
                    targetDoc = found;
                    break;
                }
            }

            if (targetApp == null || targetDoc == null)
                return NotFound("Belge bulunamadı.");

            var adminRole = LoginController.GetAdminRole(HttpContext.Session);
            var adminFaculty = LoginController.GetAdminFaculty(HttpContext.Session);
            if (adminRole == "FACULTY" && !string.Equals(targetApp.Faculty?.Trim(), adminFaculty.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Forbid();
            }

            var fileBytes = await RetrieveDocumentBytesAsync(targetDoc.FilePath);
            if (fileBytes == null || fileBytes.Length == 0)
                return NotFound("Belge dosyası fiziksel olarak bulunamadı.");

            var ext = Path.GetExtension(targetDoc.FileName);
            if (string.IsNullOrWhiteSpace(ext)) ext = ".pdf";

            var cleanDocName = MakeSafeFilename(targetDoc.DocumentName);
            var cleanStudentName = MakeSafeFilename($"{targetApp.FirstName}_{targetApp.LastName}");
            var downloadFileName = $"{targetApp.TcNo}_{cleanStudentName}_{cleanDocName}{ext}";

            var contentType = !string.IsNullOrWhiteSpace(targetDoc.ContentType) ? targetDoc.ContentType : "application/octet-stream";
            return File(fileBytes, contentType, downloadFileName);
        }

        // GET: /Admin/DownloadStudentZip?id=...
        [HttpGet]
        public async Task<IActionResult> DownloadStudentZip(Guid id)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login");

            var app = await _supabaseService.GetApplicationByIdAsync(id);
            if (app == null)
                return NotFound("Öğrenci başvurusu bulunamadı.");

            var adminRole = LoginController.GetAdminRole(HttpContext.Session);
            var adminFaculty = LoginController.GetAdminFaculty(HttpContext.Session);
            if (adminRole == "FACULTY" && !string.Equals(app.Faculty?.Trim(), adminFaculty.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Forbid();
            }

            var docs = await _supabaseService.GetApplicationDocumentsAsync(id);

            using var memoryStream = new MemoryStream();
            using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
            {
                // 1. Add Summary Info Text file for Insurance & Records
                var infoText = GenerateStudentSummaryText(app, docs);
                var infoEntry = archive.CreateEntry("00_OGRENCI_VE_SIGORTA_BILGILERI.txt", CompressionLevel.Optimal);
                using (var entryStream = infoEntry.Open())
                using (var writer = new StreamWriter(entryStream, Encoding.UTF8))
                {
                    await writer.WriteAsync(infoText);
                }

                // 2. Add each document
                int index = 1;
                foreach (var doc in docs)
                {
                    var fileBytes = await RetrieveDocumentBytesAsync(doc.FilePath);
                    if (fileBytes != null && fileBytes.Length > 0)
                    {
                        var ext = Path.GetExtension(doc.FileName);
                        if (string.IsNullOrWhiteSpace(ext)) ext = ".pdf";

                        var cleanDocName = MakeSafeFilename(doc.DocumentName);
                        var entryName = $"{index:D2}_{cleanDocName}{ext}";
                        var docEntry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                        using var docStream = docEntry.Open();
                        await docStream.WriteAsync(fileBytes, 0, fileBytes.Length);
                        index++;
                    }
                }
            }

            memoryStream.Position = 0;
            var safeName = MakeSafeFilename($"{app.FirstName}_{app.LastName}");
            var zipFileName = $"{app.TcNo}_{safeName}_ISKUR_Evraklari.zip";
            return File(memoryStream.ToArray(), "application/zip", zipFileName);
        }

        // GET: /Admin/DownloadBulkZip
        [HttpGet]
        public async Task<IActionResult> DownloadBulkZip(string? status, string? type, string? search, string? faculty)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login");

            var adminRole = LoginController.GetAdminRole(HttpContext.Session);
            var adminFaculty = LoginController.GetAdminFaculty(HttpContext.Session);

            if (adminRole == "FACULTY") faculty = adminFaculty;

            var all = await _supabaseService.GetAllApplicationsAsync();

            IEnumerable<ApplicationEntity> scoped = all;
            if (adminRole == "FACULTY")
            {
                scoped = scoped.Where(a => string.Equals(a.Faculty?.Trim(), adminFaculty.Trim(), StringComparison.OrdinalIgnoreCase));
            }
            else if (!string.IsNullOrWhiteSpace(faculty) && faculty != "ALL")
            {
                scoped = scoped.Where(a => string.Equals(a.Faculty?.Trim(), faculty.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(status)) scoped = scoped.Where(a => a.Status == status);
            if (!string.IsNullOrWhiteSpace(type)) scoped = scoped.Where(a => a.ApplicationType == type);

            var list = scoped.ToList();
            if (list.Count == 0)
            {
                TempData["ErrorMessage"] = "İndirilecek başvuru bulunamadı.";
                return RedirectToAction("Index");
            }

            using var memoryStream = new MemoryStream();
            using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
            {
                foreach (var student in list)
                {
                    var studentFolder = $"{MakeSafeFilename(student.FirstName)}_{MakeSafeFilename(student.LastName)}_{student.TcNo}";
                    var docs = await _supabaseService.GetApplicationDocumentsAsync(student.Id);

                    // Student info file
                    var infoText = GenerateStudentSummaryText(student, docs);
                    var infoEntry = archive.CreateEntry($"{studentFolder}/00_BILGILER.txt", CompressionLevel.Optimal);
                    using (var entryStream = infoEntry.Open())
                    using (var writer = new StreamWriter(entryStream, Encoding.UTF8))
                    {
                        await writer.WriteAsync(infoText);
                    }

                    // Documents
                    int docIndex = 1;
                    foreach (var doc in docs)
                    {
                        var bytes = await RetrieveDocumentBytesAsync(doc.FilePath);
                        if (bytes != null && bytes.Length > 0)
                        {
                            var ext = Path.GetExtension(doc.FileName);
                            if (string.IsNullOrWhiteSpace(ext)) ext = ".pdf";

                            var docName = MakeSafeFilename(doc.DocumentName);
                            var entry = archive.CreateEntry($"{studentFolder}/{docIndex:D2}_{docName}{ext}", CompressionLevel.Optimal);
                            using var s = entry.Open();
                            await s.WriteAsync(bytes, 0, bytes.Length);
                            docIndex++;
                        }
                    }
                }
            }

            memoryStream.Position = 0;
            var scopeLabel = adminRole == "FACULTY" ? MakeSafeFilename(adminFaculty) : "Tum_Universite";
            var statusLabel = !string.IsNullOrWhiteSpace(status) ? $"_{status}" : "";
            var zipName = $"ISKUR_Toplu_Evraklar_{scopeLabel}{statusLabel}_{DateTime.Now:yyyyMMdd_HHmm}.zip";
            return File(memoryStream.ToArray(), "application/zip", zipName);
        }

        // GET: /Admin/ExportCsv
        [HttpGet]
        public async Task<IActionResult> ExportCsv(string? status, string? type, string? faculty)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login");

            var adminRole = LoginController.GetAdminRole(HttpContext.Session);
            var adminFaculty = LoginController.GetAdminFaculty(HttpContext.Session);

            if (adminRole == "FACULTY") faculty = adminFaculty;

            var all = await _supabaseService.GetAllApplicationsAsync();
            IEnumerable<ApplicationEntity> scoped = all;

            if (adminRole == "FACULTY")
            {
                scoped = scoped.Where(a => string.Equals(a.Faculty?.Trim(), adminFaculty.Trim(), StringComparison.OrdinalIgnoreCase));
            }
            else if (!string.IsNullOrWhiteSpace(faculty) && faculty != "ALL")
            {
                scoped = scoped.Where(a => string.Equals(a.Faculty?.Trim(), faculty.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(status)) scoped = scoped.Where(a => a.Status == status);
            if (!string.IsNullOrWhiteSpace(type)) scoped = scoped.Where(a => a.ApplicationType == type);

            var apps = scoped.OrderByDescending(a => a.CreatedAt).ToList();

            var sb = new StringBuilder();
            sb.AppendLine("Takip Kodu;T.C. Kimlik No;Ad;Soyad;Telefon;E-Posta;Öğrenci No;Fakülte;Bölüm;IBAN;Başvuru Türü;Durum;Başvuru Tarihi;Yönetici Notu");

            foreach (var app in apps)
            {
                var typeStr = app.ApplicationType == "YURTTA_KALAN" ? "Yurtta Kalan" : "Yurtta Kalmayan (Hane Geliri)";
                var statusStr = app.Status switch
                {
                    "BEKLEMEDE" => "İnceleme Bekliyor",
                    "ONAYLANDI" => "Onaylandı",
                    "EKSIK_BELGE" => "Eksik Belge Talebi",
                    "REDDEDILDI" => "Reddedildi",
                    _ => app.Status
                };

                sb.AppendLine($"{app.TrackingCode};{app.TcNo};{app.FirstName};{app.LastName};{app.Phone};{app.Email};{app.StudentNo};{app.Faculty};{app.Department};{app.Iban};{typeStr};{statusStr};{app.CreatedAt:dd.MM.yyyy HH:mm};\"{app.AdminNotes?.Replace("\"", "\"\"")}\"");
            }

            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            var scopeLabel = adminRole == "FACULTY" ? MakeSafeFilename(adminFaculty) : "Universite";
            return File(bytes, "text/csv; charset=utf-8", $"ISKUR_{scopeLabel}_Basvurulari_{DateTime.Now:yyyyMMdd_HHmm}.csv");
        }

        #region Stage 2: Unit Management & Student Assignment Actions
        // GET: /Admin/Units
        [HttpGet]
        public async Task<IActionResult> Units(string? faculty)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login", new { returnUrl = "/Admin/Units" });

            var adminRole = LoginController.GetAdminRole(HttpContext.Session);
            var adminFaculty = LoginController.GetAdminFaculty(HttpContext.Session);

            if (adminRole == "FACULTY")
            {
                faculty = adminFaculty;
            }

            var units = await _supabaseService.GetAllUnitsAsync(faculty);

            ViewBag.AdminRole = adminRole;
            ViewBag.AdminFaculty = adminFaculty;
            ViewBag.CurrentFaculty = faculty;
            ViewBag.Faculties = FacultyConstants.Faculties;

            // Stats
            ViewBag.TotalUnits = units.Count;
            ViewBag.TotalQuota = units.Sum(u => u.TotalQuota);
            ViewBag.TotalAssigned = units.Sum(u => u.AssignedCount);
            ViewBag.AvailableQuota = Math.Max(0, units.Sum(u => u.TotalQuota) - units.Sum(u => u.AssignedCount));

            return View(units);
        }

        // POST: /Admin/SaveUnit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveUnit(UnitEntity unit)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login");

            if (string.IsNullOrWhiteSpace(unit.Name) || string.IsNullOrWhiteSpace(unit.Code))
            {
                TempData["ErrorMessage"] = "Birim adı ve birim kodu alanları zorunludur.";
                return RedirectToAction("Units");
            }

            if (unit.TotalQuota <= 0) unit.TotalQuota = 10;

            var existing = await _supabaseService.GetUnitByIdAsync(unit.Id);
            if (existing != null)
            {
                existing.Name = unit.Name;
                existing.Code = unit.Code;
                existing.Category = unit.Category;
                existing.FacultyScope = unit.FacultyScope;
                existing.TotalQuota = unit.TotalQuota;
                existing.SupervisorName = unit.SupervisorName;
                existing.SupervisorTitle = unit.SupervisorTitle;
                existing.SupervisorEmail = unit.SupervisorEmail;
                existing.SupervisorPhone = unit.SupervisorPhone;
                existing.WorkLocation = unit.WorkLocation;
                existing.Description = unit.Description;
                existing.IsActive = unit.IsActive;
                if(!await _supabaseService.SaveUnitAsync(existing)){TempData["ErrorMessage"]="Birim kaydedilemedi. Kod benzersizliğini ve mevcut atamalara göre kontenjanı kontrol ediniz.";return RedirectToAction("Units");}
                TempData["SuccessMessage"] = $"'{existing.Name}' birim bilgileri başarıyla güncellendi.";
            }
            else
            {
                unit.Id = Guid.NewGuid();
                unit.CreatedAt = DateTime.UtcNow;
                if(!await _supabaseService.SaveUnitAsync(unit)){TempData["ErrorMessage"]="Birim kaydedilemedi. Kod benzersizliğini ve kontenjanı kontrol ediniz.";return RedirectToAction("Units");}
                TempData["SuccessMessage"] = $"Yeni birim '{unit.Name}' başarıyla eklendi.";
            }

            return RedirectToAction("Units");
        }

        // POST: /Admin/DeleteUnit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUnit(Guid id)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login");

            if (!LoginController.IsSuperAdmin(HttpContext.Session))
            {
                TempData["ErrorMessage"] = "Birim silme yetkisi yalnızca Süper Yöneticiye (Rektörlük) aittir.";
                return RedirectToAction("Units");
            }

            var unit = await _supabaseService.GetUnitByIdAsync(id);
            if (unit != null)
            {
                await _supabaseService.DeleteUnitAsync(id);
                TempData["SuccessMessage"] = $"'{unit.Name}' birimi başarıyla silindi.";
            }

            return RedirectToAction("Units");
        }

        // POST: /Admin/AssignStudent
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignStudent(UnitAssignmentViewModel model)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login");

            var app = await _supabaseService.GetApplicationByIdAsync(model.ApplicationId);
            if (app == null) return NotFound();

            var adminRole = LoginController.GetAdminRole(HttpContext.Session);
            var adminFaculty = LoginController.GetAdminFaculty(HttpContext.Session);
            if (adminRole == "FACULTY" && !string.Equals(app.Faculty?.Trim(), adminFaculty.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "Bu öğrenciyi görevlendirme yetkiniz bulunmamaktadır.";
                return RedirectToAction("Index");
            }

            var unit = await _supabaseService.GetUnitByIdAsync(model.UnitId);
            if (unit == null)
            {
                TempData["ErrorMessage"] = "Seçilen birim bulunamadı.";
                return RedirectToAction("Detail", new { id = model.ApplicationId });
            }

            if (unit.AssignedCount >= unit.TotalQuota && app.AssignedUnitId != unit.Id)
            {
                TempData["ErrorMessage"] = $"'{unit.Name}' biriminin kontenjanı dolmuştur ({unit.AssignedCount}/{unit.TotalQuota}).";
                return RedirectToAction("Detail", new { id = model.ApplicationId });
            }

            var success = await _supabaseService.AssignStudentToUnitAsync(model.ApplicationId, model.UnitId, model.Notes, model.WorkStartDate);
            if (success)
            {
                TempData["SuccessMessage"] = $"Öğrenci başarıyla '{unit.Name}' birimine görevlendirildi.";
            }
            else
            {
                TempData["ErrorMessage"] = "Görevlendirme işlemi sırasında bir hata oluştu.";
            }

            return RedirectToAction("Detail", new { id = model.ApplicationId });
        }

        // POST: /Admin/RemoveAssignment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveAssignment(Guid applicationId)
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login");

            var app = await _supabaseService.GetApplicationByIdAsync(applicationId);
            if (app == null) return NotFound();

            var adminRole = LoginController.GetAdminRole(HttpContext.Session);
            var adminFaculty = LoginController.GetAdminFaculty(HttpContext.Session);
            if (adminRole == "FACULTY" && !string.Equals(app.Faculty?.Trim(), adminFaculty.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "Yetkisiz işlem.";
                return RedirectToAction("Index");
            }

            var success = await _supabaseService.RemoveStudentAssignmentAsync(applicationId);
            if (success)
            {
                TempData["SuccessMessage"] = "Öğrencinin birim görevlendirmesi kaldırıldı.";
            }

            return RedirectToAction("Detail", new { id = applicationId });
        }

        // POST: /Admin/AutoAssign
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AutoAssign()
        {
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login");

            var adminRole = LoginController.GetAdminRole(HttpContext.Session);
            var adminFaculty = LoginController.GetAdminFaculty(HttpContext.Session);

            string? scope = adminRole == "FACULTY" ? adminFaculty : null;
            int count = await _supabaseService.AutoAssignApprovedStudentsAsync(scope);

            if (count > 0)
            {
                TempData["SuccessMessage"] = $"Akıllı Eşleştirme Motoru: Onaylanan {count} öğrenci uygun birimlere otomatik olarak görevlendirildi!";
            }
            else
            {
                TempData["ErrorMessage"] = "Görevlendirilecek onaylı ve atanmamış öğrenci bulunamadı veya uygun kontenjan kalmadı.";
            }

            return RedirectToAction("Units");
        }
        #endregion

        // Helper: retrieve file bytes from disk or remote Supabase storage
        private async Task<byte[]?> RetrieveDocumentBytesAsync(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return null;

            // 1. Supabase public URL
            if (filePath.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                filePath.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var client = _httpClientFactory.CreateClient();
                    return await client.GetByteArrayAsync(filePath);
                }
                catch
                {
                    return null;
                }
            }

            // 2. Local uploads folder
            var cleanPath = filePath.TrimStart('/', '\\');
            if (!cleanPath.StartsWith("uploads/",StringComparison.OrdinalIgnoreCase)) return null;
            var root = Path.Combine(_env.ContentRootPath,"App_Data");
            var localPath = Path.GetFullPath(Path.Combine(root,cleanPath));
            if(!localPath.StartsWith(Path.GetFullPath(root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) return null;
            if(!System.IO.File.Exists(localPath)) {
                root = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath,"wwwroot");
                localPath=Path.GetFullPath(Path.Combine(root,cleanPath));
                if(!localPath.StartsWith(Path.GetFullPath(root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) return null;
            }
            if (System.IO.File.Exists(localPath))
            {
                return await System.IO.File.ReadAllBytesAsync(localPath);
            }

            return null;
        }

        private static string GenerateStudentSummaryText(ApplicationEntity app, List<ApplicationDocumentEntity> docs)
        {
            var sb = new StringBuilder();
            sb.AppendLine("================================================================================");
            sb.AppendLine("SELÇUK ÜNİVERSİTESİ - İŞKUR GENÇLİK PROGRAMI ÖĞRENCİ VE SİGORTA BİLGİ DOSYASI");
            sb.AppendLine("================================================================================");
            sb.AppendLine($"Tarih             : {DateTime.Now:dd.MM.yyyy HH:mm}");
            sb.AppendLine($"Takip Kodu        : {app.TrackingCode}");
            sb.AppendLine($"Durum             : {app.Status}");
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine("1. KİMLİK VE İLETİŞİM BİLGİLERİ");
            sb.AppendLine($"T.C. Kimlik No    : {app.TcNo}");
            sb.AppendLine($"Adı Soyadı        : {app.FirstName} {app.LastName}");
            sb.AppendLine($"Öğrenci Numarası  : {app.StudentNo}");
            sb.AppendLine($"Fakülte / Y.Okul  : {app.Faculty}");
            sb.AppendLine($"Bölüm / Program   : {app.Department}");
            sb.AppendLine($"Telefon           : {app.Phone}");
            sb.AppendLine($"E-Posta           : {app.Email}");
            sb.AppendLine($"Banka IBAN        : {app.Iban}");
            sb.AppendLine($"Başvuru Türü      : {(app.ApplicationType == "YURTTA_KALAN" ? "Yurtta Kalan Öğrenci" : "Yurtta Kalmayan (Hane Geliri Sınırı)")}");
            sb.AppendLine($"Başvuru Tarihi    : {app.CreatedAt:dd.MM.yyyy HH:mm:ss}");
            if (!string.IsNullOrWhiteSpace(app.AdminNotes))
            {
                sb.AppendLine($"Yönetici Notu     : {app.AdminNotes}");
            }
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine($"2. İBRAZ EDİLEN RESMİ BELGELER (Toplam: {docs.Count} Adet)");
            int i = 1;
            foreach (var d in docs)
            {
                sb.AppendLine($"[{i:D2}] {d.DocumentName} ({d.FileName}) - Boyut: {d.FileSize / 1024} KB");
                i++;
            }
            sb.AppendLine("================================================================================");
            sb.AppendLine("NOT: Bu dosya ve ekli belgeler SGK 4/a sigorta giriş işlemleri ve kurum içi");
            sb.AppendLine("arşivleme amacıyla yetkili komisyon tarafından oluşturulmuştur.");
            sb.AppendLine("================================================================================");
            return sb.ToString();
        }

        private static string MakeSafeFilename(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Belge";
            var turkishChars = new Dictionary<char, char>
            {
                {'ç','c'}, {'Ç','C'}, {'ğ','g'}, {'Ğ','G'}, {'ı','i'}, {'İ','I'},
                {'ö','o'}, {'Ö','O'}, {'ş','s'}, {'Ş','S'}, {'ü','u'}, {'Ü','U'}
            };
            var sb = new StringBuilder();
            foreach (var c in name)
            {
                if (turkishChars.TryGetValue(c, out var repl))
                    sb.Append(repl);
                else
                    sb.Append(c);
            }
            var result = Regex.Replace(sb.ToString(), @"[^a-zA-Z0-9_\-]", "_");
            return result.Trim('_');
        }
    }
}
