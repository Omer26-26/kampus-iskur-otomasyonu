Güncelleme: üye ve puantaj da SQL üzerinde; hesap/profil bağlantısı ve aktarım sonuçları [ilişkisel geçiş](iliskisel-gecis.md) belgesindedir.

# Bulut kotasına bağlı olmadan yerel geliştirme

## Uygulanan çözüm

`DataBackend:Mode=SqlServer` varsayılan yapıldı. Aynı controller/servis arayüzü üzerinden eski başvuru, öğrenci hesabı, birim ve belge metadata'sı mevcut yerel SQL Server'a yazılır. Plan, izin, QR, görev, bildirim ve rapor modülleri kendi mevcut SQL tablolarını kullanmaya devam eder. SQL hatasında sessiz JSON/sahte API fallback'i yoktur. Kaynak yerel puantaj ve katılımcı dosyaları korunur.

Eksik dört eski modül tablosu `Data/local-application-schema.sql` ile kuruldu. `EKSIK_BELGE` durumu dahil mevcut durumlar desteklenir. Şema reset, DROP/DELETE veya gerçekçi örnek kişi seed'i içermez. Var olan program tabloları ve Staff kayıtları silinmedi.

## Yapılan veri aktarımı

Yerel App_Data kaynakları önce `App_Data/backups/before-sql-store-20261020` altına kopyalandı. Ayrıca `App_Data/backups/IskurOtomasyonuDb_before_sql_store_20261020.bak` SQL yedeği COPY_ONLY/CHECKSUM ile alındı. Kaynak yedekler kişisel veri içerebilir; git'e veya ortak ZIP'e eklenmemelidir.

Önizleme ve aktarım: **3 öğrenci hesabı, 9 birim, 0 başvuru, 0 belge metadata kaydı**. Öğrenci/birim GUID'leri ve öğrenci numaraları korunur. Açık metin öğrenci parolaları hedefte PBKDF2 özetine çevrilir; kaynak dosyaların üzerine yazılmaz. Tekrar önizlemede yeni kayıt sayısı sıfırdır. Kanıt: `local-import-preview.txt`, `local-import-sonucu.txt`, `local-import-tekrar.txt`.

Bu sayıların bulut projesinin tamamını temsil ettiği iddia edilmez. Yerel applications.json/documents.json bulunmadı. Uzak PostgreSQL verileri, Supabase Auth hesapları veya Storage dosyaları indirilemedi ve aktarılmış sayılmadı. Mevcut SQL yedeği uzak Supabase verisini içermez. Depodaki PostgreSQL şeması da students/units ve tüm sonraki alanlar için tam bir export değildir.

## Bu bilgisayarda çalıştırma

SQL Server servisinin çalıştığından ve Windows hesabınızın proje veritabanına eriştiğinden emin olun. Bu bilgisayarda mevcut veritabanı ve kaynak aktarımı hazırdır; sıfırlama yapmayın.

```powershell
dotnet restore
dotnet build --no-restore
./tools/Start-Local.ps1
```

Script, `DataBackend__Mode=SqlServer` ve Development ortamını seçer; varsayılan adres [localhost:5188](http://localhost:5188) olur. Yeni modül `/Program`, öğrenci girişi `/Iskur`, personel girişi mevcut giriş penceresidir. Alternatif olarak `dotnet run` mevcut launchSettings adresini kullanır: http://localhost:5028 veya https://localhost:7123.

SQL bağlantısı farklıysa bu PowerShell oturumunda `ConnectionStrings__DefaultConnection` tanımlayın. Bağlantı parolası veya sunucu anahtarını terminal çıktısına yazdırmayın. `.env.example` otomatik yüklenmez. SQL modunda Supabase anahtarı veya Docker gerekmez.

**Yeni bir bilgisayar:** önce SQL Server ve .NET 9 kurulur; kişisel veri seed'i çalıştırmadan `./tools/Initialize-LocalDatabase.ps1` ile Data/local-application-schema.sql, Data/local-staff-schema.sql ve program/arşiv migration betikleri hedef veritabanında uygulanır. Araç ayrıca `Data/legacy-key-widths.sql` ile arşiv indeks alanlarını ve `Data/program-relational-integrity.sql` ile DbContext'ler arası personel FK'lerini tamamlar. İlk teknik yönetici için `tools/New-StaffAccount.ps1` parola isteyen araçtır. Özgün `staff_schema.sql` örnek hesap ekleyebildiğinden otomatik başlangıç kurulumu olarak çalıştırılmaz.

## Kaynak aktarımını başka hedefte çalıştırma

Hedef veritabanının ve kaynak dosyaların yedeğini alın. İlk komut yalnız önizlemedir. `ISKUR_IMPORT_SQL` hedefini **bilerek seçin**; `--apply` yazma iznidir. Bu bilgisayardaki aktarım zaten tamamlandı; tekrar çalıştırmak gerekmez.

```powershell
# ISKUR_IMPORT_SQL, hedef SQL bağlantısı olarak bu oturumda önceden tanımlanır.
dotnet run --project Verification/Verification.csproj -- --import-legacy --source ./App_Data
# Önizleme doğruysa:
dotnet run --project Verification/Verification.csproj -- --import-legacy --source ./App_Data --apply
```

Aktarım transaction kullanır, boş GUID/alan/benzersizlik/FK uyuşmazlığında durur; mevcut kayıtların üzerine yazmaz. Aynı kimliğe sahip farklı öğrenci veya takip kodu çakışması sessizce birleştirilmez. Dosya yolu/metadata aktarımı uzaktaki dosya içeriğini indirmez. Yeni App_Data dosyaları ve SQL veritabanı birlikte yedeklenmelidir.

## Durdurma, kalıcılık ve yeniden başlatma

Uygulamayı Ctrl+C ile durdurun ve aynı komutla yeniden açın. SQL tabloları ve özel disk dosyaları süreç dışında kalıcıdır. Oturum deposu mevcut ASP.NET bellek deposudur; uygulama yeniden başlarsa yeniden giriş yapılması beklenir. Bu, öğrenci/plan/izin kayıtlarının silinmesi değildir. SQL Server hizmeti bütün kullanıcıları etkileyebileceği için bu çalışma sırasında servis durdurulmadı veya veritabanı resetlenmedi; uygulama süreci yeniden başlatıldı.

Yeni SQL adapterinde 20 sentetik kontrol ve mevcut iş kurallarında 56 kontrol geçti. SQL modundaki 30 HTTP kontrolü süreç yeniden başlatıldıktan sonra tekrar 30/30 geçti. Kanıtlar: `local-core-test.txt`, `local-store-test.txt`, `local-http-first.txt`, `local-http-restart.txt`. Gerçek öğrenci verileri test senaryosuna alınmadı. Ayrı lint aracı tanımlı değil. Son build 0 hata; eski Supabase adapterinin null atanabilirlik uyarıları ayrı tutulur.

## Buluta dönüş

1. Kullanıcı, ücretsiz kotayı başka bir projesini duraklatarak uygun hâle getirir ve hedefi açar. Bu araçlar hesap kotasını değiştirmez.
2. Mevcut SQL ve App_Data yedeklenir. Hedef Supabase şeması, RLS/grants ve özel documents bucket erişimi gerçek ortamda doğrulanır. Depodaki eksik PostgreSQL şeması tam veri kurtarma planı sayılmaz.
3. Sunucu ortamına `DataBackend__Mode=Supabase`, `Supabase__Url` ve `Supabase__ServerKey` verilip uygulama yeniden başlatılır. Açık ortam URL/ServerKey değerleri eski kayıtlı ayarların önüne geçer. Anahtar frontend'e konmaz.
4. Bu seçim **yalnız eski başvuru/öğrenci/birim adapterini** değiştirir. Program/Staff modülü SQL Server bağlantısına ihtiyaç duymaya devam eder. Tüm uygulamayı yalnız Supabase'e taşımak ayrı bir migration çalışmasıdır.
5. Yerelde yeni oluşan SQL kayıtları buluta kendiliğinden senkronize olmaz. Aynı GUID/öğrenci/başvuru ilişkileriyle bir defalık kontrollü export/import planlanmalıdır. İki ortamda eşzamanlı yazma açılmamalıdır. Bu çalışma buluta veri yüklemedi.
6. Supabase Auth kullanıcıları kullanılmış olsaydı ayrı auth şema aktarımı, Storage için ayrı dosya kopyası ve servis ayarları gerekirdi. Bu kod Auth API kullanmıyor; geçmiş uzak ortamın tamamı erişilmeden buna ilişkin kayıtlar var/yok denilemez.

Geri dönmek için `DataBackend__Mode=SqlServer` seçilip uygulama yeniden açılır. SQL'de tutulan yerel kayıtlar yerinde kalır. Hiçbir reset/drop komutu gerekmez.

