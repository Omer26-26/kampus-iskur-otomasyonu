# İŞKUR Otomasyonu Vize Teslimi

## Amaç ve kapsam

Bu çalışma, Teknoloji Fakültesi İŞKUR Gençlik Programı öğrencilerinin kayıtlarını ve aylık çalışma planlarını izleyen bir bitirme projesi prototipidir. Vize kapsamı, kurgusal öğrenci kayıtlarının ilişkisel veritabanında saklanması, arayüzden eklenip güncellenmesi, ay/yıl ve bölüm/danışman ölçütleriyle görüntülenmesi ve öğrencinin kendi planını oluşturup yeniden açabilmesidir. Gerçek üniversite SSO, SÜMOB ve İŞKUR servisleri bağlı değildir; gerçek kişisel veri girilmez.

## Vize kabul ölçütleri

| Ölçüt | Durum | Gösterim |
| --- | --- | --- |
| Öğrenci ve personel için rol bazlı giriş | Çalışıyor; yalnızca geliştirme ortamında demo hesapları | Öğrenci ile personel menü/URL ayrımı |
| İlişkisel veritabanı ve test verisi | Çalışıyor | Yerel SQLite dosyası, EF Core şeması ve kurgusal kayıtlar |
| Öğrenci ekleme, görüntüleme, güncelleme | Çalışıyor | Yönetici Öğrenciler → Ekle → Detay → Düzenle |
| Bölüm, danışman, ay, yıl, ad/numara filtresi | Çalışıyor | Yönetici Öğrenciler ekranındaki GET filtreleri |
| Öğrenci profili | Çalışıyor | Öğrenci Profilim, telefon güncelleme |
| Aylık çalışma planı | Çalışıyor | Öğrenci Ders ve Çalışma Planım, hafta görünümü ve aylık kayıt özeti |
| Plan kaydının yeniden açılması | Çalışıyor | Sayfa yenileme ve uygulama yeniden başlatma sonrası aynı kayıt |
| ER diyagramı ve iş akışları | Bu belgede | Aşağıdaki şema ve süreçler |
| İzin, dinamik QR, görev/değerlendirme | Tasarım düzeyi | Vize sonrası veri modeli ve ekran taslakları |
| Gerçek kimlik ve kurum entegrasyonları | Vize sonrası | SSO/SÜMOB erişimi ve kurumsal onay bekleniyor |

## Çalıştırma ve veri saklama

`dotnet run` geliştirme profilinde çalıştığında EF Core, `App_Data/iskur-vize.db` dosyasını ilk açılışta oluşturur ve yalnızca veritabanı boşsa kurgusal örnek kayıtları ekler. Dosya `.gitignore` kapsamındadır. Kayıtlar uygulama yeniden başlatıldığında korunur. Kurumsal/üretim hedefi SQL Server'dır; ilk SQL Server migration'ı `Data/Migrations` altında korunmuştur. Bu makinede erişilebilir SQL Server örneği olmadığı için vize demosu SQLite ile yapılır. İki sağlayıcının aynı anda çalışan migration zinciri olduğu iddia edilmez: SQLite yerel demosu `EnsureCreated`, SQL Server dağıtımı migration kullanır. `Database:UseSqlServerInDevelopment=true` ayarı, hazır SQL Server üzerinde geliştirme testine geçmek içindir; bu durumda şemanın ayrıca migration ile kurulması gerekir.

## Kullanıcı rolleri ve işlemler

| Rol | Vizede çalışan kapsam | Final hedefi |
| --- | --- | --- |
| Öğrenci | Kendi profilini görme/telefonu düzenleme, kendi aylık planına gün ekleme, saat güncelleme/kaldırma | İzin talebi, devam kaydı, görev görüntüleme |
| Danışman öğretim elemanı | Yalnızca atanmış öğrencilerini listeleme ve detay görme | Görev, not ve değerlendirme, devam bildirimi |
| Bölüm başkanı | Yalnızca bölümündeki öğrencileri listeleme ve düzenleme | Tarihli danışman ataması/değişikliği, bölüm raporu |
| Fakülte sekreterliği | Öğrenci listesini yönetme, demo başvuru inceleme ekranı | İzin ve puantaj süreçleri, gerekçeli düzeltme |
| Dekanlık | Fakülte genelinde kayıt görüntüleme/yönetme | Onay ve üst düzey raporlar |

`Coordinator` rolü önceki prototipin yerel demo yönetici hesabıdır. Yetki, yalnızca menüde değil controller ve öğrenci sorgusunda da uygulanır. Danışman ve bölüm başkanı başka kapsamın öğrenci detayını doğrudan URL ile açamaz. Başvuru ve genel yönetim ekranları yalnızca fakülte yetkilerine açıktır. Gerçek kullanımda görev ayrımı ve hesap doğrulaması kurumla yeniden kararlaştırılmalıdır.

## Vize kapsamındaki veri modeli

```mermaid
erDiagram
    Department ||--o{ AppUser : belongs_to
    Department ||--o{ StudentProfile : studies_in
    AppUser ||--o| StudentProfile : has
    StudentProfile ||--o{ ProgramParticipation : joins
    WorkUnit ||--o{ ProgramParticipation : hosts
    ProgramParticipation ||--o{ AdvisorAssignment : assigned
    AppUser ||--o{ AdvisorAssignment : advisor
    ProgramParticipation ||--o{ MonthlyWorkPlan : plans
    MonthlyWorkPlan ||--o{ PlannedWorkDay : contains
    AppUser ||--o{ AuditEvent : acts

    Department { uuid Id PK string Code UK string Name }
    AppUser { uuid Id PK uuid DepartmentId FK string Email UK string Role }
    StudentProfile { uuid Id PK uuid UserId FK uuid DepartmentId FK string StudentNumber UK }
    WorkUnit { uuid Id PK string Name }
    ProgramParticipation { uuid Id PK uuid StudentProfileId FK uuid WorkUnitId FK string TermCode }
    AdvisorAssignment { uuid Id PK uuid ProgramParticipationId FK uuid AdvisorUserId FK date StartDate date EndDate }
    MonthlyWorkPlan { uuid Id PK uuid ProgramParticipationId FK int Year int Month string Status }
    PlannedWorkDay { uuid Id PK uuid MonthlyWorkPlanId FK date Date time StartTime time EndTime }
    AuditEvent { uuid Id PK uuid ActorUserId FK string Action string EntityId }
```

`ProgramParticipation(StudentProfileId, TermCode)` ve `MonthlyWorkPlan(ProgramParticipationId, Year, Month)` benzersizdir. Böylece aynı öğrenci için farklı dönem/ay/yıl kayıtları birbirine karışmaz. `PlannedWorkDay(MonthlyWorkPlanId, Date)` de aynı plana aynı günü iki kez eklemeyi engeller. İlişkiler EF Core `DbContext` içinde PK/FK ve kısıtlarla tanımlıdır. `ProgramSetting` kural değerlerini tarih aralığına göre sürümlemek için şemada bulunur.

## İş akışları

1. **Öğrenci kaydı:** Yetkili personel formdan kurgusal öğrenci ve bölüm/birim seçer → sunucu e-posta/numara benzersizliğini ve bölüm kapsamını doğrular → `AppUser`, `StudentProfile`, `ProgramParticipation`, `AuditEvent` birlikte kaydedilir → detay sayfası veritabanından yeniden okunur.
2. **Aylık plan:** Öğrenci tarih ve saat seçer → sunucu aktif katılım, 7,5 saat, 08.00–20.00, ders çakışması ve haftada en fazla 3 gün kuralını denetler → ilgili yıl/ay için `MonthlyWorkPlan` taslağını açar veya bulur → `PlannedWorkDay` kaydeder → haftalık takvim ve aylık özet aynı veriden okunur. Saat değişikliği ve kaldırma da kayıt sahipliği ve taslak durumuna bağlıdır.
3. **Danışman ataması:** Bölüm başkanı kendi bölümünden öğrenci seçer → mevcut atamanın `EndDate` değeri kapatılır → yeni `AdvisorAssignment` başlangıç tarihiyle açılır → danışman yalnızca aktif atamalarını görür. Şema ve erişim kapsamı hazır; atama formu vize sonrası.
4. **İzin:** Öğrenci gerekçeli talep açar → sekreterlik/dekanlık karar verir → izin bakiye hareketi ve denetim kaydı oluşur → devam ekranına yansır. Vizede tasarım düzeyinde; otomatik hak hesabı yapılmaz.
5. **Devam:** Yetkili belirli birim/tarih için kısa ömürlü QR oturumu açar → öğrenci geçerlilik süresinde okutur → mükerrer kayıt ve plan/kapsam kontrol edilir → giriş/çıkış kaydı tutulur → gerekçeli manuel düzeltme ayrı izlenir. Vizede tasarım düzeyinde; mevcut devam ekranı örnektir.
6. **Rapor:** Yetkili kendi kapsamı için ay/yıl/bölüm seçer → plan ve gerçekleşen devam ayrı kaynaklardan hesaplanır → özet ve dışa aktarım aynı sorguya dayanır. Vizede öğrenci listesindeki plan gün sayısı gerçektir; genel rapor ekranı örnektir.

## Vize sonrası modüllerin önerilen veri yapısı

Bu tablolar henüz migration'a eklenmedi; tasarım kararı ve güvenlik kuralları netleştikten sonra uygulanacaktır.

| Modül | Önerilen tablolar ve ana ilişkiler | Ekran taslağı |
| --- | --- | --- |
| İzin | `LeaveRequest(Id PK, ProgramParticipationId FK, StartDate, EndDate, Type, Status, DecisionByUserId FK, DecisionAt)`; `LeaveMovement(Id PK, ProgramParticipationId FK, RequestId FK, MinutesDelta, RecordedAt)` | Öğrenci: bakiye + yeni talep + geçmiş; sekreterlik: bekleyenler + gerekçeli karar |
| Dinamik QR devam | `QrSession(Id PK, WorkUnitId FK, Date, NonceHash, ExpiresAt, CreatedByUserId FK)`; `AttendanceRecord(Id PK, SessionId FK, ProgramParticipationId FK, ScanAt, Type, Status)` | Birim: süre sayacı/yenilenen kod; öğrenci: okutma sonucu; yetkili: düzeltme geçmişi |
| Görev/değerlendirme | `AdvisorTask(Id PK, ProgramParticipationId FK, AdvisorUserId FK, DueAt, Status, Description)`; `TaskEvaluation(Id PK, TaskId FK, EvaluatorUserId FK, Score, Note, EvaluatedAt)` | Danışman: atanmış öğrenciler ve görev kartları; öğrenci: kendi görevleri/durumları |
| Rapor ve dışa aktarma | Kaynak plan/devam/izin tabloları; `ReportExport(Id PK, ActorUserId FK, FilterJson, CreatedAt)` | Ay/yıl ve bölüm filtreleri, planlanan-gerçekleşen karşılaştırması, CSV |

## Temel ekran haritası

- `Account/Login`: öğrenci/personel test girişi.
- `Student/Profile`: veritabanı profilini okuma ve telefon güncelleme.
- `Student/Schedule`: haftalık takvim üzerinden aylık planın ekleme/güncelleme/kaldırılması ve aylık özeti.
- `Coordinator/Students`: veritabanı öğrenci listesi ve ad/numara, bölüm, danışman, ay/yıl filtresi.
- `Coordinator/CreateStudent`, `EditStudent`, `StudentDetail`: kayıt oluşturma, güncelleme ve yeniden görüntüleme.
- İzin, QR, görev ve tam rapor ekranları final kapsamındaki ekran taslaklarıdır; bugünkü görsel demo ekranları gerçek iş akışı sayılmaz.

## Vize sunumunda canlı demo sırası

1. `dotnet run` ile uygulamayı aç; `yonetici@selcuk.edu.tr` ve demo şifresiyle personel olarak gir.
2. Öğrenciler ekranında bölüm ve danışman filtrelerini göster. Kurgusal yeni öğrenci ekle, detayını aç, adını/telefonunu değiştir, ay/yıl filtresiyle kaydı tekrar bul.
3. Çıkıp `elif.yilmaz@ogr.selcuk.edu.tr` ile öğrenci olarak gir. Profilde telefonu değiştir; çalışma planına uygun bir gün ekle, saatini güncelle ve aylık özeti göster.
4. Uygulamayı durdurup yeniden başlat. Aynı öğrenci ve plan kayıtlarının durduğunu göster; `App_Data/iskur-vize.db` dosyasının varlığını ve ER diyagramındaki ilişkilerini açıkla.
5. İzin, dinamik QR, görev ve gerçek raporların tasarım düzeyinde kaldığını; ödeme ekranının tahmin olduğunu ve SÜMOB derslerinin örnek olduğunu açıkça belirt.
