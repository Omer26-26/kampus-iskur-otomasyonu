using IskurOtomasyonu.Services;

internal static class RealSuperMarkerGenerator
{
    public static async Task Run(string[] args)
    {
        var path = Required(args, "--marker-file");
        var expectedServer = Required(args, "--expect-server");
        var expectedDatabase = Required(args, "--expect-database");
        if (expectedDatabase != OneTimeRealSuperBootstrap.DatabaseName ||
            !Path.IsPathFullyQualified(path) ||
            Path.GetFileName(path) != OneTimeRealSuperBootstrap.MarkerFileName ||
            !Directory.Exists(Path.GetDirectoryName(path)) ||
            new DirectoryInfo(Path.GetDirectoryName(path)!).Name != "outputs")
            throw new InvalidOperationException("Git tarafından yok sayılan outputs klasöründe tam işaretçi yolu ve softetro_iskur hedefi gerekli.");

        var (marker, password) = OneTimeRealSuperBootstrap.NewMarker(expectedServer);
        var json = OneTimeRealSuperBootstrap.SerializeMarker(marker);
        await using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await using (var writer = new StreamWriter(file))
            await writer.WriteAsync(json);

        Console.WriteLine($"İşaretçi hazır: {path}");
        Console.WriteLine($"SQL hedefi: {marker.ExpectedServer} / {marker.ExpectedDatabase}");
        Console.WriteLine($"Giriş: {marker.Username} ({marker.FullName})");
        Console.WriteLine("İlk parola yalnız bu kez gösterilir; dosyada parola değil PBKDF2 doğrulayıcısı bulunur.");
        Console.WriteLine($"İlk parola: {password}");
    }

    private static string Required(string[] args, string name)
    {
        var positions = Enumerable.Range(0, args.Length)
            .Where(index => args[index] == name).ToArray();
        if (positions.Length != 1 || positions[0] + 1 >= args.Length ||
            args[positions[0] + 1].StartsWith("--"))
            throw new ArgumentException($"{name} parametresi tam bir kez verilmelidir.");
        return args[positions[0] + 1];
    }
}
