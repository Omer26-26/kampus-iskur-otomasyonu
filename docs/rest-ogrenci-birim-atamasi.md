# Öğrencinin fiilî birim ataması

`POST /api/v1/katilimlar/{katilimKimligi}/birim-atamalari`, mevcut oturum ve `RequestVerificationToken` başlığıyla çalışır.

```json
{
  "birimKimligi": "00000000-0000-0000-0000-000000000000",
  "donem": "2026-2027",
  "baslangic": "2026-11-24"
}
```

Başarılı istek `201` ve oluşturulan atama kimliği, katılım, birim, dönem, başlangıç ve atayan kimliğini döndürür. Bu aşamada tekil atama okuma ucu bulunmadığı için `Location` başlığı üretilmez; tarihli birim ağacı ve katılım bilgileri mevcut okuma uçlarından alınır.

Sekreter yalnız üst birime veya fakülte dışı alt birime; ilgili üst birimin mevcut birim sorumlusu yalnız aynı üst birimin fakülte içi alt birimine atama yapabilir. Öğrenci ve sorumlu personel bu işlemi yapamaz. Tarih bugün veya sonrası ve seçilen program dönemi içinde olmalıdır. Etkin katılım, tarihli kaynak/hedef yetkisi, aynı/sonraki gün ataması ve hem hedef hem üst birim kapasitesi tekli, toplu ve önizleme işlemlerinde aynı doğrulayıcıyla hesaplanır.

Yeni fiilî atama, önceki fiilî birim aralığını bir gün önce kapatır; birim değişiminde önceki bireysel sorumlu personel atamasını da kapatır. Gelecek tarihli atama katılımın bugünkü birimini değiştirmez. Başarılı işlem denetim izi oluşturur. `400` geçersiz tarih/dönem, `401` oturumsuz istek, `403` rol veya tarihli yetki ihlali, `404` bulunmayan veya fakülte dışı kayıt, `409` kapasite veya atama çakışması anlamına gelir.

Odak test: `dotnet run --project Verification/Verification.csproj -c Release -- --student-unit-assignment-api-tests`. Mevcut MVC/toplu atama testleri de `UnitHierarchyTests` altında genel doğrulama içinde yürür.
