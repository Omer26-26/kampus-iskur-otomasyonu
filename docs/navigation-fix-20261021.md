# Program menüsü ve ortak gezinme düzeltmesi — 21 Ekim 2026

Sorun: Katılım kaydı olmayan hesaplarda program.js menü tıklamasını işlemiyor, hash bağlantısı görünür değişiklik oluşturmuyordu. Ortak layout yan menüyü yalnız Program controller ekranlarında kullanıyor; diğer rol ekranları farklı üst menü gösteriyordu. Hash geri/ileri gezinmesi paneli geri yüklemiyordu.

Uygulananlar:
- Tüm oturumlu rol ekranlarında aynı üst kimlik/çıkış alanı ve aynı ortak yan menü kullanılır. Yetkiye göre seçenekler korunur. Mobilde aynı menü iki kontrollü kaydırılabilir satıra dönüşür; yönetici menüsü uzun olduğunda kendi içinde dikey kayar.
- Plan, izin, devam ve görev bağlantıları gerçek ?view= adresleridir. Sunucu ilk yanıtta doğru başlığı, aktif menüyü ve paneli oluşturur. JS görünüm değişikliklerinde URL, başlık, panel ve filtre formunu birlikte günceller. Eski hash bağlantıları desteklenir; geri/ileri ve Ctrl-tıklama korunur.
- Boş katılımda seçilen işlem başlığı ve neden işlem yapılamadığı görünür. Başlangıç tarihi veya danışman ataması uydurulmadı.
- Menüden açılan işlem bölümü görünür alana alınır ve klavye odağı başlığa taşınır. Rapor bağlantısı kapalı detay panelini açar.
- Yeni ortak kabuk içinde eski sayfaların genişlik ve iç boşlukları korundu.

Doğrulama:
- dotnet build IskurOtomasyonu.csproj --no-restore -p:UseAppHost=false -o Verification/NavigationBuild: 0 hata, 0 uyarı.
- node Verification/program-navigation.test.cjs: 8 kontrol başarılı (boş/dolu katılım, URL, filtre, geri/ileri, Ctrl-tıklama, kart sekmesi, devam/QR ve eski hash).
- tools/Verify-RotatedAccounts.ps1: beş rolde toplam 40 HTTP kontrolü başarılı (giriş, doğrudan işlem bağlantıları, ortak kabuk).
- Gerçek tarayıcı: öğrenci boş katılımında plan/izin/görev, belge sayfasından plana dönüş, rapor açılması; yönetici dolu katılımında plan/izin/görev sekmeleri ve başvuru sayfasına dönüş. Geri/ileri doğrulandı. 390, 820 ve 1440 pikselde sayfa genelinde yatay taşma görülmedi. Son kontrol sekmesinde konsol hatası yok.
- Ekran görüntüleri docs/navigation-fix-screenshots/ altında.

Uygulama localhost:5188 üzerinde çalışıyor. Bu değişiklikte katılım/plan/izin/görev verisi değiştirilmedi. Fiziksel QR kabul testi önceki kapsamda ertelenmiş durumdadır.
