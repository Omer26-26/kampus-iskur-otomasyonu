# Yazdırılabilir program çıktıları

Program çalışma alanındaki **Çalışma planı** ve **Raporlar** ekranları, seçili ayda onaylanmış planı olan öğrenciler için üç imza alanlı çıktı açar:

- **Aylık çalışma planı:** onaylı gün, saat aralığı, tam/yarım gün, ders beyanı, sınav nedeniyle plan dışı günler ve öğrenci parafı alanı.
- **Aylık çalışma ve devam çizelgesi:** aynı planın sisteme işlenen saatleri, QR giriş/çıkış saatleri, izin ve devam durumları.

Öğrenci yalnız kendi, danışman atandığı, bölüm başkanı kendi bölümündeki, fakülte rolleri kendi fakültesindeki, sistem yöneticisi tüm yetkili kayıtları yazdırabilir. URL'deki katılım kimliği değiştirilse de aynı sunucu kapsamı uygulanır. Bekleyen ve reddedilen planlar yazdırılmaz. Çıktı açılışı denetim kaydına yazılır; yanıt tarayıcı önbelleğine alınmaz.

Formda planın onay anında tutulan ad, bölüm, birim ve danışman kimliği kullanılır; eski planlarda eksik kayıtlar için güncel profil bilgisi gösterilir. Onaylayan yetkili ve planın onay zamanı da yazılır. T.C. kimlik numarası ve IBAN çıktıya konmaz. A4 baskı düzeninde kayıt numarası, oluşturulma zamanı ve öğrenci/danışman/birim yetkilisi imza alanları bulunur. Puantaj anlık dökümdür; açık QR girişi ve gelecekteki çalışma günleri kesinleşmiş devam olarak sunulmaz. Kararlaştırılan QR kuralı geçerli çıkıştan sonra plan saatini işler; giriş-çıkış arasındaki gerçek süreyi hesaplamaz. Bu ayrım formda açıkça yazılıdır. Form, fiziksel imza veya kurumun ayrı onayı olmadan resmî onay yerine geçmez.

**Teknik sınır:** Bu özellik tarayıcıda yazdırma penceresi açar; isteyen kullanıcı buradan PDF kaydedebilir. Mevcut belge yükleme, içerik doğrulama ve başvuru PDF akışları değiştirilmedi. Elektronik imza, seri numaralı resmî evrak ve toplu PDF üretimi bu kapsamda değildir.

**Kabul:** Sentetik SQL Server verisiyle 65 HTTP kontrolü geçti: tüm roller için yetkili plan/puantaj görünümü, başka öğrenciye ret, rapordaki bağlantılar, geçersiz istek ve bekleyen/reddedilen planlara ret. Release derlemesi 0 uyarı ve 0 hata verdi. A4 ekran görünümü yerel tarayıcıda incelendi; fiziksel yazıcı çıktısı henüz denenmedi.
