using System.Globalization;
using IskurOtomasyonu.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace IskurOtomasyonu.Services;

internal sealed class OneTimeDepartmentLeadershipMigration(IWebHostEnvironment environment,
    IHostApplicationLifetime lifetime, IServiceScopeFactory scopes,
    ILogger<OneTimeDepartmentLeadershipMigration> logger) : BackgroundService
{
    private const string LastMigration = "20261204094847_ProgramSignedAttendanceDocuments";
    internal const string MigrationId = "20261223142711_ProgramDepartmentLeadership";
    internal const string MarkerName = "apply-program-department-leadership.once";
    private const string ResultName = "apply-program-department-leadership.result";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "App_Data");
        var markerPath = Path.Combine(dataDirectory, MarkerName);
        if (!File.Exists(markerPath)) return;

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = lifetime.ApplicationStarted.Register(() => started.TrySetResult());
        var resultPath = Path.Combine(dataDirectory, ResultName);
        try
        {
            // IIS must be able to serve the health check even if SQL is delayed.
            await started.Task.WaitAsync(stoppingToken);
            if (!File.Exists(markerPath)) return;
            if (new FileInfo(markerPath).Length != "program-department-leadership\n"u8.Length ||
                !(await File.ReadAllBytesAsync(markerPath, stoppingToken))
                    .AsSpan().SequenceEqual("program-department-leadership\n"u8))
                throw new InvalidOperationException("Bölüm yönetimi geçiş işaretçisi geçersiz.");

            await ApplyMigrationAsync(stoppingToken);
            stoppingToken.ThrowIfCancellationRequested();
            File.Delete(resultPath);
            File.Delete(markerPath);
            logger.LogInformation("Bölüm yönetimi SQL geçişi doğrulandı: {MigrationId}", MigrationId);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        catch (FileNotFoundException) when (!File.Exists(markerPath)) { }
        catch (SqlException exception)
        {
            await ReportFailureAsync(markerPath, resultPath,
                "sql-error:" + exception.Number.ToString(CultureInfo.InvariantCulture), stoppingToken);
        }
        catch (Exception)
        {
            await ReportFailureAsync(markerPath, resultPath, "operation-failed", stoppingToken);
        }
    }

    private async Task ApplyMigrationAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ProgramDbContext>();
        if (!db.Database.IsSqlServer())
            throw new InvalidOperationException("Bölüm yönetimi geçişi SQL Server gerektiriyor.");

        var connection = new SqlConnectionStringBuilder(db.Database.GetDbConnection().ConnectionString);
        var source = connection.DataSource;
        var localTest = environment.IsDevelopment() &&
            connection.InitialCatalog.StartsWith("IskurVerification_", StringComparison.Ordinal) &&
            (source is "." or "localhost" ||
             source.StartsWith(@".\", StringComparison.Ordinal) ||
             source.StartsWith(@"localhost\", StringComparison.OrdinalIgnoreCase));
        if (!string.Equals(connection.InitialCatalog, "softetro_iskur", StringComparison.OrdinalIgnoreCase) &&
            !localTest)
            throw new InvalidOperationException("Bölüm yönetimi geçişi için hedef veritabanı doğrulanamadı.");

        db.Database.SetCommandTimeout(90);
        var applied = await db.Database.GetAppliedMigrationsAsync(cancellationToken);
        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToArray();
        if (!applied.Contains(LastMigration, StringComparer.Ordinal) ||
            pending.Any(migration => migration != MigrationId))
            throw new InvalidOperationException("Bölüm yönetimi geçişi için beklenen SQL sürümü bulunamadı.");

        if (pending.Length != 0)
            await db.Database.GetService<IMigrator>().MigrateAsync(MigrationId, cancellationToken);

        if (!(await db.Database.GetAppliedMigrationsAsync(cancellationToken)).Contains(MigrationId, StringComparer.Ordinal))
            throw new InvalidOperationException("Bölüm yönetimi SQL geçiş kaydı doğrulanamadı.");

        var staffRoleConstraint = await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*) AS [Value]
            FROM sys.check_constraints
            WHERE parent_object_id = OBJECT_ID(N'dbo.Personeller')
              AND name = N'CK_Staff_ProgramRoles' AND is_disabled = 0 AND is_not_trusted = 0
              AND definition LIKE N'%''ACADEMIC_STAFF''%'
            """).SingleAsync(cancellationToken);
        if (staffRoleConstraint != 1)
            throw new InvalidOperationException("Öğretim elemanı rolü için SQL kısıtı doğrulanamadı.");

        // Select the full record so all expected columns are verified, even for an empty table.
        await db.DepartmentLeadership.AsNoTracking().OrderBy(assignment => assignment.DepartmentId)
            .ThenBy(assignment => assignment.StaffId).Take(1).ToListAsync(cancellationToken);
    }

    private async Task ReportFailureAsync(string markerPath, string resultPath, string code,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(markerPath) || cancellationToken.IsCancellationRequested) return;
        logger.LogWarning("Bölüm yönetimi SQL geçişi tamamlanamadı. Sonuç: {Code}", code);
        var temporary = resultPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporary, code + "\n", cancellationToken);
            if (File.Exists(markerPath)) File.Move(temporary, resultPath, overwrite: true);
            if (!File.Exists(markerPath)) File.Delete(resultPath);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (IOException) { logger.LogWarning("SQL geçiş sonucu yazılamadı."); }
        catch (UnauthorizedAccessException) { logger.LogWarning("SQL geçiş sonucu yazılamadı."); }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
