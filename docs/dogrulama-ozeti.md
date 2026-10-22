# Doğrulama sonuçları

20 Ekim 2026 tarihindeki son kontroller:

| Kontrol | Sonuç | Kanıt |
|---|---|---|
| Uygulama ve doğrulama projesi build | 0 hata; SupabaseService içinde 12 nullable uyarısı | build-sonucu.txt |
| Bellekte SQLite kural ve API kontrolleri | 56/56 geçti | test-sonucu.txt |
| Yeni sentetik SQL Server veritabanında aynı kontroller | 56/56 geçti | sqlserver-test-sonucu.txt |
| Dört iş rolü ve teknik yönetici için gerçek HTTP ekran/form kontrolleri | 24/24 geçti | http-test-sonucu.txt |
| Model/migration farkı | Bekleyen model değişikliği yok | dotnet ef migrations has-pending-model-changes |
| Sentetik SQL Server'da migration tekrarı | Başarılı; kayıtlar korundu | migration-tekrar-test.txt |
| Kullanıcı onaylı mevcut veritabanı migration'ı | 3 migration, 18 program tablosu, Staff bölüm alanı | migration-sonucu.txt; yedek-dogrulama.txt |
| Mevcut veritabanı yedeği | COPY_ONLY/CHECKSUM ve VERIFYONLY başarılı | yedek-dogrulama.txt |

SQL kontrolleri yalnız bu çalışma için sıfırdan oluşturulan `IskurVerification_...` veritabanlarına sentetik kayıt ekledi. Mevcut veritabanındaki gerçek öğrenciler test verisi olarak kullanılmadı. Mevcut veritabanına yalnız açık onay verilen şema migration'ı uygulandı; gerçek katılımcı/puantaj aktarımı yapılmadı.

İlk test hataları giderildi: ondalık CHECK karşılaştırması, `7.50` sayı biçimi ve Türkçe sunucuda HTML number formunun `7.5` değerini yanlış yorumlaması. Sayısal form için `InvariantDecimalBinder` eklendi; gerçek HTTP POST ile doğrulandı.

HTTP testi bir ekranın 200 yanıtı ile doğru rol metnini verdiğini, personel/öğrenci girişini, kısıtlı rollerin eski yönetim URL reddini, antiforgery olmadan POST reddini, saat parametresi kaydını ve eski uploads statik erişim reddini denetler. Bu, görsel tasarım kabulü veya telefon kamerasıyla gerçek QR taraması değildir. Lint aracı mevcut projede tanımlı olmadığı için ayrı lint komutu çalıştırılmadı. Yedek üzerinden tam geri yükleme provası yapılmadı.
