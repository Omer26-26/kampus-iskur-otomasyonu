using System.Globalization;
using Microsoft.Data.SqlClient;

namespace IskurOtomasyonu.Services;

internal sealed class OneTimeDemoLibraryRetirement(IWebHostEnvironment environment,
    IHostApplicationLifetime lifetime, IConfiguration configuration,
    ILogger<OneTimeDemoLibraryRetirement> logger) : BackgroundService
{
    private const string MarkerFile = "retire-demo-library-20261206.once";
    private const string ResultFile = "retire-demo-library-20261206.result";
    private const string ResourceName = "IskurOtomasyonu.RetireDemoLibraryAndStudentOne.sql";
    private const string PreviewDeclaration = "DECLARE @Apply bit = 0;";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "App_Data");
        var markerPath = Path.Combine(dataDirectory, MarkerFile);
        if (!File.Exists(markerPath)) return;
        var resultPath = Path.Combine(dataDirectory, ResultFile);

        var applicationStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = lifetime.ApplicationStarted.Register(() => applicationStarted.TrySetResult());
        try
        {
            await applicationStarted.Task.WaitAsync(stoppingToken);
            if (!await ApplyAsync(markerPath, stoppingToken)) return;
            stoppingToken.ThrowIfCancellationRequested();
            File.Delete(resultPath);
            File.Delete(markerPath);
            logger.LogInformation("Demo temizliği doğrulandı ve tek kullanımlık yayın işaretçisi kaldırıldı.");
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        catch (SqlException ex)
        {
            await ReportFailureAsync(markerPath, resultPath,
                "sql-error:" + ex.Number.ToString(CultureInfo.InvariantCulture), stoppingToken);
        }
        catch (Exception)
        {
            await ReportFailureAsync(markerPath, resultPath, "operation-failed", stoppingToken);
        }
    }

    private async Task<bool> ApplyAsync(string markerPath, CancellationToken cancellationToken)
    {
        byte[] marker;
        try
        {
            if (new FileInfo(markerPath).Length != "retire-demo-library-20261206\n"u8.Length)
                throw new InvalidOperationException("Demo temizliği işaretçisi geçersiz.");
            marker = await File.ReadAllBytesAsync(markerPath, cancellationToken);
        }
        catch (FileNotFoundException) { return false; }
        if (!marker.AsSpan().SequenceEqual("retire-demo-library-20261206\n"u8))
            throw new InvalidOperationException("Demo temizliği işaretçisi geçersiz.");

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Demo temizliği için SQL bağlantısı bulunamadı.");
        var target = new SqlConnectionStringBuilder(connectionString);
        var localVerification = environment.IsDevelopment() &&
            target.InitialCatalog.StartsWith("IskurVerification_", StringComparison.Ordinal) &&
            IsLocal(target.DataSource);
        if (!string.Equals(target.InitialCatalog, "softetro_iskur", StringComparison.OrdinalIgnoreCase) && !localVerification)
            throw new InvalidOperationException("Demo temizliği için seçilen SQL veritabanı beklenen hedef değil.");

        using var resource = typeof(OneTimeDemoLibraryRetirement).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("Onaylı demo temizliği betiği bulunamadı.");
        using var source = new StreamReader(resource);
        var sql = await source.ReadToEndAsync(cancellationToken);
        var declaration = sql.IndexOf(PreviewDeclaration, StringComparison.Ordinal);
        if (declaration < 0 || declaration != sql.LastIndexOf(PreviewDeclaration, StringComparison.Ordinal))
            throw new InvalidOperationException("Onaylı demo temizliği betiği beklenen uygulama anahtarını içermiyor.");
        sql = sql.Replace(PreviewDeclaration, "DECLARE @Apply bit = 1;", StringComparison.Ordinal);

        await using var connection = new SqlConnection(target.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
        await using var result = await command.ExecuteReaderAsync(cancellationToken);
        if (!await result.ReadAsync(cancellationToken) || !result.GetBoolean(result.GetOrdinal("Uygulandi")) ||
            !result.GetBoolean(result.GetOrdinal("AtakanBirimsiz")) ||
            !result.GetBoolean(result.GetOrdinal("TestOgrenciPasif")) ||
            !result.GetBoolean(result.GetOrdinal("DemoBirimPasif")))
            throw new InvalidOperationException("Demo temizliğinin SQL doğrulama sonucu alınamadı.");

        return true;
    }

    private async Task ReportFailureAsync(string markerPath, string resultPath, string category,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested || !File.Exists(markerPath)) return;
        logger.LogWarning("Demo temizliği tamamlanmadı. Sonuç: {Category}", category);
        var temporary = resultPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporary, category + "\n", cancellationToken);
            if (File.Exists(markerPath)) File.Move(temporary, resultPath, overwrite: true);
            if (!File.Exists(markerPath)) File.Delete(resultPath);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (IOException) { logger.LogWarning("Demo temizliği sonuç dosyasına yazılamadı."); }
        catch (UnauthorizedAccessException) { logger.LogWarning("Demo temizliği sonuç dosyasına yazılamadı."); }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static bool IsLocal(string source) =>
        source is "." or "localhost" || source.StartsWith(@".\", StringComparison.Ordinal) ||
        source.StartsWith(@"localhost\", StringComparison.OrdinalIgnoreCase);
}
