using IskurOtomasyonu.Data;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

internal static class OneTimeProgramMigration
{
    internal const string MarkerFileName = "apply-program-migrations-20261117.once";

    private static readonly HashSet<string> AllowedMigrations =
    [
        "20261117120000_ParticipationLeaveEntitlement",
        "20261117182712_WeeklyClassSchedule"
    ];

    internal static async Task ApplyIfRequestedAsync(WebApplication app)
    {
        var marker = Path.Combine(app.Environment.ContentRootPath, "App_Data", MarkerFileName);
        if (!File.Exists(marker))
            return;

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProgramDbContext>();
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
        var unexpected = pending.Except(AllowedMigrations, StringComparer.Ordinal).ToArray();
        if (unexpected.Length > 0)
            throw new InvalidOperationException(
                $"One-time migration stopped: unexpected pending migrations: {string.Join(", ", unexpected)}");

        if (pending.Length > 0)
            await db.Database.MigrateAsync();

        var remaining = (await db.Database.GetPendingMigrationsAsync()).ToArray();
        if (remaining.Length > 0)
            throw new InvalidOperationException(
                $"One-time migration incomplete: {string.Join(", ", remaining)}");

        app.Logger.LogInformation("One-time program migrations completed: {MigrationIds}",
            string.Join(", ", pending));
        try
        {
            File.Delete(marker);
        }
        catch (IOException ex)
        {
            app.Logger.LogWarning(ex, "Program migration marker could not be removed; migrations will be checked again on restart.");
        }
    }
}
