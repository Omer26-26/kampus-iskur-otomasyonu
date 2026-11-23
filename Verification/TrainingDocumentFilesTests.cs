using System.Text;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;

static class TrainingDocumentFilesTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL " + name);
            Console.WriteLine("PASS " + name);
            checks++;
        }

        static IFormFile File(string name, byte[] bytes, long? declaredLength = null)
            => new FormFile(new MemoryStream(bytes), 0, declaredLength ?? bytes.Length, "document", name)
            {
                Headers = new HeaderDictionary(), ContentType = "application/octet-stream"
            };

        var pdf = File("report.pdf", Encoding.ASCII.GetBytes("%PDF-1.7\nsynthetic"));
        Check(TrainingDocumentFiles.ValidateMetadata(pdf) is null
              && await TrainingDocumentFiles.HasExpectedSignatureAsync(pdf),
            "PDF uzantısı ve imzası doğrulanır");
        var fakePdf = File("report.pdf", Encoding.ASCII.GetBytes("plain text"));
        Check(!await TrainingDocumentFiles.HasExpectedSignatureAsync(fakePdf),
            "PDF uzantılı düz metin rapor reddedilir");
        var png = File("report.png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00]);
        Check(await TrainingDocumentFiles.HasExpectedSignatureAsync(png), "PNG imzası kabul edilir");
        var jpeg = File("report.jpeg", [0xFF, 0xD8, 0xFF, 0xE0]);
        Check(await TrainingDocumentFiles.HasExpectedSignatureAsync(jpeg), "JPEG imzası kabul edilir");
        Check(TrainingDocumentFiles.ValidateMetadata(File("report.exe", [1, 2, 3])) is not null,
            "Çalıştırılabilir dosya uzantısı reddedilir");
        Check(TrainingDocumentFiles.ValidateMetadata(File("report.pdf", [1], TrainingDocumentFiles.MaximumBytes + 1)) is not null,
            "10 MB üstü dosya reddedilir");
        Check(TrainingDocumentFiles.SafeOriginalName("C:\\private\\report.pdf") == "report.pdf"
              && TrainingDocumentFiles.IsSafeStoredName(TrainingDocumentFiles.NewStoredName("report.pdf"))
              && !TrainingDocumentFiles.IsSafeStoredName("../report.pdf"),
            "Özel depo adları yol geçişine kapalıdır");
        Console.WriteLine($"RESULT: {checks} training-document checks passed.");
    }
}
