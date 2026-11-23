# Aylık icmal dışa aktarma

`GET /api/v1/raporlar/icmal` yalnız Teknoloji Fakültesi fakülte sekreteri oturumuna açıktır. Rapor yalnız **kilitlenmiş aylık kapanış sürümünden** okunur. Henüz kilitlenmemiş ay veya sürüm için `404` döner. Raporu indirmek kapanışı ya da puantajı değiştirmez.

| Parametre | Açıklama |
| --- | --- |
| `yil`, `ay` | Takvim yılı ve ayı; zorunlu. |
| `bicim` | `json` (varsayılan), `csv` veya `xlsx`. |
| `surumKimligi` | Belirli kilitli sürümün GUID değeri. Verilmezse en yüksek sürüm numaralı kilitli kayıt seçilir. |

## JSON ve dosya kapsamı

`bicim=json`, mevcut bölüm, birim ve öğrenci filtreleri ile `sayfa`/`sayfaBoyutu` sayfalamasını destekler. T.C. kimlik numarası ve IBAN alanları JSON yanıtında maskelidir.

`bicim=csv` ve `bicim=xlsx` **seçilen kilitli sürümün bütün öğrenci satırlarını** içerir. Bu dosyalar sekreterin muhasebe işi için tam T.C. kimlik numarası ve IBAN değerlerini taşır. Dosya isteğine `bolumKimligi`, `birimKimligi`, `ogrenciKimligi`, `sayfa` veya `sayfaBoyutu` parametresi yazılırsa, değerleri varsayılanlarla aynı olsa bile, `400` döner. Böylece filtreli JSON isteği sessizce tam dosya indirmesine dönüşmez. Bu dosyalar yalnız yetkili ortamda saklanmalıdır.

CSV, UTF-8 BOM ve noktalı virgül ayırıcı kullanır. İçerik çift tırnak ile kaçırılır; `=`, `+`, `-` veya `@` ile başlayan, başında boşluk olabilen hücrelerin önüne metin işareti eklenir. XLSX hücreleri formül değil, düz metin tipinde yazılır. Her iki dosyada aynı başlıklar ve aynı sürüm satırları bulunur. Dosya adı `iskur-icmal-YYYY-MM-vN.csv` veya `.xlsx` biçimindedir.

Başarılı dosya indirmesi; aktör, zaman, sürüm kimliği, yıl, ay, sürüm numarası, biçim, satır sayısı ve **tam kilitli ay** kapsamıyla denetim izine yazılır. Oturumsuz istek `401`, yetkisiz rol `403`, geçersiz dönem veya filtreli dosya isteği `400`, desteklenmeyen biçim `415` alır.
