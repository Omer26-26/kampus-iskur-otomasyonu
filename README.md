# Kampüs İŞKUR Otomasyonu

ASP.NET Core MVC, .NET 9 ve SQL Server tabanlı öğrenci başvuru, program, plan, izin, görev ve devam yönetimi.

## Kurulum

1. .NET 9 SDK, SQL Server ve `sqlcmd` kurun.
2. `appsettings.json` içindeki `ConnectionStrings:DefaultConnection` değerini kendi ortamınıza göre ayarlayın. Parolaları ortam değişkenlerinde veya user-secrets içinde saklayın.
3. PowerShell ile `./tools/Initialize-LocalDatabase.ps1` çalıştırın. Bu işlem eksik şemaları oluşturur; kişi veya hesap eklemez. Mevcut veritabanında önce yedek alın.
4. İlk yönetici için `./tools/New-StaffAccount.ps1 -Username yonetici -FullName 'Sistem Yöneticisi' -Faculty 'Teknoloji Fakültesi'` çalıştırın; parola gizli istenir.
5. `dotnet restore`, `dotnet build --no-restore` ve `dotnet run` çalıştırın. Adres için `Properties/launchSettings.json` dosyasına bakın.

Varsayılan veri kaynağı SQL Server'dır. İsteğe bağlı Supabase yapılandırması için `.env.example` ve `docs/yerel-gelistirme.md` dosyalarına bakın. .NET `.env` dosyasını otomatik yüklemez. Dağıtım kopyasında bulut URL ve anahtarı boş bırakılmıştır.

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
node --test Verification/program-navigation.test.cjs Verification/qr-client.test.cjs
```

Yerel veritabanı, yedekler, yüklenen kişisel belgeler, hesap bilgileri, çalışma günlükleri ve derleme çıktıları bu kopyaya dahil edilmemiştir. `docs` içindeki tarihli incelemeler geliştirme geçmişidir; bu kopyanın çalıştırma sonuçları olarak değerlendirilmemelidir.
