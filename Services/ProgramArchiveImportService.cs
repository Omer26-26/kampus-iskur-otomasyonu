using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using DocumentFormat.OpenXml.Packaging;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;

namespace IskurOtomasyonu.Services;

public sealed class ProgramArchiveImportService(
    ProgramDbContext db, IWebHostEnvironment environment, IDataProtectionProvider protection, TimeProvider clock)
{
    public const int MaximumRows = 500;
    public const int MaximumFileBytes = 2 * 1024 * 1024;
    public static readonly string[] CsvHeaders =
    [
        "Tarih", "Öğrenci No", "TC Kimlik No", "Ad Soyad", "Akademik Bölüm",
        "Fiili Çalışma Birimi", "Birim Sorumlusu", "Sorumlu Personel",
        "Planlanan Dakika", "Gerçekleşen Dakika", "Kaynak Referansı"
    ];

    private readonly IDataProtector protector = protection.CreateProtector("ProgramArchiveImport", "v1");
    private string StageFolder => Path.Combine(environment.ContentRootPath, "App_Data", "archive-staging");
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());
    private sealed record StageTicket(Guid Id, Guid ActorId, string Period, string Kind,
        string Sha256, string SourceFileName, string SourceOwner, string ColumnMeaning,
        string ReliabilityNote, DateTimeOffset UploadedAt);

    private void PruneExpiredStaging()
    {
        if (!Directory.Exists(StageFolder)) return;
        var cutoff = clock.GetUtcNow().UtcDateTime.AddHours(-1);
        foreach (var path in Directory.EnumerateFiles(StageFolder, "*", System.IO.SearchOption.TopDirectoryOnly))
        {
            if (Path.GetExtension(path) is not (".csv" or ".xlsx")) continue;
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out _)) continue;
            try { if (File.GetLastWriteTimeUtc(path) < cutoff) File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public static bool ValidPastPeriod(string? period, DateOnly today)
    {
        if (period is null || !Regex.IsMatch(period, @"^(20[0-9]{2})-(20[0-9]{2})$")) return false;
        var start = int.Parse(period.AsSpan(0, 4), CultureInfo.InvariantCulture);
        var end = int.Parse(period.AsSpan(5, 4), CultureInfo.InvariantCulture);
        var currentAcademicStart = today.Month >= 9 ? today.Year : today.Year - 1;
        return end == start + 1 && start < currentAcademicStart;
    }

    public static byte[] Template()
    {
        var example = new[]
        {
            "YYYY-AA-GG", "OGRENCI_NO", "TC_KIMLIK_NO", "AD SOYAD", "AKADEMIK BOLUM",
            "FIILI BIRIM", "BIRIM SORUMLUSU", "SORUMLU PERSONEL", "", "", "KAYNAK REFERANSI"
        };
        var content = string.Join(';', CsvHeaders) + "\r\n" + string.Join(';', example) + "\r\n";
        return new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(content)).ToArray();
    }

    public static byte[] ExcelTemplate() => ProgramArchiveWorkbook.Template();

    public static ArchivePreview ParseUploaded(byte[] bytes, string period, string kind, string sourceName, DateOnly today)
    {
        if (Path.GetExtension(sourceName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            return Parse(bytes, period, kind, sourceName, today);
        if (!Path.GetExtension(sourceName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return new ArchivePreview { AcademicPeriod = period, Kind = kind, SourceFileName = sourceName,
                Errors = [new ArchiveRowError(0, "Yalnız CSV veya XLSX dosyası yükleyiniz.")] };
        if (bytes.Length is < 1 or > MaximumFileBytes)
            return new ArchivePreview { AcademicPeriod = period, Kind = kind, SourceFileName = sourceName,
                Errors = [new ArchiveRowError(0, "Excel dosyası boş olamaz ve 2 MB'ı aşamaz.")] };

        IReadOnlyList<ArchiveWorkbookRow> workbookRows;
        try { workbookRows = ProgramArchiveWorkbook.Read(bytes); }
        catch (Exception ex) when (ex is not InvalidDataException
                                   && (ex is OpenXmlPackageException or XmlException or IOException
                                       or ArgumentException or FormatException))
        {
            throw new InvalidDataException("Excel dosyası okunamadı; geçerli bir XLSX dosyası yükleyiniz.", ex);
        }
        var header = workbookRows[0].Values;
        var rawHeaders = header.Take(Math.Max(1,
            Array.FindLastIndex(header, value => !string.IsNullOrWhiteSpace(value)) + 1)).ToArray();
        var matchesTemplate = CsvHeaders.Select((expected, index) =>
            string.Equals(expected, header[index].Trim().TrimStart('\uFEFF'), StringComparison.OrdinalIgnoreCase)).All(value => value)
            && header.Skip(CsvHeaders.Length).All(string.IsNullOrWhiteSpace);
        if (!matchesTemplate)
            return new ArchivePreview
            {
                AcademicPeriod = period, Kind = kind, SourceFileName = sourceName,
                FileSha256 = Convert.ToHexString(SHA256.HashData(bytes)), RawHeaders = rawHeaders,
                RawRows = workbookRows.Skip(1).Take(MaximumRows)
                    .Select(row => new ArchiveSourcePreviewRow(row.SourceRow, row.Values.Take(rawHeaders.Length).ToArray())).ToArray(),
                Errors = [new ArchiveRowError(workbookRows[0].SourceRow,
                    "Excel sütunları arşiv şablonuyla eşleşmiyor. Bu kaynak yalnız önizlenir; öğrenci no ve T.C. doğrulanıp şablona aktarılmadan onaylanamaz.")]
            };

        static string CsvCell(string value) => "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        var csv = string.Join("\n", workbookRows.Select(row =>
            string.Join(';', row.Values.Take(CsvHeaders.Length).Select(CsvCell)))) + "\n";
        var parsed = Parse(Encoding.UTF8.GetBytes(csv), period, kind, sourceName, today);
        int SourceRow(int line) => line is > 0 && line <= workbookRows.Count
            ? workbookRows[line - 1].SourceRow : line;
        return new ArchivePreview
        {
            AcademicPeriod = period, Kind = kind, SourceFileName = sourceName,
            FileSha256 = Convert.ToHexString(SHA256.HashData(bytes)),
            Rows = parsed.Rows.Select(row => row with { SourceRow = SourceRow(row.SourceRow) }).ToArray(),
            Errors = parsed.Errors.Select(error => error with { SourceRow = SourceRow(error.SourceRow) }).ToArray()
        };
    }

    public static ArchivePreview Parse(byte[] bytes, string period, string kind, string sourceName, DateOnly today)
    {
        var errors = new List<ArchiveRowError>();
        var rows = new List<ArchivePreviewRow>();
        if (!ValidPastPeriod(period, today)) errors.Add(new(0, "Geçmiş bir akademik dönem seçiniz (ör. 2025-2026)."));
        if (!ProgramArchiveKinds.IsSupported(kind)) errors.Add(new(0, "Veri türü geçersiz."));
        if (bytes.Length is < 1 or > MaximumFileBytes) errors.Add(new(0, "CSV dosyası boş olamaz ve 2 MB'ı aşamaz."));
        if (errors.Count > 0) return Preview();

        string content;
        try
        {
            using var stream = new MemoryStream(bytes);
            using var reader = new StreamReader(stream, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true);
            content = reader.ReadToEnd();
        }
        catch (DecoderFallbackException)
        {
            errors.Add(new(0, "CSV UTF-8 kodlamasında olmalıdır."));
            return Preview();
        }
        using var parser = new TextFieldParser(new StringReader(content))
        {
            HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = true
        };
        parser.SetDelimiters(";");
        try
        {
            if (parser.EndOfData) { errors.Add(new(0, "Dosyada başlık satırı yok.")); return Preview(); }
            var header = parser.ReadFields() ?? [];
            if (header.Length != CsvHeaders.Length || !header.Select((value, index) =>
                    string.Equals(value.Trim().TrimStart('\uFEFF'), CsvHeaders[index], StringComparison.OrdinalIgnoreCase)).All(x => x))
            {
                errors.Add(new(1, "Sütunlar şablondaki ad ve sırayla aynı olmalıdır; ayraç noktalı virgüldür."));
                return Preview();
            }

            var seenEvents = new HashSet<(string StudentNo, DateOnly Date)>();
            var studentNumbers = new Dictionary<string, string>(StringComparer.Ordinal);
            var tcNumbers = new Dictionary<string, string>(StringComparer.Ordinal);
            var processedRows = 0;
            while (!parser.EndOfData)
            {
                var line = (int)parser.LineNumber;
                var values = parser.ReadFields() ?? [];
                if (values.All(string.IsNullOrWhiteSpace)) continue;
                processedRows++;
                if (processedRows > MaximumRows)
                {
                    errors.Add(new(line, $"Bir dosyada en fazla {MaximumRows} kayıt olabilir."));
                    break;
                }
                if (values.Length != CsvHeaders.Length)
                {
                    errors.Add(new(line, $"{CsvHeaders.Length} sütun bekleniyor; satırda {values.Length} sütun var."));
                    continue;
                }
                var v = values.Select(x => x.Trim()).ToArray();
                var rowErrors = new List<string>();
                if (!DateOnly.TryParseExact(v[0], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date)) rowErrors.Add("Tarih YYYY-AA-GG biçiminde olmalıdır.");
                else
                {
                    var academicStart = int.Parse(period.AsSpan(0, 4), CultureInfo.InvariantCulture);
                    if (date < new DateOnly(academicStart, 9, 1)
                        || date > new DateOnly(academicStart + 1, 8, 31))
                        rowErrors.Add("Tarih seçilen akademik dönemin 1 Eylül–31 Ağustos aralığında olmalıdır.");
                }
                if (!Regex.IsMatch(v[1], @"^[0-9]{4,30}$")) rowErrors.Add("Öğrenci no 4–30 rakam olmalıdır; adla otomatik eşleme yapılmaz.");
                if (!Regex.IsMatch(v[2], @"^[0-9]{11}$")) rowErrors.Add("T.C. kimlik no 11 rakam olmalıdır.");
                if (v[3].Length is < 3 or > 200) rowErrors.Add("Ad soyad 3–200 karakter olmalıdır.");
                if (v[4].Length is < 2 or > 150) rowErrors.Add("Akademik bölüm 2–150 karakter olmalıdır.");
                if (v[5].Length > 200 || v[6].Length > 200 || v[7].Length > 200 || v[10].Length > 200)
                    rowErrors.Add("Birim, sorumlu veya kaynak referansı 200 karakteri aşamaz.");
                int? Minutes(int index, string label)
                {
                    if (v[index] == "") return null;
                    if (int.TryParse(v[index], NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)
                        && minutes is >= 0 and <= 720) return minutes;
                    rowErrors.Add($"{label} 0–720 arasında tam sayı veya boş olmalıdır.");
                    return null;
                }
                var plannedMinutes = Minutes(8, "Planlanan dakika");
                var actualMinutes = Minutes(9, "Gerçekleşen dakika");
                if (rowErrors.Count == 0)
                {
                    if (!seenEvents.Add((v[1], date))) rowErrors.Add("Aynı dosyada aynı öğrenci/tarih/tür tekrarlanıyor.");
                    if (studentNumbers.TryGetValue(v[1], out var knownTc) && knownTc != v[2])
                        rowErrors.Add("Öğrenci numarası dosyada farklı T.C. ile kullanılmış.");
                    if (tcNumbers.TryGetValue(v[2], out var knownNumber) && knownNumber != v[1])
                        rowErrors.Add("T.C. numarası dosyada farklı öğrenci numarasıyla kullanılmış.");
                    studentNumbers[v[1]] = v[2];
                    tcNumbers[v[2]] = v[1];
                }
                if (rowErrors.Count > 0)
                {
                    errors.AddRange(rowErrors.Select(error => new ArchiveRowError(line, error)));
                    continue;
                }
                rows.Add(new(line, date, v[1], v[2], v[3], v[4], v[5], v[6], v[7],
                    plannedMinutes, actualMinutes, v[10]));
            }
        }
        catch (MalformedLineException ex)
        {
            errors.Add(new((int)ex.LineNumber, "CSV satırında tırnak veya ayraç biçimi hatalı."));
        }
        if (rows.Count == 0 && errors.Count == 0) errors.Add(new(0, "Dosyada kayıt bulunamadı."));
        return Preview();

        ArchivePreview Preview() => new()
        {
            AcademicPeriod = period, Kind = kind, SourceFileName = sourceName,
            FileSha256 = Convert.ToHexString(SHA256.HashData(bytes)),
            Rows = rows, Errors = errors
        };
    }

    private async Task<List<ArchiveRowError>> ExistingConflictsAsync(ArchivePreview preview, CancellationToken ct)
    {
        var errors = new List<ArchiveRowError>();
        if (await db.Set<ProgramArchiveBatch>().AsNoTracking().AnyAsync(b =>
                b.Faculty == ProgramRoles.ProgramFaculty && b.FileSha256 == preview.FileSha256, ct))
            errors.Add(new(0, "Bu kaynak dosyasının SHA-256 özeti daha önce içe alınmış. Aynı dosya yeniden yüklenemez."));
        var previous = await db.Set<ProgramArchiveEvent>().AsNoTracking().Where(e =>
            e.Active && e.Faculty == ProgramRoles.ProgramFaculty && e.AcademicPeriod == preview.AcademicPeriod)
            .Select(e => new { e.StudentNo, e.TcNo, e.Date, e.Kind }).ToListAsync(ct);
        var numberToTc = previous.GroupBy(e => e.StudentNo)
            .ToDictionary(group => group.Key, group => group.Select(e => e.TcNo).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
        var tcToNumber = previous.GroupBy(e => e.TcNo)
            .ToDictionary(group => group.Key, group => group.Select(e => e.StudentNo).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
        var existingEvents = previous.Select(e => (e.StudentNo, e.Date, e.Kind)).ToHashSet();
        foreach (var row in preview.Rows)
        {
            if (numberToTc.TryGetValue(row.StudentNo, out var knownTc) && !knownTc.Contains(row.TcNo)
                || tcToNumber.TryGetValue(row.TcNo, out var knownNumbers) && !knownNumbers.Contains(row.StudentNo))
                errors.Add(new(row.SourceRow, "Bu dönemde öğrenci no/T.C. eşlemesi mevcut arşivle çakışıyor."));
            if (existingEvents.Contains((row.StudentNo, row.Date, preview.Kind)))
                errors.Add(new(row.SourceRow, "Bu öğrenci/dönem/tarih/tür olayı arşivde zaten var."));
        }
        return errors;
    }

    public async Task<ArchivePreview> StageManualAsync(ArchiveManualEntryInput entry, Guid actorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        static string Cell(string? value) => "\"" + (value ?? "").Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        var values = new[]
        {
            entry.Date, entry.StudentNo, entry.TcNo, entry.StudentName, entry.AcademicDepartment,
            entry.WorkUnitName, entry.UnitResponsibleName, entry.ResponsibleStaffName,
            entry.PlannedMinutes, entry.ActualMinutes, entry.SourceReference
        };
        var csv = string.Join(';', CsvHeaders) + "\n" + string.Join(';', values.Select(Cell)) + "\n";
        var bytes = Encoding.UTF8.GetBytes(csv);
        using var stream = new MemoryStream(bytes, writable: false);
        var upload = new FormFile(stream, 0, bytes.Length, "file", "tek-kayit.csv");
        return await StageAsync(upload, entry.Period?.Trim() ?? "", entry.Kind?.Trim() ?? "",
            actorId, entry.SourceOwner ?? "", entry.ColumnMeaning ?? "",
            entry.ReliabilityNote ?? "", cancellationToken);
    }

    public async Task<ArchivePreview> StageAsync(IFormFile file, string period, string kind,
        Guid actorId, string sourceOwner, string columnMeaning, string reliabilityNote,
        CancellationToken cancellationToken = default)
    {
        if (file is null) throw new InvalidDataException("CSV veya XLSX dosyası seçiniz.");
        sourceOwner = sourceOwner?.Trim() ?? "";
        columnMeaning = columnMeaning?.Trim() ?? "";
        reliabilityNote = reliabilityNote?.Trim() ?? "";
        if (sourceOwner.Length is < 3 or > 200 || columnMeaning.Length is < 10 or > 1000
            || reliabilityNote.Length is < 10 or > 1000)
            throw new InvalidDataException("Kaynak sahibi 3–200; sütun anlamı ve güvenilirlik notu 10–1000 karakter olmalıdır.");
        var sourceName = Path.GetFileName(file.FileName.Replace('\\', '/'));
        var extension = Path.GetExtension(sourceName).ToLowerInvariant();
        if (extension is not (".csv" or ".xlsx")
            || sourceName.Length is < 1 or > 200 || sourceName.Any(char.IsControl))
            throw new InvalidDataException("En fazla 200 karakter adlı bir CSV veya XLSX dosyası seçiniz.");
        if (file.Length is < 1 or > MaximumFileBytes) throw new InvalidDataException("Dosya 2 MB veya daha küçük olmalıdır.");
        await using var input = file.OpenReadStream();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int count;
        while ((count = await input.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + count > MaximumFileBytes) throw new InvalidDataException("Dosya 2 MB sınırını aşıyor.");
            buffer.Write(chunk, 0, count);
        }
        var bytes = buffer.ToArray();
        var parsed = ParseUploaded(bytes, period, kind, sourceName, Today);
        var preview = new ArchivePreview
        {
            AcademicPeriod = parsed.AcademicPeriod, Kind = parsed.Kind,
            SourceFileName = parsed.SourceFileName, FileSha256 = parsed.FileSha256,
            Rows = parsed.Rows, Errors = parsed.Errors, RawHeaders = parsed.RawHeaders, RawRows = parsed.RawRows,
            SourceOwner = sourceOwner, ColumnMeaning = columnMeaning, ReliabilityNote = reliabilityNote
        };
        if (preview.Errors.Count > 0) return preview;
        var conflicts = await ExistingConflictsAsync(preview, cancellationToken);
        if (conflicts.Count > 0) return CopyWithErrors(preview, conflicts);

        Directory.CreateDirectory(StageFolder);
        PruneExpiredStaging();
        var ticket = new StageTicket(Guid.NewGuid(), actorId, period, kind, preview.FileSha256,
            sourceName, sourceOwner, columnMeaning, reliabilityNote, clock.GetUtcNow());
        var path = Path.Combine(StageFolder, ticket.Id.ToString("N") + extension);
        await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write,
                         FileShare.None, 81920, FileOptions.Asynchronous))
            await output.WriteAsync(bytes, cancellationToken);
        var token = protector.Protect(JsonSerializer.Serialize(ticket));
        return new ArchivePreview
        {
            AcademicPeriod = preview.AcademicPeriod, Kind = preview.Kind,
            SourceFileName = preview.SourceFileName, FileSha256 = preview.FileSha256,
            SourceOwner = sourceOwner, ColumnMeaning = columnMeaning, ReliabilityNote = reliabilityNote,
            Rows = preview.Rows, Errors = preview.Errors, RawHeaders = preview.RawHeaders,
            RawRows = preview.RawRows, ConfirmationToken = token
        };
    }

    public async Task<ProgramArchiveBatch> ConfirmAsync(string token, Guid actorId,
        CancellationToken cancellationToken = default)
    {
        StageTicket ticket;
        try { ticket = JsonSerializer.Deserialize<StageTicket>(protector.Unprotect(token))
                       ?? throw new InvalidDataException("Önizleme anahtarı geçersiz."); }
        catch (CryptographicException) { throw new InvalidDataException("Önizleme anahtarı geçersiz veya süresi dolmuş."); }
        catch (JsonException) { throw new InvalidDataException("Önizleme anahtarı geçersiz."); }
        if (ticket.ActorId != actorId || !ValidPastPeriod(ticket.Period, Today)
            || !ProgramArchiveKinds.IsSupported(ticket.Kind)
            || ticket.UploadedAt > clock.GetUtcNow().AddMinutes(1)
            || clock.GetUtcNow() - ticket.UploadedAt > TimeSpan.FromMinutes(30))
            throw new InvalidDataException("Önizleme süresi doldu veya farklı kullanıcıya ait. Dosyayı yeniden yükleyiniz.");
        var extension = Path.GetExtension(ticket.SourceFileName).ToLowerInvariant();
        if (extension is not (".csv" or ".xlsx")) throw new InvalidDataException("Önizleme dosyasının türü geçersiz.");
        var path = Path.Combine(StageFolder, ticket.Id.ToString("N") + extension);
        if (!File.Exists(path)) throw new InvalidDataException("Önizleme dosyası bulunamadı; yeniden yükleyiniz.");
        byte[] bytes;
        await using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                         81920, FileOptions.Asynchronous))
        {
            if (input.Length > MaximumFileBytes) throw new InvalidDataException("Önizleme dosyası değişmiş.");
            using var buffer = new MemoryStream();
            await input.CopyToAsync(buffer, cancellationToken);
            bytes = buffer.ToArray();
        }
        var hash = SHA256.HashData(bytes);
        if (!CryptographicOperations.FixedTimeEquals(hash, Convert.FromHexString(ticket.Sha256)))
            throw new InvalidDataException("Önizleme dosyasının özeti değişmiş. Yeniden yükleyiniz.");
        var preview = ParseUploaded(bytes, ticket.Period, ticket.Kind, ticket.SourceFileName, Today);
        if (preview.Errors.Count > 0) throw new ArchiveImportValidationException(preview.Errors);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var conflicts = await ExistingConflictsAsync(preview, cancellationToken);
        if (conflicts.Count > 0) throw new ArchiveImportValidationException(conflicts);
        var batch = new ProgramArchiveBatch
        {
            Faculty = ProgramRoles.ProgramFaculty, AcademicPeriod = ticket.Period, Kind = ticket.Kind,
            SourceFileName = ticket.SourceFileName, FileSha256 = ticket.Sha256,
            SourceOwner = ticket.SourceOwner, ColumnMeaning = ticket.ColumnMeaning,
            ReliabilityNote = ticket.ReliabilityNote,
            RowCount = preview.Rows.Count, UploadedAt = ticket.UploadedAt,
            ImportedBy = actorId, ImportedAt = clock.GetUtcNow(), Status = "Imported"
        };
        db.Set<ProgramArchiveBatch>().Add(batch);
        foreach (var row in preview.Rows)
            db.Set<ProgramArchiveEvent>().Add(new ProgramArchiveEvent
            {
                Batch = batch, Faculty = ProgramRoles.ProgramFaculty, AcademicPeriod = ticket.Period,
                Kind = ticket.Kind, SourceRow = row.SourceRow, Date = row.Date,
                StudentNo = row.StudentNo, TcNo = row.TcNo, StudentName = row.StudentName,
                AcademicDepartment = row.AcademicDepartment, WorkUnitName = row.WorkUnitName,
                UnitResponsibleName = row.UnitResponsibleName, ResponsibleStaffName = row.ResponsibleStaffName,
                PlannedMinutes = row.PlannedMinutes, ActualMinutes = row.ActualMinutes,
                SourceReference = row.SourceReference
            });
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime, Actor = actorId.ToString(),
            Faculty = ProgramRoles.ProgramFaculty, Action = "Geçmiş veri içe aktarma",
            Record = batch.Id.ToString(), Detail = JsonSerializer.Serialize(new
            {
                batch.AcademicPeriod, batch.Kind, batch.FileSha256, batch.RowCount
            })
        });
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        // Disk temizliği DB onayını geri alamaz; tekrar kullanım SHA ve parti indeksiyle engellenir.
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return batch;
    }

    public async Task<ProgramArchivePageViewModel> ReadPeriodAsync(string period, string kind,
        string role, Guid actorId, ArchivePreview? preview = null,
        CancellationToken cancellationToken = default, int page = 1,
        ArchiveManualEntryInput? manualEntry = null)
    {
        if (!ValidPastPeriod(period, Today) || !ProgramArchiveKinds.IsSupported(kind))
            throw new InvalidDataException("Geçmiş akademik dönem veya veri türü geçersiz.");
        if (role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible) || actorId == Guid.Empty)
            throw new InvalidDataException("Arşiv görüntüleme yetkisi bulunamadı.");
        if (role != ProgramRoles.Secretary && preview is not null)
            throw new InvalidDataException("Arşiv önizlemesi yalnız yetkili sekreter içindir.");
        if (page is < 1 or > 100000) throw new InvalidDataException("Sayfa numarası geçersiz.");
        var batches = role == ProgramRoles.Secretary
            ? (await db.Set<ProgramArchiveBatch>().AsNoTracking()
                .Where(b => b.Faculty == ProgramRoles.ProgramFaculty && b.AcademicPeriod == period && b.Kind == kind)
                .ToListAsync(cancellationToken)).OrderByDescending(b => b.ImportedAt).ToList()
            : [];
        var query = db.Set<ProgramArchiveEvent>().AsNoTracking()
            .Where(e => e.Active && e.Faculty == ProgramRoles.ProgramFaculty
                        && e.AcademicPeriod == period && e.Kind == kind);
        if (role == ProgramRoles.UnitResponsible)
            query = query.Where(e => db.Units.Any(unit =>
                unit.Faculty == ProgramRoles.ProgramFaculty && unit.Name == e.WorkUnitName &&
                db.UnitStaffAssignments.Any(assignment =>
                    assignment.UnitId == unit.Id && assignment.StaffId == actorId &&
                    assignment.Role == ProgramRoles.UnitResponsible && assignment.Period == period &&
                    assignment.From <= e.Date &&
                    (assignment.Until == null || assignment.Until >= e.Date))));
        var totalRows = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(e => e.Date).ThenBy(e => e.StudentNo)
            .Skip((page - 1) * 100).Take(100).ToListAsync(cancellationToken);
        var secretary = role == ProgramRoles.Secretary;
        var events = rows.Select(e => new ArchiveEventView(e.Date, e.StudentNo,
            secretary ? e.TcNo : "", e.StudentName, e.AcademicDepartment, e.WorkUnitName,
            e.UnitResponsibleName, e.ResponsibleStaffName, e.PlannedMinutes, e.ActualMinutes,
            secretary ? e.SourceReference : "")).ToArray();
        return new ProgramArchivePageViewModel
        {
            AcademicPeriod = period, Kind = kind, Preview = preview, Batches = batches,
            Events = events, TotalRows = totalRows, Page = page, CanManageArchive = secretary,
            ManualEntry = secretary ? manualEntry : null
        };
    }

    public async Task<bool> RevertAsync(Guid batchId, Guid actorId, string reason,
        CancellationToken cancellationToken = default)
    {
        reason = reason?.Trim() ?? "";
        if (reason.Length is < 10 or > 1000) throw new InvalidDataException("Geri alma gerekçesi 10–1000 karakter olmalıdır.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var batch = await db.Set<ProgramArchiveBatch>().SingleOrDefaultAsync(b => b.Id == batchId
            && b.Faculty == ProgramRoles.ProgramFaculty, cancellationToken);
        if (batch is null || batch.Status != "Imported") return false;
        batch.Status = "Reverted";
        batch.RevertedBy = actorId;
        batch.RevertedAt = clock.GetUtcNow();
        batch.RevertReason = reason;
        var entries = await db.Set<ProgramArchiveEvent>().Where(e => e.BatchId == batchId && e.Active)
            .ToListAsync(cancellationToken);
        foreach (var entry in entries) entry.Active = false;
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime, Actor = actorId.ToString(),
            Faculty = ProgramRoles.ProgramFaculty, Action = "Geçmiş veri partisi geri alma",
            Record = batchId.ToString(), Detail = JsonSerializer.Serialize(new { reason, Rows = entries.Count })
        });
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return true;
    }

    private static ArchivePreview CopyWithErrors(ArchivePreview preview, IReadOnlyList<ArchiveRowError> errors) => new()
    {
        AcademicPeriod = preview.AcademicPeriod, Kind = preview.Kind,
        SourceFileName = preview.SourceFileName, FileSha256 = preview.FileSha256,
        SourceOwner = preview.SourceOwner, ColumnMeaning = preview.ColumnMeaning,
        ReliabilityNote = preview.ReliabilityNote,
        Rows = preview.Rows, Errors = errors, RawHeaders = preview.RawHeaders,
        RawRows = preview.RawRows
    };
}

public sealed class ArchiveImportValidationException(IReadOnlyList<ArchiveRowError> errors)
    : Exception("Önizlemeden sonra arşivde çakışma veya satır hatası oluştu; dosyayı yeniden yükleyiniz.")
{
    public IReadOnlyList<ArchiveRowError> Errors { get; } = errors;
}
