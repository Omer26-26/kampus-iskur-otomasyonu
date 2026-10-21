# Teknoloji Fakültesi İŞKUR Otomasyonu Geliştirme Planı

Bu plan, `iskur.docx` içindeki işleyiş gereksinimlerini mevcut ASP.NET Core MVC prototipine uygulamak için hazırlanmıştır. Hedef, örnek ekranları gerçek veriye dayanan, rol sınırları test edilmiş ve geçmiş kayıtları koruyan bir bitirme projesine dönüştürmektir. Aşağıdaki süreler öneri niteliğindedir; ders takvimine göre ayarlanabilir.

## 1. Mevcut durum ve hedef farkı

| Alan | Şu an | Hedef |
| --- | --- | --- |
| Kullanıcı rolleri | Öğrenci ve genel yönetici için geliştirme ortamına özel demo girişi | Öğrenci, danışman, bölüm başkanı, dekanlık/fakülte sekreterliği için ayrı yetki kapsamları |
| Veri saklama | Çalışma planı bellekte; başvuru ve belgeler yerel JSON/dosyada; birçok ekran sabit örnek verili | SQL Server üzerinde ilişkisel, dönem/ay bazlı ve geçmişi korunmuş kayıtlar |
| Çalışma planı | Haftalık görünüm, otomatik örnek vardiyalar, yalnızca 7,5 saatlik tam gün | Aylık plan, belirlenmiş düzenleme aralığı, haftada 1–3 gün, yarım gün, tatil/ders kontrolleri, onay ve değişiklik geçmişi |
| Devam ve izin | Görsel/demo ekranlar | Süresi dolan dinamik QR ile devam, izin talebi/onayı, hak bakiyesi, uyarılar ve düzeltme kaydı |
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

## 6. İlk geliştirme paketi

Bir sonraki kodlama adımı **aşama 0 ve 1'in temeli** olmalı: rol/yetki matrisi, veri modeli, `DbContext`, ilk migration, kurgusal seed verisi ve öğrenci profilinin veritabanından okunması. Böylece sonraki modüller sabit ekran verisini kopyalamak yerine aynı güvenilir kaynağa bağlanabilir.
