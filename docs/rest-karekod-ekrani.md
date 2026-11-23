# Güncel QR ekran kodu

`GET /api/v1/karekod-ekranlari/{id}/guncel-kod`, açık bir `QrWindow` için personel ekranına güncel QR kodunu verir. Yanıt `token`, `url`, `svg` ve Unix saniyesi cinsinden `expires` alanlarını içerir. Aynı hizmet mevcut `/Program/Token?id=...` ekranını da besler; tarayıcıdaki QR bileşeninin veri biçimi korunur.

Yalnız Teknoloji Fakültesi sekreteri, ilgili birimdeki etkin öğrenciyi tarihli yetki kapsamında görebilen Birim Sorumlusu veya Sorumlu Personel kodu alabilir. Öğrenci ve oturumsuz istekler sırasıyla `403` ve `401` alır. Pasif birim, imzalı devam birimi, başka fakülte birimi ve yetki dışı pencere `403` döndürür; mevcut olmayan pencere de varlığını açığa çıkarmamak için aynı sonucu verir.

Kod `ProgramRules` ile 20 saniyelik aralıkta üretilir. Açık aralık başlangıcı dahildir, bitişi hariçtir. Pencere kapalıysa `400` ve `QR zaman aralığı kapalı.` yanıtı döner. `expires`, sonraki 20 saniyelik sınır ile pencere bitişinden erken olanıdır. Eski belirteç süre sınırında geçersizleşir. Yanıt `Cache-Control: no-store, private` ve `Referrer-Policy: no-referrer` taşır; gizli QR imza anahtarı yanıtlanmaz. Bu okuma işlemi devam veya puantaj kaydı yazmaz.

Yerel HTTP doğrulaması: `dotnet run --project Verification/Verification.csproj -c Release -- --qr-display-api-tests`.
