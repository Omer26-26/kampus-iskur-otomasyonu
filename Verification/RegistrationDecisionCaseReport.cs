using System.Text.Json;

static class RegistrationDecisionCaseReport
{
    public static async Task Write(string catalog, IReadOnlyList<string> evidence)
    {
        var mappings = new Dictionary<string,(string[] Checks,string Missing)>
        {
            ["TC-0539"] = (["Dekan belgeyi gerekçeyle reddeder", "Reddedilen belge tamamlanmış sayılamaz", "Başvuru durumu SQL'de eksik belgeye döner", "Yeni bağlantı akışında ret gerekçesi ve inceleme durumu görüntülenir"], "Belge listesi/gerekçe alanı ve ret tarihi arayüzde doğrulanmadı."),
            ["TC-0540"] = (["Gerekçesiz belge reddi engellenir"], "Yalnız boş metin denendi; yalnız boşluk, 2001 karakter ve işlem sonrası değişmezlik doğrulanmadı."),
            ["TC-0541"] = (["Başka fakülte belgesine erişim reddi"], "403 controller sonucu doğrulandı; ret sonrası tüm verilerin değişmezliği ve arayüz kapsamı ayrıca doğrulanmadı."),
            ["TC-0542"] = (["Başka belge kimliği reddi"], "Rastgele bulunmayan belge kimliği denendi; iki gerçek başvurunun belge kimliklerini değiştirme ve iki kaydın değişmezliği denenmedi."),
            ["TC-0543"] = (["Aynı belge için mükerrer ret engeli", "Yeni bağlantı akışında ret gerekçesi ve inceleme durumu görüntülenir", "Kayıtlar yeni DbContext ile SQL'den okunur"], "İstekler sıralı yürütüldü; gerçek eşzamanlılık ve tekil ret denetim kaydı ayrıca doğrulanmadı."),
            ["TC-0544"] = (["Öğrenci reddedilen belgeyi yeniden yükler", "Yeni dosya sonrasında belgeler tekrar tamamlanır", "Eski retli dosya silinmeden yeni sürüm eklenir", "Yeni bağlantı akışında ret gerekçesi ve inceleme durumu görüntülenir"], "Controller/disk/SQL akışı yürütüldü; HTTP multipart, ekranda etiket/dosya adı ve tarayıcıdan indirme doğrulanmadı."),
            ["TC-0545"] = (["Reddedilen belge tamamlanmış sayılamaz", "Başvuru durumu SQL'de eksik belgeye döner"], "CompleteAsync false doğrulandı; AdminController.UpdateStatus onay isteği yürütülmedi."),
            ["TC-0546"] = (["DekanFACULTY belge beklemeden başlatır", "Öğrenci başlangıç kararını SQL'den yeniden görüntüler", "Belgesiz başlangıç gerçek program katılımı oluşturur", "Üç yetkili için gerekçeli denetim kayıtları", "Kayıtlar yeni DbContext ile SQL'den okunur"], "Arayüz seçeneği, yeni katılıma plan oluşturma, yüklenmemiş belge onay durumu ve işlem atomikliği ayrıca denenmedi."),
            ["TC-0547"] = (["Fakülte sekreteriFACULTY belge beklemeden başlatır", "Üç yetkili için gerekçeli denetim kayıtları"], "Ayrı sekreter hesabı kullanıldı; kayıt ActorId değeri ayrıca karşılaştırılmadı."),
            ["TC-0548"] = (["SUPER belge beklemeden başlatır"], "SUPER aynı fakülteye ait öğrenci üzerinde denendi; fakülteler arası erişim, fakültenin korunması ve ActorId karşılaştırması denenmedi."),
            ["TC-0549"] = (["Gerekçesiz başlangıç reddi", "Tarihsiz başlangıç reddi"], "Boşluk gerekçe ve varsayılan tarih denendi; geçersiz yıl, 2001 karakter gerekçe ve ret sonrası değişmezlik ayrıca denenmedi."),
            ["TC-0550"] = (["Mükerrer katılım engeli", "Belgesiz başlangıç gerçek program katılımı oluşturur"], "Mevcut katılım için conflict ve tek katılım doğrulandı; pasif öğrenci denenmedi."),
            ["TC-0551"] = (["Bölüm başkanı belge atlayamaz", "Danışman belge atlayamaz"], "HEAD/ADVISOR 403 doğrulandı; öğrenci rolü ve ret sonrası kayıt değişmezliği ayrıca denenmedi."),
            ["TC-0552"] = (["Başka fakülte dekanı belge atlayamaz"], "403 controller sonucu doğrulandı; kapsam arayüzü ve ret sonrası kayıt değişmezliği ayrıca denenmedi.")
        };
        var output=Path.GetFullPath("outputs/test-run-20261031");
        using var source=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output,"cases.json")));
        var rows=source.RootElement.EnumerateArray().SelectMany(x=>x.GetProperty("sheets").EnumerateArray()).SelectMany(x=>x.GetProperty("rows").EnumerateArray())
            .Where(x=>x.GetArrayLength()>=18 && x[1].ValueKind==JsonValueKind.String && x[1].GetString()=="M29").ToList();
        if(rows.Count!=14)throw new InvalidDataException("Expected 14 M29 cases.");
        var cases=rows.Select(row=>{
            var id=row[0].GetString()!;var map=mappings[id];
            if(map.Checks.Any(check=>!evidence.Contains(check)))throw new InvalidDataException("Missing executed evidence for "+id);
            return new { id,module="M29",title=row[3].GetString(),executionStatus="Kısmi",sourceExpected=row[9].GetString(),
                verifiedChecks=map.Checks,notExecuted=map.Missing,method="Doğrudan controller/service çağrısı, yeni sentetik SQL Server veritabanı",fullScenarioPassed=false };
        }).ToList();
        await File.WriteAllTextAsync(Path.Combine(output,"registration-decision-case-results.json"),JsonSerializer.Serialize(new {
            generatedAtUtc=DateTimeOffset.UtcNow,catalog,caseCount=cases.Count,fullyPassedCases=0,partiallyExecutedCases=cases.Count,
            passedChecks=evidence.Count,evidence,cases,limitations="HTTP/tarayıcı adımları yürütülmedi. Mevcut hiçbir veritabanı değiştirilmedi; yeni fixture veritabanı kanıt için korundu."
        },new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping}));
    }
}
