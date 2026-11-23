# İzin kotası yazma sözleşmesi

`PATCH /api/v1/katilimlar/{id}/izin-kotasi` yalnız Teknoloji Fakültesi fakülte sekreterinin oturumu ve CSRF belirteciyle çalışır. İstek JSON gövdesi `{"toplamGun":12,"gerekce":"Öğrenci için gerekçeli kota düzeltmesi"}` biçimindedir. Toplam hak 0–140 arasında tam gün, gerekçe 10–500 karakter olmalıdır.

Başarılı işlem `200 OK` ile katılım kimliğini, önceki ve yeni toplam günü, kullanılan veya bekleyen günleri ve kalan günü döndürür. Kapsam dışı katılım ve yetkisiz rol `403`, eksik veya geçersiz alanlar `400`, mevcut kullanılan ya da bekleyen izinlerin altına kota düşürme isteği `409` döndürür. Oturum yoksa `401`, CSRF belirteci yoksa `400` döner. MVC formu aynı kural ve işlem hizmetini kullanır.

İşlem seri yalıtımlı veritabanı transaction'ında kotayı ve gerekçeli denetim kaydını birlikte yazar. Katılım kaydında sürüm veya rowversion alanı bulunmadığı için ETag üretilmez ve `If-Match` desteklenmez; gönderilirse `400` döner. Bu uç nokta iyimser eşzamanlılık garantisi vermez. Aynı kotanın eşzamanlı düzeltmelerinde son tamamlanan işlem geçerli olabilir; işlem geçmişi denetim kayıtlarında korunur.
