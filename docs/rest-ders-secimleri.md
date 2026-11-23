# Ders şubesi okuma ve beyan sözleşmesi

Bu uçlar yalnız Teknoloji Fakültesi programı içindir. Ders kataloğu fakülte sekreteri tarafından yerel olarak oluşturulur; üniversite öğrenci bilgi sistemiyle otomatik eşleşme varsayılmaz.

## `GET /api/v1/ders-subeleri?donem=2026-2027%20G%C3%BCz`

- Öğrenci, aktif katılımının bölümü ve öğretim türüne uygun, etkin şubeleri ve haftalık gerçek ders saatlerini görür. Etkin katılım yoksa `404` döner.
- Fakülte sekreteri aynı dönemdeki tüm Teknoloji Fakültesi şubelerini, pasif olanlar dahil, okuyabilir.
- Dönem parametresi zorunludur. Oturum yoksa `401`, yetki yoksa `403` döner.
- İsteğe bağlı `bolumKimligi` filtresi yalnız belirtilen etkin Teknoloji Fakültesi bölümünün şubelerini döndürür. Öğrenci başka bölümü sorgularsa veya bölüm bulunamazsa `404` döner.

## `POST /api/v1/ders-subeleri`

Fakülte sekreteri dersin şubesini ve bütün haftalık oturumlarını tek istekte kaydeder. İstek örneği:

```json
{
  "dersKimligi": "00000000-0000-0000-0000-000000000001",
  "donem": "2026-2027 Güz",
  "subeKodu": "A",
  "ogretimTuru": "01",
  "oturumlar": [
    { "haftaGunu": 1, "baslangicSaati": "09:00:00", "bitisSaati": "10:30:00", "yer": "A101" }
  ]
}
```

- `dersKimligi`, etkin yerel Teknoloji Fakültesi dersine ait olmalıdır. `donem`, dersin kayıtlı dönemiyle birebir eşleşmelidir. `ogretimTuru` yalnız `01` (normal) veya `11` (ikinci öğretim) olabilir. Şube kodu büyük harfe normalleştirilir.
- En az bir, en fazla 14 haftalık oturum gerekir. Hafta günü `1` Pazartesi ile `7` Pazar arasındadır. Saatler `07:00`–`23:59` içinde ve başlangıç bitişten önce olmalıdır. Aynı şubedeki aynı gün oturumları çakışamaz; bitiş ve sonraki başlangıç eşit olabilir. Yer alanı en çok 100 karakterdir.
- Şube, oturumlar ve aktörlü denetim kaydı tek veritabanı işleminde kaydedilir. Başarılı yanıt `201` ile `subeKimligi`, ders/dönem/şube bilgileri, oturumlar ve dönem şubesi listesine `Location` başlığı taşır. Tekrar eden şube veya çakışan oturum `409`, hatalı alan `400`, etkin veya kapsam içi olmayan ders `404`, oturumsuz istek `401`, sekreter dışı rol `403` alır. Yazma çağrısı oturum çerezi ve `RequestVerificationToken` antiforgery başlığı ister.
- MVC şube oluşturma formu aynı servis ve denetim kaydını kullanır. Form şubeyi önce boş açar, haftalık saatler mevcut ayrı MVC formunda eklenir; JSON POST bunları tek işlemde gönderir.

Kaynak gereksinim belgesi `akademikDonemKimligi` adında bir GUID öngörür. Mevcut veritabanında akademik dönemin ayrı kimlik kaydı yoktur; dersler `donem` metniyle tutulur. Bu uç mevcut veri modelinde `donem` kullanır ve GUID eşleştirmesi yapıyormuş gibi davranmaz. Ders ve şubeler yerel katalog kayıtlarıdır; SÜMOB entegrasyonu değildir.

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
