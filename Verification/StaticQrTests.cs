using IskurOtomasyonu.Controllers;
using Microsoft.AspNetCore.Mvc;

static class StaticQrTests
{
    public static Task Run()
    {
        var controller = new ProgramController(null!, null!, null!, TimeProvider.System);
        if (controller.StaticScan("ISKUR:1:123456789012345678901234567890ab") is not ObjectResult { StatusCode: 410 })
            throw new Exception("Eski sabit QR yoklaması reddedilmelidir.");
        Console.WriteLine("PASS: Eski sabit QR yoklaması HTTP 410 ile kapalı.");
        return Task.CompletedTask;
    }
}
