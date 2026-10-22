# Yerel SQL geliştirme doğrulaması

## Ortam

Windows NT 10.0.26200, .NET SDK 10.0.401 (uygulama hedefi net9.0), mevcut SQL Server Standard Developer. Docker/Supabase CLI/psql PATH'te bulunmadı; standart Docker Desktop kurulum yolu da yok. Yerel Supabase çalıştırılmadı ve çalışıyor denilmedi; mevcut SQL Server çözümü seçildi.

## Sonuçlar

| Kontrol | Sonuç | Kanıt |
|---|---|---|
| Uygulama + doğrulama projesi build | Başarılı; nullable uyarılarının ayrıntısı çıktı dosyasında | local-build-sonucu.txt |
| Aylık plan/izin/görev/QR/rapor ve kayıt kapsamı | SQLite ve SQL Server üzerinde ayrı ayrı 56 kontrol başarılı | local-core-test.txt; local-sql-core-test.txt |
| Yeni SQL kayıt adapteri ve kaynak aktarımı | SQL bağlantısı, öğrenci kaydı/giriş/özet parola/mükerrer reddi, başvuru/belge ilişkisi, özel dosya, durum, kontenjan, kalıcılık ve aktarım kontrolleri | local-store-test.txt |
| SQL modunda dört iş rolü + teknik yönetici | 30 HTTP kontrolü başarılı | local-http-first.txt |
| Uygulama sürecini durdurup yeniden açtıktan sonra | Aynı 30 HTTP kontrolü yeniden başarılı | local-http-restart.txt |
| Temiz kurulum ve aynı kurulumun tekrarı | Başarılı; öğrenciler/personel/program öğrenci seed sayıları 0 | local-clean-init-test.txt |
| Mevcut yerel kaynak önizleme/aktarım/tekrar | 3 öğrenci, 9 birim eklendi; tekrarda 0 eklenecek kayıt | local-import-preview.txt; local-import-sonucu.txt; local-import-tekrar.txt |
| Hedefte hesap parolaları / son yedek | 3 hesabın 3'ü özetli; SQL yedeği geçerli | local-data-backup-verification.txt |
| Program modeli / migration | Bekleyen model farkı yok | local-model-migration.txt |

Son SQL adapteri setinde 20/20 kontrol geçti; eksik kaynak kimliğine yeni GUID uydurulmaması da doğrulandı. Test senaryoları sentetik veritabanlarında çalışır. Gerçek kaynak aktarımı bir test verisi üretimi değildir; kişisel alanlar çıktıya yazılmadı.

SQL Server hizmeti yeniden başlatılmadı; paylaşılan SQL hizmetini kesmek yerine uygulama süreci yeniden açıldı ve kalıcı kayıtlardan yeniden giriş doğrulandı. Oturumların uygulama yeniden başlatılınca sona ermesi mevcut bellek oturum tasarımının beklenen davranışıdır. Ayrı DbContext/bağlantıdan öğrenci/belge kayıtlarının ve diskteki dosyanın varlığı ayrıca SQL adapteri testindedir.

Uzak bulut bağlantısı, uzak RLS/Storage, Supabase Auth/Realtime/Edge Functions test edilmedi; ilk ikisine erişilmedi, diğerleri uygulamada kullanılmıyor. Telefon kamerasıyla tarama ve görsel tasarım kabulü yapılmadı. Lint aracı projede tanımlı değil. Tam yedekten geri yükleme provası yapılmadı. Bu sınırlamalar başarılı kontrollerden ayrı tutulur.
