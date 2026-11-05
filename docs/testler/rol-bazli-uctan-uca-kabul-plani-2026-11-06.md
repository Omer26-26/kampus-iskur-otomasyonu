# Kampüs İŞKUR rol bazlı uçtan uca kabul planı

Tarih: 6 Kasım 2026. İncelenen sürüm: `codex/ata-qr-cleanup`, `c9f74ca`. Testler ayrı, sentetik SQL Server veritabanlarında ve `Bitirme-FullReview-20261106` temiz kopyasında yapıldı. Gerçek öğrenci veya üretim verisi kullanılmadı. Bu belge hem tekrar uygulanabilir iş akışını hem de bu çalıştırmanın sonucunu içerir.

## Kabul yöntemi

1. Boş SQL Server veritabanına EF migration'larını uygula; yalnız sentetik kullanıcı, fakülte, bölüm, öğrenci ve katılım verisi oluştur. Her denemeyi ayrı veritabanında yap.
2. Her rol için giriş yap, oturum rolünü doğrula, menü ve doğrudan URL erişimini karşılaştır, çıkıştan sonra korumalı sayfaya erişimi dene.
3. Yetkili işlemleri gerçek form ve antiforgery belirteciyle HTTP üzerinden yap. Yanıtı, yeniden açılan ekranı, yeni SQL bağlantısındaki kaydı ve gerektiğinde denetim kaydını doğrula. Aynı isteği tekrarla; beklenen tekrar/çakışma davranışını kontrol et.
4. Aynı işlemi yetkisiz rolle, başka öğrencinin kimliğiyle, başka bölüm ve fakülte verisiyle dene. Gizlenen buton yeterli değildir: doğrudan POST/GET de reddedilmelidir; veri değişmemelidir.
5. Oluşturma, onay, ret, iptal/değişiklik, listeleme, filtreleme, CSV, dosya indirme ve eski bağlantılara erişimi birlikte sınayarak baştan sona zinciri tamamla.
6. Başarılı otomatik kontrolleri masaüstü ve mobil tarayıcı ile, QR giriş/çıkışı ise gerçek telefon ve konum izniyle saha kabulüne taşı. Tek sentetik öğrenciyle kampüste giriş/çıkış denendi; kapsamlı mobil kabul açık.

## Beklenen yetki matrisi

| İşlem | Öğrenci | Danışman | Bölüm başkanı | Fakülte yetkilisi | Dekan / sekreterlik | Sistem yöneticisi |
| --- | --- | --- | --- | --- | --- | --- |
| Kayıt/profil, belge ve kendi katılımını görme | Yalnız kendisi | Atandığı öğrenci | Kendi bölümü | Kendi fakültesi | Kendi fakültesi | Tümü |
| Ders/sınavı saatli takvime yazma/silme | Kendi kaydı | Hayır | Hayır | Hayır | Hayır | Hayır |
| Aylık plan oluşturma/düzeltme | Kendi kaydı | Görür | Görür | Fakültesinde yazar | Fakültesinde yazar | Yazar |
| Plan ve izin onay/ret | Hayır | Hayır | Hayır | Kendi fakültesi | Kendi fakültesi | Tümü |
| Danışman atama | Hayır | Hayır | Kendi bölümünde | Hayır | Hayır | Hayır |
| Görev atama | Hayır | Atandığı öğrenci | Bölümü | Fakültesi | Fakültesi | Tümü |
| Görev değerlendirme / devamsızlık bildirimi | Hayır | Atandığı öğrenci | Hayır | Hayır | Hayır | Hayır |
| Bildirimi dekanlığa iletme | Hayır | Hayır | Kendi bölümü | Hayır | Hayır | Hayır |
| Manuel belge kontrolü ve katılım başlatma | Hayır | Hayır | Hayır | Hayır | Kendi fakültesi | Tümü |
| Dönemin belge kontrol yöntemini değiştirme, sistem ayarı ve personel yönetimi | Hayır | Hayır | Hayır | Hayır | Hayır | Tümü |
| Rapor / kayıt sorgusu | Kendi kaydı | Atandığı öğrenci | Bölümü | Fakültesi | Fakültesi | Tümü |

`FACULTY`, `DEAN` ve `SECRETARY` oturumları program çalışma alanında aynı temel `FACULTY` rolüne çözümlenir. Manuel belge kontrolünde ayrıca personel unvanı denetlenir. Fakülte yetkilisinin genel kayıt/plan yetkisi olması, manuel kontrol yapabileceği anlamına gelmez.

## Baştan sona senaryolar

| No | Zincir ve beklenen sonuç | Kontrol durumu |
| --- | --- | --- |
| 1 | Tüm roller: doğru/yanlış parola, oturum açma/kapama, CSRF, kapalı oturumdan korumalı sayfa, rol menüsü ve doğrudan URL. | HTTP ve rol matrisi geçti. |
| 2 | Sistem yöneticisi: personel, fakülte/bölüm/birim, tatil, parametre, kampüs ve QR program ayarları; yetkisiz POST reddi ve denetim izi. | Çekirdek birim testleri ve bazı HTTP yetki retleri geçti; tüm ayarların olumlu HTTP akışı ayrıca uygulanmalı. |
| 3 | Kazanan/öğrenci kaydı → manuel belge kontrolü veya dijital başvuru → belge inceleme/gerekçeli ret → katılım başlangıcı; dönem modu yalnız yetkili tarafından değiştirilir. | Manuel/karar testleri geçti; öğrenci ekranında manuel mod form hatası var. |
| 4 | Öğrenci kendi iletişim bilgilerini düzenler; başka öğrencininkini değiştiremez. Yeni SQL bağlantısından kalıcılık doğrulanır. | Geçti. |
| 5 | Bölüm başkanı yalnız kendi bölümündeki öğrenciye aynı bölümün etkin danışmanını atar; önceki atama geçmişte kalır. Danışman yalnız atanmış öğrencileri görür. | Geçti. |
| 6 | Öğrenci saatli ders/sınav ekler, takvimde ay/hafta/gün görür, düzenler/siler; çakışan veya yabancı kayıt reddedilir. | Ders ekleme/görme/silme HTTP geçti; tüm etkileşimlerin görsel tarayıcı kabulü yapılmadı. |
| 7 | Öğrenci aylık planı saatleri ve sınav dışlamalarıyla kaydeder; hafta/ay sınırı ve ders çakışması sınanır; fakülte onaylar/reddeder, tekrar karar engellenir; yalnız onaylı plan takvim/QR'da görünür. | Kayıt/güncelleme, onay ve tekrar karar HTTP/SQL geçti; tam tarayıcı etkileşimi ve bütün sınır kombinasyonları açık. |
| 8 | Öğrenci onaylı çalışma gününe izin ister, belge ekler; fakülte gerekçeyle onaylar/reddeder; izin bakiyesi ve plan/QR etkisi doğrulanır. | İzin isteme/onay ve tekrar karar HTTP geçti; belge ekleme ve tüm bakiye sınırları ayrı kabul gerektirir. |
| 9 | Yetkili dinamik QR giriş/çıkış penceresi açar; token 30 saniyede yenilenir; öğrenci uygun yerde giriş ve çıkış okutur; konum, süre, eski/sahte/çift token ve eski sabit QR engellenir. Gerekçeli devam düzeltmesi ve denetim izi doğrulanır. | Otomatik QR/konum testleri ve tek gerçek telefonla kampüs içi giriş/çıkış geçti; farklı cihaz/konum ve olumsuz saha senaryoları açık. |
| 10 | Danışman, bölüm, fakülte, dekanlık/sekreterlik ve sistem yöneticisi kendi kapsamındaki öğrenciye görev atar; danışman değerlendirir/bildirir; bölüm başkanı üst birime iletir. Yabancı öğrenci/rol reddedilir. | Olumlu HTTP akışı ve yetki retleri geçti. |
| 11 | Her rol: bugün çalışanlar, dönem, fakülte/bölüm, danışman, öğrenci, iş günü, izin ve devam filtreleri; CSV kapsamı ekranla aynı; başka fakülte/bölüm/öğrenci satırı sızmaz. | 40 kapsam okuma kontrolü ve vize CSV kontrolü geçti; tüm filtre birleşimleri açık. |
| 12 | Eski veri aktarımı, ilişkisel bütünlük, tekrar import, dosya indirme gizliliği, kayıt sonrası tekrar okuma; uygulama ve tasarım kurulumu. | SQL store/ilişkisel/tasarım ve belge HTTP kontrolleri geçti; aşağıdaki test uyumsuzlukları var. |

## Bu çalıştırmanın kanıtı

- Release derleme: 0 hata, 0 uyarı. Varsayılan doğrulama: 207 kontrol; ayrıca manuel kayıt 32, başarı/güvenlik 7, konum 16, kampüs 32, QR programı 12, JavaScript 34 kontrol geçti.
- Gerçek HTTP: 62 temel akış, 125 rol ekranı/yetki reddi, 40 veri kapsamı, 29 görev/bildirim olumlu akışı, ders takvimi ekle/gör/sil, plan onayı ve izin isteme/onay tekrar engellemesi geçti.
- Sentetik SQL Server: 207 çekirdek kontrol, 26 kayıt kararı, 20 veri deposu, 26 ilişkisel veri, 32 şema kontrolü geçti. Vize akışında aşağıdaki tek beklenti geçici olarak atlanınca kalan 20 kontrol geçti; bu bir resmî tam geçiş sayılmaz.
- Belge/QR HTTP kabulünde mevcut sahte içerik beklentisi geçici olarak atlanınca kalan 42 kontrol geçti; bu da resmî tam geçiş sayılmaz. Test dosyaları deneyden sonra eski hâline getirildi.
- `docs/testler/Iskur_Tum_Moduller_Detayli_Test_Caseleri.xlsx` içindeki 624 senaryo tam otomatik yürütülmedi. Dosya doğrulama bölümündeki 42 senaryonun yalnız doğrulayıcı beklentileri denendi: 33 eşleşme, 9 uyumsuzluk. Bunlar tam senaryo geçişi değildir.

## Açık bulgular ve kabulü engelleyenler

1. **Manuel dönem ekranı:** 2026–2027 manuel belge kontrolünde `/Kayit` öğrencinin tamamlanan kontrolünü gösterirken `/Basvuru/Submit` dijital formunu da gösteriyor. Sunucu dijital yazmayı engelliyor, ancak kullanıcıya çalışmayacak bir form sunuluyor. Orijinal vize HTTP testi bu nedenle duruyor. İş kuralı değiştirilmeden görünürlük düzeltilmeli.
2. **Belge türü beklentisi:** HTTP kabul testi sahte PDF içeriğinin reddini bekliyor; mevcut `ValidateFile` uzantı ve boyutu kontrol ediyor. Excel dosya senaryolarındaki 9 uyumsuzluk da aynı ilke farkını gösteriyor. Manuel/dijital dönem için beklenen dosya doğrulama kuralı kararlaştırılıp kod, test ve belge tutarlı hâle getirilmeli. Bu çalışmada başvuru akışı değiştirilmedi.
3. **SQL test hazırlığı:** Doğrulama projesinin varsayılan policy fixture'ı kimlik sütununa sabit ID yazdığı için boş SQL'de çalışmıyor. Kimliği SQL'in üretmesiyle testler geçti; kalıcı fixture düzeltmesi gerekli.
4. **Tam kabul boşluğu:** 624 senaryonun tümü, mobil görsel gezinme, farklı telefon/konumlarla QR olumsuz saha denemeleri, dosya yükleme, bütün filtre birleşimleri ve tüm yönetim ayarlarının olumlu HTTP yolu henüz tamamlanmadı. Bunlar tamamlanana kadar “bütün özellikler sorunsuz” kararı verilmemeli.

Kod, iş kuralı, başvuru akışı ve Git geçmişi bu test çalışmasında değiştirilmedi. Bu belge dışındaki test betikleri geçici klasörde; test çıktıları temiz kopyanın `outputs/` alanında tutuldu.

## Aynı gün ek çıktı ve QR doğrulaması

Bu ilk test çalışmasından sonra aynı dalda onaylı aylık plan ve puantaj için yazdırılabilir ekranlar eklendi. Sentetik SQL Server üzerinde 65 HTTP kontrolü geçti: yedi yetki türü için erişim, başka öğrenciye erişim reddi, rapor bağlantıları, geçersiz istek ile bekleyen/reddedilen plana ret. Çıktı açılışları SQL denetim kaydına yazıldı. Bu eklemeler henüz commit edilmedi.

Dinamik QR için 16 gerçek HTTP kontrolü geçti: giriş/çıkış penceresi ve imzalı SVG üretimi, eksik/alan dışı konumun reddi, geçerli giriş/çıkışın kabulü, mükerrer okutmanın ve süresi dolmuş token'ın reddi. Ayrı olarak 16 konum, 32 yerleşke, 12 saat kuralı ve 14 tarayıcı istemcisi kontrolü geçti. Bu testte saatler ve plan günü yalnız sentetik veritabanı için oluşturuldu.

**Gerçek telefon saha sonucu:** Kullanıcı Alaeddin Keykubat ana kampüsündeyken geçici HTTPS bağlantısı üzerinden sentetik `263301803` öğrencisiyle kamera ve konum izinlerini kullanarak giriş ve çıkış QR'larını okuttu; iki işlem de telefonda başarılıydı. Yönetici devam ekranında 06.11.2026 için `Var · 7,50 saat`, giriş `01:56:52`, çıkış `01:57:47` ve “QR giriş ve çıkışı tamamlandı” kaydı doğrulandı. İlk denemede varsayılan 09:00 giriş aralığının QR'ı kapalıydı; açık 00:00–08:00 test penceresi kullanılarak sınama tamamlandı. Bu yalnız tek cihaz, tek kampüs ve olumlu akış kanıtıdır; alan dışı, zayıf GPS ve farklı cihazların gerçek saha denemeleri yapılmadı.

**Puantaj kuralı:** Kullanıcı mevcut davranışı korumayı seçti. Kod ve QR belgesi, geçerli çıkıştan sonra giriş-çıkış süresini hesaplamadan plan saatini işliyor. Testte kısa aralıklı giriş/çıkış için 7,5 saat kaydedildi. Puantaj çıktısı bu değeri “sisteme işlenen saat” olarak gösteriyor; fiilen geçen süre giriş ve çıkış zamanlarından ayrı okunmalıdır.
