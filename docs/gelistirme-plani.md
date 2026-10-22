# Teknoloji Fakültesi İŞKUR Otomasyonu Geliştirme Planı

Bu plan, `iskur.docx` içindeki işleyiş gereksinimlerini mevcut ASP.NET Core MVC prototipine uygulamak için hazırlanmıştır. Hedef, örnek ekranları gerçek veriye dayanan, rol sınırları test edilmiş ve geçmiş kayıtları koruyan bir bitirme projesine dönüştürmektir. Aşağıdaki süreler öneri niteliğindedir; ders takvimine göre ayarlanabilir.

## 1. Mevcut durum ve hedef farkı

| Alan | Şu an | Hedef |
| --- | --- | --- |
| Kullanıcı rolleri | Öğrenci ve beş personel demo hesabı; liste ve detayda bölüm/danışman kapsamı uygulanıyor, gerçek SSO yok | Kurum hesabıyla giriş, tüm işlemlerde ayrıntılı yetki kapsamları |
| Veri saklama | Öğrenci, katılım dönemi ve aylık plan SQL Server koduna taşındı; başvuru/belgeler yerel JSON/dosyada; başka ekranlarda örnek veri var | Tüm operasyon kayıtları SQL Server üzerinde ilişkisel, dönem/ay bazlı ve geçmişi korunmuş |
| Çalışma planı | Aylık kayıt ve haftalık görünüm; tam/yarım gün, haftalık alt/üst sınır, ay penceresi ve örnek ders çakışması demo varsayımlarıyla denetleniyor. Onay/geçmiş akışı var; gerçek tatil listesi henüz bağlı değil. | Yetkili birimce doğrulanmış düzenleme aralığı, yarım gün hesabı, tatil kaynağı ve onay makamı |
| Devam ve izin | İzin talebi/kararı, dönem defteri ve bakiye SQL Server üzerinde; 10 günlük tek-günlük izin demo varsayımı. QR devam henüz yok. | Süresi dolan dinamik QR ile devam; doğrulanmış izin hakkı, istisnalar, uyarılar ve düzeltme kaydı |
| Görev ve değerlendirme | Çalışma notu kalıcı değil | Danışman görev atama, not, durum ve tarihli değerlendirme geçmişi |
| Raporlar | Ağırlıklı olarak örnek rakamlar | Yetkiye göre filtrelenmiş aylık/yıllık raporlar ve CSV/Excel dışa aktarımı |

Mevcut başvuru/belge yükleme ve ödeme tahmini ekranları silinmeyecek. Başvuru, belgede tarif edilen **program onayından sonraki ilk kayıt** sürecinden ayrı ele alınacak; ödeme tahmini ise resmî puantaj/bordro gibi sunulmadan ikincil özellik olarak tutulacak.

## 2. Önce netleştirilecek iş kuralları

Bu kararlar kod içine sabit yazılmamalı; yetkili fakülte/İŞKUR birimiyle doğrulanıp sürümlü ayarlara dönüştürülmelidir.

1. Bir tam ve yarım günün saat karşılığı; haftalık 1–3 gün kuralının yarım günle nasıl sayılacağı; taslak planın en az 1 gün olmadan kaydedilip kaydedilemeyeceği.
2. Aylık planın açılma/kapanma tarihleri, planı kimin onayladığı ve onaydan sonraki düzeltme yetkisi.
3. 10 günlük izin hakkının hangi döneme ait olduğu, saatlik izin ve sağlık raporu istisnaları, devamsızlık/ilişik kesme eşikleri. Sistem uyarı verecek; nihai idari kararı otomatik vermeyecek.
4. Resmî tatil veri kaynağı ve yarım gün tatil uygulaması.
5. SÜMOB API erişimi gerçekten verilecek mi? Verilmiyorsa ders çakışması öğrenci beyanı ve yetkili incelemesiyle yürütülecek; mevcut örnek dersler gerçek veri diye gösterilmeyecek.
6. QR kodu hangi yetkilinin, hangi konum/cihazda açacağı; geç giriş, çıkış ve manuel düzeltme akışı.
7. Dört rolün kurum hesabıyla kimlik doğrulaması, birim/bölüm kapsamı ve kişisel verili raporları kimlerin dışa aktarabileceği.
8. Başvuru belgelerinin güncel listesi ve saklama/imha süresi. Gerçek kimlik, sağlık ve adli sicil belgeleri, güvenli altyapı onaylanmadan demo ortamına alınmayacak.

## 3. Uygulama mimarisi ve veri modeli

Mevcut ASP.NET Core MVC/Razor arayüzü korunacak. Kalıcı veri katmanı için Entity Framework Core ve SQL Server kullanılacak; şema değişiklikleri migration ile yönetilecek. Üniversite SSO bağlantısı ayrı bir kimlik sağlayıcı arayüzü arkasında tutulacak; erişim sağlanana kadar yalnızca kurgusal test hesapları kullanılacak. Yetkilendirme sadece menü gizleme ile değil, controller/service ve veri sorgusu düzeyinde uygulanacak.

Önerilen temel kayıtlar: `User`, `Role`, `Department`, `WorkUnit`, `StudentProfile`, `ProgramParticipation`, `AdvisorAssignment`, `MonthlyWorkPlan`, `PlannedWorkDay`, `Holiday`, `LeaveRequest`, `LeaveBalance/Movement`, `QrSession`, `AttendanceRecord`, `Task`, `TaskEvaluation`, `ProgramSetting`, `AuditEvent`. Başvuru ve belge kayıtları ayrı tutulur. `ProgramParticipation` bir öğrencinin farklı dönemlerini; danışman ataması, plan, izin ve devam tabloları da geçmiş değişimleri korur. Hassas belge dosyaları web kökü dışında saklanır; veritabanında yalnızca kontrollü dosya metaverisi tutulur.

## 4. Aşamalı yol haritası

| Aşama | Önerilen süre | İş ve teslim ölçütü |
| --- | --- | --- |
| 0 — Gereksinimi sabitleme | 3–5 gün | Dört rol için yetki matrisi, karara bağlanacak kurallar listesi, ekran-akış haritası ve kabul senaryoları yazılır. Belirsiz kurallar `ProgramSetting` olarak tasarlanır. |
| 1 — Veri ve yetki temeli | 1–2 hafta | SQL Server şeması/migration, test verisi, öğrenci profili ve katılım dönemi; dört rol ve bölüm/danışman kapsamlı erişim. Başka öğrencinin kaydına doğrudan URL ile erişim reddedilir. |
| 2 — Aylık çalışma planı | 1–2 hafta | Mevcut haftalık takvim aylık plan akışına bağlanır. Taslak/gönderildi/onaylandı/düzeltme durumları, değişiklik geçmişi, 1–3 gün, yarım gün, tatil ve ders beyanı kuralları uygulanır. Önceki aylar değişmeden kalır. |
| 3 — İzin ve QR devam | 2 hafta | Öğrenci izin talebi ve bakiye; dekanlık/sekreterlik kararı; 30 saniyede yenilenen, süre/geçerlilik kontrollü QR oturumu; aynı öğrencinin mükerrer kaydını engelleme ve gerekçeli düzeltme geçmişi. |
| 4 — Danışman iş akışı | 1 hafta | Bölüm başkanının danışman ataması, danışmanın görev/not/değerlendirme girişi, devamsızlık bildirimi; yalnızca atanmış öğrencilere erişim. |
| 5 — Raporlama | 1 hafta | Öğrenci/bölüm/fakülte bazında ay-yıl filtreleri, planlanan-gerçekleşen saatler, izin/devamsızlık ve görev raporları; yetkili CSV/Excel dışa aktarımı. Dışa aktarılan toplamlar ekrandaki ve veritabanındaki değerlerle eşleşir. |
| 6 — Sağlamlaştırma ve teslim | 1–2 hafta | Birim/entegrasyon testleri, rol güvenliği, veri doğrulama, yedekleme/geri yükleme denemesi, teknik ve kullanım kılavuzu, kurgusal veriyle uçtan uca demo. |

Toplam öneri yaklaşık **8–10 hafta**. Süre daralırsa ilk teslim hedefi aşama 0–3 ve temel raporlamadır; görev/değerlendirme ve ileri raporlar ikinci teslim olabilir. Buna rağmen erişim kontrolü, veri kalıcılığı ve testler ertelenmemelidir.

## 5. Her aşamanın ortak kabul kontrolü

- İş kuralı hem arayüzde hem sunucu tarafında doğrulanır; hatalı giriş anlaşılır mesajla reddedilir.
- Öğrenci yalnızca kendi verisini, danışman yalnızca atanmış öğrencilerini, bölüm başkanı yalnızca kendi bölümünü görür; fakülte yetkisi ayrıca sınanır.
- Oluşturma, onay, ret, düzeltme, dışa aktarma ve hassas veri erişimleri zaman/kullanıcı bilgisiyle izlenir.
- Yeni ay/dönem eski kayıtların üzerine yazmaz; raporlar aynı kaynak veriden hesaplanır.
- Gerçek kişisel veri kullanılmadan kurgusal test verisi ve otomatik testler çalışır.
- Görünür UI/UX değişikliğinde aynı görev içinde Figma eşitlemesi denenir; başarısızsa bekleyen ekranlar aktarım kaydına yazılıp durum açıkça bildirilir.

## 6. Uygulama sırası ve kabul kapıları

| Sıra | Somut çıktı | Bitmiş sayılma koşulu | Durum |
| --- | --- | --- | --- |
| 1 — Yetki temelini tamamlama | Bölüm başkanının kendi bölümüne danışman ataması; eski atamayı tarihli saklama | Başka bölüm/rol atama yapamaz; danışmanın öğrenci kapsamı yeni atamaya göre değişir; işlem denetlenir | Temel akış uygulandı; çoklu danışmanla tarih/geçiş entegrasyon testi sırada |
| 2 — Aylık plan yaşam döngüsü | Taslak → gönderildi → onaylandı/düzeltme istendi; yetkili karar kaydı | Öğrenci onaylı planı değiştiremez; geçmiş ay ve değişiklikler korunur; durum ekranda ve veritabanında aynıdır | Temel akış uygulandı; eşzamanlı düzenleme koruması ve uçtan uca SQL testi sırada |
| 3 — Plan kuralları | Yarım gün, tatil, ders beyanı, haftalık alt/üst sınır ve düzenleme penceresi | Yetkili birimce doğrulanmış parametreler hem arayüzde hem sunucuda uygulanır; sınır testleri geçer | Demo varsayımları uygulandı; kurum doğrulaması bekliyor |
| 4 — İzin | Talep, karar, dönemsel hak hareketi ve uyarılar | Ret/onay bakiyeyi doğru etkiler; işlem geçmişi ve rol sınırları test edilir | İlk uçtan uca sürüm uygulandı; kurum kuralı ve SQL entegrasyon senaryoları sırada |
| 5 — QR devam | Kısa ömürlü kod, plan/izin kontrolü, mükerrer kayıt engeli, gerekçeli düzeltme | Süresi dolmuş veya tekrar kullanılan kod reddedilir; plan-gerçekleşen ayrımı korunur | Planlandı |
| 6 — Görev ve rapor | Danışman görev/değerlendirme, yetkili aylık/yıllık rapor ve CSV | Ekran/CSV toplamları aynı SQL kaynağıyla eşleşir; kapsam dışı veri görünmez | Planlandı |
| 7 — Teslim güvenliği | Test matrisi, yedekleme/geri yükleme, kurulum ve kullanım kılavuzu | Kurgusal veriyle uçtan uca demo ve geri yükleme denemesi başarılı | Planlandı |

İlk sıradaki danışman ataması, zaten var olan tarihli `AdvisorAssignment` tablosunu kullanır; yeni şema gerektirmez. Rol ve bölüm doğrulaması yalnızca arayüzde değil sunucu tarafında da yapılır. Yarım gün, izin ve QR için mevzuat/kurum kararları kesinleşmeden gerçek hakediş veya idari karar üretilmez. Her sıranın sonunda otomatik test, canlı akış kontrolü ve görünür değişiklik varsa Figma eşitlemesi yapılır.

**Aylık plan prototip kararı (2026-10-22):** Gönderim için ayda en az bir planlı gün gerekir. İnceleme yetkisi geçici olarak fakülte yönetimi rollerindedir; kesin onay makamı kurumla doğrulanmalıdır. `Draft` ve `NeedsRevision` düzenlenebilir, `Submitted` ve `Approved` kilitlidir. Düzeltme gerekçesi ve saat değişimlerinin önceki/sonraki değerleri `AuditEvent` içinde saklanır; resmî hakediş/puantaj üretilmez. Diğer planlama sınırları aşağıdaki geçici varsayımlarla çalışır.

**Geçici planlama varsayımları (2026-10-22):** Kullanıcı onayıyla, resmî kural iddiası olmaksızın `ProgramSetting` içinde sürümlü demo değerleri tanımlandı: tam gün 450 dk, yarım gün 225 dk, haftada en çok 3 farklı tarih ve 1350 dk, çalışma içeren her haftada gönderim için en az 450 dk; boş haftalar zorunlu değil. Saat aralığı 08.00–20.00, hafta sonu kapalı, geçmiş ay kapalı, içinde bulunulan ay ve bir sonraki ay açık. `BlockedDates` ayarı virgülle ayrılmış `yyyy-MM-dd` tarihleri kabul eder; gerçek tatil takvimi bağlı değildir ve varsayılan liste boştur. Kurum kararında yarım günün gün sayımına etkisi, asgari süre, tatiller, açılma-kapanma günleri ve onay makamı yeniden doğrulanmalıdır. Bu değerler gerçek hakediş/puantaj üretmez.

**İzin akışı ilk sürüm (2026-10-22):** `LeaveRequests` ve `LeaveBalanceMovements` SQL Server tabloları dönem/katılım kaydına bağlandı. Öğrenci yalnızca kendi aktif döneminde, onaylı aylık plandaki henüz geçmemiş tek bir çalışma günü için talep açabilir. Aynı günün açık/onaylı tekrarları engellenir. Fakülte yönetimi rolü onay veya gerekçeli ret verir; onay bir günlük negatif hareket, ret sıfır hareket üretir. Bakiye açılış ve kullanım hareketlerinden hesaplanır; bekleyen talepler bakiyeyi düşürmez fakat yeni talep kullanılabilirliğinde ayrılır. `Leave.OpeningDays=10` ve `Leave.LowBalanceWarningDays=2` sürümlü demo ayarlarıdır; sağlık raporu, saatlik/yarım günlük izin, iptal-iade, dönem devri ve gerçek onay makamı henüz yoktur. Öğrenciye sağlık tanısı veya hassas veri girmemesi söylenir. Bu akış resmî hak/izin kararı yerine geçmez.

**İzin testi ve tam gün sınırı:** Bu demo sürümünde izin yalnızca `DayPart=Full` plan günü için açılır; yarım gün, bir tam gün bakiyesini tüketmez. SQL Server entegrasyon testi ayrı ve benzersiz bir `KampusIskurLeaveTest_*` veritabanı oluşturup yalnızca onu temizler; `ISKUR_SQL_TEST_CONNECTION` sağlandığında talep, rol, onay, ret ve bakiye kalıcılığı sınanır. Gerçek uygulama veritabanı testte kullanılmaz.
