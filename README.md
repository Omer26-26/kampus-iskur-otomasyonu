# Kampüs İŞKUR Otomasyonu

Selçuk Üniversitesi Kampüs İŞKUR öğrencilerinin devam/devamsızlık, günlük çalışma, belge ve onay süreçlerini takip etmek için hazırlanan ASP.NET Core MVC prototipi.

## İlk fazda tamamlananlar

- Öğrenci genel bakış ve devam takvimi
- Günlük çalışma kaydı formu
- Belge yükleme ve durum ekranı
- Öğrenci profil ekranı
- İŞKUR sorumlusu yönetim paneli
- Günlük operasyon merkezi ve anlık katılım dağılımı
- Öncelikli işlem/risk kuyruğu ve canlı hareket akışı
- Altı haftalık performans grafiği ve birim karşılaştırması
- Öğrenci listesi ve öğrenci detay sayfası
- Çalışma kaydı/belge onay ekranı
- Rapor ve birim performans ekranı
- Öğrenci görev merkezi, haftalık çalışma planı ve sonraki vardiya kartı
- Yaklaşan teslim tarihleri ve belge tamamlama göstergesi
- Responsive mobil menü
- Duyuru modalı, toast bildirimi ve klavye arama kısayolu
- 403/404 durum ekranları
- Öğrenci başvurusu: koşullu belge listesi, PDF/JPG/PNG yükleme, tamamlanma göstergesi ve durum takibi
- Yönetici başvuru listesi, yetkili belge indirme, ön inceleme onayı veya gerekçeli düzeltme/ret
- Öğrenci ödeme tahmini: ay içindeki planlı günler, günlük İŞKUR tutarı, saatlik net asgari ücret karşılaştırması ve duyurulan ödeme tarihi alanı

Proje hâlâ örnek verilerle çalışan bir prototiptir. Ana sayfa, üniversite sitesinden Kampüs İŞKUR portalına geçişi canlandırır; gerçek Selçuk Üniversitesi sitesinde bir bağlantı yayımlanmış değildir. Geliştirme ortamında örnek öğrenci/yönetici hesaplarıyla çerez tabanlı rol ayrımı çalışır. Gerçek okul hesabı, SSO ve SÜMOB henüz bağlı değildir. SQL Server için ilişkisel veri modeli ve ilk migration hazırlanmıştır; mevcut ekranlar henüz bu veritabanını kullanmaz.

## Dokümana göre geliştirme

- [Geliştirme planı](docs/gelistirme-plani.md)
- [Dört rol için yetki matrisi](docs/yetki-matrisi.md)
- İlk migration: `Data/Migrations/*_InitialCore.cs`. Öğrenci, bölüm, çalışma birimi, katılım dönemi, tarihli danışman ataması, aylık plan, planlanan gün, sürümlü ayar ve denetim kaydı tablolarını oluşturur.
- Varsayılan bağlantı `appsettings.json` içinde SQL Server LocalDB içindir. Bu makinede LocalDB yoksa uygulamanın mevcut demo ekranları açılır fakat migration uygulanamaz; gerçek veritabanı bağlantısı ayrı yapılandırılmalıdır.
- Bağlantı hazır olduğunda `dotnet ef database update --context IskurDbContext` ile şema kurulabilir. Gerçek T.C. kimlik numarası/IBAN verisi, şifreleme ve saklama politikası tamamlanmadan girilmemelidir.

## Yeni portal akışı

- Ana sayfadan öğrenci veya yönetici girişi
- Öğrenci için SÜMOB benzeri örnek ders programı ve haftalık ders/çalışma takvimi
- Vardiya ekleme ve kaldırma; ders çakışması, günlük 7,5 saat ve haftalık 3 gün / 22,5 saat denetimi
- Kaynak bağlantılarıyla program kuralları
- Geliştirme ortamı için örnek hesaplar: `elif.yilmaz@ogr.selcuk.edu.tr` / `Deneme2026!` ve `yonetici@selcuk.edu.tr` / `Deneme2026!`

Gerçek okul şifreleri bu demoya girilmemelidir. Demo vardiyaları yalnızca uygulama çalıştığı sürece bellekte tutulur. İŞKUR Gençlik Programı sınırları için [İŞKUR](https://engelsiz.iskur.gov.tr/faaliyetlerimiz/iskur-genclik-programi/) ve [Selçuk Üniversitesi](https://selcuk.edu.tr/birim/icerik/3762/iskur-genclik-programi-basvurulari-basladi-52622?culture=en-US&ui-culture=en-US) açıklamaları esas alınmıştır.

`Ödemelerim` ekranı bordro değildir: planlanan gün × İŞKUR'un yayımladığı günlük 1.375 TL ile tahmini program tutarını hesaplar. Ayrıca karşılaştırma için [2026 net asgari ücretini](https://www.csgb.gov.tr/poco-pages/asgari-ucret/) (28.075,50 TL/ay) 225 saate bölüp planlanan saatlerle çarpar; bu ikinci tutar İŞKUR ödeme formülü değildir. Her iki oran `appsettings.json` içindeki `Payments` bölümünden güncellenebilir. Kesin ödeme günü yayımlanmadığı için tarih boş gösterilir; resmî duyuru gelirse ilgili ay için `Payments:AnnouncedPaymentDates` altında `"2026-10": "YYYY-MM-DD"` biçiminde girilebilir. Fiilî katılım, onaylı puantaj, gerçek ödeme ve banka entegrasyonu henüz yoktur.

Başvuru ekranı da yalnızca demodur; resmî başvuru veya kabul işlemi yapmaz. Belge kontrol listesi geçmiş Selçuk Üniversitesi duyurularından örneklenmiştir ve her dönem değişebilir. Gerçek kişisel belgeler yüklenmemelidir. Demo dosyaları `App_Data/DemoApplications` altında, web kökünün dışında tutulur; bu klasör `.gitignore` kapsamındadır. Yükleme 5 MB ile ve PDF/PNG/JPG imza kontrolüyle sınırlıdır. Gerçek kullanım öncesinde kurum SSO'su, veritabanı, virüs taraması, erişim/audit kayıtları, KVKK saklama-imha politikası ve güncel belge kuralları gereklidir. Palet resmî site renklerinden esinlenir; resmî kurumsal kimlik veya logo kopyalanmaz.

## Çalıştırma

```powershell
dotnet restore
dotnet run
```

Uygulamanın verdiği yerel adresi tarayıcıda açın. Ana sayfadaki **Kampüs İŞKUR portalına git** bağlantısından giriş ekranına geçin. İki rol, farklı demo hesaplarıyla açılır.

## Teknolojiler

- .NET 9 / ASP.NET Core MVC
- Razor Views
- Bootstrap 5
- Özel responsive CSS ve JavaScript
