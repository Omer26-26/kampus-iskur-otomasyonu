# Yedekleme ve geri yükleme

**Yerel SQL adapteri güncellemesi:** eski başvuru, öğrenci hesabı, birim ve belge metadata işlemleri artık SQL Server'dadır. Geçiş öncesi güncel veritabanı `App_Data/backups/IskurOtomasyonuDb_before_sql_store_20261020.bak`, yerel kaynak dosyalar `App_Data/backups/before-sql-store-20261020` konumuna alındı. Bu SQL yedeği VERIFYONLY/CHECKSUM kontrolünden geçti; kanıt `local-data-backup-verification.txt`. SQL Server'da üç giriş hesabının üçü de özet parola içeriyor; kaynak ve yedekler yerinde korunur. Yedekten tam geri yükleme provası yapılmadı.

SQL Server ile özel dosyalar birlikte korunmalıdır. Yeni program ve personel tabloları SQL Server'dadır; SQL modunda eski başvuru/hesap/birim/belge metadata kayıtları da aynı veritabanındadır. Katılımcı/puantaj dosyaları ve özel belgeler `App_Data`, eski yüklemeler `wwwroot/uploads` altındadır. Uzak Supabase kullanılıyorsa onun veritabanı ve storage yedeği ayrıca gerekir; yerel SQL yedeği uzak projeyi içermez.

## Alınan yedek

20 Ekim 2026 tarihinde mevcut veritabanına dokunmadan `COPY_ONLY, CHECKSUM` ile `App_Data/backups/IskurOtomasyonuDb_before_program_20261020.bak` üretildi. Yedek kişisel veri içerebilir; kaynak kod deposuna veya paylaşılan ZIP dosyasına eklemeyin. SQL Server servis hesabının erişimi ve yedeğin izinleri ayrıca kurum tarafından denetlenmelidir. Bu dosya silinmedi/üzerine yazılmadı. Kullanıcı onayından sonra üç migration mevcut veritabanına uygulandı; alınan yedek VERIFYONLY ve CHECKSUM denetiminden geçti. Sonuç docs/yedek-dogrulama.txt dosyasındadır.

## Düzenli yedek önerisi

Kurumun kurtarma hedefleri belirlenene kadar günlük tam SQL yedeği ve aynı anda uygulama yazmaları durdurularak dosya kopyası alın. Tam kurtarma modeli kullanılıyorsa uygun işlem günlüğü yedekleri de planlayın. Yedekleri şifreli, uygulama hesabından ayrı erişimli ve başka bir depoda tutun. Saklama süresi, veri kaybı toleransı ve kurtarma süresi idari/teknik sahiplerce belirlenmelidir.

SQL Server servisinin yazabildiği onaylı bir dizine şu komut uyarlanabilir:

```sql
BACKUP DATABASE [IskurOtomasyonuDb]
TO DISK = N'<onaylı mutlak yol>\IskurOtomasyonuDb_full.bak'
WITH COPY_ONLY, CHECKSUM;
RESTORE VERIFYONLY FROM DISK = N'<onaylı mutlak yol>\IskurOtomasyonuDb_full.bak'
WITH CHECKSUM;
```

`RESTORE VERIFYONLY`, okunabilirliği denetler; tek başına başarılı uygulama kurtarması demek değildir.

## Kurtarma provası

1. Yedeği mevcut veritabanının üstüne geri yüklemek yerine ayrı bir **yeni kurtarma veritabanına** alın. Önce `RESTORE FILELISTONLY` ile mantıksal dosya adlarını öğrenin; `RESTORE DATABASE ... WITH MOVE` için hedefleri SQL Server yöneticisi belirlesin. `WITH REPLACE` kullanmayın.
2. Kaynak yedek tarihine karşılık gelen `App_Data` ve eski belge kopyasını ayrı test içerik köküne alın. Uzak erişim anahtarlarını test ortamında devre dışı bırakın.
3. Uygulamayı kurtarma veritabanına bağlayın. Öğrenci/plan/devam/izin/görev ve işlem izi sayılarını, örnek sentetik/izinli kontrol kayıtlarının raporlarını karşılaştırın. Belge indirmelerini ve dört rol kapsamını doğrulayın.
4. Kabul bitmeden mevcut veritabanı bağlantısını değiştirmeyin. Kurtarma provası sonucunu tarih, sorumlu ve ölçülen süreyle kaydedin.

Bu çalışmada mevcut veritabanı üzerine geri yükleme yapılmadı. Ayrı SQL Server test veritabanları gerçek yedekten değil, boş şema ve sentetik kayıtlardan oluşturuldu; bunlar veri kurtarma provası yerine geçmez.
