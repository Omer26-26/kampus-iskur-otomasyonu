# Arayüzden dene, SQL'den kontrol et

SSMS'de [arayuz-sql-prova.sql](arayuz-sql-prova.sql) dosyasını aç. Üstteki veritabanı listesinden **çalıştırdığın uygulamanın veritabanını** seç. `Start-Vize.ps1` ayrı `IskurVerification_Vize_…` veritabanını kullanır; `Start-Local.ps1` ile açılan ortamla karıştırma. Vize veritabanının adı `docs/vize/kanitlar/2026-11-02/vize-http-fixture.json` içindedir.

Başta üç numara ayarlanır: `@NewStudentNo` yeni eklediğin öğrenci, `@ManualStudentNo` manuel kontrol yaptığın kazanan, `@StudentNo` plan/izin/QR denediğin hazır hesap. Aynı kişi olmak zorunda değiller. `@Year`, `@Month`, `@QrDate` arayüzde seçtiğin tarihlerle aynı olmalı. Dosyanın tamamını F5 ile çalıştır; bir bölümü tek başına çalıştırmak için DECLARE satırlarını da seç. Her işlemden önce ve sonra aynı sorguyu çalıştırarak karşılaştır.

| Adım | SQL bölümü / asıl tablo | Beklenen değişiklik |
|---|---|---|
| 1. Öğrenci ekle | 1 / `ProgramProgramStudent`, `ProgramParticipation` | Yeni profil ve başlangıçlı katılım oluşur. `Students` giriş hesabı tablosu ve `StudentAccountLink` kendiliğinden dolmaz. |
| 2. Manuel kontrol | 2 / `ProgramManualRegistrationReview` | Kazanan + dönem için kontrol eden ve kontrol tarihi dolar. Başlangıç ayrı onaylanınca `ProgramParticipation` oluşur. |
| 3. Profil güncelle | 3 / `ProgramProgramStudent` | Telefon/e-posta değişir. Bağlı hesap varsa SQL Server'da `Students` ve `LegacyMember` iletişim alanları da aynı işlemde eşitlenir; ikinci sorgu üçünü karşılaştırır. |
| 4. Plan kaydet/değiştir | 4 / `ProgramMonthlyPlan`, `ProgramPlannedDay` | Aynı katılım/yıl/ay için tek PlanId korunur. Gün satırları yeniden oluşturulabilir; gün kimliklerinin aynı kalması beklenmez. Saat toplamı değişir, plan yeniden Bekliyor olur. |
| 5. Dönem değiştir | 5 / aynı plan tabloları | Filtre yalnız okuma yapar. Yıl/aylara ait ayrı PlanId görünür; boş ayda PlanId boş olmalıdır. Önceden veri yoksa 2025 planı kendiliğinden oluşmaz. |
| 6. Danışman ata | 6 / `ProgramParticipation`, `ProgramAdvisorAssignment` | Güncel AdvisorId değişir; eski atamanın Until tarihi dolar ve yeni atama satırı oluşur. Bölüm/danışman filtreleri veri yazmaz. |
| 7. Plan onayı | 4 / `ProgramMonthlyPlan` | State ve ApprovedBy değişir. |
| 7. İzin | 7A / `ProgramProgramLeave` | Başvuruda Bekliyor; karar sonrası State, ReviewedBy, ReviewedAt ve ReviewNote dolar. Bakiye katılımın izinlerinden hesaplanır; ayrı bir bakiye satırı azalmaz. |
| 7. Görev | 7B / `ProgramProgramTask`, `ProgramTaskEvaluation` | Görev yeni satırdır; değerlendirmeler ayrı tarihli satırlardır. |
| 8. QR | 8A–8B / `ProgramQrWindow`, `ProgramProgramAttendance` | Giriş ve çıkış oturumları aynı GroupId ile ilişkilidir. Girişte Open/0 saat; çıkışta aynı devam satırı Complete/plan saati olur. |
| 9. Rapor/şema | 9A–9E | Gün/saat toplamlarını ve gerçek FK zincirini görürsün. CSV kayıtları değiştirmez; yalnız denetim izi ekler. |

## QR provasının güncel hali

Eski listedeki “öğrenci → QR okut → test afişi göster” adımı artık kullanılmıyor:

1. Bilgisayarda dekan/fakülte yetkilisiyle **Devam takibi → Dinamik QR ekranını aç**. Giriş/çıkış saatlerini doğru seç.
2. Telefonda öğrenci hesabıyla giriş yap. **Devam takibi → Kamerayla QR okut** üzerinden bilgisayardaki güncel kodu okut. Telefonun kendi kamerasıyla QR bağlantısını açarsan formdaki **Devamı doğrula** düğmesini kullan.
3. “QR okundu” yalnız kodun kamerayla çözüldüğünü gösterir. Başarı için sunucudan **Giriş kaydedildi** mesajı gelmeli; 8B'de `Open` satırı bulunmalı.
4. Çıkış aralığında yetkili ekrandan **Çıkış QR'ını göster** bağlantısını açar. Öğrenci yeni kodu okutur; aynı DevamId üzerinde CheckoutWindowId/CheckoutAt dolar ve State `Complete` olur.
5. Kampüs dışı, süresi dolmuş kod, onaysız plan veya onaylı izin halinde devam yazılmaz; reddin nedeni öğrenci hesabıyla ilişkili QR denetim sorgusunda görünür. Oturum açılmadan/antiforgery kontrolünde reddedilen her HTTP isteğinin QR denetim kaydı oluşturması beklenmez.

QR için **bugün**, izin talebinden farklı onaylı bir çalışma günü olmalı. Giriş/çıkış zaman aralıkları ve konum koşulları birlikte sağlanmalı. Tekrar okutma ikinci devam satırı oluşturmamalı.

`QrWindow.Id` oturumu gösterir; her 30 saniyelik imzalı token için ayrı tablo satırı yoktur. Önceki konuşmada önerilen bağımsız “QR zaman dilimi” sütunu henüz eklenmedi. Bu sorgular var olmayan bir alanı kullanmaz ve gizli QR imzalama anahtarını listelemez.

## Kontrolün sınırı

Sorgular mevcut EF tablo/alan eşlemeleri ve controller davranışları üzerinden hazırlanmıştır; bu görevde SQL Server'a bağlanıp çalıştırılmadı. Şema değiştirme veya veri güncelleme komutu içermez. SSMS'de görülen tüm kayıtlar uygulamadaki rol yetkisinin kanıtı değildir; danışman/bölüm kapsamını ayrıca ilgili kullanıcıyla arayüzde denemelisin. Rapor sorgusu saat ve gün toplamlarının kontrolüdür; tüm CSV alanlarının birebir yeniden üretimi değildir. CSV kişisel alanlarda planın kaydedildiği andaki profil anlık görüntüsünü kullanabilir.
