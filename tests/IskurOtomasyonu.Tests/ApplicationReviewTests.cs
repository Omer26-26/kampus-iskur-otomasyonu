using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class ApplicationReviewTests
{
    [Fact]
    public async Task RejectedDocumentCanBeReuploadedWithoutLosingReviewHistory()
    {
        var testRoot = Path.Combine(Path.GetTempPath(), "IskurApplicationTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testRoot);
        try
        {
            var service = new ApplicationService(new TestEnvironment(testRoot));
            const string student = "student@example.test";
            var application = await service.GetOrCreateAsync(student, "Test Student");
            await service.SetResidenceAsync(student, "Dorm");
            foreach (var requirement in ApplicationDocuments.Requirements.Where(x => ApplicationDocuments.IsRequired(x, "Dorm")))
            {
                var document = PdfFormFile();
                Assert.Null(await service.UploadAsync(student, requirement.Key, document));
            }

            Assert.Null(await service.SubmitAsync(student));
            Assert.Null(await service.ReviewDocumentAsync(application.Id, "identity", "Rejected", "Kimlik okunmuyor.", "reviewer@example.test"));

            var rejected = (await service.FindAsync(application.Id))!;
            Assert.Equal("Rejected", rejected.Status);
            Assert.False(rejected.IsComplete);
            Assert.Equal("Kimlik okunmuyor.", rejected.Documents.Single(x => x.Kind == "identity").ReviewNote);

            var replacement = PdfFormFile();
            Assert.Null(await service.UploadAsync(student, "identity", replacement));

            var revised = (await service.FindAsync(application.Id))!;
            Assert.Equal("Draft", revised.Status);
            Assert.True(revised.IsComplete);
            Assert.Equal("Pending", revised.Documents.Single(x => x.Kind == "identity").ReviewStatus);
            Assert.Single(revised.DocumentHistory);
            Assert.Equal("Rejected", revised.DocumentHistory[0].ReviewStatus);
            Assert.NotNull(service.ResolveFile(revised.DocumentHistory[0]));

            Assert.Null(await service.SubmitAsync(student));
            Assert.Null(await service.DecideAsync(application.Id, "Approved", null, "reviewer@example.test"));
            var approved = (await service.FindAsync(application.Id))!;
            Assert.Equal("Approved", approved.Status);
            Assert.All(approved.Documents, x => Assert.Equal("Accepted", x.ReviewStatus));
        }
        finally
        {
            var resolved = Path.GetFullPath(testRoot);
            var parent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "IskurApplicationTests")) + Path.DirectorySeparatorChar;
            if (resolved.StartsWith(parent, StringComparison.OrdinalIgnoreCase) && Directory.Exists(resolved))
                Directory.Delete(resolved, recursive: true);
        }
    }

    private static IFormFile PdfFormFile()
    {
        var bytes = "%PDF-1.4\n%%EOF"u8.ToArray();
        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, bytes.Length, "file", "document.pdf") { Headers = new HeaderDictionary() };
    }

    private sealed class TestEnvironment(string root) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "IskurOtomasyonu.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = root;
        public string EnvironmentName { get; set; } = "Development";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = root;
    }
}
