using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

public class HomeController : Controller
{
    public IActionResult Index() => View();

    public IActionResult Rules() => View();

    [Route("Home/Error")]
    public IActionResult Error() => View();

    [Route("Home/StatusCode")]
    public IActionResult StatusCodePage(int code)
    {
        Response.StatusCode = code;
        return View("StatusCode", code);
    }
}
