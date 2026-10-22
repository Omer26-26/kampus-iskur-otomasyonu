# Yayına hazırlık doğrulaması — 21 Ekim 2026

## Uygulanan düzeltmeler

- Plan değerlendirmesi artık yalnız bekleyen planda, serializable işlem içinde yapılır. Önceki karar ve devam kayıtları korunur; tekrar istek 409 döner. Arayüz kararı verilmiş planda onay/ret düğmesi sunmaz.
- Bekleyen/reddedilen planlar devamsızlık üretmez. Ekran ve CSV raporuna plan durumu eklendi; geçmiş planlar rapordan silinmedi.
- Fetch ile kayıt sonrasında yönlendirme sırasında tüketilen başarı mesajı korundu. Süresi bitmiş oturum başarı sayılmaz. Hata sonrasında form değerleri ve düğmelerin önceki devre dışı durumu korunur; işlem sırasında aria-busy kullanılır.
- Program formlarında kaydedilmemiş değişiklikler için sayfadan ayrılma uyarısı eklendi.
- Boş öğrenci numarasıyla üye formunun null başvuru hatası giderildi.
- Fakülte araması Türkçe harf dönüşümüyle ve yapıştırma dahil input olayıyla çalışır. Bozuk Türkçe başlık ve alt bilgide fazladan karakter düzeltildi.
- Ortak içerik bağlantısının aşırı üst/alt boşluğu giderildi. Programdaki yardımcı metinler ve dokunma hedefleri büyütüldü. Dar ekran boşlukları, uzun metinlerin sarılması, klavye odağı ve azaltılmış hareket tercihi düzenlendi.
- Tablolar/takvim klavyeyle odaklanabilir kaydırma bölgelerine dönüştürüldü. Raporda başlıklar sabit, kaydırma kontrollü; IBAN tek satırda tutulur.
- Giriş alanlarının etiketleri ve parola gösterme düğmelerinin erişilebilir adları tamamlandı. Bootstrap CSS/JS mevcut yerel dosyalardan yüklenir.
- İsteğe bağlı DataProtection:KeyDirectory ayarı eklendi. Start-Local.ps1 geliştirme anahtarlarını gitignore kapsamındaki App_Data/keys altında tutar; Windows üzerinde DPAPI ile korur. Üretim için mevcut varsayılan depo davranışı kendiliğinden değiştirilmedi.
- Doğrulama çalıştırıcısı ISKUR_TEST_SQL ile IskurVerification_ öneki olmayan veritabanına bağlanmayı reddeder.

## Çalıştırılan kontroller

| Kontrol | Sonuç |
|---|---|
| dotnet build --no-restore (tam yeniden derleme de yapıldı) | 0 hata, 0 uyarı (kapanış düzeltmeleri sonrasında) |
| dotnet run --project Verification/Verification.csproj --no-restore | Bellekte SQLite ve PostgREST istek gövdesi: 70/70 |
| tools/Verify-ReleaseHttp.ps1 -BaseUrl http://localhost:5190 | 36/36; beş rol, giriş/rapor/yetki/antiforgery ve yönetim sayfaları |
| node --check wwwroot/js/program.js ve site.js | Başarılı |
| Tarayıcı | Portal/giriş, yönetici ve öğrenci çalışma alanı, üyeler, üye formu, aktarım, birimler ve rapor incelendi |
| Responsive | 1440×1000, 768×1024, 390×844; çalışma alanı/raporda sayfa genelinde yatay taşma görülmedi |

İlk turda 5189, kapanış turunda izole dosya köküyle 5190 kullanıldı. HTTP kontrolleri ve oturumlu tarayıcı kontrolleri yalnız `IskurVerification_RelationalCore_R2_20261020` sentetik veritabanına bağlı ayrı sunucuda yapıldı. Gerçek proje veritabanındaki kayıtlar değiştirilmedi. SQLite kural testleri SQL Server üzerinde tekrar çalıştırılmadı; HTTP testleri SQL Server üzerinden çalıştı. Ayrı lint aracı tanımlı değil.

Kanıt dosyaları: release-build.txt, release-core-test.txt, release-http-test.txt ve release-screenshots/ altındaki masaüstü/mobil/tablet PNG dosyaları. Eski teslimlerin test raporları değiştirilmedi.

## Kapanış düzeltmeleri ve testler

- Supabase nullable seçicileri, kurulu PostgREST 8.1.1 imzasına uygun bir ifade köprüsüyle düzenlendi. Null değerler boş metin veya varsayılan tarihle değiştirilmedi. Gerçek kütüphanenin oluşturduğu PATCH istekleri, dış ağa çıkmayan HttpMessageHandler ile doğrulandı. Son giriş güncellemesi artık bekleniyor; gözlemlenmeyen görev bırakılmıyor.
- Eksik localhost logo manifesti eklendi; masaüstü ve mobil logolar yerel dosyalara bağlandı. Ana sayfada ara genişliklerde menü/logo çakışması giderildi. Zaman zaman yüklenmeyen uzak kapak yerine mevcut yerel kampüs görseli kullanılır; bu tek kapakta işlevi olmayan slider kontrolleri gösterilmez.
- İçeriği PNG olan eski iskur-logo-color.jpg dosyası doğru .png uzantısına taşındı ve görünüm bağlantısı güncellendi.
- QR istemcisi eşzamanlı istek açmaz; hatada beş saniye bekler, on saniyede zaman aşımı uygular, eski görseli ve elle giriş kodunu birlikte temizler. Gizli sekmede istek başlatmaz, sayfadan ayrılırken zamanlayıcıyı kapatır. Sunucu kodun geçerliliğini oturumun bitişiyle sınırlar.
- İzin belgesinin eşzamanlı iki istekle yüklenmesi atomik koşullu SQL güncellemesiyle korunur. İkinci istek 409 alır; başarısız kayıt dosyası temizlenir.
- finalization-acceptance-http.txt: 38/38 gerçek SQL/HTTP kontrolü. PDF, gerçek JPG, PNG; multipart yükleme, birebir indirme, rol/kayıt kapsamı, boş/sahte/izin verilmeyen/büyük dosya, dizin geçişi, tekrar ve paralel yükleme; QR oluşturma, imza, devam, tekrar ve kapanmış oturum. Dosya akışı izin belgesi endpointidir; tüm diğer başvuru belgelerinin ayrı ayrı tarayıcı kabulü yapılmış sayılmaz.
- finalization-qr-client.txt: 7/7 zamanlayıcı, ağ hatası, gizli sekme ve eski kod temizliği kontrolü.
- finalization-build.txt, finalization-core-test.txt ve finalization-role-http.txt güncel sonuçları içerir. Tarayıcıda QR sayacı/görseli, masaüstü ve 390×844 mobil görünüm, yerel logo/kapak ve temiz konsol doğrulandı. Kanıtlar finalization-screenshots/ altındadır.

## Kalan sınırlar

- Nullable uyarıları kapatıldı. Canlı Supabase projesine erişim/RLS kabulü yapılmadı; SQL modu kullanıldı. PostgREST sözleşme testleri uzak bulutun erişilebilirliğini kanıtlamaz.
- Logo manifest ve kapak hatası giderildi. Ana sayfanın diğer üniversite içerikleri/harici bağlantıları dış kaynaklara bağlı kalır.
- Kullanıcının “Şimdilik tarayıcı testlerini tamamla” tercihiyle fiziksel telefon kamerası testi ertelendi. QR/dosya HTTP ve tarayıcı kontrolleri fiziksel kamera testi olarak raporlanmadı. Yüksek hacimde yük testi yapılmadı.
- Git deposu bulunmadı; commit/diff geçmişi üretilemedi. Bağımlılık güncellemesi, veritabanı migration'ı veya canlı dağıtım yapılmadı.

Bu kayıt, bütün üretim kabul testlerinin tamamlandığı iddiası değildir.


Ana sayfanın dekoratif düğmelerini pasifleştiren mevcut kodun çerez tercih düğmelerini de kapatması giderildi; çerez paneli bu kapsamdan çıkarıldı.

## Yeniden çalıştırma

Mevcut sentetik test veritabanı ve sentetik rol hesapları gereklidir. Gerçek proje bağlantısını kullanmayın. Önce `dotnet build Verification/Verification.csproj --no-restore` çalıştırın; `ISKUR_TEST_SQL` değişkenine `IskurVerification_` önekli test bağlantısını verip `./tools/Start-Acceptance.ps1` ile 5190 sunucusunu açın. Bu araç bağımsız içerik/dosya kökünü hazırlar. İkinci terminalde aynı test bağlantısıyla:

```powershell
dotnet Verification/bin/Debug/net9.0/Verification.dll --acceptance-http
./tools/Verify-ReleaseHttp.ps1 -BaseUrl http://localhost:5190
node Verification/qr-client.test.cjs
```

Bulut seçici uyarlamasında kullanılan sözleşme: [Supabase C# güncelleme dokümantasyonu](https://supabase.com/docs/reference/csharp/update) ve yerel NuGet PostgREST 8.1.1 API imzaları. Uzak şema veya paket sürümü değiştirilmedi. `Start-Acceptance.ps1` sözdizimi ayrıştırıldı; bu oturumdaki sunucu aynı ayarlarla doğrudan DLL üzerinden çalıştırıldı.
