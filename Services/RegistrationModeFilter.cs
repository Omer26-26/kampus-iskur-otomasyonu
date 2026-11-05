using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
namespace IskurOtomasyonu.Services;

public class RegistrationModeFilter(RegistrationModeService mode) : IAsyncActionFilter
{
    public static bool IsDigitalWrite(string? controller, string? action) => (controller, action) is
        ("Basvuru", "Submit" or "UploadMissingDocument") or
        ("Admin", "UpdateStatus") or
        ("RegistrationDecisions", "RejectDocument" or "StartWithoutDocuments");

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var period = await mode.CurrentAsync();
        if (context.Controller is Controller controller)
        {
            controller.ViewData["ManualRegistration"] = period.Manual;
            controller.ViewData["RegistrationPeriod"] = period.Period;
        }
        if (period.Manual && IsDigitalWrite(context.RouteData.Values["controller"]?.ToString(), context.RouteData.Values["action"]?.ToString()))
        {
            context.Result = new ConflictObjectResult("Bu dönem belge işlemleri manuel yürütülmektedir. Kayıt işlemleri ekranını kullanınız.");
            return;
        }
        await next();
    }
}
