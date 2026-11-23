# QR okutma REST sözleşmesi

Teknoloji Fakültesi programında, fakülte içi QR yöntemli fiilî çalışma biriminde bulunan öğrenci kendi onaylı plan günü için bu kaynağı kullanır. Kod 20 saniyelik zaman diliminde geçerlidir; öğrenci, T.C. numarası ve konum bilgisi taşımaz.

`POST /api/v1/plan-gunleri/{id}/karekod-okutmalari` JSON gövdesi:

```json
{"karekodBelirteci":"yetkili-ekranindaki-guncel-belirtec"}
```

Yerel oturum ve `RequestVerificationToken` başlığı gerekir. `id` öğrencinin bugünkü onaylı plan günüdür. Sunucu kod süresini, giriş/çıkış penceresini, fiilî birimi, aktif katılımı, izni ve önceki okutmayı doğrular. Başarılı yanıt `201 Created` ve okunabilir kanıt kaynağının `Location` başlığını döndürür:

```json
{
  "devamOlayKimligi":"00000000-0000-0000-0000-000000000000",
  "planGunuKimligi":"00000000-0000-0000-0000-000000000000",
  "pencere":"GIRIS",
  "kayitZamani":"2026-11-23T08:45:00+03:00",
  "durum":"Open",
  "aciklama":"Giriş kanıtı kaydedildi. Çıkış QR'ını da okutunuz."
}
```

`GET /api/v1/plan-gunleri/{id}/karekod-okutmalari/{scanId}` aynı öğrenciye ait **güncel kanıt durumunu** döndürür. Giriş ve çıkış, aynı günlük devam kaydının iki aşamasıdır; bu nedenle `devamOlayKimligi` günlük kanıt kaydının kimliğidir ve çıkıştan sonra GET sonucu `CIKIS` durumunu gösterir. Bu kimlik ayrı bir ödeme/çalışılmış gün kararı değildir.

Bozuk veya süresi geçmiş kod `400`, izin veya tekrar okutma `409`, personel hesabıyla öğrencinin yerine işlem `403` üretir. Her okutma ve ret denetim izine yazılır. QR kanıtı kendi başına puantajda çalışılmış saat veya ödeme oluşturmaz; yetkili günlük sonucu ve gerçekleşen süreyi ayrıca kaydeder.
