# Önyüz yenilemesi — 21 Ekim 2026

Selçuk Üniversitesi logo dosyaları ve mevcut lacivert/sarı renk değişkenleri korundu. Program ekranına rol kapsamındaki bağlantıları sunan yan menü, sade oturum başlığı ve daha küçük kurumsal alt bilgi eklendi. Mobilde menü yatay kaydırılarak kullanılabilir; kayıt/belge bağlantıları erişilebilir kalır.

Öğrenci özeti artık öğrenci sayısı yerine planlanan saat, doğrulanan saat, güncel dönem izin bakiyesi ve bekleyen görevleri gösterir. Yönetici özeti gerçek kapsamındaki öğrenci/onay sayılarını korur.

Öğrenci kartları Genel bilgiler, Çalışma planı, İzinler, Devam ve Görevler sekmelerine ayrıldı. Sekmeler klavye okları/Home/End ile kullanılabilir. URL bölümünü koruyarak yeniden yüklemede ilgili işlem açılır. JavaScript kapalıysa içerik ve standart formlar erişilebilir kalır. Boş durumlar ve eksik profil alanları açık metinlerle gösterilir.

Filtre/rapor/kurallar araçları kompakt bir satıra alındı. QR işlemi açılır alan olarak korundu. Çalışmayan sürüm seçicisi ve sunucuda uygulanmayan “Beni hatırla” seçenekleri giriş formundan çıkarıldı.

Kontroller: öğrenci sekmeleri ve yan menü bağlantıları, klavye geçişi, hatalı telefon gönderiminde sayfa içi hata mesajı, 390 px mobil genişlikte sayfa taşması ve belge menüsüne erişim tarayıcıda kontrol edildi. Geçersiz gönderim gerçek profil verisini değiştirmedi. Veri modeli veya iş kuralları değiştirilmedi.

Son derleme: 0 hata (önceden mevcut 12 Supabase nullable uyarısı). Beş sentetik rolle 35 HTTP kontrolü geçti. Kanıtlar: `frontend-refresh-build.txt`, `frontend-refresh-http.txt`, `frontend-refresh-desktop.png`, `frontend-refresh-mobile.png`.
