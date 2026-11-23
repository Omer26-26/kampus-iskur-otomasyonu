# Öğrenci okuma uçları

`GET /api/v1/ogrenciler` ve `GET /api/v1/ogrenciler/{ogrenciKimligi}` Teknoloji Fakültesi programındaki öğrenci katılımlarını okur. Mevcut oturum gerekir. T.C. kimlik numarası, IBAN, e-posta ve telefon yanıt alanı değildir. Mevcut `/api/v1/students` yolları değişmedi.

## Ay kesiti ve filtreler

Liste `yil`, `ay`, `bolumKimligi`, `birimKimligi`, `durum` ve `sayfa` parametrelerini kabul eder. Detay yolunda `yil` ve `ay` isteğe bağlıdır. Yıl ve ay birlikte verilir; verilmezse içinde bulunulan ay kullanılır. **Görünüm tarihi** içinde bulunulan ay için bugündür, başka bir ay için o ayın son günüdür. Katılımın ayın en az bir günüyle kesişmesi gerekir. Bir öğrencinin seçilen ayda birden çok katılımı varsa yetki kapsamındaki başlangıcı en yeni katılım gösterilir.

`durum` değerleri şöyledir:

| Değer | Görünüm tarihinde anlamı |
| --- | --- |
| `aktif` | Profil etkin; katılım başlamış ve sona ermemiş. |
| `gelecek` | Profil etkin; katılım bu ay içinde görünüm tarihinden sonra başlayacak. |
| `pasif` | Profil pasif veya katılım görünüm tarihinden önce bitmiş. |
| `tum` | Üç durumun tamamı; varsayılan. |

`birimKimligi` seçilen tarihteki **tam fiilî birim kimliğine** eşleşir; üst birimin tüm alt birimlerini kapsamaz. Önce tarihli fiilî atama, yoksa ilk atama kullanılır. Eski `Participation.UnitId` alanı yalnız bugünkü kesitte, tarihli atama yoksa yedektir. Geçmiş ayda bugünkü birim geriye taşınmaz. `bolumKimligi` Teknoloji Fakültesi bölüm kimliğine tam eşleşir.

## Yetki ve sayfalama

Sekreter Teknoloji Fakültesi kayıtlarını görebilir. Birim sorumlusu ve sorumlu personel ancak görünüm tarihinde **hem katılım sürüyorsa hem tarihli yetkisi varsa** kaydı görebilir. Öğrenci yalnız kendi kaydına erişir. Kapsam dışı detay `404`, oturumsuz istek `401`, geçersiz filtre `400` döndürür.

Liste ad, öğrenci numarası ve kimliğe göre kararlı sıralanır. `sayfa` 1–1000 arasındadır; her sayfada en çok 50 öğrenci vardır. `toplamKayit` tüm yetki ve filtreler uygulandıktan sonra hesaplanır. Yanıt `yil`, `ay`, `gorunumTarihi`, `durum`, `sayfa`, `sayfaBoyutu`, `toplamKayit` ve `ogrenciler` alanlarını içerir. Öğrenci satırı yalnız kimlik, numara, ad, bölüm, katılım tarihleri, birim ve durum alanlarını içerir.

Odak HTTP kontrolü: `dotnet run --project Verification/Verification.csproj -c Release -- --students-api-tests`.
