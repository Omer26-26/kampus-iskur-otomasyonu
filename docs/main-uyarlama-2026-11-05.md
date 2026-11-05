# Main uyarlaması — 5 Kasım 2026

> Güncelleme: Kullanıcının sonradan paylaştığı gereksinim belgesine göre dinamik QR etkinleştirildi; sabit QR kapatıldı ve izin limitindeki otomatik ret yerine yetkili kararını destekleyen uyarılar uygulandı. Güncel durum: [gereksinim uyarlaması](gereksinim-uyarlamasi-2026-11-05.md). Aşağıdaki notlar önceki aşamanın kaydıdır.

İncelenen uzak dal: `origin/main`, `a7a941d1d3bd9729a2be997de63c80b46cefdfb4`.
Kaynak: https://github.com/Omer26-26/kampus-iskur-otomasyonu

Çalışma kökündeki ASP.NET MVC uygulamasına uyarlama yapıldı. `GitHub-Kopyasi` içindeki kullanıcı değişiklikleri korunuyor; dal birleştirilmedi ve uzak depoya gönderim yapılmadı.

## İzin işlemleri

`main/Services/LeaveService.cs` içindeki 10–500 karakter gerekçe doğrulaması, bekleyen normal izinlerin kullanılabilir haktan ayrılması ve onay anında bakiye kontrolü mevcut `ProgramLeave` modeline uyarlandı. Seri hale getirilebilir işlemler, rol/fakülte kapsamı, belge yükleme, devam çakışması ve tekrar karar engeli korundu.

Kaynak dal tek günlük/tam günlük demo modeli kullanıyor. Yereldeki tarih aralığı, yarım gün, sağlık raporu ve özel durum desteği korundu; demo veri modeli veya migrationları taşınmadı. İzin hakkı mevcut program parametresinden okunuyor. Bakiye mevcut izin kayıtlarından hesaplanıyor; ayrı hareket tablosu eklenmedi.

## Çalışma alanı

Genel bakışa işlem takibi ve son hareketler eklendi. Dört gösterge ortak bir şeritte; takip ve geçmiş hizalı 7/5 sütunlarda, çalışma alanları alt bağlantı gridinde sunuluyor. Lacivert/gold kurumsal renkler, ince sınırlar ve hafif gölgeler kullanıldı. Mobil kırılımlar, klavye odağı, azaltılmış hareket ve yazdırma stilleri korundu. İzin ekranında kullanılabilir/bekleyen/onaylanan günler ayrıştırıldı.

## Açık konu: dinamik QR

Güncel main ağacında Controllers, Services, Views ve Models altında QR uygulaması bulunamadı. Yerel dinamik QR uçları önceden HTTP 410 ile kapatılmış; sabit fakülte QR akışı etkin. Kaynak commit/dal netleşmeden eski dinamik uçlar yeniden açılmadı. Kullanıcıdan QR commit bağlantısı veya dal adı istendi.

## Doğrulama

Uygulama derlemesi başarılı. SQLite üzerinde 199 kontrol geçti (yeni gerekçe, bekleyen bakiye ve onay bakiyesi senaryoları dahil). Test çıktısı: `outputs/main-adaptation-tests.txt`.
Test projesine yanlışlıkla dahil olan `RenderGitHubSource` ve `AcceptanceWebRoot` kaynak kopyaları derleme kapsamından çıkarıldı.
Tarayıcı önizlemesi ve localhost HTTP bağlantısı zaman aşımına uğradı; görsel doğrulama tamamlanamadı. Canlı veritabanına migration uygulanmadı.
