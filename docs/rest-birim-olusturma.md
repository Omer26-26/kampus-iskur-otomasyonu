# Birim oluşturma REST uçları

Mevcut birim yönetimi ekranıyla aynı kayıt kurallarını kullanan iki kurum içi uç vardır. İstekler oturum çerezi ve `RequestVerificationToken` başlığıyla alınır. Başarılı yanıtta `201 Created` ve oluşturulan birimin okunabilir `/api/v1/birimler/{id}/agac` adresi `Location` başlığında döner. Yanıtlar önbelleğe alınmaz.

## Üst birim oluşturma

`POST /api/v1/birimler` yalnız Teknoloji Fakültesi fakülte sekreterine açıktır.

```json
{
  "ad": "Merkez Kütüphane",
  "birimKodu": "KUTUPHANE-1",
  "konumAciklamasi": "Merkez Kütüphane giriş katı",
  "konumTuru": "FAKULTE_ICI",
  "devamYontemi": "KAREKOD",
  "bolumKimligi": null,
  "sorumluPersonelKimligi": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
  "donem": "2026-2027",
  "baslangicTarihi": "2026-10-01",
  "bitisTarihi": null
}
```

`konumTuru` ve `devamYontemi` eşleşmek zorundadır: `FAKULTE_ICI` → `KAREKOD`, `FAKULTE_DISI` → `IMZA`. Seçilen sorumlu, sistemde kayıtlı ve etkin `UNIT_RESPONSIBLE` rolündeki Teknoloji Fakültesi personeli olmalıdır. Dönem `YYYY-YYYY` biçiminde ardışık akademik yıllardan oluşur; başlangıç ve isteğe bağlı bitiş tarihi o dönemin 1 Eylül–31 Ağustos aralığında kalır. İsteğe bağlı bölüm kimliği etkin bir Teknoloji Fakültesi akademik bölümüne ait olmalıdır. Bölüm seçildiğinde uygun öğrencilerin **ilk sorumluluk** bağı kurulur; mevcut fiilî çalışma yeri değiştirilmez. `201` yanıtı birim ve ilk personel ataması kimliklerini, bölüm kapsamında ilk sorumluluk bağı kurulan öğrenci sayısını içerir.

## Alt birim oluşturma

`POST /api/v1/birimler/{id}/alt-birimler` yalnız ilgili üst birimde belirtilen dönem için **bugün geçerli** tarihli ataması bulunan Birim Sorumlusuna açıktır.

```json
{
  "ad": "Kütüphane Arşiv",
  "birimKodu": "KUTUPHANE-ARSIV",
  "konumAciklamasi": "Arşiv odası",
  "konumTuru": "FAKULTE_ICI",
  "devamYontemi": "KAREKOD",
  "sorumluPersonelKimligi": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
  "donem": "2026-2027",
  "baslangicTarihi": "2026-11-23",
  "bitisTarihi": null
}
```

Üst birim etkin ve Teknoloji Fakültesine ait olmalıdır. Alt birimin konumu ve QR/imza devam yöntemi kendi çalışma yerine göre seçilir; üst biriminkinden farklı olabilir. Seçilen kişi sistemde kayıtlı, etkin, Teknoloji Fakültesine ait `RESPONSIBLE_STAFF` personeli olmalıdır. İlk atama bugünden önce başlayamaz; bitişi ve başlangıcı Birim Sorumlusunun üst birimdeki tarihli yetkisine sığmalıdır. `201` yanıtı alt birim kimliğiyle birlikte tarihli `sorumluAtamaKimligi` döndürür. Mevcut MVC alt birim formu ayrıca sorumlu seçmediğinden kendi eski akışında konum/yöntemi üst birimden devralır; personel daha sonra ayrı atama ekranında seçilir.

## Ortak kurallar

- Birim kodu büyük harfe dönüştürülür ve 2–50 karakterlik harf, rakam veya tireden oluşur. Ad 2–200, API üst ve alt birim konum açıklaması 3–300 karakterdir.
- Birim kodu sistem genelinde, birim adı fakülte içinde benzersizdir. Eşzamanlı çakışma dâhil mükerrer oluşturma `409 Conflict` döndürür.
- Geçersiz veri `400`, oturumsuz istek `401`, rol/kapsam ihlali `403`, bulunmayan veya pasif üst birim `404` döndürür. CSRF belirteci eksik veya yanlışsa işlem yazılmadan reddedilir.
- Üst birim, tarihli ilk sorumlu bağı, isteğe bağlı öğrenci ilk sorumluluk bağları ve işlem denetimi tek veritabanı işleminde kaydedilir. API alt birim, ilk sorumlu personel bağı ve işlem denetimi de tek işlemde kaydedilir.
- Personel dizini veya kurumsal kimlik API'si bu uçların parçası değildir. `sorumluPersonelKimligi` mevcut yerel personel kaydının kimliğidir; dış dizin `sorguReferansi` alanı henüz desteklenmez.

Yerel doğrulama: `dotnet run --project Verification/Verification.csproj -c Release -- --unit-create-api-tests`.
