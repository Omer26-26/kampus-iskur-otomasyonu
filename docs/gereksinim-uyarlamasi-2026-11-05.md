# Paylaşılan gereksinime göre QR ve izin uyarlaması

Kaynak: Kullanıcının 5 Kasım 2026 tarihinde paylaştığı “Teknoloji Fakültesi İŞKUR Otomasyonu — Yazılım Geliştirme Gereksinimleri ve İşleyiş Dokümanı”. Bu belge, önceki main uyarlama notundaki QR bekleme durumunu ve katı bakiye engelini geçersiz kılar.

## Dinamik QR — bölüm 6

- Yetkili, Devam takibi ekranından bugünün giriş/çıkış saatlerini veya başka bir günün açık saat aralıklarını seçer.
- QR ekranı, mevcut HMAC imzalı 30 saniyelik zaman dilimleriyle yenilenir. Sunucu süreyi, rolü, fakülte kapsamını, onaylı planı, katılım dönemini, konumu, izin durumunu ve mükerrer giriş/çıkışı denetler.
- Öğrenci oturum açtıktan sonra telefon kamerasıyla bağlantıyı açabilir veya çalışma alanındaki QR okuyucuyu kullanabilir. Ekrandaki kısa ömürlü kod elle de girilebilir; aynı sunucu kontrollerinden geçer.
- Sabit afiş okutma HTTP 410 döndürür; kalıcı bir görselden yeni geçerli token üretilerek yoklama alınamaz.
- QR yanıtları önbelleğe alınmaz; token gezinme bağlantılarına taşınmaz ve öğrenci formuna aktarıldıktan sonra adres çubuğundan temizlenir.
- Önceki giriş/çıkış, konum doğrulaması, gerekçeli düzeltme ve denetim kayıtları korunur. Yeni veritabanı migrationı gerekmez.

## İzin — bölümler 2 ve 5

- Bölüm başkanı yalnız kendi bölümünün, danışman yalnız atanmış öğrencilerinin izin durumunu görüntüler. Karar yetkisi fakülte yönetimi/teknik yönetici kapsamıyla sınırlıdır.
- Parametrik toplam hak, onaylanan, bekleyen, kalan ve bekleyen talepler sonrası bakiye ayrı gösterilir. Sağlık raporu ve özel durum normal izin tüketiminden ayrı tutulur.
- Tarih aralığı, yarım gün karşılığı, belge, başvuru/karar tarihleri, karar sahibi ve gerekçe korunur.
- Limit aşımı ve aşım riski genel bakış ile izin ekranında uyarılır. Başvuru veya gerekçeli yetkili kararı otomatik reddedilmez; sistem kendiliğinden ilişik kesmez.

## Doğrulama ve sınırlar

`dotnet run --project Verification/Verification.csproj --no-restore` ile SQLite testleri; JavaScript için `node --check` kullanılır. Güncel sonuç `outputs/requirements-adaptation-tests.txt` dosyasındadır.

Gerçek telefonda kamera/konum ve QR'nin 30 saniyelik yenilenmesinin uçtan uca görsel kabulü ayrıca yapılmalıdır. Önceki tarayıcı önizleme bağlantısı zaman aşımına uğradığından görsel kabul tamamlanmış sayılmaz. Bu görev, belgenin QR ve izin akışlarını mevcut projeye uyarlar; diğer tüm modüllerin eksiksiz kabul edildiği anlamına gelmez.
