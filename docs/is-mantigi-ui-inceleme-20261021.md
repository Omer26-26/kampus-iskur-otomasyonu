# İş mantığı ve arayüz incelemesi — 21 Ekim 2026

İnceleme `http://localhost:5189` üzerindeki ayrı `IskurVerification_RelationalCore_R2_20261020` veritabanında yapıldı. Asıl `IskurOtomasyonuDb` kayıtları değiştirilmedi. Uygulama kodunda düzeltme yapılmadı; bu belge analiz ve yeniden üretim kanıtıdır.

Öğrenci hesabında sekmeler, rapor açma, rapordan çalışma planına dönüş ve QR bağlantısı incelendi. Danışman, bölüm başkanı, fakülte ve SUPER hesaplarında giriş sonrası hedef, menüler ve görev ekranındaki işlem butonları karşılaştırıldı. Bu çalışma tüm butonların bütün olası veri/tarih/eşzamanlılık kombinasyonlarının kabul testi değildir.

## P1 — Öncelikle düzeltilmesi gerekenler

### 1. Devam kaydı olan plan sonradan reddedilebiliyor

- Konum: `Controllers/ProgramController.cs`, `ApprovePlan` (satır 233).
- Yeniden üretim: SUPER hesabıyla devam kaydı bulunan onaylı planın `Reddet` işlemi gönderildi.
- Sonuç: HTTP 302; planın SQL durumu `Reddedildi` oldu. Aynı kayıt yeniden onaylanınca işlem yine kabul edildi.
- Eksik kontrol: yalnız bekleyen planı değerlendirme; devam/izin bulunan planı sonradan geçersiz kılmayı önleme; gerekçeli ayrı düzeltme akışı. Tekrarlı onay mevcut profil anlık görüntüsünü de yeniden yazıyor.
- Etki: onay, gerçekleşmiş devam ve geçmiş rapor birbirinden kopabilir. Normal onay/ret ile gerçekleşmiş dönemin idari düzeltmesi ayrılmalı.
- Kanıt: `flow-audit-business-evidence.json`. Testten sonra özgün durum, onaylayan, değişiklik zamanı ve profil anlık görüntüsü geri yüklendi. Sentetik işlem izleri test geçmişinde kaldı.

### 2. Rapor, reddedilmiş/bekleyen planı onaylı plan gibi değerlendirebiliyor

- Konum: `Controllers/ProgramController.cs`, `Report` (plan sorgusu satır 395 ve devamındaki devamsızlık hesabı).
- Yeniden üretim: yukarıdaki planda durum `Reddedildi` iken ilgili ayın CSV raporu alındı; ay satırı raporda kaldı.
- Kod incelemesi: plan sorgusunda durum filtresi yok; geçmiş günlere devamsızlık hesaplanırken de onay durumu aranmıyor. Raporda plan durumu sütunu bulunmuyor.
- Etki: onaylanmamış veya reddedilmiş bir plandan devamsızlık/inceleme uyarısı üretilebilir; okuyucu satırın hangi durumda olduğunu göremez.
- Öneri: gerçekleşen/devamsızlık raporunu geçerli onaylı planlarla sınırla; taslak/ret raporu gerekiyorsa ayrı, açık durum sütunuyla göster. Geçmiş onayların düzeltme sürümleri korunmalı.

### 3. Hesaptan oluşan profilin eksik IBAN bilgisini tamamlama yolu yok

- Konum: `Services/ProgramIdentityService.cs:19`; `ProgramController.Register` ve `Profile`.
- Kod incelemesi: otomatik program profili `Iban=""` ile açılıyor. Profil güncelleme yalnız e-posta/telefon kabul ediyor. Yönetici yeniden kayıt açmayı denerse mevcut T.C. nedeniyle "Öğrenci zaten kayıtlı" yanıtı veriliyor. Üye düzenleme modelinde de IBAN alanı yok.
- Etki: başlangıç tarihi girilse bile mevcut öğrenci profilinin ödeme bilgisi yeni raporda eksik kalabilir. Hesap bağlantısının kurulmuş olması profilin tamamlandığı anlamına gelmiyor.
- Öneri: yetkili için mevcut profili tamamlama/düzeltme formu; IBAN biçimi ve sahiplik süreci; eksik profil göstergesi. Eski plan anlık görüntüleri güncel profil değişikliğiyle değiştirilmemeli.
- Bu madde kaynak kod ve form kapsamıyla doğrulandı; gerçek ödeme yapılmadı.

## P2 — Akışı aksatan arayüz/durum sorunları

### 4. QR bağlantısı doğrulama alanını açmıyor

- Konum: `Views/Program/Index.cshtml:52` ve `:107`; `wwwroot/js/program.js`.
- Tarayıcı kanıtı: `/Program?token=diagnostic-invalid-token` açıldığında kod alanı dolu, `#program-checkin.open` ise `false` idi. Geçersiz tanılama kodu gönderilmedi; bu kontrol tokenın geçerliliğini sınamıyor.
- Etki: kamera bağlantısını açan öğrenci doğrulama adımını görmeden normal panele düşüyor. Geçerliliği kısa kodu ararken süre dolabilir.
- Öneri: token parametresinde doğrulama alanını aç, görünür alana kaydır; açık bir onay düğmesi ve süre dolduğunda yeniden okutma mesajı göster.
- Ekran kanıtı: `flow-audit-qr-collapsed.png`.

### 5. Fakülte ve SUPER girişleri eski başvuru paneline açılıyor

- Konum: `Controllers/LoginController.cs:34–36`.
- Tarayıcı kanıtı: ADVISOR/HEAD → `/Program`; FACULTY/SUPER → `/Admin`.
- Etki: yeni menü ve iş süreçlerini kontrol etmek isteyen kullanıcı farklı panelden başlayıp ayrıca çalışma alanına geçiyor. Bu bir yetki aşımı değil, tutarsız başlangıç akışı.
- Öneri: açık yerel dönüş adresi yoksa bütün program rollerini `/Program` ana ekranına yönlendir; başvurular mevcut menüde ayrı kalsın.

### 6. Gelecek katılım dönemi güncel dönemden önce ve "Aktif" etiketiyle gösteriliyor

- Konum: `Views/Program/Index.cshtml:56–58`.
- Tarayıcı kanıtı: Ekim 2026 ekranında 1 Ocak 2027 başlangıçlı kart ilk sıradaydı; güncel Ekim kartı aşağıdaydı. Etiket katılım tarihinden değil öğrencinin genel aktif bayrağından üretiliyor.
- Etki: öğrenci önce seçili ayda bütün günleri kapalı olan takvime ulaşabiliyor. Gelecek dönem ile yürürlükteki dönem açıkça ayrılmıyor.
- Öneri: seçili döneme uyan katılımı öne al; "Gelecek dönem / Devam ediyor / Tamamlandı" etiketleri üret. Bu gözlem testteki çok dönemli fixture üzerindendir; uygulamanın dönem çakışması kontrolünü atlatabildiği iddiası değildir.

### 7. Raporda danışmanın adı yerine teknik kimlik gösteriliyor

- Konum: `ProgramController.Report`, 16. CSV/tablo alanı.
- Tarayıcı kanıtı: danışman hücresinde ad yerine GUID görüldü.
- Etki: yönetici raporu okuyup kişiyi tanıyamıyor. Bu tek başına yetki açığı değildir.
- Öneri: onay anındaki danışman adını rapor anlık görüntüsünde koru; teknik kimlik görünür rapor alanı olmasın.

### 8. QR ekranı oturum kapanınca süresiz istek üretmeye devam ediyor

- Konum: `Views/Program/Qr.cshtml:5–7`.
- Kod incelemesi: sürenin bitmesi, yetki hatası veya ağ hatasında sayaç her saniye yeniden `refresh()` çağırıyor. Devam eden isteği engelleyen bayrak veya deneme aralığını artırma yok.
- Etki: kapalı oturumda gereksiz istek, yavaş ağda eşzamanlı yenileme ve anlaşılmaz sürekli hata oluşabilir.
- Öneri: kalıcı 401/403/kapalı oturumda dur; geçici ağ hatasında kontrollü tekrar ve elle yenileme sun. Bu madde koddan saptandı; ağ yük testi yapılmadı.

## P3 — Görsel temizlik

### 9. Alt bilgide fazladan `}` karakteri görünüyor

- Konum: `Views/Shared/_Layout.cshtml`, hızlı menü listesinin kapanışından hemen önceki fazladan süslü parantez.
- Tarayıcıda `/Iskur?tab=login` alt bilgisinde tek başına `}` metni görüldü. Önceki önyüz düzenlemesinden kalmış bir hata.
- Program ekranının kısa alt bilgisi bu alanı gizlediği için ana çalışma alanında fark edilmiyor; giriş ve kayıt sayfalarında görünüyor.

## Çalıştığı görülenler ve sınırlar

- Beş rolün girişleri ve temel menü kapsamları çalıştı. Danışmanda görev atama/bölüme bildirme; diğer personel rollerinde bu görev yazma butonlarının gizlenmesi doğrulandı.
- Öğrenci raporu açılabildi; rapordan çalışma planına dönüş iki katılım kartında da plan sekmesini açtı.
- İzinlerin hak aşımında yalnız uyarı üretmesi mevcut belgelenmiş idari tercihtir; bu incelemede otomatik ilişik kesme eksikliği olarak hata sayılmadı.
- Ana sayfadaki birçok üniversite menüsü kaynak kodda bilerek pasif yapılmış. Kullanıcıya çalışır genel üniversite menüsü izlenimi vermesi ürün tercihi olarak sadeleştirilmeli; işlev testinde başarılı buton sayılmamalı.
- Önceki 35 HTTP kontrolü giriş/yetki/ekran erişimi regresyonlarıdır. Plan durum geçişi ve rapor bütünlüğünün tamamını kanıtlamaz. Bu incelemede bulunan ilk iki sorun, bu senaryolar için ek test gerektiğini gösterir.
- Fiziksel telefon kamerası, dosya yüklemenin bütün uzantı/boyut seçenekleri, tam başvuru-belge onay zinciri ve gerçek çok kullanıcılı yük testi tamamlanmış sayılmadı.

Ek kanıtlar: `flow-audit-role-ui.json`, `flow-audit-business-evidence.json`; tekrar üretim aracı `tools/Audit-ProgramFlows.ps1` yalnız sabit sentetik veritabanında çalışır ve değiştirdiği plan alanlarını geri yükler.
