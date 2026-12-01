using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers
{
    public class BasvuruController : Controller
    {
        private readonly ISupabaseService _supabaseService;
        private readonly ITaahhutnameService _taahhutnameService;
        private readonly RegistrationService _registration;

        public BasvuruController(ISupabaseService supabaseService, ITaahhutnameService taahhutnameService, RegistrationService registration)
        {
            _supabaseService = supabaseService;
            _taahhutnameService = taahhutnameService;
            _registration = registration;
        }

        // GET: /Basvuru
        [HttpGet]
        public IActionResult Index() => RedirectToAction("Index", "Kayit");

        private async Task<MemberViewModel?> CurrentMemberAsync()
        {
            if (!IskurController.IsStudentLoggedIn(HttpContext.Session)) return null;
            return await _registration.FindMemberAsync(HttpContext.Session.GetString(IskurController.StudentTcNoKey) ?? "", HttpContext.Session.GetString(IskurController.StudentNoKey) ?? "");
        }

        // GET: /Basvuru/DownloadTaahhutname
        [HttpGet]
        public IActionResult DownloadTaahhutname(string? tcNo, string? fullName, string? studentNo, string? faculty, string? department, string? iban, string? phone, string? appType)
        {
            if (SyntheticAccountCatalog.IsSyntheticStudentNo(HttpContext.Session.GetString(IskurController.StudentNoKey)))
                return StatusCode(403, "Pilot test hesabı için resmî taahhütname oluşturulmaz.");
            var docBytes = _taahhutnameService.GenerateTaahhutnameWord(tcNo, fullName, studentNo, faculty, department, iban, phone, appType);
            var fileName = "ISKUR_Genclik_Programi_Katilimci_Taahhutnamesi.docx";
            return File(docBytes, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", fileName);
        }

        // POST: /Basvuru/Submit
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(140 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 140 * 1024 * 1024)]
        public async Task<IActionResult> Submit(ApplicationSubmitViewModel model)
        {
            if (SyntheticAccountCatalog.IsSyntheticStudentNo(HttpContext.Session.GetString(IskurController.StudentNoKey)))
                return StatusCode(403, "Pilot test hesabıyla gerçek başvuru belgesi yüklenemez.");
            using var lease = await _registration.LockAsync(HttpContext.Session.GetString(IskurController.StudentTcNoKey) ?? "");
            var member = await CurrentMemberAsync();
            if (member == null || !member.IsActive) return StatusCode(StatusCodes.Status403Forbidden);
            var registration = await _registration.ForMemberAsync(member);
            if (registration.Application != null) return RedirectToAction("Index", "Kayit");
            model.TcNo = member.TcNo; model.StudentNo = member.StudentNo;
            model.FirstName = member.FirstName; model.LastName = member.LastName;
            model.Faculty = member.Faculty; model.Department = member.Department;
            model.Email = member.Email; model.Phone = member.Phone;
            foreach (var key in new[] { "TcNo", "StudentNo", "FirstName", "LastName", "Faculty", "Department", "Email", "Phone" }) ModelState.Remove(key);
            if (model.ApplicationType != "YURTTA_KALAN" && model.ApplicationType != "YURTTA_KALMAYAN") ModelState.AddModelError("ApplicationType", "Geçerli bir başvuru türü seçiniz.");
            foreach (var file in Request.Form.Files)
            {
                var error = RegistrationService.ValidateFile(file);
                if (error != null) ModelState.AddModelError("", error);
            }
            if (!ModelState.IsValid)
            {
                ViewBag.ErrorMessage = "Lütfen formdaki tüm zorunlu alanları ve belgeleri kontrol ediniz.";
                return View("Index", model);
            }

            // Generate unique tracking code
            var trackingCode = $"ISK-{DateTime.Now.Year}-{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}";

            var application = new ApplicationEntity
            {
                Id = Guid.NewGuid(),
                TcNo = model.TcNo.Trim(),
                FirstName = model.FirstName.Trim().ToUpperInvariant(),
                LastName = model.LastName.Trim().ToUpperInvariant(),
                Phone = model.Phone.Trim(),
                Email = model.Email.Trim().ToLowerInvariant(),
                StudentNo = model.StudentNo.Trim(),
                Faculty = model.Faculty.Trim(),
                Department = model.Department.Trim(),
                Iban = model.Iban.Trim().ToUpperInvariant(),
                ApplicationType = model.ApplicationType, // "YURTTA_KALAN" veya "YURTTA_KALMAYAN"
                Status = "BEKLEMEDE",
                TrackingCode = trackingCode,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            var documents = new List<ApplicationDocumentEntity>();

            // Helper to upload and create doc entry
            async Task ProcessDocument(IFormFile? file, string category, string displayName)
            {
                if (file != null && file.Length > 0)
                {
                    var fileUrl = await _supabaseService.UploadFileAsync(file, application.Id.ToString());
                    documents.Add(new ApplicationDocumentEntity
                    {
                        Id = Guid.NewGuid(),
                        ApplicationId = application.Id,
                        DocumentCategory = category,
                        DocumentName = displayName,
                        FileName = file.FileName,
                        FilePath = fileUrl,
                        FileSize = file.Length,
                        ContentType = file.ContentType,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            // Ortak / Kategori 1 Belgeleri
            await ProcessDocument(model.OgrenciBelgesi, "ogrenci_belgesi", "Öğrenci Belgesi");
            await ProcessDocument(model.KimlikFotokopisi, "kimlik_fotokopisi", "Kimlik Fotokopisi");
            await ProcessDocument(model.AdliSicil, "adli_sicil", "Adli Sicil Kaydı (e-Devlet)");
            await ProcessDocument(model.IbanBelgesi, "iban_belgesi", "Banka IBAN Belgesi / Dekont");
            await ProcessDocument(model.YerlesimYeri, "yerlesim_yeri", "Tarihçeli Yerleşim Yeri ve Diğer Adres Belgesi");
            await ProcessDocument(model.SgkDokumu, "sgk_dokumu", "SGK Tescil ve Hizmet Dökümü");
            await ProcessDocument(model.SaglikRaporu, "saglik_raporu", "Sağlık Raporu");
            await ProcessDocument(model.Taahhutname, "taahhutname", "İŞKUR Gençlik Programı Katılımcı Taahhütnamesi (Islak İmzalı)");

            // Kategori 2: Yurtta Kalmayan Belgeleri
            if (model.ApplicationType == "YURTTA_KALMAYAN")
            {
                await ProcessDocument(model.NufusKayit, "nufus_kayit", "Nüfus Kayıt Örneği Belgesi");
                await ProcessDocument(model.AyniHanedeIkamet, "ayni_hanede_ikamet", "Aynı Hanede İkamet Eden Kişi Belgesi");

                if (model.SgkDokumuHane != null)
                {
                    int index = 1;
                    foreach (var file in model.SgkDokumuHane)
                    {
                        await ProcessDocument(file, "sgk_dokumu_hane", $"Hane Bireyi SGK Tescil Dökümü ({index++})");
                    }
                }

                if (model.HaneGelirBeyani != null)
                {
                    int index = 1;
                    foreach (var file in model.HaneGelirBeyani)
                    {
                        await ProcessDocument(file, "hane_gelir_beyani", $"Hane Gelir Beyanı - Maaş Bordrosu ({index++})");
                    }
                }
            }

            application.Status = RegistrationService.Complete(application, documents) ? "BEKLEMEDE" : "EKSIK_BELGE";
            await _supabaseService.SaveApplicationAsync(application, documents);

            TempData["SuccessMessage"] = application.Status == "EKSIK_BELGE" ? "Yüklenen evraklar kaydedildi. Eksik belgeleri Kayıt İşlemleri bölümünden tamamlayınız." : "Evraklarınız kaydedildi ve yetkili incelemesine gönderildi. Kayıt, yetkili onayıyla tamamlanır.";
            return RedirectToAction("Index", "Kayit");
        }

        // GET: /Basvuru/Success?trackingCode=...
        [HttpGet]
        public async Task<IActionResult> Success(string trackingCode)
        {
            if (string.IsNullOrWhiteSpace(trackingCode))
                return RedirectToAction("Index");

            var member = await CurrentMemberAsync();
            if (member == null) return RedirectToAction("Index");
            var app = await _supabaseService.GetApplicationByTrackingAsync(member.TcNo, trackingCode);
            if (app == null || app.StudentNo != member.StudentNo || app.Faculty != member.Faculty)
                return RedirectToAction("Index");

            ViewBag.TrackingCode = app.TrackingCode;
            ViewBag.StudentName = $"{app.FirstName} {app.LastName}";
            ViewBag.ApplicationType = app.ApplicationType;
            return View();
        }

        // GET: /Basvuru/Sorgula
        [HttpGet]
        public IActionResult Sorgula()
        {
            return View(new ApplicationInquiryViewModel());
        }

        // POST: /Basvuru/Sorgula
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Sorgula(ApplicationInquiryViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var application = await _supabaseService.GetApplicationByTrackingAsync(model.TcNo, model.TrackingCode);
            if (application == null)
            {
                ModelState.AddModelError("", "Belirtilen T.C. Kimlik Numarası ve Takip Kodu ile eşleşen bir başvuru bulunamadı. Lütfen bilgilerinizi kontrol ediniz.");
                return View(model);
            }

            var documents = await _supabaseService.GetApplicationDocumentsAsync(application.Id);

            var detailVm = new ApplicationDetailViewModel
            {
                Application = application,
                Documents = documents
            };

            return View("Durum", detailVm);
        }

        // POST: /Basvuru/UploadMissingDocument
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadMissingDocument(MissingDocumentUploadViewModel model)
        {
            if (SyntheticAccountCatalog.IsSyntheticStudentNo(HttpContext.Session.GetString(IskurController.StudentNoKey)))
                return StatusCode(403, "Pilot test hesabıyla gerçek başvuru belgesi yüklenemez.");
            using var lease = await _registration.LockAsync(HttpContext.Session.GetString(IskurController.StudentTcNoKey) ?? "");
            var member = await CurrentMemberAsync();
            if (member == null || !member.IsActive) return StatusCode(StatusCodes.Status403Forbidden);
            if (model.File == null || model.File.Length == 0)
            {
                TempData["ErrorMessage"] = "Lütfen yüklenecek geçerli bir dosya seçiniz.";
                return RedirectToAction("Index", "Kayit");
            }

            var app = await _supabaseService.GetApplicationByIdAsync(model.ApplicationId);
            if (app != null && (app.TcNo != member.TcNo || app.StudentNo != member.StudentNo || app.Faculty != member.Faculty)) return StatusCode(StatusCodes.Status403Forbidden);
            if (app == null)
            {
                TempData["ErrorMessage"] = "Başvuru bulunamadı.";
                return RedirectToAction("Index", "Kayit");
            }
            if (app.Status == "ONAYLANDI" || app.Status == "REDDEDILDI") return StatusCode(StatusCodes.Status403Forbidden);
            var requirement = RegistrationService.Required(app.ApplicationType);
            if (!requirement.ContainsKey(model.DocumentCategory)) return BadRequest();
            var fileError = RegistrationService.ValidateFile(model.File);
            if (fileError != null) { TempData["ErrorMessage"] = fileError; return RedirectToAction("Index", "Kayit"); }

            var fileUrl = await _supabaseService.UploadFileAsync(model.File, app.Id.ToString());
            var doc = new ApplicationDocumentEntity
            {
                Id = Guid.NewGuid(),
                ApplicationId = app.Id,
                DocumentCategory = model.DocumentCategory,
                DocumentName = requirement[model.DocumentCategory],
                FileName = model.File.FileName,
                FilePath = fileUrl,
                FileSize = model.File.Length,
                ContentType = model.File.ContentType,
                CreatedAt = DateTime.UtcNow
            };

            if (!await _supabaseService.AddAdditionalDocumentAsync(app.Id, doc))
            { TempData["ErrorMessage"] = "Belge kaydedilemedi. Tekrar deneyiniz."; return RedirectToAction("Index", "Kayit"); }
            var docs = await _supabaseService.GetApplicationDocumentsAsync(app.Id);
            await _supabaseService.UpdateApplicationStatusAsync(app.Id, RegistrationService.Complete(app, docs, await _registration.ReviewsAsync(app.Id)) ? "BEKLEMEDE" : "EKSIK_BELGE", app.AdminNotes);

            TempData["SuccessMessage"] = "Belgeniz kaydedildi. Tüm evraklar tamamlandığında kayıt yetkili incelemesine gönderilir.";
            return RedirectToAction("Index", "Kayit");
        }
    }
}

