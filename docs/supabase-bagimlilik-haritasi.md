# Supabase bağımlılık haritası ve çözüm seçimi

20 Ekim 2026 tarihinde mevcut kod, SQL dosyaları, yerel dosyaların yalnız yapısı/sayıları ve yerel SQL Server şeması incelendi. Gizli anahtar değerleri rapora alınmadı. Bulut hesabına yönetim işlemi yapılmadı.

## Hesap kotası

Görülen hata uygulama exception'ı değildir; bulut hesabının aktif ücretsiz proje sınırıdır. İlk seçenek, kullanıcının başka bir ücretsiz projeyi duraklatıp bu projeyi yeniden açmasıdır. Resmî belge, ücretsiz sınırın Owner/Administrator olunan organizasyonların tamamında toplam iki proje olduğunu ve duraklatılmış projelerin sayılmadığını belirtir. Yeni organizasyon açmak aynı hesabın toplam sınırını sıfırlamaz. Kod bu kotayı kaldıramaz. Hiçbir proje bu çalışma sırasında duraklatılmadı, silinmedi, taşınmadı veya ücretli plana alınmadı. [Supabase faturalama belgesi](https://supabase.com/docs/guides/platform/billing-on-supabase)

## Mevcut teknolojiler

ASP.NET Core MVC/Razor ve .NET 9; EF Core SQL Server 9.0; Supabase .NET 8.1.1; OpenXML 3.5.1; QRCoder 1.7.0. `ApplicationDbContext` mevcut hesap/başvuru modellerini, `ProgramDbContext` plan/izin/görev/QR/geçmiş modellerini tanımlar. SQL Server Standard Developer Edition yerelde erişilebilir. Bu sürüm geliştirme/test içindir; üretim yayını için lisans/sürüm ayrıca seçilmelidir.

## Bağımlılık tablosu

| Başlık | Kanıt dosyası ve kullanım | Seçilen yerel ortamdaki karşılığı / geçiş ihtiyacı |
|---|---|---|
| PostgreSQL / REST tabloları | `Models/Entities.cs`: `applications`, `application_documents`, `units`, `students`. `Services/SupabaseService.cs`: `.From<T>()`, filtre/insert/update/upsert | `Services/SqlApplicationStore.cs`, aynı `ISupabaseService` sözleşmesiyle mevcut EF `Applications`, `ApplicationDocuments`, `Units`, `Students` tablolarına erişir. Tek MVC uygulaması ve her süreçte tek etkin veri adapteri vardır. |
| Şema ve migration | `supabase_schema.sql` yalnız applications/application_documents için temel şema, indeksler, trigger ve storage/RLS tanımları içerir. `Data/supabase-security.sql` eski politikaları sıkılaştırma hazırlığıdır. Tam uzak şema export'u yoktur. | `Data/local-application-schema.sql` eksik dört eski modül tablosunu veri silmeden ve kişi seed'i eklemeden oluşturur. `Data/ProgramMigrations` ve `docs/program-migration.sql` mevcut SQL program tablolarını korur. |
| Eksik uzak şema | Supabase modelinde students/units ve uygulamada birim atama alanları bulunur; eski PostgreSQL SQL dosyası bunların tamamını kurmaz. | Yerel SQL modelleri/DDL yeterlidir. Bulut geri kurulumu için eksik gerçek şema/migration veya doğrulanmış export gerekir; eksikler varmış gibi kabul edilmedi. |
| Auth / oturum | `Controllers/IskurController.cs`, `LoginController.cs`, `StaffService.cs`, `StudentPassword.cs`, `Program.cs`. Öğrenci için özel students tablosu sorgulanır. Supabase Auth signIn/signOut/signUp API çağrısı yok. SDK'daki AutoRefreshToken seçeneği Auth kullanımının kanıtı değildir. | ASP.NET Session, mevcut PBKDF2 parola özeti ve SQL Staff/Students korunur. OAuth sağlayıcısı, Supabase Auth callback'i veya yerel Auth sunucusu gerekmiyor. |
| Roller / kayıt kapsamı | `ProgramAccess.cs`, `LegacyRoleFilter.cs`, ilgili controller kontrolleri. Önceki SQL RLS politikaları proje dosyalarındadır; uzak gerçek durumu doğrulanmadı. | Öğrenci/kendi kaydı, danışman/atanmış öğrenci, başkan/bölüm, yönetim/fakülte sınırları sunucuda korunur. Tarayıcıya SQL bağlantısı verilmez. SQL modunda PostgreSQL RLS kullanılmaz; uygulama kapsam kontrolü devam eder. |
| Storage / yeni dosya | `SupabaseService.UploadFileAsync` önceki geliştirmede zaten `App_Data/uploads` kullanır; aktif Supabase Storage upload çağrısı yok. `OgrenciBelgeleriController` schedules, `ProgramController` leave-documents kullanır. | Yeni SQL adapteri aynı özel dosya düzenini, boyut/tür/içerik kontrollerini ve yetkili indirme controller'larını korur. Yeni bucket servisi gerekmez. |
| Storage / eski uzak dosya | `AdminController.RetrieveDocumentBytesAsync` eski uzak URL'leri destekler. `supabase_schema.sql` belgeler için documents bucket tanımı içerir. | URL/metadata aktarımı dosya içeriğini kurtarmaz. Erişilemeyen bulut dosyaları indirilmiş sayılmadı. Özel uzak bucket'a dönüşte kimlik doğrulamalı/imzalı indirme geçişi ayrıca gerekir. |
| Realtime | `AutoConnectRealtime = false`; abonelik, channel veya değişiklik dinleyicisi yok | Kurulmadı. QR ekranındaki JavaScript zamanlayıcı HTTP ile kod yeniler; Supabase Realtime değildir. |
| Edge Functions | Function invoke, Functions istemcisi veya fonksiyon kaynak klasörü yok | Kurulmadı. |
| RPC / SQL fonksiyon / trigger | `supabase_schema.sql`: `update_updated_at_column()` ve applications update trigger'ı. Uygulamada RPC çağrısı yok | SQL adapteri güncellemelerde `UpdatedAt` değerini UTC olarak yazar; yeni SQL tablolarında oluşturma zamanı default'ları vardır. PostgreSQL fonksiyonu çalıştırılması gerekmez. |
| Zamanlanmış servis | Supabase Cron/Queues, pg_cron migration'ı veya zamanlanmış Edge Function çağrısı yok | Ek altyapı kurulmadı. QR'nın 30 saniyelik HMAC dilimi mevcut uygulama sunucusunda hesaplanır. |
| Eski yerel depolar | `MemberService`: members.json; `AttendanceService`: attendance.json. Supabase adapterinin yerel gölgeleri: students/units/applications/documents.json | İlk iki mevcut dosya deposu bu altyapı işi kapsamında korunur; programın ilişkisel ana modülü değişmez. Son dört gölge için kimlik koruyan `LegacySqlImporter` eklendi. SQL modunda başvuru/öğrenci/birim işlemleri JSON fallback'e düşmez. |

## Seçim gerekçesi

**Bu projede mevcut SQL Server ile devam edildi.** İş kurallarını içeren iki DbContext zaten SQL Server kullanıyor. Özel Auth/Session ve özel disk Storage hazır. Bu nedenle aynı servis sözleşmesinin SQL adapterini tamamlamak, tam Supabase yığınını veya başka veritabanı motorunu eklemekten daha az değişiklik gerektiriyor. Yeni bir API sunucusu, ikinci aktif backend veya sahte veri cevabı eklenmedi. Mevcut bulut adapteri yalnız açık `DataBackend__Mode=Supabase` seçimi için korunur.

Yerel Supabase seçeneği değerlendirildi: REST katmanına yakınlık avantajı var, fakat yerelde SQL Server program modülünün yanında ayrı PostgreSQL/servis yığını gerektiriyor. Docker/Supabase CLI PATH'te bulunmadı; standart Docker Desktop konumunda kurulum da bulunmadı. CLI sürümü ve `--help` çıktısı bu yüzden çalıştırılamadı. Mevcut `supabase/config.toml` yok; kullanılmayacak kurulum dosyaları oluşturulmadı. [Yerel CLI belgesi](https://supabase.com/docs/guides/local-development/cli/getting-started)

Standart PostgreSQL de değerlendirildi: lisans maliyeti olmadan kullanılabilir, ancak mevcut `UseSqlServer`, T-SQL default'ları, SQL Server migration'ları ve yedekleme akışının Npgsql/PostgreSQL'e taşınmasını gerektirir. Ayrıca yalnız PostgreSQL bağlantısı, eski Supabase REST `.From<T>()` API'sini kendiliğinden sağlamaz. Auth, Storage, Realtime ve REST ayrı servislerdir. Sadece URL değiştirme çözümü uygulanmadı.

## Ortam değişkeni isimleri

| ASP.NET yapılandırma anahtarı | Ortam değişkeni | Amaç |
|---|---|---|
| DataBackend:Mode | `DataBackend__Mode` | SqlServer (varsayılan) veya mevcut Supabase adapteri |
| ConnectionStrings:DefaultConnection | `ConnectionStrings__DefaultConnection` | İki EF DbContext'in SQL bağlantısı; değer raporlanmaz |
| Supabase:Url | `Supabase__Url` | Yalnız bulut/isteğe bağlı yerel Supabase adresi |
| Supabase:ServerKey | `Supabase__ServerKey` | Yalnız sunucuda service_role/secret; frontend'e verilmez |
| Supabase:Key | uyumluluk için `Supabase__Key` | Eski yapılandırma adı; yeni kurulumda ServerKey tercih edilir. Anon anahtar sunucu veri erişimini etkinleştirmez. |
| ASP.NET hosting | `ASPNETCORE_ENVIRONMENT`, `ASPNETCORE_URLS` | Çalışma ortamı ve dinleme adresi |
| Yalnız doğrulama aracı | `ISKUR_TEST_SQL`, `ISKUR_IMPORT_SQL` | Sırasıyla sentetik test ve açıkça seçilmiş veri aktarım hedefi; uygulama hosting ayarı değildir |

`.env.example` yalnız örnekler içerir. ASP.NET Core bu dosyayı otomatik okumaz. Değişkenler PowerShell ortamına, servis yapılandırmasına veya user-secrets'e verilmelidir. `.env` dosyaları, App_Data ve test fixture'ları gitignore kapsamındadır.
