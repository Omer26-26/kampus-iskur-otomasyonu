# Program dönemi, bölüm ve yerleştirme aktarımı: geçiş tasarımı

**Tarih:** 23 Kasım 2026

**Dayanak:** `ISKUR_Otomasyonu_Gereksinimler_Sistem_Tasarimi_ve_REST_API.docx` (özellikle 3, 4, 15 ve 19. bölümler) ve mevcut yerel veri modeli.
**Durum:** Uygulama tasarımıdır; şema, API ve canlı veri henüz değiştirilmedi.

## 1. Ayrı tutulacak kavramlar

| Kavram | Mevcut kayıt | Hedef ve geçiş ilkesi |
| --- | --- | --- |
| İŞKUR program dönemi | `Participation` başlangıç/bitiş tarihleri var, dönem kimliği yok. | Teknoloji Fakültesine bağlı, benzersiz dönem kodu ve tarih aralığı olan ayrı `ProgramPeriod` kaydı. Katılım bu kayda bağlanır. |
| Başvuru kontrol dönemi | `RegistrationPeriod` yalnız `Period` ve manuel/dijital belge kontrol modunu tutuyor. | Başvuru akışı korunur; `ProgramPeriod` yerine kullanılmaz veya otomatik birleştirilmez. |
| Akademik ders dönemi | `ProgramCourse.Term`, örneğin `2026-2027 Güz`, metin olarak tutuluyor. | Ders dönemi program dönemine eşit sayılmaz; doğrulanmış eşleme gerekirse ayrıca kaydedilir. |
| Eski yıl arşivi | `ProgramArchiveBatch.AcademicPeriod` ve tarihsel olaylar var. | Salt okunur arşiv ve mevcut kaynak etiketleri korunur; güncel haklara, 140 gün sayacına ve ödemeye otomatik aktarılmaz. |
| Akademik bölüm | `ProgramDepartment` ad/fakülte/aktiflik taşıyor; kurum kodu ve kaynak varyantı yok. | Kurum bölüm kodu ve kaynak etiketleri ayrı eşleme kaydıyla eklenir. Mevcut bölüm kimlikleri değişmez. |
| Yerleştirme dosyası | `Uyeler/Import` kazanan listesini kaydediyor; `ProgramArchiveImportService` geçmiş günleri içe alıyor. | Kimliksiz `iskur_yerlestirme.xlsx` için bağımsız önizleme ve eşleştirme akışı kurulur. Bu iki mevcut akış onun yerine geçmez; başvuru iş akışı değiştirilmez. |

## 2. Gerekli ek alanlar ve sınırlar

**Program dönemi.** Yeni kayıt: `Id`, `Faculty`, `Code`, `StartsOn`, `EndsOn`, `DefaultLeaveDays`, `WorkDateLimit`, isteğe bağlı `FinalMonthLeaveLimit` ve `MinimumFinalMonthBalance`, `Active`, oluşturma/değişiklik denetimi. Teknoloji Fakültesinde dönem kodu tekil; tarih aralığı geçerli ve çakışmayan olmalı. Mevcut genel varsayımlar yeni dönem için 10 izin günü ve 140 farklı tarihtir. Önceki katılımların kişi bazlı izin hakkı ve gerçekleşmiş kayıtları geriye dönük yeniden hesaplanmaz. **Son ayın sayısal sınırı bilinmiyor:** iki alan başlangıçta `null` kalır; hayalî bir limit girilmez.

**Katılım bağı.** `Participation` için başlangıçta boş olabilen `ProgramPeriodId`, açık durum/pasife alma gerekçesi ve eşzamanlı değişiklik sürümü eklenmesi tasarlanır. Mevcut `Start`, `End`, `PlannedEnd`, `Decision`, `Student.Active` alanlarının anlamı korunur. `Student.Active` tüm yıllara yayılan bir profil bayrağı olduğundan tek başına dönem durumunun yerine geçmez. Öğrenci+dönem tekilliği, eski çakışmalar incelenmeden zorunlu indeks olarak uygulanmaz. Birim/personel atamalarındaki metin `Period` alanları geçişte korunur; doğrulanmış dönem kimliği ayrıca bağlanabilir.

**Bölüm eşlemesi.** `ProgramDepartment` mevcut kimliğiyle kalır. Kurum bölüm kodu, doğrulama kaynağı/zamanı ve özgün Excel bölüm etiketleri için ayrı eşleme tablosu tasarlanır: `DepartmentId`, `SourceKind`, `RawLabel`, `InstitutionalCode` (varsa), `VerifiedBy`, `VerifiedAt`, etkin tarih aralığı. `İ.Ö.` ve `M.T.O.K.` varyantları yalnız kurum kodu veya sekreterin belgelenmiş doğrulamasıyla eşlenir. Fakülte dışı veya belirsiz etiketler beklemede kalır; ad benzerliği otomatik eşleme nedeni olmaz.

**Yerleştirme aktarımı.** Güncel yerleştirme için ayrı parti ve satır kayıtları gerekir. Parti: `Id`, `ProgramPeriodId`, dosya SHA-256 özeti, özgün ad, kaynak sahibi, yükleyen/zaman, satır sayısı, durum, karar ve denetim izi. Satır: kaynak sıra, ham ad-soyad, ham bölüm ve çalışma yeri etiketleri, eşleşen öğrenci/bölüm/birim kimlikleri (başlangıçta boş), kimlik doğrulama kaynağı, durum ve hata/gerekçe. Dosyadaki cinsiyet alanı operasyonel öğrenci profiline aktarılmaz. Aynı dosya özeti+dönem tekrar uygulanmaz; aynı öğrenci+dönem için tekrar katılım açılmaz.

Kaynak belgedeki örnek dosyada öğrenci numarası ve T.C. kimlik numarası bulunmadığından **ad-soyadla otomatik öğrenci hesabı veya katılımı oluşturulmaz**. Personel adı gibi görünen çalışma yeri etiketi birim kabul edilmez; gerçek birim ve personel ayrı doğrulanır. Dosyanın 150 satır/23 çalışma yeri/19 bölüm etiketi bilgisi yalnız örnek envanterdir, dosya doğrulamasına sabit sınır olarak kodlanmaz.

## 3. Veri kaybı olmadan geçiş sırası

1. **Salt okunur envanter:** Mevcut katılımlar, başlangıç-bitiş aralıkları, öğrenci başına birden fazla kayıt, `DepartmentId` boşlukları, bölüm varyantları ve metin dönemli atamalar sayılır. Eski yıl arşivi ve başvuru tabloları ayrı raporlanır. Canlı işlemden önce yedek alınır.
2. **Eklemeli migration:** Yeni dönem/eşleme/aktarım tabloları ve katılımın boş olabilen dönem bağı eklenir. Mevcut sütun silinmez, eski kayıt yeniden yazılmaz. İlk aşamada yalnız güvenli benzersizlik ve FK kuralları uygulanır.
3. **Dönem ve bölüm doğrulaması:** Sekreter kurumca onaylanan dönem tarihlerini ve kodlarını girer. Geçmiş katılım yalnız tek bir onaylı dönemle açıkça örtüşüyorsa eşleme önerilir; sınırda, çakışan veya belirsiz kayıtlar karar listesine alınır. Bölüm kodu/etiketleri güvenilir kurum listesi veya gerekçeli manuel doğrulamayla eşlenir.
4. **Önizleme:** Yerleştirme XLSX'i yüklenince ham satırlar, dosya özeti, bekleyen kimlik ve birim eşlemeleri gösterilir. Hatalı/kapsam dışı satır sessizce atlanmaz. Yalnız doğrulanmış öğrenci kimliği, Teknoloji Fakültesi program kapsamı ve gerçek çalışma birimi bulunan satırlar uygulanabilir olur.
5. **Onaylı uygulama:** Sekreter doğrulanmış satırları tek işlemde uygular; öğrenci, dönem, fiilî birim ve tarihli sorumlu atamasında tekrar/çakışma yeniden denetlenir. Başarısız parti yarım kayıt bırakmaz. Parti ile satırların kaynak bağı ve karar denetim izi saklanır. Geçmiş arşiv ve başvuru kayıtları değişmez.
6. **Geçiş ve sıkılaştırma:** Yeni yazmalar doğrulanmış dönem kimliği ister; eski okumalar geçici olarak tarih/metin dönemiyle çalışır. Eski belirsiz kayıtlar çözüldükten sonra uygun tekillik ve zorunluluk kuralları aşamalı uygulanır. Geri dönüşte uygulama eski okuma yoluna dönebilir; yeni tabloları silmek veya mevcut veriyi geriye doğru ezmek gerekmez.

## 4. API ve yetki sırası

İlk paket, **salt okunur** `GET /api/v1/program-donemleri`, `GET /api/v1/bolumler` ve kapsamlı `GET /api/v1/ogrenciler` ile başlar. Sekreter için `POST /program-donemleri` yalnız onaylı dönem tarihleri/ayarlarını; `PUT /bolumler/{id}` yalnız doğrulanmış kurum kodu ve bölüm eşlemesini kaydeder. Ardından `POST /aktarimlar` (`multipart/form-data`, dönem kimliği), `GET /aktarimlar/{id}` (satır eşleşme durumları) ve `POST /aktarimlar/{id}/uygulamalar` (doğrulanmış eşlemeler) eklenir. Oluşturma `201` ve `Location`, kapsam ihlali `403`, veri/çakışma `400/409`, sürüm uyuşmazlığı `412` ve dosya sınırı `413/415` ile döner; tarayıcı yazmalarında CSRF uygulanır.

`POST/PATCH /ogrenciler` ve `POST/PATCH /katilimlar` mevcut başvuru, profil ve dönem açma işlemlerinden **ayrı** tasarlanır. Bu uçlar ancak dönem bağı, doğrulanmış kimlik ve pasife alma geçişi netleştirilince açılır. Eski `ProgramController.Register` öğrenci ile ilk katılımı aynı anda oluşturduğundan doğrudan API'ye taşınmaz. Yalnız Teknoloji Fakültesi sekreteri kayıt yazabilir; öğrenci ve tarihli yetkisi olan personel yalnız kendi kapsamını okuyabilir. Program dönemi, birim ve katılım yazmaları eski raporların yıl bazlı görüntüsünü değiştiremez.

## 5. Dış bağımlılıklar ve yerel çalışma

- Kurumun **öğrenci/personel dizini, bölüm kodları ve kimlik doğrulama** sözleşmesi henüz sağlanmadı. Gerçek kaynak yokken API'den doğrulanmış gibi kimlik veya bölüm kodu üretilmez; sekreterin kaynağını kaydettiği manuel doğrulama kullanılır. Kurumsal okul parolası yerel uygulamada toplanmaz.
- Yerleştirme dosyasının yetkili sahibi, hangi yılların aktarılacağı ve kolonların kesin anlamı kurumla teyit edilir. Kaynak dosya örneğinin eksik kimlik alanları tahminle doldurulmaz.
- Yarım gün izin kesintisi, son ay sayısal eşiği, eğitim ödemesi ve banka hesabı sahipliği bu geçişin kapsamındaki verilere uydurulmaz. `null`/beklemede durumları korunur; ödeme hazır sayılmaz.

**Tamamlanma ölçütü:** Aynı öğrenci/dönem ve aynı dosya tekrarı güvenle reddedilir; belirsiz etiketler bekler; yalnız doğrulanmış satırlar katılım yaratır; geçmiş yıl ve başvuru kayıtları aynı kalır; yetki, migration ve geri dönüş ayrı SQL kabul veritabanında doğrulanır.
