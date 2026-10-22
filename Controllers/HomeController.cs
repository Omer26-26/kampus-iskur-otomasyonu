using Microsoft.AspNetCore.Mvc;
using IskurOtomasyonu.Services;

namespace IskurOtomasyonu.Controllers;

public class HomeController(WorkPlanPolicyProvider policies) : Controller
{
    public IActionResult Index() => View();

    public async Task<IActionResult> Rules() => View(await policies.GetAsync(DateOnly.FromDateTime(DateTime.Today)));

    [Route("Home/Error")]
    public IActionResult Error() => View();

    [Route("Home/StatusCode")]
    public IActionResult StatusCodePage(int code)
    {
        Response.StatusCode = code;
        return View("StatusCode", code);
    }
}
