# Görev REST sözleşmesi

Görev uçları `/api/v1` altında çalışır. Kimlik doğrulaması mevcut oturumla yapılır. POST ve PATCH isteklerinde ASP.NET antiforgery tokenı `RequestVerificationToken` başlığında gönderilir. Tüm yanıtlar yalnız Teknoloji Fakültesi programının tarihli yetki kapsamına göre üretilir.

| Yöntem ve yol | Yetki | Gövde / sonuç |
| --- | --- | --- |
| `GET /katilimlar/{id}/gorevler` | Öğrenci kendi katılımı; sekreter/teknik yönetici kendi programı; birim sorumlusu ve sorumlu personel görev tarihindeki kapsamı | Görevlerin ve geçmiş değerlendirmelerin listesi. Personel yalnız yetkili olduğu tarihlerin görevlerini görür. |
| `POST /katilimlar/{id}/gorevler` | Sekreter, birim sorumlusu, sorumlu personel, teknik yönetici | `{ "aciklama": "...", "sonTarih": "2026-11-27" }`; yeni görev ve kimliği, `201`. Görev tarihi bugünden önce veya katılım dışında olamaz. |
| `PATCH /gorevler/{id}` | Açıklama/tarih için atama yetkisi; durum/not için görev tarihindeki birim sorumlusu veya sorumlu personel | Açıklama/tarih: `{ "aciklama": "...", "sonTarih": "2026-11-28", "gerekce": "..." }`. Durum/not: `{ "tamamlandi": true, "not": "..." }`; yalnız not da eklenebilir. `200`. Bu iki değişiklik türü aynı istekte birleştirilemez. Değerlendirilmiş görevin açıklaması/tarihi değiştirilemez. |
| `POST /gorevler/{id}/degerlendirmeler` | Görev tarihinde yetkili birim sorumlusu veya sorumlu personel | `{ "not": "...", "tamamlandi": true }`; yeni değerlendirme `201`. `tamamlandi` verilmezse mevcut durum korunur. Önceki değerlendirmeler saklanır. |

Öğrenci görevleri okuyabilir; görev atayamaz, düzenleyemez veya değerlendiremez. `PATCH` ile tamamlanma değişirse aynı değerlendirme olay servisi yeni tarihçeyi yazar; yalnız not eklenirse mevcut tamamlanma durumu ve zamanı korunur. `400` geçersiz alanı, `401` oturumsuz isteği, `403` rol veya öğrenci kapsamı ihlalini, `409` değerlendirilmiş ya da değişmeyen görevi belirtir. Her başarılı yazma işlemi aktör ve istek kimliğiyle denetim izine kaydedilir.

Görev tablosunda sürüm alanı olmadığı için bu uçlar ETag/If-Match güvencesi sunmaz. Yazma işlemleri serializable transaction içinde yürür ve veritabanı çakışması `409` döner; istemci güncel listeyi okuyup işlemini yeniden değerlendirmelidir.
