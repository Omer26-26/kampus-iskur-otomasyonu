# İdari varsayımlar ve doğrulama sınırları

**Güncel ilişkisel geçiş:** SQL modunda üye ve eski puantaj servisleri de SQL kullanır. Kaynaklar alan karşılaştırmasıyla aktarıldı ve dört giriş hesabı profillere bağlandı. Atakan demo katılımı açık; diğer üç gerçek başlangıç tarihi kurumca tamamlanmalı. Mevcut kaynakta geçmiş yoklama/ay yoktur; dolu arşiv raporu sentetik testle doğrulandı. Ayrıntılar: iliskisel-gecis.md.

Belge gereksinim kaynağıdır; ekli belgenin içeriği ayrı bir kullanıcı talimatı olarak yürütülmedi. Kullanıcının yapıştırdığı istek, inceleme ve geliştirme yetkisini tanımladı. Aşağıdaki seçimler belgeden kesin idari kural çıkarıldığı anlamına gelmez.

## Yapılandırılabilir varsayımlar

İzin hakkı varsayılan **katılım dönemi başına 10 gün**. Yedek öğrenciler için eski ekrandaki 7 günlük ayrım yeni modüle taşınmadı; belge böyle bir ayrım tanımlamıyor. Sistem yöneticisi ve fakülte sekreteri uyarı payını, devamsızlık inceleme eşiğini, günlük saati, ay içindeki düzenleme günlerini ve kaç ay ilerisi için plan açılacağını ekrandan değiştirebilir. Öğrenciye özel izin hakkı ayrı, gerekçeli işlemle düzenlenir.

Tam gün 7,5 saat, yarım gün 3,75 saat varsayılandır. Kayıtlı plan saatleri sonradan parametre değişince değişmez. Yarım gün, haftalık 1–3 tarih sınırında **bir tarih** sayılır. Haftalar pazartesi başlar; üst sınırda komşu ayların kayıtları da hesaba katılır. Alt sınır, katılım döneminde çalışılabilir günü olan her ay parçasında en az bir tarih gerektirir. Bu iki seçim idari onay gerektirir.

Sınav günleri öğrenci beyanıyla plan dışında bırakılabilir ve çalışılabilir gün hesabından çıkarılır. Ders olan gün seçildiğinde açıklama gerekir; plan yetkili onayını bekler. Ders programı otomatik çekilmez. Tatil ve hafta sonu seçilemez; resmî tatil kayıtlarını sistem yöneticisi veya fakülte sekreteri girmelidir. Yarım günlük resmî tatiller için ayrı saatli takvim desteği henüz yoktur; böyle bir tarihin tam kapatılması ihtiyatlı geçici davranıştır.

İzin sayımı, yalnız onaylı plandaki tarihlere dayanır. Tam/yarım gün sırasıyla 1/0,5 gün sayılır. Bekleyen talepler bakiyeyi düşürmez, aşım riski uyarısına eklenir. Onaylanan normal izinler bakiyeyi düşürür; reddedilenler düşürmez. Sağlık raporu/özel durumlar ayrı kaydedilir ve bu uygulamada normal izin kotasından düşmez. Bu istisna sayımı yetkili birimlerce kesinleştirilmelidir. Onaylanan izin ve devam kaydı aynı tarihte bulunamaz. Onay/ret geçmişi işlem izinde saklanır; verilmiş karar ikinci kez değiştirilmez.

QR, sunucu UTC zamanının 20 saniyelik diliminde HMAC ile üretilir; geçerlilik tam dilim sınırında biter. Oturum açık, katılım aktif, bugünün planı onaylı, birim QR yöntemiyle çalışıyor ve izin çakışmasız olmalıdır. Yeni planlarda öğrenci başlangıç/bitiş saatini girer; QR okutması yalnız onaylı plan tarihine kanıt sağlar. Yetkili personel kendi birimi için günlük giriş/çıkış saat aralıklarını belirler; o gün okutma başladıktan sonra mevcut aralıklar değiştirilmez. QR tek başına fiziksel konumu veya başka birine ekran görüntüsü gönderilmediğini kanıtlamaz.

QR taraması giriş/çıkış ölçümü değildir; doğrulanmış tarihin plan saatini kredilendirir. Bu yöntem arayüzde açıklanır. Gerçek giriş/çıkış süresi istenirse ayrı olay modeli ve idari karar gerekir. Devamsızlık, raporda geçmiş plan tarihinin devam veya onaylı izinle karşılanmaması olarak hesaplanır; bugün, henüz tamamlanmamış olabileceğinden devamsız sayılmaz. İnceleme eşiği varsayılan 3 gündür; **mevzuat iddiası değildir**. Hiçbir eşik otomatik ilişik kesmez.

## Kalan geçiş ve doğrulamalar

- Mevcut IskurOtomasyonuDb migration değişikliği başlangıçta otomatik inceleme tarafından engellendi. Kullanıcı açıkça onayladıktan sonra üç migration uygulandı; 18 tablo ve Staff bölüm sütunu doğrulandı. Yedek VERIFYONLY/CHECKSUM denetimi başarılı. Gerçek veri aktarımı ve tam geri yükleme provası bu adıma dahil değildir.
- Eski üye ve puantaj kaynakları Legacy* SQL tablolarına aktarıldı ve tüm alanlar doğrulandı. Hesaplar StudentAccountLink üzerinden bağlıdır. Kaynakta bulunmayan gerçek başlangıç tarihleri yetkilinin bekleyen listesinde tamamlanır.
- Eski kaynakta saat bilgisi yoktur. Bu nedenle geçmiş gün durumları salt okunur SQL arşivi ve Excel raporunda korunur; yeni saat raporuna ölçülmemiş saat eklenmez.
- Yeni dönemler /Program üzerinden yürütülür. /Yoklama SQL arşividir ve geçmiş kayıtlar salt okunurdur; bu yoldan yeni/çift puantaj girilemez.
- Resmî tatil takvimi, idari kurallar ve başlangıç personel yetkileri kurum tarafından tanımlanıp doğrulanmalıdır. Boş/eksik tatil listesi resmî takvim doğruluğunu sağlamaz.
- Uzak Supabase projesinin gerçek RLS/grant/bucket politikaları doğrulanmadı ve değiştirilmedi. Depodaki eski açık politikalar yerel dosyada kapatıldı; uzak düzeltme betiği ayrı verildi. Anon anahtar artık bağlantı açmaz. Uzak özel belge indirmeleri için imzalı/kimlik doğrulamalı erişim ve eski public URL geçişi henüz tamamlanmadı.
- SQL'e aktarılmış üç yerel giriş hesabının parolaları hedefte özetlidir. Kaynak JSON, eski yedekler ve erişilemeyen uzak tablodaki parolalar bununla dönüştürülmüş sayılmaz. Kaynak/yedek erişimi ve gerekirse parola yenileme planı ayrı veri bakım adımıdır.
- Hassas dosyalar için uzantı/boyut/imza ve kayıt kapsamı kontrolü vardır. Zararlı yazılım tarama servisi, dağıtık oturum deposu, çok sunuculu JSON geçiş kilidi ve kapsamlı sızma testi yoktur. SQL puantaj güncellemeleri işlem ve uygulama kilidiyle korunur; JSON canlı depo değildir.
- CSV raporları yeni program modülünde ortaktır ve testlidir. Tüm eski başvuru dışa aktarmalarının filtre/satır bazında karşılaştırılması yapılmadı; eski raporlar yeni modülün uygunluk iddiasına dahil değildir.
- Dört rol için Razor ekranları derlendi; tarayıcıda görsel kabul, telefon kamerasıyla gerçek QR okuma ve eşzamanlı yoğunluk testi tamamlanmadı. Veritabanı kısıtları tekrar kayıtları korur; dağıtık/çok kullanıcılı yarışların her kombinasyonu test edilmedi.
- İşlem geçmişi uygulamada eklemelidir; veritabanı yöneticisinin tabloyu değiştirmesine karşı kriptografik veya WORM koruma yoktur. Denetim kayıtları için saklama, yedek şifreleme ve erişim politikalarını kurum belirlemelidir.
