# İŞKUR Gençlik Programı — Vize Sunumu ve Teslim Raporu

> Bu rapor 23 Ekim 2026 tarihindeki durumu kaydeder. Sonraki geliştirmede sabit QR yoklaması kapatılarak gereksinim belgesindeki 30 saniyede yenilenen dinamik QR akışı açılmıştır. Güncel işlem için [QR ve konum iş akışına](../qr-giris-cikis-yerleske.md) bakınız.

**Tarih:** 23 Ekim 2026
**Uygulama:** ASP.NET Core MVC / .NET 9
**Etkin veri kaynağı:** Yerel SQL Server — IskurOtomasyonuDb
**Değerlendirme dayanağı:** Öğretim elemanının paylaşılan vize ölçütleri, mevcut kaynak kod, veritabanı şema kataloğu ve kayıtlı doğrulama sonuçları.

## 1. Genel değerlendirme

Proje, statik ekranlardan oluşan bir tasarım değildir. Öğrenci, personel, katılım, aylık plan, evrak, izin, görev ve devam işlemleri veritabanıyla çalışmaktadır. Vizenin asgari ölçütü olan **veri ekleme → arayüzde görüntüleme → güncelleme → ay/yıl veya bölüm gibi bir kritere göre filtreleme** işlemleri uygulanmıştır ve test kanıtları bulunmaktadır.

23 Ekim 2026 tarihindeki bu kontrolde uygulama yeniden derlenmiştir: **0 hata, 0 uyarı**. Mevcut doğrulama çalıştırıcısında **176 kontrol yeniden başarılı olmuştur**. Bu sayı tüm olası kullanıcı senaryolarının tamamlandığı anlamına gelmez. Önceden gerçekleştirilen 26 SQL bütünleşme kontrolü ve tarayıcıdan kayıt gösterimi ayrıca dosyalanmıştır; bunlar bu rapor hazırlanırken yeniden çalıştırılmış gibi sunulmamıştır.

**Kabul edilen QR iş akışı:** Her fakülte için bir sabit QR hazırlanır ve fakülteye asılır. Öğrenci kendi hesabıyla siteye girer, QR okutma ekranını açar ve bu kodu okutur. Sunucu öğrencinin hesabını, fakültesini, konumunu, onaylı planını ve yetkilinin belirlediği giriş/çıkış zamanlarını denetler. QR'ın kendisi değişmez; okutmanın kabulü güncel sunucu koşullarına bağlıdır.

## 2. Vize gereksinimlerinin karşılaştırılması

| Özellik / ölçüt | Vize beklentisi | Mevcut durum | Gösterilecek ekran / kanıt |
|---|---|---|---|
| Çalışan uygulamayı test verisiyle gösterme | İşleyen prototip | Hazır; örnek öğrenci ve altı rol için hesap var | Giriş ve Program çalışma alanı; örnek hesap listesi |
| Veritabanı ve ilişkiler | Tamamlanmalı | 46 tablo, 334 sütun ve 42 SQL FK kısıtını kapsayan şema hazır | Yedi sayfalı Türkçe draw.io dosyası |
| Öğrenci profili | Temel sürüm çalışmalı | Hesaba bağlı profil ve iletişim güncelleme var | Öğrenci kaydı / iletişim formu |
| Aylık çalışma planı | Temel sürüm çalışmalı | Plan kaydetme, yeniden görüntüleme ve yetkili onayı var | Çalışma planı |
| Rol bazlı yetkilendirme | Temel sürüm | Öğrenci, danışman, bölüm başkanı, dekan, fakülte sekreteri ve sistem yöneticisi kapsamları var | Aynı öğrenciyi farklı rollerden kontrol etme |
| Ay/yıl ve bölüm filtreleri | Temel filtreler çalışmalı | Program listesi ve rapor sorgularında var | Dönem ve öğrenci filtreleri / Raporlar |
| Arayüzden SQL'e yazma ve tekrar okuma | En az bir örnek | Tarayıcıdan belge beklemeden başlangıç oluşturuldu; yenilemede ve SQL sorgusunda görüldü | Kanıt görseli ve SQL sorgu çıktısı |
| En az bir kaydı güncelleme | Çalışmalı | Öğrenci iletişim bilgilerini güncelleme var; otomatik kontrolde kalıcılığı doğrulanıyor | İletişim bilgilerini güncelle → yenile |
| İzin talebi ve izin hakkı | Tasarım | Tasarımın ötesinde talep, değerlendirme, kullanılan/bekleyen/kalan izin ve uyarılar var | İzin işlemleri, ProgramRules ve rapor |
| QR ile devam | Tasarım ve iş akışı | Fakülteye asılan sabit QR; öğrenci oturumu, zaman ve konum kontrolleri uygulanmış | Sabit afiş QR iş akışı ve giriş/çıkış kaydı |
| Danışman görev ve değerlendirme | Ekran taslağı / veri modeli | Görev atama ve geçmişi koruyan değerlendirme uygulanmış | Danışman hesabı → Görevler |
| Aylık son döküm ve dışa aktarma | Örnek rapor taslağı | Ay/yıl filtreli rapor ve CSV dışa aktarma var | Raporlar → raporu görüntüle / CSV |
| Denetim kayıtları | Temel tasarım | İşlem zamanı, kullanıcı, ilgili kayıt ve ayrıntı tutuluyor | ProgramProgramAudit ve belge/başlangıç karar kayıtları |
| Yedekleme | Temel tasarım | SQL ve belge dosyalarını birlikte koruma planı var; önceki SQL yedekleri doğrulanmış | Yedekleme belgesi; tam geri yükleme provası henüz yapılmadı |
| Güvenlik | Temel tasarım | Parola özetleme, oturum, sunucu tarafı kapsam, CSRF, giriş hız sınırı ve özel dosya alanı var | ProgramAccess, LegacyRoleFilter ve doğrulama sonuçları |

## 3. Sunum öncesi hazırlık

1. Proje klasöründe `dotnet run` çalıştırın. Terminalde yazan yerel adrese gidin; önceki 5190 test adresinin açık kaldığını varsaymayın.
2. [Örnek hesapları](Test_Verileri.md) kontrol edin. Öğrenci ve yetkili için ayrı tarayıcı oturumları kullanın.
3. Ekran paylaşımı için sentetik bir öğrenci hazırlayın. Mevcut gerçek kişiye ait geçmiş kayıtları gösterim amacıyla değiştirmeyin.
4. Plan gösterilecek öğrencinin hesabı, aktif kazanan kaydı ve geçerli katılım dönemi bulunmalıdır. Belge beklemeden başlatma gösterimi için henüz katılımı açılmamış ayrı bir kazanan kullanın.
5. Çalışma planı için hafta içi, katılım dönemine uyan ve tatil olmayan günleri seçin. Haftalık gün/saat ve aylık düzenleme kuralları geçerlidir. Geçersiz tarih seçilmesi kayıt hatası gibi sunulmamalıdır.
6. Birden çok bölümün bulunduğu test verisi kullanın. Aksi halde bölüm filtresi çalışsa bile sonuç farkını göstermek zorlaşır.
7. QR için konum, güncel plan ve okutma aralığı koşulları gerekir. Sunumda bu koşullar sağlanamıyorsa QR'ı çalışan canlı demo olarak vaat etmek yerine iş akışını anlatın.
8. Draw.io dosyasını ve kanıt görsellerini sunumdan önce açın. İnternet gerekmeden incelemek için PNG kopyası da klasördedir.

## 4. Önerilen canlı gösterim sırası — yaklaşık 10 dakika

| Süre | İşlem | Beklenen sonuç |
|---|---|---|
| 1 dk | Öğrenci ve dekan hesabıyla ayrı ayrı giriş yapın | Rol ve veri kapsamı farklı görünür |
| 2 dk | Yetkili → Öğrenciler → Manuel Üye Ekle; sentetik kazanan kaydını kaydedin | Kayıt listede görünür; sayfa yenilenince kaybolmaz |
| 1 dk | Bu kazanan için Belge beklemeden başlat alanından tarih ve gerekçe girin | Katılım oluşturulur; başlangıç tarihi ve gerekçe listede tekrar görünür |
| 2 dk | Hesabı katılıma bağlı öğrenciyle çalışma planını kaydedin; başka ekrana gidip geri dönün | Aynı ay ve yıl için seçilen günler veritabanından tekrar gelir |
| 1 dk | Öğrenci iletişim formunda telefon/e-posta değiştirin ve yenileyin | Güncellenen değer kalır |
| 1 dk | Yetkili ekranında ay/yıl, bölüm ve öğrenci filtresi uygulayın | Yalnız seçilen kapsamdaki kayıtlar listelenir |
| 1 dk | Raporu açın ve CSV indirin | Seçili dönemin verileri ekranda ve dosyada görünür |
| 1 dk | Draw.io üzerinden PK/FK ve iki N–N örneğini anlatın; final planını özetleyin | Veritabanı ile iş akışı bağlantısı açıklanmış olur |

**Önemli:** Kazanan listesine üye eklemek, otomatik olarak giriş hesabı oluşturmakla aynı işlem değildir. Canlı plan gösteriminde önceden hazırlanmış ve programa bağlı test hesabını kullanın. Belge beklemeden başlangıç için yeni eklenen kazananın hesabının bulunması şart değildir; kendi hesabından işlem yapabilmesi için hesap bağlantısı ayrıca tamamlanmalıdır.

## 5. Arayüzden başlayıp SQL'e ulaşan somut işlem

Önceki tarayıcı gösteriminde yalnız **IskurVerification_RegistrationDecisions** test veritabanı kullanılmıştır:

1. Test dekanıyla Öğrenciler ekranı açıldı.
2. `233301705` numaralı test kazananı için “Belge beklemeden başlat” formu kullanıldı.
3. Başlangıç `23.10.2026`, gerekçe “Arayüzden SQL kaydı ve yeniden görüntüleme gösterimi” olarak kaydedildi.
4. Form, `RegistrationDecisionsController.StartWithoutDocuments` işlemine gönderildi.
5. Aynı SQL işlemi içinde gerçek katılım, başlangıç kararı ve denetim kaydı kaydedildi.
6. Sayfa yenilenip numarayla arandığında aynı tarih ve gerekçe görüntülendi.
7. SQL sorgusunda kararın gerçek katılım kaydına bağlı olduğu doğrulandı.

Tablolar: `ProgramParticipation`, `ProgramEnrollmentOverride`, `ProgramProgramAudit`. Karar kaydı, kazanan öğrenciye ve katılım dönemine FK ile bağlıdır. Aynı kazanan için mükerrer başlangıç engellenir.

[Arayüzden kayıt ve yeniden görüntüleme kanıtı](kanitlar/arayuzden-kayit-ve-goruntuleme.png)
[SQL karşılığı](kanitlar/arayuz-kaydinin-sql-karsiligi.txt)

İkinci örnek: Yetkili tek belgeyi gerekçeyle reddeder; öğrenci gerekçeyi görür ve yeniden yükler. Eski dosya ve karar korunur. Sistem PDF, JPG/JPEG, PNG ve DOCX uzantılarını ve dosya boyutunu kontrol eder; okunaklılık/uygunluk kararını insan verir.

[Belge reddi ve yeniden yükleme ekranı](kanitlar/belge-reddi-ve-yeniden-yukleme.png)

## 6. Veritabanını anlatma notları

- **PK:** Bir satırı benzersiz tanımlar.
- **FK:** Alt tablodaki alanı üst tablonun anahtarına bağlar; geçersiz referansları engeller.
- **UK:** Benzersiz alan veya alan grubudur. Aynı UK numarasına sahip alanlar birlikte değerlendirilir.
- **1–N:** Bir öğrenci birden çok katılım dönemine; bir katılım birden çok aylık plana; bir plan birden çok plan gününe sahip olabilir.
- **1–0..1:** Bir plan günü için en fazla bir devam kaydı bulunur. Hesap bağlantısında benzersizlik kısıtları bir hesabın birden çok öğrenciye bağlanmasını engeller.
- **N–N:** Katılım dönemi ↔ personel ilişkisi danışman atama geçmişiyle; görev ↔ personel ilişkisi görev değerlendirmeleriyle ara tablo üzerinden kurulur.
- **Kesikli çizgi:** Uygulamanın eşleştirdiği, fakat SQL FK kısıtı bulunmayan bağlantıdır. Belge ret kararının bazı kimlik alanları ve genel denetim kaydı bu ayrımla gösterilir.

[Draw.io şeması](../veritabani/Iskur_ERD_PK_FK_TR.drawio)
[Şema görseli](../veritabani/Veritabani_Semasi.png)
[İlişki kılavuzu](../veritabani/Semayi_Okuma_Kilavuzu_TR.md)

## 7. Fakülteye asılan sabit QR ile devam iş akışı

1. Her fakülte için kalıcı, fakülteye özgü bir QR oluşturulur ve fakülteye asılır.
2. Yetkili giriş ve çıkış için ortak okutma saatlerini belirler; gerektiğinde belirli bir gün için farklı ayar yapar.
3. Öğrenci kendi hesabıyla siteye giriş yapar ve “QR okut” ekranından afişteki kodu okutur.
4. Sunucu fakülte eşleşmesini, aktif katılımı, onaylı plan gününü, izin durumunu, konumu ve okutma zamanını denetler. Öğrenci kimliği istemciden alınmaz.
5. Aynı sabit QR girişte ve çıkışta kullanılır. Sunucu geçerli zaman aralığına göre işlemi belirler; mükerrer kayıt engellenir.
6. İki okutma tamamlandığında gün “var” olur. Çıkış eksikse gün tamamlanmış sayılmaz. Yetkilinin gerekçeli var/yok düzeltmesi ayrıca denetlenir.

QR afişi sürekli kullanılabilir; günlük yetki, saat, konum ve plan kontrolleri sunucuda yapılır. Dinamik QR üretimi kullanılmaz. Bu sabit QR tercihi projenin kararlaştırılmış kapsamıdır.

## 8. Henüz tamamlanmamış veya ayrıca doğrulanması gerekenler

| Konu | Açık durum |
|---|---|
| Tam kurtarma provası | SQL ve belge dosyalarıyla ayrı ortamda uçtan uca geri yükleme henüz doğrulanmadı |
| Düzenli yedekleme işletimi | Plan ve önceki yedek kanıtları var; zamanlanmış işletim ve başarısızlık takibi bu incelemede doğrulanmadı |
| Gerçek telefonla saha kabulü | Kamera, HTTPS, tarayıcı izinleri ve kampüs sınırları farklı cihazlarla sahada ayrıca denenmeli |
| Yerleşke verilerinin onayı | Tanımlı sınırlar ve dış yerleşke eşleştirmeleri sorumlu birimle doğrulanmalı |
| Üretim yayını | Kalıcı HTTPS adresi, ortam ayarları ve operasyonel izleme tamamlanmış üretim kabulü olarak sunulamaz |
| Tüm manuel testlerin uygulanması | Excel'de 624 senaryo ve 5056 adım bulunur; tümü çalıştırılmış değildir |
| Nihai kurumsal rapor biçimi | Mevcut rapor/CSV var; istenen son puantaj şablonu ayrıca doğrulanmalı |
| Yeni yüklemelerin güvenliği | İçerik uygunluğu insan incelemesindedir; üretim için zararlı dosya taraması ayrı geliştirme konusu olabilir |

## 9. Final dönemine yönelik geliştirme planı

| Aşama | Yapılacak iş | Kabul ölçütü |
|---|---|---|
| 1 — Kapsamı netleştirme | Sabit QR iş akışını belgeleyip yetki matrisi, izin kuralları ve rapor şablonunu kesinleştirme | Öğretim elemanının beklentileriyle eşleşen yazılı kapsam |
| 2 — QR saha doğrulaması | Seçilen QR yöntemini HTTPS ve gerçek telefonlarda sınama | Geçerli okutma başarılı; yanlış hesap/konum/saat ve tekrar kayıt reddedilir |
| 3 — Rapor ve iş akışı kabulü | Aylık son döküm, izin bakiyesi, görev değerlendirme ve dönem kapatmayı birlikte kontrol etme | Ekran, veritabanı ve dışa aktarma değerleri tutarlı |
| 4 — Güvenlik ve kurtarma | Rol sınırları, dosya erişimi, oturumlar, yedekleme ve ayrı ortamda geri yükleme | Yetkisiz erişim engellenir; SQL ve dosyalarla kurtarma başarıyla gösterilir |
| 5 — Kullanıcı kabulü ve teslim | Ayrıntılı testlerden kritik senaryoları uygulama; hataları kapatma; kullanım ve kurulum belgelerini güncelleme | Kritik açık hata kalmaz; kurulum ve gösterim adımları tekrarlanabilir |

## 10. Teslim dosyaları ve doğrulama sınırı

- Bu rapor ve `kanitlar/` klasörü.
- `docs/veritabani/`: düzenlenebilir şema, PNG ve Türkçe ilişki kılavuzu.
- [Örnek test hesapları](Test_Verileri.md).
- [Yedekleme ve kurtarma tasarımı](../yedekleme.md).
- [Ayrıntılı Excel test planı](../testler/Iskur_Tum_Moduller_Detayli_Test_Caseleri.xlsx).
- [176 kontrolün güncel sonucu](kanitlar/176-kontrol-sonucu.txt).
- [Önceki 26 SQL bütünleşme kontrolü](kanitlar/26-sql-kontrol-sonucu.txt).

Bu rapor test kanıtı, kodda bulunan işlev ve ileride yapılacak iş ayrımını korur. Eski YAPILACAKLAR.md belgesindeki PostgreSQL/JSON varsayımları güncel etkin SQL Server mimarisini tanımlamadığından bu rapora dayanak yapılmamıştır. İnceleme bir üretim güvenlik sertifikasyonu veya tüm manuel senaryoların tamamlandığına ilişkin beyan değildir.
