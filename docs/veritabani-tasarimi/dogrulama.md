# Veritabanı tasarımı doğrulaması — 21 Ekim 2026

| Kontrol | Gerçek sonuç |
|---|---|
| `Test-DatabaseDesign.ps1` | SQL Server üzerinde 32 kontrol başarılı |
| Boş veritabanında aynı kurulum | `IskurVerification_DatabaseDesign_Fresh_20261021` üzerinde 32 kontrol başarılı |
| Çekirdek test çalıştırıcısı | Güncel derlemeyle 72 kontrol başarılı |
| Gerçek yerel uygulamanın beş rolü | 40 giriş/ekran HTTP kontrolü başarılı |
| `dotnet build Verification/Verification.csproj --no-restore -p:UseAppHost=false -o Verification/DatabaseDesignBuild` | 0 hata, 0 uyarı |
| EF model / migration uyumu | LegacyDbContext için bekleyen model değişikliği yok |
| Seed güvenliği | Gerçek veritabanı adı verildiğinde SQL bağlantısından önce reddedildi |
| Gerçek yerel şema | 9 personel FK'si etkin ve trusted; arşiv genişlikleri 400/14/400 bayt olarak doğrulandı |
| SVG ve veri sözlüğü | İki ER görseli tarayıcıda yüklendi; aylık planın 9 alanı, PK ve FK'leri açılıp incelendi |
| Mobil HTML inceleme | 390 piksel viewport / 375 piksel sayfa genişliği; tablo kendi içinde kaydırılıyor |

Temiz kurulumda tarihsel ilk arşiv migration'ı oluşturulurken geniş indeks uyarıları görülebilir. Ardından gelen `LegacyIndexWidths` migration'ı bunları düzeltir; son kontrolde 900/1700 bayt sınırını aşan ilgili arşiv anahtarı kalmadığı ayrıca sınandı. Geçiş, fazla uzun değer varsa `THROW` ile durur; sessiz truncation yapılmaz. EF'nin ürettiği ilk taslak migration'daki birincil anahtar bağımlılığı sentetik testte yakalanıp açık DropPrimaryKey/AddPrimaryKey adımlarıyla düzeltildi.

Tarayıcı aracı SVG geçişleri sırasında kaynağı belirtilmeyen `animation` konulu üç otomasyon hatası kaydetti. Teslim HTML/SVG sayfaları JavaScript içermiyor; iki görselin yüklendiği, alan tablosunun açıldığı ve mobil ölçümler doğrulandı. Bu nedenle tarayıcı konsolu için “sıfır hata” iddiasında bulunulmadı.

Yerel veritabanındaki ek şema değişiklikleri öncesi alınan COPY_ONLY/CHECKSUM yedeği RESTORE VERIFYONLY ile doğrulandı. Gerçek kişilere örnek veri eklenmedi; hesaplar, katılım ve iş kayıtları silinmedi. Testte reddedilmesi beklenen yazma/silme denemeleri yalnız sentetik veritabanında ve rollback kapsamındadır. Şema örnekleri gerçek kullanıcı kabul planı değildir. Fiziksel QR/kamera testi ve canlıya dağıtım bu doğrulamanın kapsamı dışındadır.

Ham çıktılar bu klasördeki `*-sonucu.txt` dosyalarındadır. İki SVG XML olarak parse edildi; 22 tablonun tamamında PK bulunduğu ve 25 FK metadata kaydı olduğu da kontrol edildi. ER PNG görüntüsü `ekran-goruntuleri/er-temel.png` içindedir; orijinal vektör kaynakları SVG ve Mermaid dosyalarıdır.

