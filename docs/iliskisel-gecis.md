# İlişkisel veri geçişi

## Aktif depolar

SQL Server modunda giriş hesapları ve başvurular `Students`, `Staff`, `Applications`, `ApplicationDocuments`, `Units` tablolarındadır. Eski üye/puantaj servisleri de artık SQL kullanır. `members.json` ve `attendance.json` çalışma sırasında okunmaz veya yazılmaz. Kaynaklar ve geçiş öncesi yedekler geri dönüş için saklanır.

`LegacyMember`, `LegacyProfile`, `LegacyProfileDay`, `LegacyWeek`, `LegacyWeekDay`, `LegacyEntry`, `LegacyTraining`, `LegacyCompletion`, `LegacyMonth`, `LegacySnapshot`, `LegacyCell`, `LegacyChange`, `LegacyCorrection`, `LegacyWorkdayChange` eski ekranın ilişkisel kayıtlarıdır. Gün listeleri ve ay hücreleri JSON sütunlarına sıkıştırılmadan ayrı satırlardır. Tarihi ad, birim ve iletişim bilgileri kilitli ay anlık görüntülerinde korunur.

`StudentAccountLink` tablosu giriş hesabını, program profilini ve eski üye kimliğini yabancı anahtarlarla bağlar. Her hesap/program profili/üye yalnız bir kez bağlanabilir. Öğrenci erişimi oturumda taşınan T.C./numara metnine değil, veritabanında doğrulanan hesap bağlantısına dayanır. Yeni hesaplar ilk başarılı girişte de idempotent biçimde eşleştirilir; mevcut kayıtlar geçiş aracılığıyla topluca bağlanır.

## Katılım tarihleri ve geçmiş raporlar

Hesap açılışı programa kabul anlamına gelmez. Kaynakta başlangıç tarihi bulunmuyorsa sistem tarih üretmez. Bu profiller yetkilinin çalışma alanında başlangıç tarihi bekleyen listede yer alır. Kayıtlı bir başlangıç/bitiş tarihi varsa program katılımına aynen taşınır.

Eski gün durumları SQL puantaj arşivinde, Excel raporu dahil, salt okunur tutulur. Yeni aylık çalışma/saat raporları `/Program` üzerinden yürütülür. Eski kaynakta saat ölçümü bulunmadığından geçmiş çalışma işaretlerine tahmini saat yazılmaz. Arşiv raporu ile yeni saat raporu farklı kapsamları açıkça belirtir.

## Yeniden kurulum / aktarım

1. Uygulamayı durdurup SQL yedeğini ve kaynak dosyaları yedekleyin.
2. `tools/Initialize-LocalDatabase.ps1` eksik şemaları ve migration geçmişlerini kurar; demo kişi eklemez.
3. `ISKUR_IMPORT_SQL` bağlantısıyla doğrulama uygulamasının `--relational-import --source App_Data` komutu önizler. `--apply` eklenince seri işlem içinde aktarır ve bütün alanları tekrar okuyup karşılaştırır. Eksik kaynak dosyası boş kabul edilmez. Kimlik çakışmaları ve bilinmeyen alanlar aktarımı durdurur. Aynı kaynak tekrar kayıt üretmez; değiştirilmiş kaynak mevcut SQL verisinin üzerine yazmaz.
4. `--bridge-program` mevcut üyeleri program profillerine ve yalnız bilinen katılım tarihlerine eşler. `--link-accounts` giriş hesaplarını bu profillere bağlar. Birden fazla kişi için çakışan numara/T.C. otomatik birleştirilmez.

Puantaj güncellemeleri işlem ve SQL uygulama kilidi içinde yapılır. Bu geçiş, eski veri sözleşmesini korumak için puantaj kümesini tek işlemde yeniler; çok büyük veri hacimlerinde artımlı güncellemeye dönüştürülmesi performans iyileştirmesi olacaktır.

Dosya eklerinin ikili içerikleri özel dosya deposunda kalır; sahiplik ve dosya bilgileri SQL'dedir. Yedek dosyaları canlı veri kaynağı değildir.

## Bu bilgisayardaki sonuç

20 Ekim 2026 geçişinde kaynakta 1 üye ve 1 puantaj profili bulundu; geçmiş yoklama günü, eğitim, değişiklik, düzeltme veya kilitli ay yoktu. Kaynaktaki bütün üye/puantaj alanları SQL ile karşılaştırılarak doğrulandı. Kaynak dosyalar geçiş öncesi yedekleriyle aynı SHA256 değerlerinde kaldı. Tekrarlı aktarım kayıt üretmedi.

Mevcut durumda 4 giriş hesabı, 4 üye ve 4 program profili arasında 4 bağlantı vardır. Kimlik uyuşmazlığı 0; SQL CHECK/FK denetimi başarılıdır. Atakan Arslan hesabının demo katılımı açıkça demo kararıyla açıldı ve gerçek yerel uygulamada giriş/plan ekranına erişimi doğrulandı. Diğer 3 profil için kaynakta bulunmayan gerçek katılım başlangıcını yetkili tamamlamalıdır.

Yedek: `App_Data/backups/relational-20261020-222304/IskurOtomasyonuDb.bak`; COPY_ONLY/CHECKSUM ve RESTORE VERIFYONLY başarılı. Bu işlem öncesi JSON kaynakları aynı klasörde korunur.

Kanıtlar: `relational-actual-import.json`, `relational-actual-source-match.txt`, `relational-actual-repeat.json`, `relational-source-integrity.txt`, `relational-actual-validation.txt`, `relational-demo-http.txt`. Dolu geçmiş raporların korunması sentetik SQL verileriyle `Verification/RelationalTests.cs` içinde sınanır; gerçek kaynakta bulunmayan raporlar varmış gibi kabul edilmez.

Son test sonuçları: 26 ilişkisel aktarım/bağlantı/senkronizasyon kontrolü, SQLite ve SQL Server üzerinde ayrı ayrı 56 iş kuralı kontrolü, beş rolle 35 HTTP kontrolü başarılı. EF model/migration karşılaştırmalarında bekleyen değişiklik yok. Testler ayrı `IskurVerification_*` veritabanlarında çalıştı. Yeni öğrenci hesabı veritabanından doğrulanır; eski veya değiştirilmiş oturum kimlik alanları başka öğrencinin kapsamını açmaz.
