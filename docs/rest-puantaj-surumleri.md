# Puantaj sürümü REST sözleşmesi

`POST /api/v1/puantaj-surumleri`, Teknoloji Fakültesi fakülte sekreteri tarafından geçmiş bir ayın puantajını kilitli sürüm olarak oluşturur. Bu işlem, mevcut `ProgramAccountingController.Lock` ekranıyla aynı `ProgramAccountingService.LockAsync` işlemini kullanır. Her iki yolda da aylık kontroller, kaynak özeti, seri işlem, sürüm ve denetim kaydı aynıdır.

## İstek

Kimliği doğrulanmış sekreter oturumu ve `RequestVerificationToken` CSRF başlığı gerekir. JSON gövdesi:

```json
{"yil":2026,"ay":10,"gerekce":"Aylık kayıtlar ve hesap bilgileri denetlendi"}
```

Yıl 2000–2100, ay 1–12, gerekçe boşluklar çıkarıldıktan sonra 10–1000 karakter olmalıdır. Öğrenci ve diğer personel rolleri bu işlemi yapamaz. Oturum yoksa `401`, rol uygun değilse `403`, CSRF hatasında `400`, biçim ve alan hatasında `400` döner.

## Kapanış kuralları

Geçmemiş ay kapatılamaz. Ayda etkin katılımın onaylı planı, en az bir doğrulanmış çalışma veya eğitim tarihi, yetkili IBAN doğrulaması, çözümlenmiş devam kanıtı ve eksiksiz birim/sorumlu bilgisi gerekir. 140 günlük sınır, izin, eski veri ve çakışma kontrolleri de mevcut muhasebe servisinde uygulanır. Herhangi bir eksik varsa `409 application/problem+json` ve `kontroller` dizisi döner; hiçbir sürüm oluşturulmaz. Aynı kaynak kayıtları tekrar gönderilirse `409` döner. Eşzamanlı kilit yarışındaki veritabanı çakışması da `409` olur.

Başarılı işlem `201 Created` döner. `Location` başlığı `/api/v1/puantaj-surumleri/{id}` kaynağına yönelir. Yanıt; sürüm kimliği, yıl, ay, sürüm numarası, önceki sürüm kimliği, kilit zamanı, gerekçe, kaynak özeti ve satır sayısını içerir. Öğrenci kimliği, T.C. veya IBAN bu metaveri yanıtında bulunmaz.

`GET /api/v1/puantaj-surumleri/{id}` yalnız aynı yetkili sekretere ilgili kilitli sürüm metaverisini verir; bilinmeyen kimlik `404` döner. Mevcut `GET /api/v1/puantaj-surumleri?yil=2026&ay=10` sürüm listesi, yeni oluşturulan sürümleri de gösterir.

Kaynak kayıtları gerekçeli olarak değiştiğinde yeni kilit, önceki sürümü değiştirmeden bir sonraki sürüm numarası ve `PreviousVersionId` bağıyla saklanır. CSV/Excel çıktıları mevcut yetkili akışta seçilen kilitli sürümden üretilir. Bu uç nokta ödeme tutarı veya ödeme onayı üretmez.
