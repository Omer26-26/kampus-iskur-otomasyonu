# Evrak değerlendirmesi ve belge beklemeden başlangıç gösterimi

Bu akışlar yerel SQL Server'a kayıt yapar. Belge dosyaları App_Data/uploads altında, belge bilgileri Applications/ApplicationDocuments tablolarında tutulur. Ret kararı ProgramDocumentReview, belge beklemeden başlangıç ProgramEnrollmentOverride ve ProgramParticipation tablolarına yazılır. İşlemi yapan personel kimliği, tarih, gerekçe ve ilgili kayıt numarası ProgramProgramAudit denetim kaydında tutulur.

## Kullanım

1. Dekan, fakülte sekreteri veya sistem yöneticisi hesabıyla giriş yapın.
2. **Öğrenciler** listesinden aktif kazanan öğrenciyi bulun.
3. Katılımı henüz başlamamış öğrenci için **Belge beklemeden başlat** alanını açın.
4. Başlangıç tarihi ve gerekçe girip **Asil katılımcı olarak başlat** düğmesine basın.
5. Listeyi yenileyin ve öğrenci numarasıyla arayın. Başlangıç tarihi ve gerekçe yeniden görünür. Öğrenci kendi hesabıyla çalışma planına erişebilir.
6. Belgeler onaylanmış sayılmaz; belge durumu ayrıca takip edilir. Var olan katılım için ikinci başlangıç oluşturulmaz.

Belge reddi için **Başvurular → İncele → ilgili belge → Belgeyi reddet** yolunu kullanın. Gerekçe zorunludur. Öğrenci **Kayıt ve belgeler** ekranında ret gerekçesini görür ve **Belgeyi Yeniden Yükle** düğmesiyle yeni dosya ekler. Eski reddedilmiş dosya ve karar korunur. Eksikler tamamlanınca başvuru yeniden incelemeye geçer; normal onay ayrıca yetkili tarafından verilir. Başvurunun tamamını reddetmek ile tek belgeyi yeniden istemek ayrı işlemlerdir.

## Gerçekleştirilen gösterim

Asıl kayıtlar değiştirilmeden IskurVerification_RegistrationDecisions test veritabanı kullanıldı.

- Test öğrencisi **233301705**, tarayıcıdaki Öğrenciler formundan **23.10.2026** başlangıcı ve **Arayüzden SQL kaydı ve yeniden görüntüleme gösterimi** gerekçesiyle başlatıldı.
- Sayfa yenilendi, öğrenci numarasıyla arandı ve aynı başlangıç ile gerekçe tekrar görüntülendi.
- SQL sorgusuyla ProgramEnrollmentOverride kaydının gerçek ProgramParticipation kaydına bağlı olduğu ayrıca doğrulandı. Sorgu çıktısı: Verification/registration-ui-sql-results.txt.
- Test öğrencisi **233301704** için Kimlik Fotokopisi tarayıcıdan gerekçeyle reddedildi. Öğrenci hesabıyla girişte gerekçe ve Belgeyi Yeniden Yükle düğmesi görüldü.
- SQL bütünleşme testinde reddedilen belge tekrar yüklendi, eski sürüm korundu ve başvuru inceleme durumuna döndü.
- 26 yeni SQL kontrolü ve mevcut 160 kontrol başarılı oldu. Excel'deki senaryolar planlanan manuel kontrollerdir; tamamı çalıştırılmış olarak işaretlenmedi.

Görseller: Verification/registration-ui-sql-proof.png ve Verification/document-rejection-ui-proof.png.
