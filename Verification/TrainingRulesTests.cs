using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

static class TrainingRulesTests
{
    public static void Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL " + name);
            Console.WriteLine("PASS " + name);
            checks++;
        }

        var date = new DateOnly(2026, 11, 18);
        var student = new ProgramStudent { Active = true, Faculty = TrainingRules.ProgramFaculty };
        var participation = new Participation { Student = student, Start = new(2026, 10, 1), End = new(2027, 9, 30) };
        Check(TrainingRules.IsEligible(participation, date),
            "Aktif Teknoloji Fakültesi katılımcısına ortak eğitim zorunludur");
        Check(!TrainingRules.IsEligible(participation, new(2026, 9, 30))
              && !TrainingRules.IsEligible(participation, new(2027, 10, 1)),
            "Katılım dönemi dışındaki eğitim kapsam dışıdır");
        student.Faculty = "Fen Fakültesi";
        Check(!TrainingRules.IsEligible(participation, date), "Başka fakülte programı kapsama girmez");
        student.Faculty = TrainingRules.ProgramFaculty;
        student.Active = false;
        Check(!TrainingRules.IsEligible(participation, date), "Pasif öğrenci eğitime eklenmez");
        student.Active = true;

        var work = new[] { new DateOnly(2026, 11, 17), date, date };
        var training = new[] { date, new DateOnly(2026, 11, 19) };
        Check(TrainingRules.CountDistinctProgramDates(work, [new(2026, 11, 17)], training) == 2,
            "İzinli çalışma rezervasyonu kalkar ve eğitimle çakışan tarih çift sayılmaz");
        Check(TrainingRules.FitsProgramLimit(work, [new(2026, 11, 17)], training, 2)
              && !TrainingRules.FitsProgramLimit(work, [], training, 2),
            "140 tarih sınırı gerçek tarih birleşimine göre uygulanır");
        Check(TrainingRules.MonthlyVerifiedActivityDates(2026, 11, [date], [date]) == 1
              && TrainingRules.HasMonthlyVerifiedActivity(2026, 11, [], [date]),
            "Doğrulanmış eğitim aylık asgari günü sağlar ve çalışma ile çift sayılmaz");
        Check(!TrainingRules.HasMonthlyVerifiedActivity(2026, 11, [new(2026, 10, 31)], []),
            "Başka ayın doğrulanmış günü bu ayı kapatmaz");
        var conflict = TrainingRules.PreviewConflict(date, work, [new(2026, 11, 17)]);
        Check(conflict.HasPlannedWork && !conflict.HasLeave,
            "Eğitim duyurusunda plan ve izin çakışması ayrı önizlenir");

        Console.WriteLine($"RESULT: {checks} training-rule checks passed.");
    }
}
