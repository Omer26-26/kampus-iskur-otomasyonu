# Birim düzenleme ve silme: uygulanmadan önce gereken tasarım

Kaynak: `ISKUR_Otomasyonu_Gereksinimler_Sistem_Tasarimi_ve_REST_API.docx`, 03 Birim hiyerarşisi ve REST kataloğu. Belge, fakülte sekreterinin `PATCH /api/v1/birimler/{id}` ile ad/devam yöntemini değiştirmesini ve `DELETE` ile ilişki durumuna göre birimi silmesini veya pasife almasını öngörür. Açık alt birim ve etkin atamalar önce kapatma ya da taşıma ekranında gösterilmelidir. Bu uçlar henüz açılmadı.

## Mevcut modeldeki engeller

1. `ProgramWorkUnit.Name`, `LocationType`, `AttendanceMethod`, `OutsideFaculty` ve `Active` tek güncel değerdir; geçerlilik tarihi veya sürüm yoktur. Tarih parametresi alan birim ağacı okuması bile birimin **bugünkü** adını ve yöntemini döndürür. Bu alanları doğrudan değiştirmek geçmiş dönemin birim görünümünü yeniden yazar.
2. `Participation.UnitId` ve `Participation.Unit` güncel fiilî çalışma yerini ayrıca tutar. Tarihli `ProgramStudentUnitAssignment` ve `ProgramUnitStaffAssignment` kayıtları ise birim kimliğine bağlıdır. Sadece birim adını değiştirmek bu denormalize alanları tutarsız bırakır; hepsini topluca değiştirmek geçmiş planın anlamını bozabilir.
3. Aktif birimi hemen pasife almak, `ProgramQrScanService` ve yeni QR ekranının `Active` denetimi nedeniyle çalışanın bugünkü QR girişini kapatır. Yeni öğrenci ataması ve izin kontrolleri de etkin birim arar. Açık/future görevli ve öğrenci atamaları, plan günleri ve QR pencereleri önce kapatılmalı veya taşınmalıdır.
4. Fiziksel silme, üst-alt birim, katılım, tarihli öğrenci/personel ataması, QR penceresi, imza olayı ve mesajların birim yabancı anahtarlarıyla çatışır. Kilitli aylık puantaj satırları adları kopya olarak saklasa da ilişkili canlı tarihçe silinmemelidir. Birim kapasitesi dolu hedefe taşıma da mevcut kapasite doğrulamasını geçmelidir.
5. Birim yönetimi ekranında bugün birim oluşturma ve atama vardır; belgeye uygun açık ilişkileri görüp kapatma/taşıma ile ardından silme işlemini tamamlama akışı yoktur.

## Güvenli sözleşme önerisi

1. Önce sekreter için salt okunur **işlem önizlemesi** eklenir: etkin/pasif alt birimler, bugün ve ileri tarihli personel ile öğrenci atamaları, eski `Participation.UnitId`, plan/QR/imza kayıtları ve kilitli aylık sürümler sayılır. Yanıt, işlemin neden bloke olduğunu kimlikleri ve tarihleriyle gösterir; başka fakülte verisini açmaz.
2. Kapatma veya taşıma işlemi aynı veritabanı işleminde yapılır. Gelecek ve bugün geçerli tarihli atamaların bitişi, yeni atamaların başlangıcı, güncel `Participation.UnitId/Unit` ve denetim kaydı birlikte yazılır. Hedef birimin etkinliği, yetki kapsamı ve tarih bazlı kapasitesi yeniden doğrulanır. Açık QR penceresi bulunan günün ortasında yöntem/etkinlik değişimi engellenir.
3. Birim adı veya yönteminin geçmiş için nasıl gösterileceği belirlenir. Öneri: etkili tarihli birim sürümü; geçmiş `GET /birimler/{id}/agac?tarih=...` doğru sürümü okur. Bu şema gelmeden, referansı veya geçmiş olayı olan birimin ad/yöntem PATCH’i reddedilir. Yöntem her sürümde fakülte içi → QR, fakülte dışı → imza kuralına uyar.
4. İlişkisi kalmamış, hiç kullanılmamış birim için fiziksel silme; geçmiş ilişkisi olup etkin/future bağı kalmayan birim için pasife alma değerlendirilebilir. Geçmiş personel, öğrenci, QR, imza ve kilitli puantaj kayıtları olduğu gibi kalır. Etkin alt birim veya atama varken `DELETE` bağımlılık dökümüyle `409` döndürür.

Kabul kontrolleri: geçmiş tarihli birim ağacının adı/yöntemi sabit kalır; kilitli puantaj sürümü değişmez; aktif öğrenci ve personel kapsamı taşınana kadar çalışır; kapasite aşımı ve eşzamanlı silme/atama yarışları hiçbir kısmi kayıt üretmez; pasif birime yeni QR veya atama açılmaz. Bu önkoşullar sağlanmadan `PATCH`/`DELETE` uçlarını etkinleştirmek belgeyle ve mevcut iş akışıyla tutarlı değildir.
