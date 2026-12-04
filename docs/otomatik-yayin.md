# GitHub'dan canlı yayına otomatik dağıtım

`main` dalına gönderilen her değişiklik `.github/workflows/deploy.yml` iş akışını başlatır. GitHub Actions önce uygulama ve JavaScript doğrulamalarını çalıştırır, ardından uygulamayı .NET 9 için Windows `win-x64` ve çalışma zamanı dahil olacak biçimde yayımlar; `scripts/deploy_ftps.py` çıktıyı şifreli FTPS ile Plesk'e aktarır. Kaynak kodu Plesk Git eklentisiyle doğrudan site dizinine dağıtmayın. Mevcut Plesk Git bağlantısındaki **Dağıtım: Devre Dışı** ayarı korunmalıdır.

## Bir defalık kurulum

1. Plesk'te yalnız bu siteye ait bir FTP hesabı açın. **Ana dizin** `/iskur.omeratici.com`, izinleri **okuma ve yazma** olmalıdır. Ana dizin, çalışan uygulamanın `web.config`, `IskurOtomasyonu.exe` ve `App_Data` öğelerini doğrudan göstermelidir. Üst dizin veya başka bir sitenin kökü kullanılmamalıdır.
2. GitHub deposunun **Settings → Secrets and variables → Actions** bölümüne `ISKUR_FTPS_HOST` ve `ISKUR_FTPS_USER` adlı **repository variable**, `ISKUR_FTPS_PASSWORD` adlı **repository secret** ekleyin. Varsayılan FTPS portu 21'dir. Şifreyi depoya, iş akışı dosyasına veya rapora yazmayın.
3. `main` dalına iş akışı gönderildiğinde **Actions → Publish live site** çalışmasını izleyin. İlk çalışma, henüz aktarım manifesti bulunmadığından tüm yayın dosyalarını aktarır; sonrakiler yalnız değişen yayın dosyalarını aktarır.

Dağıtım başlamadan önce betik mevcut site kökünü doğrular. `appsettings*.json`, `web.config`, `App_Data` ve yüklenen belgeler korunur. Dosyalar önce geçici adlarla yüklenir. Uygulama kısa süreli `app_offline.htm` bakım moduna alınır, dosyalar yer değiştirilir ve ana sayfanın HTTP 200 yanıtı kontrol edilir. Hata halinde eski dosyaları geri yükleme denenir. Geri yükleme de başarısız olursa bakım dosyası ve yedek dosyalar yerinde bırakılarak Plesk'ten müdahale istenir. Eski sürümden kalıp yeni yayında bulunmayan dosyalar otomatik silinmez.

Son başarılı sürüm ve yayın dosyalarının SHA-256 özetleri canlı sunucuda `App_Data/codex-deploy-state.json` içinde tutulur. Bu dosyayı silmeyin. İlk canlı sürümün temel commit kimliği iş akışında kayıtlıdır; önceki manuel yayından sonra yapılmış şema değişiklikleri de bu temelden itibaren taranır.

## Veritabanı değişiklikleri

EF migration, DbContext, tek seferlik geçiş hizmeti veya tanımlı SQL şema dosyası değişirse otomatik dağıtım **dosyalara dokunmadan durur**. SQL değişikliğini canlı veritabanında ayrıca uygulayıp doğruladıktan sonra **Actions → Publish live site → Run workflow** üzerinden `schema_already_applied` seçeneğini açarak aynı sürümü dağıtın. İş akışı veritabanına bağlanmaz ve migration çalıştırmaz. Daha sonraki normal gönderim, son başarılı canlı commit ile arasındaki tüm değişiklikleri yeniden karşılaştırır; başarısız gönderimi atlamaz.

**2 Aralık 2026 Excel öğrenci kayıtları istisnası:** Yalnız `20261202185256_StudentRegistrationExcelStaging` adlı, iki yeni hazırlık tablosu ekleyen migration için yayın betiği dosya listesini sıkı biçimde kontrol eder. Başka şema dosyası değişmişse eski güvenlik durdurması geçerlidir. Onaylı değişiklikte FTPS ile tek kullanımlık `App_Data/apply-program-migrations-20261202.once` işaretçisi bakım sırasında yazılır; yeni uygulama açılışta önce önceki migration temelini denetler, yalnız bu migration'ı uygular ve işaretçiyi siler. Yayın, işaretçinin tüketilmesini ve sitenin HTTP 200 durumunu doğrulamadan başarılı sayılmaz. Bu dar istisna sonraki şema değişiklikleri için genel otomatik migration yetkisi vermez.

**4 Aralık 2026 imzalı devam yayını:** `20261204094847_ProgramSignedAttendanceDocuments` geçişi yalnızca `ProgramImzaliDevamBelgeleri` tablosunu ekler. Onaylı temel commit ve şema dosyalarının özeti eşleşirse yayın `App_Data/apply-program-migrations-20261204-signature.once` işaretçisini yazar. Uygulama, Excel öğrenci kayıtları geçişinin uygulandığını doğrular ve yalnızca imzalı devam geçişini çalıştırır. Yayın tamamlanmadan önce işaretçinin tüketildiği ve sitenin açıldığı doğrulanır.

## FTPS sertifikası

Hosting sağlayıcısının FTPS sunucusu kendi imzaladığı sertifikayı kullanmaktadır. İncelenen açık sertifika `scripts/mt-victoria-ftps.pem` dosyasına, SHA-256 parmak izi de dağıtım betiğine sabitlenmiştir. TLS şifrelemesi ve sunucu adı doğrulaması açıktır; sertifika değişirse yayın otomatik olarak durur. Böyle bir durumda sertifikanın yeni parmak izini sağlayıcı üzerinden doğrulayın, PEM dosyasıyla sabit izi birlikte gözden geçirerek güncelleyin. Sertifika doğrulamasını kapatmayın.
