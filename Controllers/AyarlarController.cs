using System.Threading.Tasks;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers
{
    public class AyarlarController : Controller
    {
        private readonly ISupabaseService _supabaseService;

        public AyarlarController(ISupabaseService supabaseService)
        {
            _supabaseService = supabaseService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if(_supabaseService is SqlApplicationStore){ViewBag.LocalSql=true;ViewBag.SqlConnected=await _supabaseService.TestConnectionAsync();return View(new SupabaseConfigViewModel());}
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login", new { returnUrl = "/Ayarlar" });

            var isConnected = await _supabaseService.TestConnectionAsync();
            var model = new SupabaseConfigViewModel
            {
                Url = _supabaseService.CurrentUrl,
                IsConnected = isConnected
            };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(SupabaseConfigViewModel model)
        {
            if(_supabaseService is SqlApplicationStore)return BadRequest("SQL Server modu etkin. Ortam seçimi DataBackend__Mode üzerinden yapılır.");
            if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", "Login", new { returnUrl = "/Ayarlar" });

            if (string.IsNullOrWhiteSpace(model.Url) || !SupabaseService.IsServerKey(model.Key??""))
            {
                TempData["ErrorMessage"] = "Sunucu bağlantısı için Supabase URL ve yalnız sunucuda tutulan service_role/secret anahtarı gerekir.";
                return View("Index", model);
            }

            await _supabaseService.UpdateCredentialsAsync(model.Url, model.Key!);
            var isConnected = await _supabaseService.TestConnectionAsync();

            if (isConnected)
            {
                TempData["SuccessMessage"] = "Supabase bağlantısı başarıyla sağlandı ve kaydedildi!";
            }
            else
            {
                TempData["WarningMessage"] = "Bilgiler kaydedildi ancak Supabase ile bağlantı kurulamadı. URL ve Key bilgilerini veya tablolarınızın oluşturulup oluşturulmadığını kontrol ediniz.";
            }

            return RedirectToAction("Index");
        }
    }
}
