# Aylık çalışma planı taslağı REST sözleşmesi

Bu kaynak yalnız Teknoloji Fakültesi programındaki öğrencinin kendi **aktif katılımı** içindir. Taslak kaydetmek, gönderilmiş veya onaylı planı değiştirmez; izin ve devam günü üretmez. Fakülte sekreteri taslağı öğrencinin yerine yazamaz.

1. `GET /api/v1/katilimlar/{id}/planlar/{yil}/{ay}` mevcut taslağı, gönderilmiş plan sürümünü ve `ETag` başlığını döndürür. Taslak yoksa `ETag: "d0-p0"` örneğindeki gibi sıfır taslak sürümü verilir.
2. `PUT /api/v1/katilimlar/{id}/planlar/{yil}/{ay}` taslağı kaydeder. `If-Match` başlığı GET yanıtındaki `ETag` değeridir. Yeni taslak `201`, güncelleme ve aynı verinin tekrarı `200` döner. Aynı içerik taslak sürümünü artırmaz. Gövde örneği:

   ```json
   {
     "gunler": [{ "tarih": "2026-12-07", "dilim": "Tam", "baslangic": "09:00:00", "bitis": "17:00:00" }],
     "sinavlar": [],
     "dersSinavBeyani": true,
     "aciklama": "Derssiz çalışma günü"
   }
   ```

   Ders ve çalışma saatleri dakika düzeyinde tutulduğu için başlangıç/bitiş saatleri gereklidir. Kısmi taslak kaydedilebilir; **gönderimde** katılım tarihi, ders ve sınav çakışması, tatil, derssiz gün önceliği, haftalık 1–3 tarih ve 22,5 saat, 140 tarih, plan penceresi ve kanıtlı gün kuralları sunucuda birlikte doğrulanır.
3. `POST /api/v1/planlar/{taslakId}/gonderimler` taslağı açıkça gönderir. `If-Match` taslak sürümüdür. İlk gönderim veya düzenleme isteğine yanıt `Bekliyor` plan sürümü oluşturur; taslak kaldırılır. Onaylı plan varsa aynı işlem yalnız bekleyen **düzeltme talebi** üretir ve yürürlükteki onaylı planı korur.
   - `Location` başlığı okunabilir `GET /api/v1/planlar/{planId}` kaynağını gösterir. Taslak kaldırıldıktan sonra aylık GET de gönderilmiş planın kimliğini, durumunu ve günlerini döndürür.
4. `POST /api/v1/planlar/{planId}/duzeltme-talepleri` onaylı plan için açık düzeltme talebi alternatifidir; gövdede `{ "taslakKimligi": "..." }` ve taslağın `If-Match` başlığı gerekir. Plan kimliği taslağın planıyla uyuşmadan hiçbir işlem yapılmaz.
5. `POST /api/v1/planlar/{planId}/duzenleme-talepleri` yalnız fakülte sekreterinindir. `{ "not": "..." }` gerekçesi zorunludur; bekleyen ilk plan `Düzenleme İstendi` durumuna geçer, önceki günleri ve sürümü saklar, öğrenciye bildirim bırakır. Öğrenci yeni taslak gönderdiğinde aynı plan yeni sürümle tekrar `Bekliyor` olur.

Öğrenci, çalışma ayı Türkiye saatiyle başlayana kadar taslağını güncelleyebilir ve planını gönderebilir. Bu süre düzenleme ve düzeltme talepleri için de geçerlidir. Süre dolduğunda önceki planlar okunabilir ve bekleyen kararlar fakülte sekreterinin incelemesinde kalır.

Yazma uçları oturum çerezi ve `RequestVerificationToken` başlığı ister. Eksik `If-Match` `428`, sürüm uyuşmazlığı `412`, iş kuralı ihlali `400/409`, kapsam dışı katılım `404`, yetkisiz rol `403` döner. Hatalar `application/problem+json` biçimindedir. Yanıtlarda T.C. kimlik numarası veya IBAN bulunmaz.

Mevcut MVC plan formu kaydetme anında planı doğrudan gönderir; REST taslak akışıyla aynı gönderim ve doğrulama servisini kullanır. Onay ve düzeltme kararı mevcut sekreter ekranından devam eder.
