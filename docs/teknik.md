# Teknik açıklama ve doğrulama

**Güncel yerel veri yolu:** `DataBackend:Mode=SqlServer` varsayılandır; eski başvuru/öğrenci/birim controller'ları `ISupabaseService` uyumluluk arayüzü üzerinden `SqlApplicationStore` kullanır. Bulut istemcisi SQL modunda oluşturulmaz. `LegacySqlImporter`, var olan yerel kimlikleri korur; dört eski modül tablosu `Data/local-application-schema.sql` ile kurulur. Aşağıdaki önceki mimari açıklaması tarihsel başlangıcı anlatır. Ayrıntılı güncel harita `supabase-bagimlilik-haritasi.md` dosyasındadır.

## Mevcut mimari ve eklenen modül

Uygulama .NET 9, ASP.NET Core MVC/Razor, EF Core SQL Server, OpenXML ve Supabase .NET 8 kullanıyor. Yeni QR görseli QRCoder 1.7.0 ile sunucuda SVG olarak üretilir. QR içeriği üçüncü taraf bir QR resim servisine gönderilmez. Kullanım örneği [QRCoder'ın resmi renderer belgesine](https://github.com/Shane32/QRCoder/wiki/Advanced-usage---QR-Code-renderers) dayanır.

Önceki mimaride `SupabaseService` başvuru/öğrenci/birim için Supabase veya yerel JSON, `MemberService` katılımcılar için JSON, `AttendanceService` puantaj için JSON kullanır. `ApplicationDbContext` ve SQL şeması vardır; bu durum eski başvuruların tamamının MSSQL'de olduğu anlamına gelmez. Yeni `ProgramDbContext`, program süreçlerini ilişkisel tablolarda tutar. Eski modüller silinmedi; geçiş açık bir aktarım işlemidir.

`ProgramAccess` her istekte personeli SQL Staff kaydından doğrular ve tek kapsam sorgusu oluşturur. FACULTY fakülte, HEAD fakülte+bölüm, ADVISOR atama+fakülte kapsamındadır. STUDENT hesabı SQL'de doğrulanır ve `StudentAccountLink` üzerinden kendi program profiline bağlanır; oturumdaki T.C./numara metinlerine yetki kaynağı olarak güvenilmez. `ProgramController` alt kayıtları bu katılım sorgusuyla tekrar bağlar. İşlem yetkisi ayrıca kontrol edilir. `LegacyRoleFilter` yeni kısıtlı personel rollerinin eski geniş yönetim uçlarına ulaşmasını engeller ve hesap pasifleşmesini denetler.

`Models/ProgramModels.cs`, `Data/ProgramDbContext.cs`, `Services/ProgramRules.cs`, `Services/ProgramAccess.cs`, `Controllers/ProgramController.cs` ve `Views/Program` yeni modülün ana dosyalarıdır. `Data/ProgramMigrations` EF migration'larını, `docs/program-migration.sql` tekrar uygulanabilir SQL çıktısını içerir. Staff tablosunun mevcut verileri korunur; bölüm sütunu eklenir ve rol CHECK kısıtı dört iş rolü + teknik yönetici için genişletilir.

## İlişkiler

```mermaid
erDiagram
    ProgramDepartment ||--o{ ProgramStudent : okudugu_bolum
    ProgramStudent ||--o{ Participation : katilim_donemleri
    ProgramWorkUnit ||--o{ Participation : calistigi_birim
    Participation ||--o{ AdvisorAssignment : danisman_gecmisi
    Participation ||--o{ MonthlyPlan : ay_yil
    MonthlyPlan ||--o{ PlannedDay : tarihler
    MonthlyPlan ||--o{ PlanExcludedDay : sinav_istisnalari
    PlannedDay ||--o| ProgramAttendance : tekil_devam
    QrWindow ||--o{ ProgramAttendance : oturum
    Participation ||--o{ ProgramLeave : izinler
    Participation ||--o{ ProgramTask : gorevler
    ProgramTask ||--o{ TaskEvaluation : degerlendirme_gecmisi
    Participation ||--o{ ProgramNotice : bildirimler
```

21 Ekim 2026 veritabanı tasarım güncellemesiyle danışman/onaylayan/görevi atayan gibi dokuz personel referansı Staff tablosuna fiziksel FK ile bağlandı. DbContext'ler arası bu ilişkilerin kurulum kaynağı `Data/program-relational-integrity.sql` betiğidir; rol ve fakülte/bölüm yetkisi ayrıca uygulamada doğrulanır. Tam fiziksel alan ve ilişki dökümü `docs/veritabani-tasarimi/README.md` içindedir. Aynı öğrenciye T.C./öğrenci no/e-posta benzersiz indeksleri; aylık plana katılım+yıl+ay; güne plan+tarih; devama çalışma günü benzersiz indeksi uygulanır. Bitiş/başlangıç, ay aralığı ve saat sınırları CHECK kısıtlarıdır. Silmeler `Restrict` kullanır. Aylık rapor profil/birim anlık görüntüsünü kullanır; sonradan profil değişimi geçmiş rapor adını değiştirmez. Görev/danışman/izin değişiklikleri eski kaydı silmek yerine ayrı hareket veya audit üretir.

## Güvenlik ve işlem bütünlüğü

Yeni modülün mutasyonları POST ve antiforgery doğrulamalıdır. İzin çakışması, plan kaydı ve QR kayıtlarında seri hale getirilebilir işlem kullanılır. Tekil devam indeksi ek koruma sağlar. Geçersiz istemci alanları ve kayıt kapsamı hem denetlenir. PII, danışman/bölüm başkanı raporunda maskelenir; öğrenci kendi kaydını, fakülte yetkilisi kendi kapsamını görür. Yeni CSV çıktısı aynı rapor satırlarını kullanır; hücre formül başlangıçları kaçışlanır.

Öğrenci parolaları rastgele tuzlu PBKDF2-SHA256, 210.000 tur ile özetlenir; eski başarılı girişler kademeli dönüştürülür. Personelin önceki 100.000 turlu PBKDF2 biçimi uyumluluk için korunur. Açık örnek öğrenci hesaplarının kendiliğinden üretilmesi kaldırıldı. Eski JSON dosyası bozuksa sessizce boş veriye dönüştürülmez. Oturum HttpOnly/SameSite cookie kullanır, HTTPS yönlendirmesi vardır; production için TLS sonlandırma/proxy ve güvenli cookie ayarları dağıtım ortamında doğrulanmalıdır. Girişler IP başına dakikada 20 istekle sınırlıdır.

Yeni başvuru/izin belgeleri `App_Data` altında tutulur. Eski `/uploads` yolu statik sunulmaz; yönetici indirmesi kayıt kapsamını denetler. Dosya boyutu, uzantı ve magic byte kontrolleri kullanılır. Yeni izin belgeleri öğrenci ve fakülte yetkilisine özeldir. Eski uzak Supabase belge indirme/politika geçişi sınırlar dosyasında açıkça eksik gösterilmiştir.

## Test senaryoları

`Verification` mevcut projeyi referanslayan, hata durumunda sıfırdan farklı çıkan bir test çalıştırıcısıdır. Ek birim test altyapısı mevcut projede bulunmadığı için paket yükü küçük tutulmuştur. Bellekte SQLite ve aynı testlerin ayrı SQL Server veritabanında çalışması desteklenir. **Bunlar gerçek öğrenci kaydıyla çalıştırılmaz.**

Kontroller: boş/hatalı/mükerrer profil, haftada 1–3 tarih, tatil, ders beyanı/açıklama, düzenleme penceresi, yarım gün saatleri, izin durumları ve sağlık istisnası, uyarı, parola özeti, geçerli/bozuk/süresi bitmiş/tekrarlanan QR, öğrenci ve bölüm kapsamı, gerçek kayıt saatleri, yeni dönemde geçmiş, değerlendirme ve danışman geçmişi, API üzerinden görev ve devamsızlık bildirimi, izin başvuru/onay yetkileri, bakiye ve karar tekrarı, parametre güncellemesi, aylık plan/onay ve rapor/CSV sayısal tutarlılığı.

Testler önce iki gerçek farkı ortaya çıkardı: SQLite'ın ondalık CHECK karşılaştırması ve SQL Server'ın `7.50` biçimlendirmesi. İlki açık sayısal dönüşümle, ikincisi testte sayısal karşılaştırmayla düzeltildi. Geliştirme sırasında görülen başarısız çalıştırmalar başarı olarak raporlanmaz; son test çıktı dosyalarındaki sonuç geçerlidir.

Tarayıcıda dört rol, mobil QR tarama, tüm eski controller'ların kapsam denemeleri, dosya yükleme yarışları ve tam yedekten geri yükleme bu otomatik setin kapsamında değildir. Yeni modülün derlenmesi veya View dosyasının bulunması tek başına uçtan uca kabul sayılmamıştır.

