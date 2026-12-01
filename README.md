# Kampüs İŞKUR Otomasyonu

ASP.NET Core MVC, .NET 9 ve SQL Server tabanlı öğrenci başvuru, program, plan, izin, görev ve devam yönetimi.

## Kurulum

1. .NET 9 SDK, SQL Server ve `sqlcmd` kurun.
2. `appsettings.json` içindeki `ConnectionStrings:DefaultConnection` değerini kendi ortamınıza göre ayarlayın. Parolaları ortam değişkenlerinde veya user-secrets içinde saklayın.
3. PowerShell ile `./tools/Initialize-LocalDatabase.ps1` çalıştırın. Bu işlem eksik şemaları oluşturur; kişi veya hesap eklemez. Mevcut veritabanında önce yedek alın.
4. Şema hazırlandıktan sonra ilk gerçek teknik yönetici hesabını aşağıdaki yerel konsol aracıyla oluşturun. Eski `tools/New-StaffAccount.ps1` betiği kullanımdan kaldırılmıştır.
5. `dotnet restore`, `dotnet build --no-restore` ve `dotnet run` çalıştırın. Adres için `Properties/launchSettings.json` dosyasına bakın.

Varsayılan veri kaynağı SQL Server'dır. İsteğe bağlı Supabase yapılandırması için `.env.example` ve `docs/yerel-gelistirme.md` dosyalarına bakın. .NET `.env` dosyasını otomatik yüklemez. Dağıtım kopyasında bulut URL ve anahtarı boş bırakılmıştır.

## İlk gerçek teknik yönetici hesabı

Yerel kurulumda aşağıdaki konsol komutu kullanılabilir; web üzerinden bootstrap uç noktası yoktur. Önce bağlantı dizesini proje deposu dışında, erişimi kısıtlı bir metin dosyasına koyun. Dosyayı Git'e eklemeyin ve konsol çıktısını günlük dosyasına yönlendirmeyin. SQL Server şeması ve migration'ları uygulanmış olmalıdır.

```powershell
dotnet run --project Verification/Verification.csproj -- --bootstrap-real-super `
  --connection-file 'C:\Secure\iskur-sql-connection.txt' `
  --expect-server 'SQL-SERVER' `
  --expect-database 'IskurOtomasyonuDb' `
  --username '230101001' `
  --name 'Ad Soyad' `
  --confirm CREATE-REAL-SUPER
```

`--expect-server` ve `--expect-database` değerleri bağlantı dosyasındaki hedefle birebir eşleşmelidir. `--username` yalnız ilk teknik yönetici için dokuz haneli numara kabul eder; mevcut öğrenci hesabını değiştirmeden ayrı bir personel kaydı oluşturur. Kurumsal e-postası bulunan yönetici için bunun yerine `--email` kullanılabilir. Araç gerçek bir teknik yönetici zaten varsa reddeder; sabit demo yönetici hesabını gerçek hesap saymaz. Teknik yönetici parolası 24 karakterlik rastgele harf ve rakamlardan üretilir, PBKDF2 ile saklanır ve başarılı commit sonrasında yalnız bir kez konsolda gösterilir. Hesap ve işlem izi aynı SQL transaction içinde kaydedilir. İlk giriş bilgilerini güvenli iletin, gerçek teknik yöneticiyle giriş yapın ve gerekiyorsa fakülte sekreterini **Birim ve sorumlu yönetimi** ekranından oluşturun. Barındırılan demo personel kimlikleri giriş ve oturum kontrolünde reddedilir.

Canlı Plesk sunucusunda SQL konsolu yoksa, yalnız `233301066` / Ömer Atıcı için tek kullanımlık başlangıç işaretçisi hazırlanabilir. Komutu yerelde çalıştırın; `--expect-server` değerini canlı bağlantı dizesinin `Server` alanıyla birebir eşleştirin:

```powershell
$marker = Join-Path (Resolve-Path ./outputs).Path 'create-real-super-233301066.once.json'
dotnet run --project Verification/Verification.csproj -- --generate-real-super-marker `
  --marker-file $marker `
  --expect-server '<CANLI_SQL_SERVER>' --expect-database 'softetro_iskur'
```

Araç 24 karakterlik ilk parolayı yalnız bir kez gösterir. İşaretçi yalnız PBKDF2 tuzu ve özetini içerir; `outputs/` ve `App_Data/` Git tarafından yok sayılır. Parolayı ve işaretçiyi Git'e koymayın. Canlı geçişte trafiği kısa süre durdurup yeni sürümü, `App_Data/apply-program-migrations-20261130.once` ve `App_Data/create-real-super-233301066.once.json` dosyalarını yerleştirin. İlk başlatma önce migration'ı, ardından yalnız beklenen SQL sunucusu/veritabanında gerçek SUPER hesabını ve işlem kaydını oluşturur. Başarılı işlemden sonra iki işaretçi silinir; aynı hesap ikinci kez açılmaz. Hesabın girişini doğrulamadan trafiği açmayın. Demo kimlikleri yeni sürümde reddedilir. Test hesaplarını devreden çıkarma ekranı ayrıca gerçek fakülte sekreteri ve atama bağımlılıklarının incelenmesini gerektirir.

Yerel gösterimde tek tık demo girişini kullanmak için ayrı bir test veritabanı kurup `ASPNETCORE_ENVIRONMENT=Development` ve `DemoLogin__Enabled=true` ortam değişkenlerini ayarlayın. Giriş penceresindeki **Demo hesaplarını göster** bölümü yalnız geliştirme ortamında ve sentetik veritabanında kullanılmalıdır. Gerçek başvuru/katılım verisi oluşturmaz. Barındırılan ortamın test hesaplarıyla hızlı giriş uç noktası kaldırılmıştır; sabit demo personel kimlikleri normal girişte de reddedilir.

Canlı gösterim için iki sentetik öğrenci ve bir demo fakülte sekreteri gerektiğinde `Verification` aracındaki `--generate-synthetic-accounts-marker` komutu, `outputs/create-synthetic-accounts.once.json` dosyasını etkileşimli olarak oluşturur. Araç öğrenci parolalarını gizli terminal girdisiyle alır; dosyaya yalnız PBKDF2 özetleri yazılır ve sekreterin üretilen ilk parolası konsolda bir kez görünür. İşaretçiyi yalnız hedef sunucunun `App_Data` klasörüne koyun. Uygulama başlatılırken beklenen SQL sunucusu ve `softetro_iskur` veritabanı doğrulanır; `990101903`, `990101904` ve `demo.fakulte.sekreteri@selcuk.edu.tr` hesapları bağlı sentetik kayıtlarıyla tek işlemde oluşturulur, başarılı işlemden sonra işaretçi silinir. Çakışma halinde hiçbir kayıt eklenmez. Eski ve yeni sentetik öğrenci numaraları resmî muhasebe önizlemesi ve kilitli CSV/XLSX çıktılarından çıkarılır. Canlıdaki tek tık rol önizlemesi yalnız gerçek SUPER yöneticinin **Program yönetimi** ekranında görünür; önizlemeden yöneticiye dönmek için yeniden giriş gerekir.

`tools/Seed-PreviewData.ps1` eski fiziksel SQL adlarını kullanan tarihsel önizleme veritabanları içindir. Türkçeleştirme migration'ı uygulanmış yeni veritabanında bu eski veri ekleme betiğini çalıştırmayın.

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

Yetkili personel kendi QR biriminde o güne ait giriş ve çıkış saat aralıklarını seçerek QR ekranını açar. Giriş ve çıkış kodları ayrıdır; her biri yalnız kendi aralığında gösterilir ve 20 saniyede yenilenir. Öğrenci kendi hesabıyla kodu okutur. Kodun süresi, onaylı plan, aktif katılım, birim ve izin durumu sunucuda denetlenir. Okutmalar yalnız devam kanıtıdır; gerçekleşen çalışma süresini yetkili personel ayrıca karara bağlar. Eski sabit QR afişleri artık yoklama için kabul edilmez.

Belgeler gerekçeyle reddedilip yeniden yüklenebilir. PDF, JPG/JPEG, PNG ve DOCX kabul edilir; belge uygunluğunu yetkili değerlendirir. Dekan, fakülte sekreteri ve sistem yöneticisi aktif kazanan öğrenciyi başlangıç tarihi ve gerekçeyle belge beklemeden başlatabilir.

- [Vize teslim raporu ve gösterim sırası](docs/vize/Vize_Teslim_Raporu.md)
- [Türkçe PK/FK draw.io şeması](docs/veritabani/Iskur_ERD_PK_FK_TR.drawio)
- [Şema görseli ve açıklamaları](docs/veritabani/README.md)
- [624 senaryo ve 5056 adımlı Excel test planı](docs/testler/Iskur_Tum_Moduller_Detayli_Test_Caseleri.xlsx)
- [Kurgusal test verisi kuralları](docs/vize/Test_Verileri.md)

Personel kullanıcı adları kurumsal `@selcuk.edu.tr` e-posta adresidir; ilk teknik yönetici güvenilir konsoldan ayrı bir dokuz haneli numarayla da oluşturulabilir. Eski personel parolaları altı küçük harf, yeni teknik yönetici parolası 24 harf/rakam, öğrenci parolası altı rakamdır. Güncel personel rolleri teknik yönetici, fakülte sekreteri, Birim Sorumlusu ve Sorumlu Personel'dir.
