# Rol hiyerarşisi ve ekranlar

25 Ekim 2026. Kullanıcı talebine göre uygulanmıştır. Dekan ve fakülte sekreteri farklı hesaplara ve unvanlara, aynı FACULTY yetkisine sahiptir.

| Rol | Kayıt kapsamı | Açılış ve işlemler |
|---|---|---|
| Sistem yöneticisi / bilgi işlem | Üniversitenin tamamı | Kullanıcı oluşturma, rol tanımlama, katalog, program ayarları, kayıtlar, kararlar, görev atama, raporlar |
| Dekan | Kendi fakültesi | Başvuru ve belge kararı, belge beklemeden başlatma, plan ve izin onayı, devam düzeltme, görev atama, fakülte raporu |
| Fakülte sekreteri | Kendi fakültesi | Dekanla aynı işlemler; bağımsız hesap ve denetim izi |
| Bölüm başkanı | Kendi fakültesindeki kendi bölümü | Öğrenci takibi, aynı bölüm danışmanı atama, görev atama, devamsızlık bildirimini dekanlığa iletme, bölüm raporu |
| Danışman | Kendi fakültesinde kendisine atanmış öğrenciler | Plan ve devamı izleme, görev atama ve değerlendirme, bölüm başkanına bildirim |
| Öğrenci | Yalnız kendi kaydı | Profil, belgeler, plan oluşturma, izin talebi, sabit fakülte QR okuma, görev ve devam geçmişi |

Menü, sayfa erişimi ve görev atama ProgramWorkspace üzerinden tanımlanır. Doğrudan URL istekleri sunucuda reddedilir. Yazma işlemleri ayrıca ProgramAccess.Scope ile kayıt kapsamını doğrular. Menüde bağlantıyı gizlemek tek başına yetkilendirme değildir. TC ve IBAN yalnız öğrenci ve idari yetkililerce görüntülenir. Danışman/bölüm başkanı belge kararına ve izin onayına erişmez. Kullanıcı yönetimi yalnız sistem yöneticisindedir.

Öğrenci takvimi “Takvimim”, personel takvimi “Birim takvimi”dir. Onaylı çalışma, ders/sınav beyanı, tatil, onaylı izin, görev hedefi ve devam kayıtları gösterilir. “Bugün” Türkiye tarihiyle hesaplanır. Planlanan süre ücret/puantaj kararı değildir; giriş ve çıkış tamamlanmasıyla gün var sayılır. Sabit fakülte QR akışı korunur.

Takvim katkısı origin/ata dalındaki 8872c8d üzerinden alınmıştır. origin/main farklı controller/veri modeliyle ilerlediğinden bu göreve bütün olarak birleştirilmemiştir; ana dala kontrolsüz birleştirme yapılmamıştır.

Çıkış dilekçesi ayrı bir iş akışı olarak henüz bulunmaz. Mevcut katılım dönemi kapatma işlemi gerekçeli idari karardır; dilekçe onayı gibi sunulmaz. Dekan ve sekreter eşit yetkili tutulmuştur.

## Doğrulama

- .NET derleme ve sentetik SQLite/servis testleri: 221 kontrol geçti. Rol sayfa matrisi, doğrudan yasak sayfa istekleri, bölüm dışına görev atama reddi ve takvim ay/kapsam sınırları dahil.
- Sabit QR: 23 kontrol geçti.
- JavaScript gezinme: 20 kontrol geçti.
- Saatli plan migration'ı program-migration.sql dosyasına eklendi. Canlı veritabanı bu görevde değiştirilmedi.
- Figma: düzenleme erişimi yok; ekranlar aktarım kaydında bekliyor.
