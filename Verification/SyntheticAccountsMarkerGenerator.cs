using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

internal static class SyntheticAccountsMarkerGenerator
{
    public static async Task Run(string[] args)
    {
        var path = Required(args, "--marker-file");
        var expectedServer = Required(args, "--expect-server");
        if (!Path.IsPathFullyQualified(path) ||
            Path.GetFileName(path) != OneTimeSyntheticAccountsBootstrap.MarkerFileName ||
            !Directory.Exists(Path.GetDirectoryName(path)) ||
            new DirectoryInfo(Path.GetDirectoryName(path)!).Name != "outputs")
            throw new InvalidOperationException(
                "İşaretçi tam yoluyla, Git tarafından yok sayılan outputs klasöründe oluşturulmalıdır.");
        if (Console.IsInputRedirected)
            throw new InvalidOperationException("Parolaları gizli girmek için etkileşimli terminal gerekli.");

        var atakanPassword = ReadSecret("Atakan Arslan için altı rakamlı parola: ");
        var husnuPassword = ReadSecret("Hüsnü Caner Eyüpoğlu için altı rakamlı parola: ");
        if (!AccountConventions.ValidStudentPassword(atakanPassword) ||
            !AccountConventions.ValidStudentPassword(husnuPassword))
            throw new InvalidOperationException("Öğrenci parolaları altı rakam olmalıdır.");

        var (marker, secretaryPassword) = OneTimeSyntheticAccountsBootstrap.NewMarker(
            expectedServer, atakanPassword, husnuPassword);
        await using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write,
                         FileShare.None))
        await using (var writer = new StreamWriter(file))
            await writer.WriteAsync(OneTimeSyntheticAccountsBootstrap.SerializeMarker(marker));

        Console.WriteLine("Sentetik hesap işaretçisi hazır. Dosyada yalnız parola özetleri var.");
        Console.WriteLine($"SQL hedefi: {marker.ExpectedServer} / {marker.ExpectedDatabase}");
        Console.WriteLine("Öğrenci girişleri: 990101903 ve 990101904");
        Console.WriteLine("Sekreter girişi: demo.fakulte.sekreteri@selcuk.edu.tr");
        Console.WriteLine($"Sekreter ilk parolası (bir kez gösterilir): {secretaryPassword}");
    }

    private static string ReadSecret(string prompt)
    {
        Console.Write(prompt);
        var value = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (value.Count > 0) value.RemoveAt(value.Count - 1);
                continue;
            }
            if (!char.IsControl(key.KeyChar) && value.Count < 128)
                value.Add(key.KeyChar);
        }
        Console.WriteLine();
        return new string(value.ToArray());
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
