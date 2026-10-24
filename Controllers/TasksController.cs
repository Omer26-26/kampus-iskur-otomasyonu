using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace IskurOtomasyonu.Controllers;

[Authorize(Policy = PolicyNames.TaskAssignment)]
public sealed class TasksController(StudentTaskService tasks) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(Guid? studentId) =>
        View(await tasks.GetStaffPageAsync(Email, studentId));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TaskCreateInput input)
    {
        var error = await tasks.CreateAsync(Email, input);
        TempData[error is null ? "SuccessMessage" : "TaskError"] =
            error ?? "Görev öğrenciye atandı.";
        return RedirectToAction(nameof(Index), new { studentId = input.StudentProfileId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(Guid id, Guid? studentId)
    {
        var error = await tasks.CancelAsync(Email, id);
        TempData[error is null ? "SuccessMessage" : "TaskError"] = error ?? "Görev iptal edildi.";
        return RedirectToAction(nameof(Index), new { studentId });
    }

    private string Email => User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
}
