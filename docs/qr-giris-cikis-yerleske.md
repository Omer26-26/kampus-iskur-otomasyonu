# QR giriş–çıkış ve yerleşke doğrulaması

## Güncel işlem: fakülteye asılan sabit QR

Öğrenci önce kendi hesabına giriş yapar, Devam takibinde **QR okut** düğmesine basar ve fakültesinin afişini okutur. Aynı QR her gün hem giriş hem çıkış için kullanılır. Sunucu Türkiye saatine göre işlemi seçer; hesap, aktif öğrenci, onaylı plan, izin, saat aralığı ve mevcut yerleşke sınırı kontrollerini uygular. İki okutma tamamlanınca gün var sayılır. Yetkili gerekçeli düzeltme yapabilir.

24 fakültenin her birinin kalıcı QR kimliği vardır. QR bir internet adresi içermez; sistem içindeki kamera okuyucusu içindir. Yetkili ekranında QR afişi, yazdırma veya SVG indirme bulunmaz. Eski afiş adresi yetkiliyi devam takibine yönlendirir; SVG adresi erişimi reddeder. Öğrencinin QR okut alanı korunur. Günlük QR başlatılması ve öğrenciye kod yapıştırılması kaldırılmıştır. Eski dinamik QR uçları HTTP 410 döndürür.

Giriş/çıkış saatleri ve gün bazında istisnalar ayarlardan yönetilir. İlk okutma denemesinde oluşturulan o günün aralıkları korunur. Kamera görüntüsü telefonda işlenir ve sunucuya gönderilmez. Telefonda kamera ve konum için HTTPS gerekir. Gerçek telefon ve fiziksel konumla uçtan uca kontrol henüz yapılmadı.

## Fakülte ve yerleşke kapsamı

Yalnız tanımlı 24 fakülte kullanılır. Ana kampüs fakülteleri kampüs sınırlarında, dış fakülteler kendi yerleşke alanlarında işlem yapar. Eski MYO ve yerleşke kimlikleri geçmiş kayıtları korumak için pasif arşivde tutulur. Konum ve sınırlar gerçek cihazlarla saha kabulünde ayrıca doğrulanmalıdır.

## Denetim ve düzeltme

Geçersiz QR, fakülte uyuşmazlığı, konum ve zaman reddi kaydedilir. Aynı plan gününde mükerrer giriş/çıkış önlenir. Dekan ve fakülte sekreteri kendi fakültesinde, sistem yöneticisi tüm fakültelerde gerekçeli var/yok düzeltmesi yapabilir. Yalnız giriş okutmak günün tamamlandığı anlamına gelmez.
