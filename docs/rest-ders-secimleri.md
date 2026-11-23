# Ders şubesi okuma ve beyan sözleşmesi

Bu uçlar yalnız Teknoloji Fakültesi programı içindir. Ders kataloğu fakülte sekreteri tarafından yerel olarak oluşturulur; üniversite öğrenci bilgi sistemiyle otomatik eşleşme varsayılmaz.

## `GET /api/v1/ders-subeleri?donem=2026-2027%20G%C3%BCz`

- Öğrenci, aktif katılımının bölümü ve öğretim türüne uygun, etkin şubeleri ve haftalık gerçek ders saatlerini görür. Etkin katılım yoksa `404` döner.
- Fakülte sekreteri aynı dönemdeki tüm Teknoloji Fakültesi şubelerini, pasif olanlar dahil, okuyabilir.
- Dönem parametresi zorunludur. Oturum yoksa `401`, yetki yoksa `403` döner.

## `PUT /api/v1/katilimlar/{id}/ders-secimleri/{donem}`

İstek gövdesi:

```json
{ "subeKimlikleri": ["00000000-0000-0000-0000-000000000001"] }
```

- Yalnız öğrencinin **kendi aktif katılımı** için geçerlidir. Liste, belirtilen dönemin bütün aktif ders seçimini temsil eder. Boş liste, o dönemdeki bütün aktif beyanları geri çeker.
- Öğrenci yalnız kendi bölümüne ve öğrenci numarasındaki öğretim türüne uygun şubeleri seçebilir. Aynı dersin iki şubesi, çakışan ders saatleri ve onaylı çalışma saatiyle çakışma reddedilir.
- Değişiklik tek veritabanı işleminde yapılır. Geri çekilen beyan ve geçmiş ders olayları saklanır; yalnız bugünden sonraki bağlı ders olayları kaldırılır. İşlem audit kaydı üretir.
- Aynı liste tekrar gönderilirse `200` ve `degisti: false` döner; yeni beyan, takvim olayı veya audit üretilmez. Bir listedeki tek bir geçersiz şube bütün işlemi reddeder.
- JSON isteklerinde oturum çerezi ve `RequestVerificationToken` antiforgery başlığı gerekir. Başkasının katılımı `404`, başka rol `403`, geçersiz liste `400`, saat çakışması `409` döner.

Eski MVC ders ekleme ve geri çekme formları aynı seçim servisini kullanır; formların CSRF koruması sürer.
