using IskurOtomasyonu.Data;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

internal static class OneTimeProgramMigration
{
    internal const string MarkerFileName = "apply-program-migrations-20261117.once";
    internal const string NovemberReleaseMarkerFileName = "apply-program-migrations-20261123.once";
    private const string NovemberReleaseBaseline = "20261117182712_WeeklyClassSchedule";

    private static readonly HashSet<string> AllowedMigrations =
    [
        "20261117120000_ParticipationLeaveEntitlement",
        "20261117182712_WeeklyClassSchedule"
    ];

    private static readonly HashSet<string> NovemberReleaseMigrations =
    [
        "20261122192943_ProgramUnitHierarchy",
        "20261122193239_ProgramTrainingAndLeave",
        "20261122194228_ProgramArchiveMessagesPlanRevisions",
        "20261122202244_ProgramOperationsAndCourses",
        "20261122205953_ProgramPlanChangeRequests",
        "20261122221120_ProgramPlannedParticipationEnd",
        "20261123152133_ProgramPlanDraft"
    ];

    internal static async Task ApplyIfRequestedAsync(WebApplication app)
    {
        var markerDirectory = Path.Combine(app.Environment.ContentRootPath, "App_Data");
        var legacyMarker = Path.Combine(markerDirectory, MarkerFileName);
        var releaseMarker = Path.Combine(markerDirectory, NovemberReleaseMarkerFileName);
        var legacyRequested = File.Exists(legacyMarker);
        var releaseRequested = File.Exists(releaseMarker);
        if (!legacyRequested && !releaseRequested)
            return;
        if (legacyRequested && releaseRequested)
            throw new InvalidOperationException("One-time migration stopped: multiple migration markers are present.");

        var marker = releaseRequested ? releaseMarker : legacyMarker;
        var allowedMigrations = releaseRequested ? NovemberReleaseMigrations : AllowedMigrations;

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProgramDbContext>();
        if (releaseRequested)
        {
            var applied = (await db.Database.GetAppliedMigrationsAsync()).ToHashSet(StringComparer.Ordinal);
            if (!applied.Contains(NovemberReleaseBaseline))
                throw new InvalidOperationException(
                    $"One-time migration stopped: required baseline {NovemberReleaseBaseline} is not applied.");
        }

        var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
        var unexpected = pending.Except(allowedMigrations, StringComparer.Ordinal).ToArray();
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
