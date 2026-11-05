# Dinamik QR ile giriş–çıkış ve yerleşke doğrulaması

## Güncel işlem

Fakülte yetkilisi veya sistem yöneticisi giriş/çıkış saatlerini ve okutma aralığını kaydeder; Devam takibinde **Bugünün QR ekranını aç** düğmesine basar. Ekranda giriş ve çıkış için ayrı kodlar bulunur. Yalnız ilgili saat aralığında görünen imzalı kod 30 saniyede bir yenilenir. Süresi dolan kod sunucuda reddedilir. Geçmiş günler için yeni QR açılamaz.

Öğrenci kendi hesabıyla Devam takibine girer ve ekrandaki kodu telefon kamerasıyla okutur. Telefonun normal QR okuyucusu bağlantıyı açtıysa aynı sayfada **Okunan kodu doğrula** düğmesine basar. Sunucu öğrenci kimliğini oturumdan alır; kodun imzasını ve süresini, aktif katılımı, onaylı plan gününü, izin durumunu, giriş/çıkış sırasını, yetki kapsamını ve tanımlı yerleşke konumunu denetler. Kamera görüntüsü ve koordinatlar saklanmaz; konum denetiminin sonucu denetim kaydına yazılır. İlk okutma günü tamamlamaz. Geçerli çıkıştan sonra gün planlanan saatleriyle tamamlanır.

Kod veya konum geçersizse, aralık kapalıysa, aynı işlem yinelenirse ya da öğrenci yanlış fakülte kapsamındaysa devam oluşmaz ve ret kaydedilir. Yetkili gerekçeli var/yok düzeltmesi yapabilir. Eski sabit afişten gelen yoklama isteği HTTP 410 ile reddedilir; afişin SVG dışa aktarımı kapalıdır. Önceden alınmış devam kayıtları korunur.

## Yerleşke ve saha doğrulaması

Yalnız tanımlı 24 fakülte kullanılır. Ana kampüs fakülteleri ve dış fakülteler kendi tanımlı yerleşke alanlarında işlem yapar. Kamera ve konum için telefonda HTTPS gerekir. Gerçek telefon, tarayıcı izinleri ve fiziksel yerleşke sınırlarıyla saha kabulü henüz yapılmadı; bu adım final doğrulamasında tamamlanmalıdır.
