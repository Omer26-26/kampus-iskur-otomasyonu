using Microsoft.Data.SqlClient;

namespace IskurOtomasyonu.Services;

internal static class OneTimeDemoLibraryRetirement
{
    private const string MarkerFile = "retire-demo-library-20261206.once";
    private const string ResourceName = "IskurOtomasyonu.RetireDemoLibraryAndStudentOne.sql";
    private const string PreviewDeclaration = "DECLARE @Apply bit = 0;";

    internal static async Task ApplyIfRequestedAsync(WebApplication app)
    {
        var markerPath = Path.Combine(app.Environment.ContentRootPath, "App_Data", MarkerFile);
        if (!File.Exists(markerPath)) return;

        byte[] marker;
        try
        {
            if (new FileInfo(markerPath).Length != "retire-demo-library-20261206\n"u8.Length)
                throw new InvalidOperationException("Demo temizliği işaretçisi geçersiz.");
            marker = await File.ReadAllBytesAsync(markerPath);
        }
        catch (FileNotFoundException) { return; }
        if (!marker.AsSpan().SequenceEqual("retire-demo-library-20261206\n"u8))
            throw new InvalidOperationException("Demo temizliği işaretçisi geçersiz.");

        var connectionString = app.Configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Demo temizliği için SQL bağlantısı bulunamadı.");
        var target = new SqlConnectionStringBuilder(connectionString);
        var localVerification = app.Environment.IsDevelopment() &&
            target.InitialCatalog.StartsWith("IskurVerification_", StringComparison.Ordinal) &&
            IsLocal(target.DataSource);
        if (!string.Equals(target.InitialCatalog, "softetro_iskur", StringComparison.Ordinal) && !localVerification)
            throw new InvalidOperationException("Demo temizliği için seçilen SQL veritabanı beklenen hedef değil.");

        using var resource = typeof(OneTimeDemoLibraryRetirement).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("Onaylı demo temizliği betiği bulunamadı.");
        using var source = new StreamReader(resource);
        var sql = await source.ReadToEndAsync();
        var declaration = sql.IndexOf(PreviewDeclaration, StringComparison.Ordinal);
        if (declaration < 0 || declaration != sql.LastIndexOf(PreviewDeclaration, StringComparison.Ordinal))
            throw new InvalidOperationException("Onaylı demo temizliği betiği beklenen uygulama anahtarını içermiyor.");
        sql = sql.Replace(PreviewDeclaration, "DECLARE @Apply bit = 1;", StringComparison.Ordinal);

        await using var connection = new SqlConnection(target.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
        await using var result = await command.ExecuteReaderAsync();
        if (!await result.ReadAsync() || !result.GetBoolean(result.GetOrdinal("Uygulandi")) ||
            !result.GetBoolean(result.GetOrdinal("AtakanBirimsiz")) ||
            !result.GetBoolean(result.GetOrdinal("TestOgrenciPasif")) ||
            !result.GetBoolean(result.GetOrdinal("DemoBirimPasif")))
            throw new InvalidOperationException("Demo temizliğinin SQL doğrulama sonucu alınamadı.");

        File.Delete(markerPath);
        app.Logger.LogInformation("Demo temizliği doğrulandı ve tek kullanımlık yayın işaretçisi kaldırıldı.");
    }

    private static bool IsLocal(string source) =>
        source is "." or "localhost" || source.StartsWith(@".\", StringComparison.Ordinal) ||
        source.StartsWith(@"localhost\", StringComparison.OrdinalIgnoreCase);
}
