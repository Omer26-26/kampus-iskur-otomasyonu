using System.Text.Json;

static class RegistrationDecisionCaseReport
{
    public static async Task Write(string catalog, IReadOnlyList<string> evidence)
    {
        // The old M29 case mapping assumes removed dean and faculty roles. Report only
        // checks actually executed by this suite; the workbook needs a separate revision.
        var output = Path.GetFullPath("outputs/test-run-20261031");
        Directory.CreateDirectory(output);
        await File.WriteAllTextAsync(Path.Combine(output, "registration-decision-check-results.json"),
            JsonSerializer.Serialize(new
            {
                generatedAtUtc = DateTimeOffset.UtcNow,
                catalog,
                passedChecks = evidence.Count,
                evidence,
                workbookCasesClaimedPassed = 0,
                limitation = "Controller/service ve sentetik SQL kontrolleri; eski M29 workbook senaryolarıyla bire bir eşleştirme yapılmadı."
            }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
