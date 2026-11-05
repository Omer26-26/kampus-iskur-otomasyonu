# Kampüs İŞKUR Otomasyonu

ASP.NET Core MVC, .NET 9 ve SQL Server tabanlı öğrenci başvuru, program, plan, izin, görev ve devam yönetimi.

## Kurulum

1. .NET 9 SDK, SQL Server ve `sqlcmd` kurun.
2. `appsettings.json` içindeki `ConnectionStrings:DefaultConnection` değerini kendi ortamınıza göre ayarlayın. Parolaları ortam değişkenlerinde veya user-secrets içinde saklayın.
3. PowerShell ile `./tools/Initialize-LocalDatabase.ps1` çalıştırın. Bu işlem eksik şemaları oluşturur; kişi veya hesap eklemez. Mevcut veritabanında önce yedek alın.
4. İlk yönetici için `./tools/New-StaffAccount.ps1 -Username sistem_yoneticisi -FullName 'Sistem Yöneticisi' -Faculty 'Teknoloji Fakültesi'` çalıştırın; parola gizli istenir.
5. `dotnet restore`, `dotnet build --no-restore` ve `dotnet run` çalıştırın. Adres için `Properties/launchSettings.json` dosyasına bakın.

Varsayılan veri kaynağı SQL Server'dır. İsteğe bağlı Supabase yapılandırması için `.env.example` ve `docs/yerel-gelistirme.md` dosyalarına bakın. .NET `.env` dosyasını otomatik yüklemez. Dağıtım kopyasında bulut URL ve anahtarı boş bırakılmıştır.

Yerel gösterimde tek tık demo girişini kullanmak için ayrı bir test veritabanı kurup `ASPNETCORE_ENVIRONMENT=Development` ve `DemoLogin__Enabled=true` ortam değişkenlerini ayarlayın. Giriş penceresindeki **Demo hesaplarını göster** bölümünde temel öğrenci, yönetici, danışman, bölüm başkanı, fakülte sekreterliği ve dekanlık bulunur. Hesaplar yalnız tıklandıklarında test veritabanında oluşturulur; gerçek üniversite kimlik doğrulaması veya gerçek başvuru/katılım verisi oluşturulmaz. Bu ayar üretimde kapalıdır ve gerçek veritabanına karşı kullanılmamalıdır.

Ekim 2026 ekranlarını dolu görmek için ayrı `KampusIskurAtaPreview...` veritabanında önce temel öğrenci, yönetici, danışman ve fakülte sekreterliği demo hesaplarına birer kez tıklayın; ardından `./tools/Seed-PreviewData.ps1 -Server '.\SQLEXPRESS' -Database 'KampusIskurAtaPreview20261024'` çalıştırın. Araç sekiz ek kurgusal öğrenci, farklı durumlarda dokuz başvuru, birimler, katılım dönemleri, planlar, görevler, izinler ve takvimde görülebilen örnek sınav/tatil tarihleri ekler. Çalışan, başlangıç bekleyen, eksik belgeli ve reddedilmiş dört öğrenci profili daha tek tık giriş listesinde görünür. Diğer kurgusal hesapların parolaları bilinmez ve elle girişe açık değildir. Araç yalnız bu öneke sahip önizleme veritabanlarında çalışır ve ikinci çalıştırmada kayıtları çoğaltmaz.

## SQL dosyaları

- `Data/local-application-schema.sql` ve `Data/local-staff-schema.sql`: temel tablolar.
- `docs/program-migration.sql` ve `docs/legacy-relational-migration.sql`: program ve ilişkisel arşiv tabloları.
- `Data/legacy-key-widths.sql` ve `Data/program-relational-integrity.sql`: ek bütünlük düzenlemeleri.
- `docs/veritabani-tasarimi/ornek-sorgular.sql`: örnek sorgular.
- `Data/ProgramMigrations` ve `Data/LegacyMigrations`: EF migration kaynakları.
- `mssql_schema.sql`, `staff_schema.sql`, `supabase_schema.sql`: tarihsel/alternatif şemalar; güncel kurulumda yukarıdaki başlangıç aracını kullanın. Tarihsel SQL Server şemalarından örnek hesap ve birim kayıtları çıkarılmıştır.
- `Data/database-design-test-seed.sql`: yalnız ayrı test veritabanı için kurgusal test verileri.

## Doğrulama

```powershell
dotnet run --project Verification/Verification.csproj
node --test Verification/program-navigation.test.cjs Verification/qr-client.test.cjs Verification/dynamic-qr-client.test.cjs
```

Öğrenci **Takvimim** ekranı, plan düzenleyicisinden ayrı ve salt okunurdur. Ay/hafta görünümü, ay ve hafta gezinmesi ile güne tıklanınca açılan ayrıntı penceresi içerir. Çalışma olayları yalnız onaylı aylık plandan gelir; ders ve sınav tarihleri son planın öğrenci beyanından, tatiller program tatil kataloğundan alınır. Mevcut veritabanı ders/sınav adı ve saati tutmadığı için bu ayrıntılar takvimde üretilmez; SÜMOB bağlantısı yapılmış gibi gösterilmez.

Yerel veritabanı, yedekler, yüklenen kişisel belgeler, hesap bilgileri, çalışma günlükleri ve derleme çıktıları bu kopyaya dahil edilmemiştir. `docs` içindeki tarihli incelemeler geliştirme geçmişidir; bu kopyanın çalıştırma sonuçları olarak değerlendirilmemelidir.

## Dinamik QR ve güncel iş akışı

Yetkili giriş ve çıkış saatlerini kaydeder, sonra Devam takibinden o günün QR ekranını açar. Giriş ve çıkış kodları ayrıdır; her biri yalnız kendi aralığında gösterilir ve 30 saniyede yenilenir. Öğrenci kendi hesabıyla kodu okutur. Kodun süresi, onaylı plan, aktif katılım, izin ve zorunlu yerleşke konumu sunucuda denetlenir. İki geçerli okutma tamamlandığında gün var sayılır. Eski sabit QR afişleri artık yoklama için kabul edilmez.

Belgeler gerekçeyle reddedilip yeniden yüklenebilir. PDF, JPG/JPEG, PNG ve DOCX kabul edilir; belge uygunluğunu yetkili değerlendirir. Dekan, fakülte sekreteri ve sistem yöneticisi aktif kazanan öğrenciyi başlangıç tarihi ve gerekçeyle belge beklemeden başlatabilir.

- [Vize teslim raporu ve gösterim sırası](docs/vize/Vize_Teslim_Raporu.md)
- [Türkçe PK/FK draw.io şeması](docs/veritabani/Iskur_ERD_PK_FK_TR.drawio)
- [Şema görseli ve açıklamaları](docs/veritabani/README.md)
- [624 senaryo ve 5056 adımlı Excel test planı](docs/testler/Iskur_Tum_Moduller_Detayli_Test_Caseleri.xlsx)
- [Kurgusal test verisi kuralları](docs/vize/Test_Verileri.md)

Personel kullanıcı adları `isim_soyisim@selcuk.edu.tr` biçimindedir; personel parolası altı küçük harf, öğrenci parolası altı rakamdır. Örnek sistem yöneticisi oluşturma komutunda `-Username sistem_yoneticisi` kullanın. Fakülte hesabı oluştururken `-Role FACULTY -Title 'Dekan'` veya `-Title 'Fakülte sekreteri'` seçin.
