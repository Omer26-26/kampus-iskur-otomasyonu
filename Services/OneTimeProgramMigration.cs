using IskurOtomasyonu.Data;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

internal static class OneTimeProgramMigration
{
    internal const string MarkerFileName = "apply-program-migrations-20261117.once";
    internal const string NovemberReleaseMarkerFileName = "apply-program-migrations-20261123.once";
    internal const string TurkishSchemaMarkerFileName = "apply-program-migrations-20261130.once";
    internal const string PlacementCohortMarkerFileName = "apply-program-migrations-20261201.once";
    internal const string StudentRegistrationMarkerFileName = "apply-program-migrations-20261202.once";
    internal const string SignedAttendanceMarkerFileName = "apply-program-migrations-20261204-signature.once";
    private const string NovemberReleaseBaseline = "20261117182712_WeeklyClassSchedule";
    private const string TurkishSchemaBaseline = "20261123152133_ProgramPlanDraft";
    private const string TurkishSchemaMigration = "20261130164924_TurkishPhysicalDatabaseNames";
    private const string TurkishLegacySnapshotMigration = "20261130165102_TurkishLegacySnapshot";
    private const string PlacementCohortMigration = "20261201161239_PlacementCohortStaging";
    private const string StudentRegistrationMigration = "20261202185256_StudentRegistrationExcelStaging";
    private const string SignedAttendanceMigration = "20261204094847_ProgramSignedAttendanceDocuments";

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

    private static readonly HashSet<string> TurkishSchemaMigrations =
    [
        TurkishSchemaMigration
    ];
    private static readonly HashSet<string> PlacementCohortMigrations =
    [
        PlacementCohortMigration
    ];
    private static readonly HashSet<string> StudentRegistrationMigrations =
    [
        StudentRegistrationMigration
    ];
    private static readonly HashSet<string> SignedAttendanceMigrations =
    [
        SignedAttendanceMigration
    ];

    internal static async Task ApplyIfRequestedAsync(WebApplication app)
    {
        var markerDirectory = Path.Combine(app.Environment.ContentRootPath, "App_Data");
        var legacyMarker = Path.Combine(markerDirectory, MarkerFileName);
        var releaseMarker = Path.Combine(markerDirectory, NovemberReleaseMarkerFileName);
        var turkishSchemaMarker = Path.Combine(markerDirectory, TurkishSchemaMarkerFileName);
        var placementCohortMarker = Path.Combine(markerDirectory, PlacementCohortMarkerFileName);
        var studentRegistrationMarker = Path.Combine(markerDirectory, StudentRegistrationMarkerFileName);
        var signedAttendanceMarker = Path.Combine(markerDirectory, SignedAttendanceMarkerFileName);
        var legacyRequested = File.Exists(legacyMarker);
        var releaseRequested = File.Exists(releaseMarker);
        var turkishSchemaRequested = File.Exists(turkishSchemaMarker);
        var placementCohortRequested = File.Exists(placementCohortMarker);
        var studentRegistrationRequested = File.Exists(studentRegistrationMarker);
        var signedAttendanceRequested = File.Exists(signedAttendanceMarker);
        if (!legacyRequested && !releaseRequested && !turkishSchemaRequested &&
            !placementCohortRequested && !studentRegistrationRequested && !signedAttendanceRequested)
        {
            // The current models require the renamed physical schema. Do not serve
            // requests against the previous schema when an operator forgot the marker.
            using var readinessScope = app.Services.CreateScope();
            var readinessDb = readinessScope.ServiceProvider.GetService<ProgramDbContext>();
            if (readinessDb is not null && readinessDb.Database.IsSqlServer())
            {
                var applied = await readinessDb.Database.GetAppliedMigrationsAsync();
                if (!applied.Contains(TurkishSchemaMigration, StringComparer.Ordinal))
                    throw new InvalidOperationException(
                        $"Database schema is older than this application. Apply {TurkishSchemaMigration} " +
                        $"with the {TurkishSchemaMarkerFileName} marker before starting the site.");
                if (!applied.Contains(StudentRegistrationMigration, StringComparer.Ordinal))
                    throw new InvalidOperationException(
                        $"Database schema is older than this application. Apply {StudentRegistrationMigration} " +
                        $"with the {StudentRegistrationMarkerFileName} marker before starting the site.");
                if (!applied.Contains(SignedAttendanceMigration, StringComparer.Ordinal))
                    throw new InvalidOperationException(
                        $"Database schema is older than this application. Apply {SignedAttendanceMigration} " +
                        $"with the {SignedAttendanceMarkerFileName} marker before starting the site.");
                var legacyFactory = readinessScope.ServiceProvider.GetRequiredService<IDbContextFactory<LegacyDbContext>>();
                await using var legacyDb = await legacyFactory.CreateDbContextAsync();
                var legacyApplied = await legacyDb.Database.GetAppliedMigrationsAsync();
                if (!legacyApplied.Contains(TurkishLegacySnapshotMigration, StringComparer.Ordinal))
                    throw new InvalidOperationException(
                        $"Archive migration history is older than this application. Apply {TurkishLegacySnapshotMigration} " +
                        $"with the {TurkishSchemaMarkerFileName} marker before starting the site.");
            }
            return;
        }
        if ((legacyRequested ? 1 : 0) + (releaseRequested ? 1 : 0) +
            (turkishSchemaRequested ? 1 : 0) + (placementCohortRequested ? 1 : 0) +
            (studentRegistrationRequested ? 1 : 0) + (signedAttendanceRequested ? 1 : 0) > 1)
            throw new InvalidOperationException("One-time migration stopped: multiple migration markers are present.");

        var marker = signedAttendanceRequested ? signedAttendanceMarker :
            studentRegistrationRequested ? studentRegistrationMarker :
            placementCohortRequested ? placementCohortMarker :
            turkishSchemaRequested ? turkishSchemaMarker : releaseRequested ? releaseMarker : legacyMarker;
        var allowedMigrations = signedAttendanceRequested ? SignedAttendanceMigrations :
            studentRegistrationRequested ? StudentRegistrationMigrations :
            placementCohortRequested ? PlacementCohortMigrations :
            turkishSchemaRequested ? TurkishSchemaMigrations : releaseRequested ? NovemberReleaseMigrations : AllowedMigrations;

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProgramDbContext>();
        if (releaseRequested || turkishSchemaRequested || placementCohortRequested ||
            studentRegistrationRequested || signedAttendanceRequested)
        {
            var applied = (await db.Database.GetAppliedMigrationsAsync()).ToHashSet(StringComparer.Ordinal);
            var baseline = signedAttendanceRequested ? StudentRegistrationMigration :
                studentRegistrationRequested ? PlacementCohortMigration :
                placementCohortRequested ? TurkishSchemaMigration :
                turkishSchemaRequested ? TurkishSchemaBaseline : NovemberReleaseBaseline;
            if (!applied.Contains(baseline))
                throw new InvalidOperationException(
                    $"One-time migration stopped: required baseline {baseline} is not applied.");
        }

        var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
        var unexpected = pending.Except(allowedMigrations, StringComparer.Ordinal).ToArray();
        if (unexpected.Length > 0)
            throw new InvalidOperationException(
                $"One-time migration stopped: unexpected pending migrations: {string.Join(", ", unexpected)}");

        if (pending.Length > 0)
        {
            if (signedAttendanceRequested)
                await db.Database.MigrateAsync(SignedAttendanceMigration);
            else
                await db.Database.MigrateAsync();
        }

        var remaining = (await db.Database.GetPendingMigrationsAsync()).ToArray();
        if (remaining.Length > 0)
            throw new InvalidOperationException(
                $"One-time migration incomplete: {string.Join(", ", remaining)}");
        if (signedAttendanceRequested && !(await db.Database.GetAppliedMigrationsAsync())
            .Contains(SignedAttendanceMigration, StringComparer.Ordinal))
            throw new InvalidOperationException($"One-time migration incomplete: {SignedAttendanceMigration} is not applied.");

        if (turkishSchemaRequested)
        {
            var legacyFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<LegacyDbContext>>();
            await using var legacyDb = await legacyFactory.CreateDbContextAsync();
            var legacyPending = (await legacyDb.Database.GetPendingMigrationsAsync()).ToArray();
            var unexpectedLegacy = legacyPending
                .Where(id => id != TurkishLegacySnapshotMigration).ToArray();
            if (unexpectedLegacy.Length > 0)
                throw new InvalidOperationException(
                    $"One-time archive snapshot migration stopped: unexpected pending migrations: {string.Join(", ", unexpectedLegacy)}");
            if (legacyPending.Length > 0)
                await legacyDb.Database.MigrateAsync();
            var legacyRemaining = (await legacyDb.Database.GetPendingMigrationsAsync()).ToArray();
            if (legacyRemaining.Length > 0)
                throw new InvalidOperationException(
                    $"One-time archive snapshot migration incomplete: {string.Join(", ", legacyRemaining)}");
        }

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
