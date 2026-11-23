# Teknoloji Fakültesi İŞKUR çalışma ve puantaj geliştirme planı

19 Kasım 2026 · 22 Kasım 2026 kararlarıyla güncellendi · Taslak iş kuralları ve uygulama sırası

## 1. Kapsam ve mevcut durum

Bu plan, mevcut ASP.NET Core + SQL Server uygulamasının **Teknoloji Fakültesi İŞKUR programı** akışını geliştirir. Öğrencinin fiilî çalışma birimi fakülte dışında olabilir; yine de bu öğrencinin devamı burada, ilgili birimin imza kaydıyla takip edilir. Diğer fakültelerin program katılımcıları ve devamsızlığı bu sistemin kapsamına alınmaz. Eski `Yoklama` kayıtları arşiv olarak kalır; yeni devam, izin ve eğitim işlemleri oraya yazılmaz. Öğrenci başvuru ve evrak onayı akışı bu planın dışındadır; eğitim günü mazeret dosyası ayrı bir işlemdir.

| Konu | Bugünkü durum | Hedef |
| --- | --- | --- |
| Ders ve çalışma planı | Haftalık ders beyanı ve boş yarım gün denetimi var. | Boş gün önceliği, saatli ikinci öğretim planı, dolu günün kapatılması ve sürümlü plan düzeltmesi. |
| Asgari katılım | Uygun haftada en az bir **planlanan** tarih isteniyor. | Haftada 1–3 seçili tarih; ayda ayrıca en az bir **doğrulanmış çalışma veya eğitim** tarihi. |
| İzin | Onaylı plan günlerinden tarih aralığıyla talep ve yetkili onayı var. | Planlı günden anında izin, kişi bazlı kota, son ay sınırı ve üç izinli plan gününün haftalık düzeltme/iadesi. |
| Eğitim | Eski arşivde eğitim görünümü var; yeni kayıt akışı yok. | Sekreterin ilan ettiği tüm aktif katılımcılara ortak zorunlu eğitim, mazeret dosyası ve doğrulanmış katılım. |
| Devam | Dinamik QR ve konum denetimi var; kapsam geniş. | Yalnız Teknoloji Fakültesi programında fakülte içi birimlerde kısa ömürlü, konumsuz QR; fakülte dışı çalışma birimlerinde imzalı devam ve Word föyü. |
| Birim ve amir | Çalışma birimi var; birim amiri rolü, yetkili personel ve yıl bazlı atama yok. | Sekreter üst birimi ve sorumlusunu tanımlar; birim sorumlusu alt birimi ve sorumlu personeli tanımlar; öğrenciler tarihli fiilî birime atanır. |
| Roller | Bölüm başkanı ve dekan dahil eski roller kullanılıyor. | Program akışı Fakülte Sekreteri, Birim Sorumlusu, Sorumlu Personel ve Öğrenci rollerini kullanır. Mevcut hesap/atama geçmişi korunarak eski rol yetkileri dönüştürülür. |
| Personel kimliği | E-posta kullanıcı adı ve yerel parola var; sicil alanı, personel API'si ve kurumsal giriş entegrasyonu yok. | Kurumsal e-posta temel eşleştirme anahtarı, sicil isteğe bağlı alan; mevcut API doğrulanırsa personel bilgisi oradan alınır. Giriş yöntemi ayrıca doğrulanır. |
| Geçmiş yıllar | Eski SQL arşivinden öğrenci/katılım eşlemesi ve salt okunur yoklama var; CSV/XLSX yalnız kazanan listesi alıyor. | Akademik dönem ve kaynak bilgisiyle çok yıllı kayıtları önizleyerek, çakışmaları denetleyerek arşive ekleme. |
| Program sonu | Katılım kapanınca öğrenci pasife düşüyor. | Pasif durum bütün yazma akışlarında tutarlı; geçmiş salt okunur. |
| IBAN | Türkçe IBAN biçimi doğrulanıyor. | Öğrencinin kendi hesabı ve sanal/ön ödemeli hesap kısıtının doğrulanması. |
| Çıktı | Program CSV'sinde T.C. var; eski Excel'de yok. | Yetkili Excel'de T.C. ve muhasebe için ayrı aylık özet CSV. |
| Mesaj | Sürece bağlı sınırlı bildirim var. | Kapsam denetimli öğrenci/personel mesaj kutusu. |

`ISKUR_Otomasyonu_Gereksinimler_Sistem_Tasarimi_ve_REST_API.docx` güncel hedef akışın temelidir. Belgede öneri veya kurum teyidine bağlı olarak işaretlenen sayısal/idari kurallar, bu görüşmede ayrıca kararlaştırılan aylık asgari gün ve doğrulanmış eğitimin 140 güne sayılması dışında kesin mevzuat hükmü gibi sunulmaz. Önceki `iskur.docx` ve mevcut çalışan kayıtlar veri geçişinde korunur.

## 2. Bu görüşmede kararlaştırılan kurallar

1. Haftada **1–3 seçili tarih** ve en fazla **22,5 planlı saat** kuralı uygulanır; ay sınırını geçen hafta birlikte denetlenir. Ay kapanışında ayrıca en az bir doğrulanmış fiilî çalışma **veya katılımı doğrulanmış ortak eğitim** tarihi aranır.
2. İkinci öğretim için ayrı sabit “yalnız sabah” kuralı olmayacak. Ders beyanındaki gerçek boş saatler ve tanımlı iş saatleri kesiştirilerek uygunluk hesaplanacak.
3. Hem öğleden önce hem öğleden sonra dersli tarih ve resmî tatil öğrenciye kapalıdır. Derssiz günler önce seçilir; tek dilimi boş günün seçimi açıklamayla sunulur. Önceden önerilen sekreterin tam dolu güne çalışma istisnası bu hedef akıştan çıkarılır.
4. Fakülte içi birimlerin yetkili ekranındaki QR 15–20 saniyede yenilenir; **konum sınırı uygulanmaz**. QR öğrenciye veya T.C. kimlik numarasına ait veri taşımaz. Fakülte dışı fiilî çalışma birimlerinde imza föyü ve yetkili günlük değerlendirme kullanılır. Her iki yöntem yalnız Teknoloji Fakültesi programı öğrencileri için işler.
5. Program üst sınırı **140 farklı çalışma/eğitim tarihidir**. Etkin çalışma planında seçilen tam/yarım her tarih 1 gün olarak yer ayırır; izinli hâle gelen tarih bu rezervasyonu bırakır ve gerçekleşmiş çalışma sayılmaz. Doğrulanmış ortak eğitim tarihi de toplamda bir kez sayılır; aynı tarihteki çalışmayla çift sayılmaz. Planlanan ve gerçekleşen dakikalar ayrı tutulur.
6. Öğrenci etkin plan gününden hakkı varsa doğrudan izin alır. Varsayılan toplam hak 10 gündür; sekreter öğrenci bazında gerekçeyle değiştirir. Son aya özel sınır ve haftanın üç planlı gününün de izinli olması durumunda belgede tarif edilen iki günü plandan çıkarma/hak iadesi uygulanır.
7. Fakülte sekreteri ortak eğitim gününü ilan eder; dönemin aktif katılımcıları için zorunludur. Danışman onayı aranmaz. Katılım ve mazeret dosyası ayrı kayıtlardır; mazeret onay akışı kurulmaz. Doğrulanmış eğitim, aylık asgari güne ve 140 günlük toplama sayılır.
8. Programın görev rolleri **Fakülte Sekreteri, Birim Sorumlusu, Sorumlu Personel ve Öğrenci** olarak düzenlenir. Bölüm Başkanı ve Dekan uygulama rollerinden çıkarılır. Birim Sorumlusu üst birim ve alt birimlerin, Sorumlu Personel ise kendisine bağlanan öğrenci ve işlerin yetkisine sahiptir.
9. Sorumlu Personel hesabı yetkili tarafından tek tek oluşturulur. Personel eşleştirmesinde temel bilgi **kurumsal e-postadır**; sicil numarası varsa ayrıca tutulur. Kurum API'sinin e-posta/sicil sorgusu ve kurumsal giriş yöntemi gerçek sözleşmeyle teyit edilir.
10. Birim, sorumlu personel ve öğrenci atamaları yıl/dönem ve geçerlilik tarihleriyle tutulur; sonraki yılın değişikliği geçmiş atamayı ve raporu değiştirmez.
11. Geçmiş yılların kayıtları kaynaklarıyla birlikte toplanıp dönem bazında içe alınabilir. Arşiv aktarımı güncel plan, QR, izin, 140 gün ve ödeme hesaplarını kendiliğinden değiştirmez.

**Ayrı hesaplar:** 140 sınırı, izinli olmayan seçili çalışma tarihleriyle doğrulanmış ortak eğitim tarihlerinin birleşimini sayar; yarım gün de **1 tarih** yer tutar. İzin alınınca 140 rezervasyonu bırakılır, fakat izin hakkı hareketi ayrıca işlenir. Yarım günün izin bakiyesindeki karşılığı ve eğitimin ücret hesabı henüz kurumca teyit edilmemiştir. Aylık asgari koşul o ayın en az bir **doğrulanmış etkinlik tarihini** arar.

## 3. Uygulama sırası

### Aşama 1 — Kural çekirdeği ve yetki ayrımı

- Eski `FACULTY`/`HEAD`/`ADVISOR` yetkilerini otomatik olarak yeni role eşitlemeden, aktif hesap ve tarihli atamaları gözden geçirerek dört program rolüne geçir: **Fakülte Sekreteri, Birim Sorumlusu, Sorumlu Personel, Öğrenci**. Teknik sistem yöneticisi hesabı bakım için ayrı kalabilir; dekan ve bölüm başkanı programda işlem rolü olmaz.
- Yetki her POST/servis işleminde aktörün görevi, Teknoloji Fakültesi programına katılımı, aktif dönemi, fiilî çalışma birimi ve öğrenci/personel ataması üzerinden denetlensin. Akademik bölüm bilgisi ilk sorumluluk eşlemesine yardımcı olur; tek başına fiilî devam yetkisi vermez. Menü gizlemek yeterli değildir.
- Belgedeki `/api/v1` kimlik, birim, plan, izin, eğitim, devam ve rapor kaynakları DTO ve yetki sözleşmesiyle uygulama servislerine bağlansın. Yazma çağrılarında oturum/CSRF, kayıt sürümü, tutarlı HTTP hata kodları ve kapsam denetimi; dış personel servisinde zaman aşımı ve servis kesintisi davranışı test edilsin. Kurumsal servis sözleşmesi gelene kadar taklit bağlayıcı kullanılsın.
- Her istisna/düzeltmede aktör, zaman, öğrenci, eski/yeni değer ve zorunlu gerekçe kaydedilsin. Pasif veya kilitli kayıtlar için ayrı açık düzeltme yolu olsun.
- Mevcut program dönemleri ve onaylı planlar için veri kaybı olmayan SQL migration tasarla. Önce ayrı kabul veritabanında uygula.

**Bitti ölçütü:** Yalnız dört program rolü yetki alanına girer; eski dekan/bölüm başkanı rolüyle işlem yapılmaz. Birim Sorumlusu ve Sorumlu Personel yalnız tarihli atamalarının kapsamındaki öğrencileri görür; başka birim ve öğrenci doğrudan URL/POST ile yetkisiz işlemleri yapamaz.

### Aşama 1.1 — Üst birim, alt birim ve sorumlu personel

- Sekreter Teknoloji Fakültesi programının üst birimini ad/kod, konum, QR veya imza yöntemi ve varsa akademik bölüm eşlemesiyle açar; birimin kimliği yıllar boyunca kalır. Aynı işlemde dönemin Birim Sorumlusunu atar. Sorumlu ve öğrenci atamaları dönem ile geçerlilik tarihine bağlanır. E-posta zorunlu, sicil varsa ek alandır; yinelenen veya çakışan atamalar engellenir.
- Kurumun gerçek personel API sözleşmesi ve erişimi incelenir. API e-posta veya sicille personel aramayı destekliyorsa ad/kurumsal e-posta/aktiflik doğrulanıp yerel hesapla eşlenir; API yoksa yetkili kapsamda elle tanımlama ve doğrulama durumu kullanılır. API'den kurumsal parola alınacağı varsayılmaz. Okul e-postası ve okul şifresiyle giriş ancak kurumsal SSO/kimlik doğrulama entegrasyonu doğrulanınca açılır; o zamana kadar mevcut yerel parola akışı açıkça gösterilir.
- Sekreter yalnız Teknoloji Fakültesi programındaki **aktif öğrenci ve açık katılımı** üst birime veya fakülte dışı fiilî çalışma birimine yönlendirir. Akademik bölümle eşlenen üst birim, ilgili öğrencilerin **ilk sorumluluk kapsamını** belirleyebilir; öğrencinin önceden atanmış fiilî çalışma yerini değiştirmez.
- Birim Sorumlusu, yetkili olduğu üst birimin altında alt birim açar ve Sorumlu Personel atar; öğrencileri kendi alt birimlerine yönlendirir. Sorumlu Personel hesabı, mevcut karar gereği sekreterlikçe kurumsal e-postayla **tek tek** oluşturulur; sicil varsa kaydedilir. Personel API sorgusu birim sorumlusu için kullanılabilir, ancak Sorumlu Personel hesabını kendiliğinden açmaz. Fakülte dışı birimler arası transferi sekreter yürütür.
- Birim, ilk sorumluluk, fiilî çalışma yeri ve kişiye bağlı Sorumlu Personel ayrı tarihli kayıtlardır. Birim Sorumlusu alt birimlerindeki plan, izin ve devamı görür; Sorumlu Personel kendisine bağlı öğrencilerin günlük devamını teyit eder, görev ve değerlendirmelerini yürütür. Birim Sorumlusu fiilî birimi için imza föyü üretir ve yetkili haftalık izin düzeltmesini yapar.
- Atama değişince başlangıç/bitiş tarihi ve işlem geçmişi korunur; eski yılın raporu o tarihteki birimi ve sorumluyu gösterir. Pasif öğrenci/personel, kapanmış katılım ve yinelenen atama sunucuda denetlenir. Mevcut bölüm adıyla çalışan kapsam ve `DepartmentId` alanını boşaltan eski üye senkronizasyonu veri kaybı olmadan dönüştürülür.

| Rol | Bu akıştaki görevi | Sınır |
| --- | --- | --- |
| Fakülte Sekreteri | Dönem, üst birim, ilk sorumlu, fakülte dışı fiilî atama ve tek tek Sorumlu Personel hesabını yönetir. | Yalnız Teknoloji Fakültesi programı ve kendi işlemleri. |
| Birim Sorumlusu | Yetkili üst birim altında alt birim/personel atar; kapsamındaki öğrenci, izin, görev ve devamı izler; imza föyü ile haftalık izin düzeltmesini yönetir. | Tarihli üst/alt birim ataması ve fiilî birim kapsamı. |
| Sorumlu Personel | Kendisine bağlanan öğrencinin günlük devamını teyit eder, görev ve değerlendirme kaydeder, devamsızlığı Birim Sorumlusuna bildirir. | Tarihli alt birim veya bireysel öğrenci ataması. |
| Öğrenci | Kendi derslerini, planını, izin ve eğitimini, QR işlemini ve geçmişini görür. | Yalnız kendi aktif katılımı; pasifken geçmiş salt okunur. |

**Bitti ölçütü:** Sekreter üst birim ve ilk sorumluyu, Birim Sorumlusu alt birim ve Sorumlu Personeli tanımlar; fiilî çalışma yeri ilk akademik sorumluluktan ayrı kalır. Yıl değişimi geçmiş raporu değiştirmez ve yetkisiz URL/POST reddedilir.

### Aşama 2 — Ders beyanı, ikinci öğretim ve plan takvimi

- Öğrenci aldığı dersleri ve şubeleri dönem kataloğundan seçerek **kendi derslerini beyan eder**. Katalog kurumdan alınamıyorsa sekreter ders/şube ve tüm oturum saatlerini girer. Gün, başlangıç/bitiş saati, sınav tarihi ve beyan değişikliği kaydedilir. Mevcut sabah/öğleden sonra işaretleri geçiş boyunca okunur; ikinci öğretim için gerçek saatler gerekir.
- Ay/hafta takvimi ders, sınav, **geçerli gönderilmiş plan**, izin ve eğitimleri ayrı simge/metinlerle gösterir. Güne tıklanınca saatlik ayrıntı açılır.
- Plan seçiminde önce derssiz tam günler sunulur. Tek dilimi boş gün için açıklama alınır; iki dilimi dersli tarih öğrenciye kapalıdır. Plan taslak, gönderildi, düzenleme istendi ve yeniden gönderildi durumlarını taşır; düzeltme notu ve sürümü saklanır. Güncelleme tamamlanana kadar son gönderilmiş sürüm geçerlidir.
- Sadece sabah dersi varsa derssiz öğleden sonra, sadece öğleden sonra dersi varsa derssiz sabah önerilir. Saatli kayıtlar için çalışma bloğu ile ders aralığı çakışamaz. Resmî tatil, hafta sonu, sınav engeli ve haftalık sınırlar sunucuda da doğrulanır.
- Hiç uygun gün bulunmayan haftanın işlemi ayrı idari istisna olarak kaydedilir; iki dilimi dersli güne otomatik öğrenci seçimi veya genel sekreter istisnası açılmaz.
- Katılımın geçerli planlarında izinli olmayan **seçili çalışma tarihleri** 140 sınırında 1'er yer ayırır; yarım gün de 1 tarih sayılır. İzinli tarih rezervasyondan çıkar. Doğrulanmış ortak eğitim aynı toplamda, çakışan çalışma tarihiyle çift sayılmadan yer alır. Planlanan ve gerçekleşen süre dakika olarak ayrıca tutulur.

**Bitti ölçütü:** Normal ve ikinci öğretim öğrencisi ders boşluklarına göre yalnız uygun saatleri seçer; ders dolu gün ve tatil kapalıdır; hafta sınırı, 140 tarih ve gönderilmiş plan sürümü sunucuda doğrulanır.

### Aşama 3 — Takvimden izin, son ay ve haftalık düzeltme

- Öğrenci geçerli **gönderilmiş plandaki** kendi çalışma gününü ay/hafta takviminden açıp “İzin al” işlemini yapar. Tarih, izin türü, gerekçe ve işlem sonrası bakiye önceden gösterilir. Tek günlük izin yalnız seçilen plan tarihini kapsar; uygun işlem idari onay beklemeden kesinleşir, 140 tarih rezervasyonu serbest kalır ve ilgili Sorumlu Personele, atanmamışsa Birim Sorumlusuna bildirilir.
- Varsayılan toplam izin hakkı **10 gündür**. Fakülte Sekreteri öğrenci bazında kotayı gerekçeyle değiştirebilir; eski/yeni değer ve hak hareketi saklanır. Yeni kota kullanılmış tutarın altındaysa mevcut izinler silinmez, bakiye sıfır gösterilir ve yeni izin durur. Aynı güne çift istek, etkin olmayan plan, pasif katılım, geçmiş/kilitli ay ve devamla çakışma reddedilir. Yarım gün iznin bakiye karşılığı kurum kararıyla kesinleşir.
- Katılımın **son ayında** toplam izin hakkını tüketen yeni izin reddedilir. Son aya özel sayısal sınır veya korunacak asgari bakiye dönem ayarıdır; kurum değeri gelmeden sabit sayı kodlanmaz.
- Haftanın üç etkin planlı tarihinin üçü de izinliyse Fakülte Sekreteri veya öğrencinin **fiilî Birim Sorumlusu** haftayı açar; bir izinli günü koruyup iki tarihi plandan çıkarır. Çıkarılan iki tarihin izin hakları bağlı ters hareketle iade edilir. Gerekçe, önce/sonra bakiyesi, plan sürümü ve bildirim tek transaction içinde tutulur. Kapanmış puantaj etkilenirse gerekçeli yeni rapor sürümü hazırlanır.
- Ayda en az bir doğrulanmış çalışma/eğitim tarihi koşulu ayrıca kalır. İzin veya haftalık düzeltme o ayda sıfır fiilî etkinlik bırakıyorsa öğrenci ve sekreter uyarılır; eksik gerçek kayıt giderilmeden ay kapanışı/ödeme hazır durumu açılmaz. Sınav tarihi çalışma seçimine yardımcı takvim bilgisidir; kanıt ve izin bakiyesine etkisi kesinleşmeden otomatik sınav muafiyeti oluşturulmaz.

**Bitti ölçütü:** Seçilen plan tarihi dışında izin oluşmaz; çift kullanım engellenir; 10 gün kotası, son ay sınırı ve üç izinli günün iki günlük iadesi aynı hak hareketleriyle açıklanır; aylık fiilî gün koşulu ay kapanışında korunur.

### Aşama 4 — Ortak eğitim ve Teknoloji Fakültesi devamı

- Fakülte Sekreteri ortak eğitim tarihini, başlığı ve duyurusunu kaydeder. Eğitim o tarihte programa dahil **tüm aktif Teknoloji Fakültesi katılımcıları** için zorunlu görünür; çalışma günü olmasa da takvimde yer alır. Önceden planlanmış çalışma ve izin çakışmaları önizlenir. Danışman/Sorumlu Personel izni şartı aranmaz.
- Öğrenci eğitim günü için mazeret açıklaması ve destekleyici rapor dosyası yükleyebilir. Dosya yetki denetimli özel depoda tutulur; belge onayı iş akışı kurulmaz. Eğitim katılımı ve mazeret ayrı kayıttır. Katılım yetkili tarafından doğrulanınca aylık asgari güne ve 140 günlük toplama sayılır; aynı tarihteki çalışma ile ikinci kez sayılmaz. Mazeretin izin bakiyesi ve eğitim ücretinin puantaja etkisi kurum kararı bekler.
- Fakülte **içindeki** çalışma birimlerinin yetkili ekranlarında 15–20 saniyede yenilenen dinamik QR gösterilir; başlangıç yapılandırması belgedeki **20 saniye önerisini** kullanır. Öğrenci kendi geçerli plan tarihinden 08.30–09.00 giriş veya 16.30–17.00 çıkış penceresinde okutur. Bu sabit pencereler yarım günün çalışma saatini ölçmez; QR yalnız planlı tarihte bulunma kanıtıdır, gerçekleşen çalışma süresi yetkili kararıyla ayrıca kaydedilir. Sunucu Teknoloji Fakültesi program katılımını, fiilî birimin QR yöntemini, planı, izni, kod süresini ve pencereyi denetler; **konum sınırı kullanmaz**.
- Bir QR kodu aynı pencerede birden çok uygun öğrenci için çalışabilir; kod öğrenci/T.C./konum verisi taşımaz. Öğrenci, plan günü ve pencere başına tek okutma olayı kaydedilir. Tek başına QR okutması kesin çalışılmış gün veya ödeme üretmez; yetkili Sorumlu Personel günlük kanıt ve gerçekleşen dakikayı değerlendirir.
- Teknoloji Fakültesi katılımcısı **fakülte dışındaki birimde** çalışıyorsa Birim Sorumlusu birim/tarih için Word imza föyü üretir. Sabah/akşam imza olayları kaydedilir; yetkili personel gün sonunda kanıtları ve gerçekleşen süreyi işler. Diğer fakültelerin kendi program öğrencileri bu devam, QR ve puantaj akışlarına alınmaz.
- Ay kapanışında QR ve imza olayları aynı günlük sonuç modelinde değerlendirilir. Eksik kanıt otomatik “çalıştı” olmaz; düzeltme aktör/gerekçeyle izlenir. Ayda sıfır doğrulanmış çalışma/eğitim tarihi varsa ay kapanışı ve ödeme hazır durumu durur; sistem tek başına ilişik kesmez.

**Bitti ölçütü:** Yalnız Teknoloji Fakültesi program öğrencisi geçerli plan/pencere QR'sı veya fiilî dış birimin imzalı devamıyla izlenir. Kod süresi, tekrar ve plan dışı işlem reddedilir; başka fakültenin program öğrencisi bu akışta kayıt oluşturamaz.

### Aşama 5 — Operasyon araçları ve öğrenci bilgileri

- Birim atamasına yıl/dönem, akademik bölüm, durum, uygunluk ve mevcut fiilî birim filtreleri ekle. Çoklu öğrenci seçimi, birim kapasitesi/çakışma önizlemesi ve tek işlemde toplu atama sağla; başarısız toplu işlem yarım atama bırakmasın. Sorumlu değişimi öğrencilerin eski yıl sorumlusunu geriye dönük değiştirmez.
- İşten çıkışta mevcut pasife alma korunur. Pasif öğrenci yeni plan/izin/QR/birim ataması yapamaz; kendi geçmişini salt okunur görebilir. Yeniden katılım yalnız ayrı dönem işlemiyle açılır.
- IBAN biçim kontrolüne ek olarak hesap sahibi adı ile öğrenci kimliği eşleşmesi, IBAN değişikliği geçmişi ve “doğrulanmadı/doğrulandı/reddedildi” durumu ekle. **IBAN metninden sanal kart veya hesap sahipliği kesin anlaşılamaz.** Otomatik ret için güvenilir banka doğrulama servisi gerekir; entegrasyon yoksa yetkili belge/kurum kaynağına göre manuel kontrol eder. Doğrulanmamış IBAN muhasebe çıktısında ödeme hazır görünmez.
- Kapsama bağlı mesaj kutusu ekle: öğrenci ↔ dönemin Birim Sorumlusu/Sorumlu Personeli/sekreter; Birim Sorumlusu ↔ kendi alt birimi ve personeli; sekreter ↔ Teknoloji Fakültesi programındaki birimler. Gönderici, alıcı, konu, tarih, okunma durumu ve ilgili kayıt tutulur. Genel toplu mesaj ayrı yetki olur.

**Bitti ölçütü:** Filtreli toplu atama kapasiteyi aşmaz; pasif öğrenci işlem yapamaz; başka birim veya program öğrencisinin mesajı ve verisi sızmaz.

### Aşama 5.1 — Geçmiş yılların verilerini toplama ve içe alma

- Güncel yerleştirme Excel'i ile geçmiş yılların arşiv dosyaları ayrı aktarım türleri olsun. Belgedeki `iskur_yerlestirme.xlsx` satırlarında öğrenci no ve T.C. bulunmadığından ad-soyadla otomatik hesap birleştirilmesin; ham çalışma yeri/bölüm etiketleri önizlemede korunsun ve doğrulanmış kimlik ile birim eşlemesi tamamlanmadan program katılımı açılmasın.
- Önce eski SQL arşivi, Teknoloji Fakültesi dosyaları ve mevcut CSV/XLSX örnekleri için veri envanteri çıkar: akademik dönem, öğrenci kimliği, akademik bölüm, fiilî çalışma birimi, o dönemin Birim Sorumlusu/Sorumlu Personeli, katılım tarihleri, planlanan/gerçekleşen günler, izin ve eğitim. Her kaynağın sahibi, sütun anlamı ve güvenilirliği kaydedilir. Eksik sütunlar uydurulmaz.
- Bir dönem ve veri türü seçilerek CSV/XLSX şablonu indirilir; küçük düzeltmeler için yetkili tek kayıt girişi sağlanır. Yükleme önce **önizleme** üretir: zorunlu alan, kimlik, tarih, dönem, bölüm eşlemesi, aynı dosyadaki tekrar ve mevcut arşivle çakışma satır bazında raporlanır. Hatalı satırlar sessizce atlanmaz.
- Her yükleme için kaynak dosya özeti, akademik dönem, fakülte, aktaran, yükleme zamanı, satır sayıları ve karar kaydedilir. Aynı dosyanın ikinci kez yüklenmesi ve aynı öğrenci/dönem/gün olayının tekrar eklenmesi engellenir. Yetkili onayıyla işlem tek veritabanı transaction'ında tamamlanır; parti bazında geri alma/düzeltme geçmişi tutulur.
- Mevcut `ImportLegacy` öğrenci/katılım eşlemesi ve `Yoklama` salt okunur arşivi korunur. Yeni tarihsel kayıtlar arşiv görünümünde ve dönem filtreli raporda yer alır; güncel programın QR, izin, aylık asgari, 140 gün ve muhasebe hesabına ancak ayrıca tasarlanmış, onaylı mutabakat yoluyla aktarılabilir.
- T.C. ve diğer kişisel alanlar yalnız yetkili kapsamda gösterilir ve dışa aktarılır. Birim Sorumlusu kendi tarihli birim kapsamı, sekreter Teknoloji Fakültesi programıyla sınırlıdır; arşiv dışa aktarma ve düzeltmeleri denetim izine yazılır.

**Bitti ölçütü:** Bir geçmiş dönem dosyası önizleme, hata raporu ve onaydan sonra tek kez içe alınır; tekrar yükleme/kimlik çakışması reddedilir; eski ve yeni arşivler dönemle sorgulanır; güncel hak/sayaçlar değişmez.

### Aşama 6 — Excel ve muhasebe son dökümü

- Güncel yetkili Excel puantajına T.C. alanı ekle; eski arşiv Excel'i ile güncel program çıktısı karıştırılmasın. T.C. ve IBAN yalnız yetkili indirmelerde açık, diğer rollerde maskeli/çıkarılmış olsun.
- Muhasebe için ayrı, sabit kolonlu aylık CSV üret: dönem, ay, T.C., öğrenci no, ad soyad, akademik bölüm, fiilî çalışma birimi ve dönemin sorumlusu, doğrulanmış çalışma gün/dakika, doğrulanmış eğitim tarihleri, izin gün karşılığı, ödemeye esas toplam, IBAN doğrulama durumu, IBAN, tutar ve kontrol durumu. Öğrenci-ay başına tek satır üret. Ayrıntılı puantajda **1=çalıştı, İ=izinli, G=gelmedi** kodları ve eğitim/mazeret ayrı alanları kullanılır.
- Ay kapandığında o tarihteki birim, sorumlu, günlük kodlar ve toplamlarla **puantaj sürümü** saklanır; gerekçeli düzeltme yeni sürüm üretir, eskisini değiştirmez. CSV yalnız kilitli ve mutabakatı tamamlanmış ay için üretilebilsin. Ödeme hesabı ve eğitim ücretlendirmesi kurumca onaylanana kadar tutar “öneri” olarak işaretlensin; açık/çakışmalı kayıtlar ayrı hata listesine gitsin. Dışa aktarma aktörü, filtre ve zaman denetim izinde tutulsun.

**Bitti ölçütü:** Excel'de yetkili T.C. görür; muhasebe CSV'sinde aynı öğrenci/ay iki kez yer almaz ve toplamlar günlük kayıtlarla mutabıktır.

### Aşama 7 — Kabul ve canlı geçiş

- Her aşamada servis/HTTP yetki ve kural testleri, SQL migration geri dönüş provası ve ay sınırı testleri çalıştır. Dört program rolü, eski rol yetkisinin kapanması, Teknoloji Fakültesi dışı öğrencinin reddi, fakülte dışı birimde çalışan Teknoloji Fakültesi öğrencisinin imzalı devamı, aynı personelin iki rolü, yıl değişimi, pasif personel, mükerrer e-posta/sicil, API erişilemezliği, yarım günün 140 güne 1 sayılması, üç izinli günün iadesi, ortak eğitim, konumsuz QR süresi/tekrarı ve kilitli ay örneklerini kapsa.
- Canlıya geçmeden önce ayrı kabul veritabanı ve kurgusal hesaplarla tüm rol akışını dene. Üretim verisi için yedek, migration sırası, kısa bakım aralığı ve geri dönüş adımı hazır olsun.
- Canlıya yalnız test edilmiş aşamalar yayımlansın. Her yayından sonra rol kapsamı, takvim, izin, devam ve CSV toplamları okunarak doğrulansın.

## 4. Önerilen veri değişiklikleri

| Alan | Veri ihtiyacı | Korunacak kayıtlar |
| --- | --- | --- |
| Personel kimliği | İç sistemde değişmez hesap kimliği, tekil normalize kurumsal e-posta, isteğe bağlı sicil, kaynak/API doğrulama durumu ve hesap aktifliği. Birim Sorumlusu ve Sorumlu Personel ayrı tarihli rol/yetki atamalarıdır. | Mevcut e-posta ve yerel parola hesapları geçişte korunur; eski Dekan/Bölüm Başkanı/Danışman yetkileri yeni rollerle otomatik eşitlenmez. Kurumsal parola API'den alınmaz. |
| Birim ve sorumlu | Kalıcı üst/alt birim kimliği, kod, konum/QR-imza yöntemi, akademik bölüm eşlemesi; ayrı dönem ve tarihli ilk sorumluluk, fiilî birim, Sorumlu Personel ve öğrenci ataması. | Önceki yılın birim/sorumlusu silinmez; mevcut `Participation.UnitId`, `AdvisorId` ve `AdvisorAssignment` kayıtları tarihsel anlamlarıyla korunur. |
| Eski rol geçişi | Mevcut Bölüm Başkanı/Dekan/Danışman hesapları için açık eşleme ve kaldırma planı; yeni dört program rolü için yetki ve kayıt kapsamı. | Eski atama ve işlem geçmişi silinmez; eski rol adı yeni program işlemi yapma yetkisi vermez. |
| Geçmiş veri | Akademik dönem ve veri türüne bağlı içe aktarma partisi; kaynak dosya özeti, aktör, zaman, satır sonuçları, kaynak satır ve normalize edilmiş arşiv kaydı. | `ProgramLegacyBridge`, eski yoklama arşivi ve güncel katılımlar korunur; tarihsel veri otomatik aktif kayda/ödemeye dönüşmez. |
| Ders | Haftalık ders toplantısının dönem, gün, başlangıç/bitiş saati; mevcut `WeeklyClassDay` sabah/öğleden sonra bayrakları geçiş boyunca okunur. | Eski beyanlar otomatik kesin saatli derse dönüştürülmez; kullanıcı doğrulayana kadar yaklaşık dilim olarak kalır. |
| Plan sürümü | Katılım/ay, taslak ve son gönderilmiş sürüm, düzeltme notu, değişen günler, aktör ve zaman. | Mevcut onaylı planlar geriye dönük geçersiz sayılmaz; geçişte hangi sürümün etkin olduğu açıkça belirlenir. |
| Sınırlar | Dönem üst sınırı 140 farklı tarih: izinli olmayan seçili çalışma tarihi yarım günde de 1 yer ayırır, izin rezervasyonu bırakır, doğrulanmış ortak eğitim aynı tarihli çalışmayla çift sayılmaz. İzin için 10 gün dönem varsayılanı ve gerekçeli kişi bazlı kota/hareketler. | Kullanılmış gün, eski 10/7 izin bakiyesi ve onaylı geçmiş plan migration sırasında korunur; yeni varsayılan eski kayıtları sessizce yeniden hesaplamaz. |
| İzin | Tekil geçerli plan gününe bağlı izin; kullanım/iade hareketi, son ay ayarı, haftanın üç izinli gününden ikisinin plan dışına çıkarıldığı işlem grubu ve gerekçe. | Eski başlangıç/bitiş aralıklı izinler okunur; yeni tek tarihli model eski aralığı sessizce genişletmez. |
| Eğitim ve mazeret | Dönemin ortak zorunlu eğitim tarihi, tüm aktif katılımcıların kayıtları, yetkili katılım doğrulaması ve özel dosyadaki mazeret referansı. | Eski arşiv eğitimi yeni katılım gibi sayılmaz; mazeret dosyası bir belge onay kuyruğu oluşturmaz. |
| Devam ve imza | Yalnız Teknoloji Fakültesi programı için fakülte içi kısa ömürlü, konumsuz QR olayları; dış birim Word föyü, sabah/akşam imza olayları ve yetkili günlük sonuç/dakika. | Aynı öğrenci/plan günü/QR penceresi için tek olay; eski QR ve devam kayıtları kaynağıyla korunur, gerekçeli düzeltme ayrı sürüm üretir. |
| Banka ve iletişim | IBAN doğrulama durumu/kaynağı, değişiklik geçmişi; kapsamlı mesaj/alıcı/okunma kayıtları. | Eski IBAN'lar başlangıçta “doğrulanmadı” olur; otomatik “kişiye ait” ilan edilmez. |

Her yeni tablo/indeks için öğrenci, katılım ve tarih kapsamı; silme davranışı; eşzamanlı değişiklik koruması; yetki ve denetim izi birlikte tasarlanmalıdır. Muhasebe CSV'si ayrı bir veri kopyası değil, kilitli ayın değişmez kaynaklarından hesaplanan bir çıktı olmalıdır.

## 5. Açık kararlar

| Karar | Geçici yaklaşım | Kesinleşince etkilenen bölüm |
| --- | --- | --- |
| Sınav haftası beyanını kim/hangi kayıtla doğrular? | Sınav tarihleri takvimde görünür; otomatik muafiyet ve izin bakiyesi etkisi oluşturulmaz. | Sınav takvimi ve puantaj. |
| Eğitim günü ücretli mi; kaç saat sayılır? | Doğrulanmış eğitim aylık asgari güne ve 140 güne **1 tarih** olarak sayılır; ödeme ve dakika karşılığı ayrıca kararlaştırılır. | Puantaj ve muhasebe CSV. |
| Yarım gün iznin bakiye karşılığı nedir? | 140 çalışma sınırındaki yarım tarih **1 gün** sayılır; izin hakkındaki kesinti kurum kararı gelene kadar ayrı ayar olarak kalır. | İzin hareketleri ve bakiye. |
| Son ayda korunacak izin bakiyesi veya sınırı kaçtır? | Tüm kotayı tüketen yeni izin reddedilir; kesin sayısal eşik dönem ayarı olarak bekler. | İzin doğrulaması. |
| Ayın tamamında tatil/sınav/katılım dışı durum varsa aylık asgari nasıl uygulanır? | Gerekçeli idari istisna; sistem otomatik ilişik kesmez. | Ay kapanışı uyarısı. |
| Sanal/ön ödemeli hesap doğrulama kaynağı nedir? | Güvenilir banka servisi yoksa manuel doğrulama; yalnız IBAN biçiminden karar verilmez. | Profil ve ödeme hazır durumu. |
| Planlanan eğitimle çalışma aynı gün/saat çakışırsa hangisi esas? | 140 ve aylık asgari sayaçta tarih bir kez sayılır; çalışma/izin/mazeret ve ödemeye etkisi ayrı kurum kuralıyla sonuçlandırılır. | Takvim, devam ve ödeme. |
| Geçmiş yıl dosyalarının sahibi ve kesin formatı nedir? | SQL arşivi ile fakülte CSV/XLSX dosyaları ayrı kaynak olarak envantere alınır; zorunlu şablon gerçek örneklere göre netleşir. | İçe aktarma eşlemesi ve arşiv raporları. |
| Eski kayıtlar yalnız arşiv mi, güncel haklara da etki edecek mi? | Salt okunur arşiv; güncel sayaç/ödeme aktarımı ancak açık kurum kararı ve ayrı mutabakatla. | 140 gün, izin ve muhasebe. |
| Akademik bölüm ve çalışma birimi eşlemesi hangi kodlarla yapılacak? | Bölüm ilk Birim Sorumlusu kapsamını belirleyebilir; fiilî birim ve devam yetkisi tarihli çalışma yeri atamasından gelir. Kurum bölüm kodları teyit edilir. | İçe aktarma, personel kapsamı, raporlar ve QR. |
| Kurumsal personel API'si hangi arama ve doğrulamayı sağlıyor? | E-posta temel eşleştirme, sicil isteğe bağlı; API sözleşmesi doğrulanana kadar manuel kayıt ve doğrulama durumu. | Personel oluşturma ve güncelleme. |
| Kurumsal e-posta/şifreyle giriş hangi yöntemle sağlanacak? | Mevcut yerel parola akışı sürer; okul parolası ancak onaylı SSO/LDAP/kimlik doğrulama bağlantısı ile kullanılır. | Personel girişi ve hesap güvenliği. |
| Eksik tek QR, yarım gün ve imzalı föyün kesin puantaj karşılığı nedir? | QR/imza kanıttır; yetkili Sorumlu Personel günlük sonuç ve gerçekleşen dakikayı gerekçeyle belirler. Kurumun Word föy şablonu ve eksik kanıt kuralı beklenir. | Devam ve puantaj. |
| Ders ve şube kataloğunun güvenilir kaynağı nedir? | Kurum entegrasyonu gelene kadar sekreter dönem kataloğunu girer; öğrenci şube seçerek beyan eder. Eski sabah/öğleden sonra kayıtları doğrulanmadan saatli derse çevrilmez. | Ders seçimi ve uygunluk hesabı. |

## 6. Önerilen ilk geliştirme paketi

Önce Aşama 1 ve 1.1 ile dört program rolü ve eski rol geçişi, sekreterin üst birim/ilk sorumlu tanımı, Birim Sorumlusunun alt birim/Sorumlu Personel ataması ve öğrencinin tarihli fiilî birim kaydı tamamlanır. Personel API sözleşmesi ve kurumsal giriş yöntemi bu sırada doğrulanır; entegrasyon mümkün değilse doğrulanmış manuel kayıt ve mevcut yerel girişle çalışan akış kurulur. Ardından Aşama 2'de gerçek saatli ders beyanı, boş gün önceliği, iki dilimi dolu günün kapatılması, geçerli plan sürümü ve her seçili tarihi 1 sayan 140 gün sınırı uygulanır. Aşama 3–4 doğrudan izin, üç gün düzeltmesi, ortak eğitim, konumsuz kısa ömürlü QR ve dış birim imza föyünü ekler. Geçmiş veri kaynağı envanteri eşzamanlı başlatılır; Aşama 5.1 arşiv aktarımı Aşama 6 muhasebe çıktısından önce doğrulanır. Her paket Teknoloji Fakültesi programı ile sınırlı rol ve kayıt testlerini geçer.
