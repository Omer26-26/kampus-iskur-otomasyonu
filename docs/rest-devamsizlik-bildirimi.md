# Devamsızlık bildirimi REST kaynağı

`POST /api/v1/katilimlar/{id}/devamsizlik-bildirimleri` yalnız Teknoloji Fakültesi programındaki öğrenciye belirtilen tarihte atanmış **Sorumlu Personel** tarafından kullanılır. Oturum ve `RequestVerificationToken` gerekir.

```json
{"planGunuKimligi":"00000000-0000-0000-0000-000000000000","not":"Planlı çalışma gününde öğrenci gelmedi."}
```

Plan gününün bu katılıma ait, bugünün veya geçmişin **onaylı** çalışma günü olması ve o gün için kişisel onaylı izin bulunmaması gerekir. Başarılı çağrı `201 Created` ile bildirim ve denetim kaydını birlikte yazar; `Location`, tarihli yetki kapsamıyla okunabilen `GET /api/v1/katilimlar/{id}/devamsizlik-bildirimleri/{noticeId}` kaynağına gider. Birim Sorumlusu ve Sekreter, kendilerine tarihli kapsamda kalan kaydı bu yoldan okuyabilir. Bildirim nihai devam/ödeme kararı değildir.

Geçersiz not veya gelecek tarih `400`, yetki dışı katılım `403`, bilinmeyen plan günü `404`, onaysız veya izinli çalışma günü `409` döndürür. Mevcut MVC kuralındaki gibi aynı güne birden fazla bildirim eklenebilir; bunlar ayrı olay ve denetim kayıtlarıdır. Önceden oluşturulmuş bildirim, plan daha sonra değişse bile kendi tarihli kaydı olarak kalır; geçmiş plan günü kimliği yeni tabloda ayrıca saklanmadığından GET sırasında etkin onaylı plan bulunmazsa `planGunuKimligi` boş dönebilir.
