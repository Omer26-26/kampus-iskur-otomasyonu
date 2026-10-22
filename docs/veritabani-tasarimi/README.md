# İŞKUR Otomasyonu — İlişkisel Veritabanı Tasarımı

**Tarih:** 21 Ekim 2026 · **Platform:** SQL Server / EF Core 9  
**Kapsam:** vizeye kadar öğrenci, bölüm, kullanıcı, danışman ataması ve aylık plan; sonraki aşama için izin, devam ve görev veri yapıları.

## 1. Teslim dosyaları

| Dosya | İçerik |
|---|---|
| [index.html](index.html) | Çevrimdışı açılabilen ER ve alan inceleme sayfası |
| [veri-sozlugu.md](veri-sozlugu.md) | Fiziksel SQL şemasından üretilen 22 tablonun tüm alanları, SQL tipleri, PK/FK, NULL, indeks ve CHECK bilgileri |
| [er-temel.svg](er-temel.svg) | Vize kapsamındaki tablolar ve kimlik/katılım ilişkileri |
| [er-sonraki-moduller.svg](er-sonraki-moduller.svg) | İzin, devam, QR, görev, değerlendirme ve bildirim ilişkileri |
| [er-diyagrami.mmd](er-diyagrami.mmd) | Bu kapsamın bütün fiziksel ilişkilerini içeren düzenlenebilir Mermaid ER kaynağı |
| [ornek-sorgular.sql](ornek-sorgular.sql) | Aynı öğrencinin ay/yıl/dönem ayrımı ve geçmiş danışman sorguları |
| [sql-test-sonucu.txt](sql-test-sonucu.txt) | Gerçek SQL Server üzerinde 32 şema/veri kontrolünün sonucu |

Ana DDL ve çalıştırma araçları: `Data/local-application-schema.sql`, `Data/local-staff-schema.sql`, `docs/program-migration.sql`, `docs/legacy-relational-migration.sql`, `Data/program-relational-integrity.sql`, `Data/legacy-key-widths.sql`; `tools/Initialize-LocalDatabase.ps1`, `tools/Test-DatabaseDesign.ps1`, `tools/Export-DatabaseDesign.ps1`, `tools/Render-DatabaseEr.py`, `tools/Render-DatabaseDesign.ps1`.

## 2. Tasarım ilkeleri

1. **Kalıcı öğrenci kimliği:** `ProgramProgramStudent.Id` değişmeyen GUID anahtarıdır. Öğrenci no/T.C./e-posta benzersizdir; kişi verileri her ay için tekrar oluşturulmaz.
2. **Hesap ile program profili ayrıdır:** `Students` giriş hesabıdır. `StudentAccountLink` hesabı program profiline ve mevcut arşiv üyesine bağlar. Hesap açmak katılım tarihi üretmez.
3. **Katılım dönemi ayrı bir varlıktır:** Bir öğrencinin farklı yıllarda birden çok `ProgramParticipation` kaydı olabilir. Başlangıç/bitiş ve danışman/birim o katılıma bağlanır.
4. **Aylık plan döneme aittir:** Plan anahtarı GUID; iş anahtarı **`ParticipationId + Year + Month`** birleşimidir. Aynı katılıma aynı ay/yılda ikinci plan eklenemez. Yıl alanı atlanarak yalnız ay numarasıyla raporlanmaz.
5. **Geçmiş hareketler silinmez:** Atamada From/Until, görevde ayrı değerlendirme satırları, planlarda profil anlık görüntüsü ve işlemlerde audit kaydı tutulur. Kullanıcıyı pasifleştirmek geçmiş FK'leri bozmaz.
6. **Genişleme çocuk tablolarla yapılır:** İzin, görev ve bildirim katılıma; devam plan gününe bağlanır. Yeni modül için öğrenci veya plan tablosuna tekrarlanan ay sütunları eklenmez.
7. **Kısıtlar veritabanındadır:** PK, FK, benzersiz indeks ve CHECK kontrolleri yalnız arayüz doğrulamasına bırakılmaz. Kayıt kapsamı/rol, haftalık gün sınırı ve işlem yetkisi gibi iş kuralları ayrıca sunucuda kontrol edilir.

## 3. Vizeye kadar oluşturulmuş temel tablolar

| Tablo | PK / iş anahtarı | Başlıca alanlar | İlişki / gerekçe |
|---|---|---|---|
| `ProgramProgramDepartment` | `Id`; UNIQUE(Faculty,Name) | Faculty nvarchar(200), Name nvarchar(150), Active bit | Bir bölüm, çok sayıda öğrenci |
| `ProgramProgramStudent` | `Id`; StudentNo, TcNo, Email ayrı UNIQUE | Name, DepartmentId, Faculty, Department, Phone, Iban, RegistrationYear, Active | DepartmentId → bölüm; kalıcı kişi profili |
| `Students` | `Id`; StudentNo, TcNo, StudentEmail UNIQUE | Parola özeti, ad/soyad, akademik/iletişim alanları, CreatedAt, LastLogin | Öğrenci giriş hesabı; program katılımından ayrı |
| `Staff` | `Id`; Username UNIQUE | FullName, PasswordHash, PasswordSalt, Role, Faculty, Department, IsActive | Personel hesabı; atama ve kararların kimlik kaynağı |
| `StudentAccountLink` | `AccountId` aynı zamanda FK | ProgramStudentId, MemberId | Students / ProgramProgramStudent / LegacyMember arasında üç fiziksel FK |
| `ProgramParticipation` | `Id` | StudentId, Start, End, AdvisorId, UnitId, Unit, Decision | Öğrenci, çalışma birimi ve danışmana FK; birden çok katılım dönemi |
| `ProgramAdvisorAssignment` | `Id` | ParticipationId, AdvisorId, From, Until | Katılım ve personel FK; tarihli danışman geçmişi |
| `ProgramMonthlyPlan` | `Id`; UNIQUE(ParticipationId,Year,Month) | Year int, Month int, State, ChangedAt, ApprovedBy, Explanation, ProfileSnapshot | Katılıma ve onaylayan personele FK |
| `ProgramPlannedDay` | `Id`; UNIQUE(PlanId,Date) | Date date, Slot, Hours decimal(9,2), HasClass | Aylık planın tam/yarım çalışma günleri |
| `ProgramPlanExcludedDay` | `Id`; UNIQUE(PlanId,Date) | Date, Reason | Beyan edilen sınav/dışlama günü |
| `ProgramProgramWorkUnit` | `Id`; UNIQUE(Faculty,Name) | Faculty, Name, Active | Çalışma birimi kataloğu |
| `LegacyMember` | `Id`; TcNo ve StudentNo UNIQUE | Mevcut üye kimliği ve temel profil | Arşivle uyum bağlantısı; yeni kişi kabul edilmez |

`DepartmentId`, geçmiş uyumluluk nedeniyle nullable'dır. Fakülte/bölüm metinleri mevcut ekranlar ve kapsam sorguları için korunur. Katalog ilişkisi bulunan kayıtta FK geçersiz bir bölüm kimliğini reddeder. `Staff` kapsamı mevcut kodda fakülte/bölüm metinleriyle doğrulanır; personel → bölüm için henüz fiziksel bir `DepartmentId` FK varmış gibi gösterilmemiştir. Genişleme aşamasında bu metin kapsamını katalog kimliğine taşımak veri eşleştirmesi ve uygulama değişikliği gerektirir.

**Rol modeli:** Öğrenci `Students` hesabındadır. Danışman `ADVISOR`, bölüm başkanı `HEAD`, sekreterlik/dekanlık ortak `FACULTY` olarak `Staff` tablosundadır. `SUPER` teknik yöneticidir. Örnek veride sekreterlik ve dekanlık ayrı kullanıcı satırları, aynı yetki koduyla gösterilmiştir. Ayrı onay zinciri uygulandığı iddia edilmez.

**Parola saklama:** Öğrenci alanı açık parola değil, tuzlu `PBKDF2$...` biçiminde özettir. Personelde `PasswordHash` ve `PasswordSalt` ayrıdır. Test veri üreticisi de aynı özetleme biçimlerini kullanır.

## 4. Sonraki aşama modüllerinin veri yapıları

| Tablo | PK ve FK | Tasarlanan alanlar / geçmiş yaklaşımı |
|---|---|---|
| `ProgramProgramLeave` | Id; ParticipationId → katılım, ReviewedBy → Staff | Start/End, Type, Reason, State, Days decimal(9,2), AppliedAt, ReviewedAt, ReviewNote, DocumentPath/Name |
| `ProgramProgramAttendance` | Id; PlannedDayId → gün UNIQUE, WindowId → QR, CorrectedBy → Staff | At datetimeoffset, Hours decimal(9,2), Reason; gün başına tek devam |
| `ProgramQrWindow` | Id; CreatedBy → Staff | Faculty, Start/End datetimeoffset, Secret; süreli imzalı oturum |
| `ProgramProgramTask` | Id; ParticipationId → katılım, AssignedBy → Staff | Description, AssignedAt, Due date, Completed, CompletedAt |
| `ProgramTaskEvaluation` | Id; TaskId → görev, By → Staff | At, Note, Completed; her değerlendirme ayrı satır |
| `ProgramProgramNotice` | Id; ParticipationId → katılım, By → Staff | Date, Message, State, At; bölüm/dekanlık bildirim kaydı |
| `ProgramProgramAudit` | Id bigint IDENTITY | At, Actor, Action, Record, Detail; öğrenci/personel/aktarımı kapsayan metinsel işlem izi |
| `ProgramProgramPolicy` | Id | Günlük saat, izin/uyarı/eşik ve plan düzenleme parametreleri |
| `ProgramProgramHoliday` | Date | Name; tarihe göre tatil kaydı |
| `ProgramIntegrityHistory` | VersionId | AppliedAt; DbContext'ler arası fiziksel ilişki betiğinin sürümü |

İzin/devam/görev tabloları projede zaten bulunduğu için silinip tekrar tasarlanmamıştır; mevcut yapı belgelenmiş ve kullanıcı referansları güçlendirilmiştir. İleri aşama işlev geliştirmesi mevcut kayıtlar korunarak devam edebilir.

`ProgramProgramAudit.Actor` tek bir kullanıcı türüne bağlı değildir; bu alanın tek tip Staff FK'si olduğu varsayılmaz. Kullanıcı bazlı işlem yetkisi uygulama katmanında doğrulanır. Mevcut başvuru/evrak (`Applications`, `ApplicationDocuments`, `Units`) ve ayrıntılı eski puantaj tabloları ayrıca varlığını sürdürür; bu teslimin 22 tablolu program/kimlik ER görünümüne tamamı dahil edilmemiştir.

## 5. Anahtarlar ve veri bütünlüğü

| Kontrol | Fiziksel karşılığı |
|---|---|
| Aynı öğrencinin tekrarlanmaması | Profilde öğrenci no, T.C. ve e-posta için ayrı UNIQUE indeksler |
| Bir katılımda tek aylık plan | UNIQUE(ParticipationId,Year,Month) |
| Bir planda tek günlük satır | UNIQUE(PlanId,Date) |
| Tek devam | PlannedDayId UNIQUE |
| Geçerli ay/yıl | Month 1–12; Year 2000–2100 CHECK |
| Geçerli katılım tarihleri | End NULL veya End ≥ Start CHECK |
| Geçerli atama geçmişi | Until NULL veya Until ≥ From CHECK |
| Geçerli saatler | Plan günü >0 ve ≤12; gerçekleşen saat ≥0 ve ≤12 CHECK |
| İzin tarih/süre alanları | End ≥ Start ve Days ≥0 CHECK |
| Personel kayıtlarının korunması | 9 etkin, doğrulanmış FK; ON DELETE NO ACTION |
| Dönem/yıl sorgusu | Year,Month,ParticipationId; StudentId,Start; ParticipationId,From indeksleri |

İlişkisel FK, kişinin “danışman rolünde ve aynı bölümde” olduğunu tek başına kanıtlamaz; bu kontrol `ProgramController.Assign` ve `ProgramAccess` tarafından yapılır. Plan gününün planın ayına ait olması ve komşu ay dahil haftalık sınır gibi çapraz satır iş kuralları da servis katmanındadır. Tablolara serbest SQL yazma yetkisi son kullanıcılara verilmemelidir.

**Silme politikası:** Program modülü çocuk ilişkileri geçmişi korumak için Restrict/NO ACTION kullanır. Eski başvuru belgeleri gibi diğer modüllerin farklı davranışları bu tasarımla topluca değiştirilmemiştir. Öğrenci veya personel kaydını fiziksel silmek yerine uygun pasifleştirme ve dönem sonlandırma süreçleri kullanılır.

## 6. Aynı öğrenciye ait ay/yıl ve dönem ayrımı

Test öğrencisi `990000101` için:

| Katılım ID sonu | Katılım dönemi | Plan yılı | Plan ayı | Gün sayısı | Saat |
|---|---|---|---|---|---|
| 0001 | 01.09.2025–31.07.2026 | 2025 | 10 | 2 | 11,25 |
| 0001 | 01.09.2025–31.07.2026 | 2025 | 11 | 2 | 11,25 |
| 0002 | 01.09.2026–devam | 2026 | 10 | 2 | 11,25 |
| 0002 | 01.09.2026–devam | 2027 | 1 | 2 | 11,25 |

2025 toplamı 22,50; 2026 toplamı 11,25; 2027 toplamı 11,25 saattir. Ekim 2025 ve Ekim 2026, ay numarası aynı olsa da farklı planlardır. Aynı öğrenciye farklı katılım dönemlerinde aynı takvim ayı için kayıt gerekmesi durumunda dönemi de sorgulamak gerekir; öğrenci+yıl+ay tek başına planın PK'si değildir.

`ornek-sorgular.sql`, öğrenci → katılım → aylık plan → plan günü zincirini kullanır. Geçmiş danışmanlar `ProgramAdvisorAssignment` tarih aralığından bulunur. Aylık rapor güncel öğrenci adını değil `ProfileSnapshot` içindeki tarihsel adı kullanabilir. Plan gününün `Hours` değeri saklandığından sonraki günlük saat parametresi değişikliği geçmiş gün saatini yeniden yazmaz.

**Genişleme notu:** Genel izin limiti gibi `ProgramProgramPolicy` değerleri şu anda tekil güncel parametrelerdir. Tüm geçmiş yıllar için o dönemin politika sürümüne dayalı bakiye raporu istenirse tarihli politika sürümü/snapshot eklenmelidir. Böyle bir sürümleme bugün uygulanmış kabul edilmez.

## 7. Kurulum ve örnek test verisi

```powershell
# Boş / mevcut veritabanında yalnız eksik şema ve doğrulanmış ilişkiler:
./tools/Initialize-LocalDatabase.ps1 -Server localhost -Database IskurOtomasyonuDb

# Kurgusal veriler yalnız ayrı test veritabanına eklenir:
./tools/Test-DatabaseDesign.ps1 -Database IskurVerification_DatabaseDesign_20261021

# Fiziksel şemadan alan sözlüğü ve ER kaynağı üret:
./tools/Export-DatabaseDesign.ps1
./tools/Render-DatabaseDesign.ps1
```

Örnek veriler: 2 bölüm, 1 çalışma birimi, 1 öğrenci hesabı/profili/arşiv üyesi, 6 personel hesabı (teknik yönetici, sekreterlik, dekanlık, başkan, güncel ve önceki danışman), 2 katılım, 3 atama geçmişi, 4 aylık plan, 8 çalışma günü, 1 sınav günü, 1 izin, 1 QR oturumu/devam, 1 görev, 2 değerlendirme ve 1 bildirim.

Test kimlikleri kurgusaldır; e-postalar `example.invalid` alanındadır. T.C./telefon/IBAN alanları gerçek kişi veya ödeme bilgisi değildir. Test hesaplarının ortak parolası yalnız bu izole veri setinde `DatabaseDesign-Only-2026!` değeridir. Önceki danışman pasiftir. Gerçek yerel hesaplar değiştirilmemiştir.

Bu veri seti **şema ve ilişkiler örneğidir**; her uygun haftayı kapsayan gerçek çalışma planı veya kurumsal kabul verisi değildir. Plan iş kuralları ayrı çekirdek testlerle sınanır. Seed tekrar çalıştırıldığında mevcut örneği silmez/yeniden yazmaz. Negatif testlerdeki denemeler transaction ile geri alınır.

## 8. Uygulanan değişiklikler ve doğrulama

- Var olan EF tabloları, kimlik bağlantıları ve bileşik aylık anahtar korundu.
- Programdaki 9 personel referansı gerçek `Staff.Id` yabancı anahtarlarıyla tamamlandı. Önce yetim referans taraması yapılır; belirsiz eski kullanıcıyı uydurmak veya tarihi veriyi silmek yerine betik hata verip transaction'ı geri alır.
- Arşivde SQL Server anahtar uzunluğu uyarısına yol açan alanlar EF migration ile düzeltildi: LegacyMonth.Month nvarchar(7), LegacyMonth.Faculty ve LegacyCompletion.Faculty nvarchar(200). Değer uzunluğu ön kontrolü uyuşmazlıkta geçişi durdurur; kesme yapılmaz. Birincil anahtar bağımlılığı geçiş sırasında açıkça kaldırılıp aynı anahtarla yeniden kurulur.
- Tarih sorguları için üç indeks ve danışman atama tarih CHECK'i eklendi. Yeni kurulum aracına güçlendirme betiği dahil edildi.
- Betik DbContext'ler arası fiziksel FK'lerin yetkili kaynağıdır; bu FK'ler program EF modelinde olmayan navigation'lar varmış gibi gösterilmez. Yeni ortam kurarken yalnız `EnsureCreated` çalıştırmak bu SQL güçlendirmesinin yerine geçmez.
- Gerçek `IskurOtomasyonuDb` üzerinde önce COPY_ONLY + CHECKSUM yedek alınıp RESTORE VERIFYONLY ile doğrulandı; sonra ek ilişkiler/indeksler uygulandı. Örnek kayıtlar yalnız `IskurVerification_DatabaseDesign_20261021` içindedir.
- SQL Server: **32 kontrol başarılı.** Çekirdek regresyon: **72 kontrol başarılı.** Beş rolün **40 HTTP erişim kontrolü** başarılı. Derleme: **0 hata, 0 uyarı**. Çıktılar aynı klasörde tutulur.

## 9. İleri aşama ve açık kararlar

Sekreterlik/dekanlık rol ayrımı, personel kapsamının bölüm kimliklerine taşınması, tarihli politika sürümleri, resmi çıktı formatları ve kurum entegrasyonu daha sonraki tasarım kararlarıdır. Tablo PK'leri değiştirilmeden bu modüller FK ile eklenebilir. Bu teslim fiziksel QR kabulü veya canlıya dağıtım onayı değildir.


