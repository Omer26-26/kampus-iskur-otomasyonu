# Veritabanı, kullanıcı, izin ve sorumlu personel geliştirme planı

**Tarih:** 30 Kasım 2026
**Kapsam:** Teknoloji Fakültesi İŞKUR programı, ASP.NET Core MVC ve SQL Server.

## Kararlar ve mevcut durum

- “Danışman atama izleme”, öğrencinin **Sorumlu Personel** atamasını izleme anlamındadır. Önceki akademik danışman kayıtları tarihsel veri olarak kalır; yeni yetki veya güncel sorumluluk kaynağı olmaz.
- İzin yalnız öğrencinin gelecekteki, onaylı çalışma planı tarihinden alınır; uygun işlem anında geçerlidir. Sunucu tarafındaki plan, bakiye, tatil, devam ve son ay denetimleri korunur. Mevcut arayüz bu günleri açılır listede gösteriyor.
- Sekreter bugün Birim Sorumlusu ve Sorumlu Personel hesabı oluşturabiliyor. Öğrenciye bireysel Sorumlu Personel ataması tarihli olarak kaydediliyor; ekranda yalnız güncel kişi öne çıkarılıyor. Genel izleme ve boş/çakışan atama görünümü eksik.
- Hesap tabloları, program tabloları ve eski arşiv tabloları ayrı EF Core bağlamlarında. Tablo/alan adları ile bazı doğrudan SQL sorguları İngilizce. Canlı ortamda barındırılan hızlı demo girişleri ve sentetik hesaplar var.

## 1. Envanter ve ad sözlüğü

1. SQL Server'daki tablo, sütun, PK/FK, indeks, kısıt, görünüm, migration ve doğrudan SQL sorgularını çıkar. Üç bağlamı (`ApplicationDbContext`, `ProgramDbContext`, `LegacyDbContext`) ayrı kaydet.
2. Her ad için eski → yeni eşleme tablosu hazırla. SQL tanımlayıcılarında Türkçe sözcüklerin ASCII yazımını kullan (`Ogrenciler`, `Katilimlar`, `AylikPlanlar`, `PlanliGunler`, `Izinler`, `Birimler`, `Personeller`, `OgrenciSorumluAtamalari`); ekrandaki etiketlerde doğru Türkçe karakterleri kullan. Teknik `Id` anahtarları ve mevcut dönem kodları için tek bir kural belirle.
3. Canlıdaki sentetik hesapları yalnız e-posta adına göre değil, sabit kimlikleri, hesap bağlantıları ve ilişkili program kayıtlarıyla envantere al. İlk gerçek yetkili hesapların kim tarafından açılacağını ve öğrenci hesabının hangi doğrulanmış kayıttan üretileceğini belirle.

**Bitti ölçütü:** Her tablo ve alanın sahibi, yeni adı ve etkilenen kod/sorgu listesi belli; test hesapları gerçek hesaplardan güvenle ayrılabiliyor.

## 2. Gerçek kullanıcı oluşturma ve demo hesaplarını kaldırma

1. Mevcut sekreter ekranındaki personel oluşturmayı temel al. Teknik yöneticinin sekreter hesabı açabildiği, sekreterin yalnız Birim Sorumlusu ve Sorumlu Personel oluşturabildiği rol sınırını arayüz ve sunucuda uygula. Kurumsal e-posta tekil, sicil isteğe bağlı, hesap etkinlik durumu ve işlem izi zorunlu olsun.
2. Öğrenci giriş hesabını doğrulanmış öğrenci/kayıt kaydıyla eşleştir. Hesap açmak, öğrenciyi programa kabul etmek veya katılım başlatmak anlamına gelmesin. Mevcut başvuru/evrak karar akışını bu paket içinde değiştirme.
3. İlk gerçek teknik yönetici ve sekreter hesaplarını oluştur; her rol ve en az bir öğrenciyle giriş, yetki kapsamı ve parola teslimini dene. Tek kullanımlık ilk parola yalnız oluşturma anında gösterilsin; düz metin log veya dışa aktarıma girmesin.
4. Ardından canlı `HostedDemoLogin` özelliğini ve hızlı giriş düğmelerini kapat. Sabit demo kimliklerine bağlı hesapları pasife alıp oturumlarının artık işlem yapamadığını doğrula. Bu hesapların bağlı olduğu sentetik iş kayıtlarını ve dış anahtarları envantere al; doğrulanmış kimlik listesiyle hesapları canlı hesap tablolarından kaldır. Geçmiş işlem izinin tutulması gereken alanları kişisel test kimliği taşımayacak biçimde koru. Geliştirme/test verileri ayrı sentetik veritabanında kalsın.

**Bitti ölçütü:** Gerçek kullanıcılar kendi rolleriyle giriş yapıyor; canlı hızlı demo girişi yok; canlı hesap tablolarında sentetik test kullanıcısı kalmıyor; program ve denetim geçmişi tutarlı kalıyor.

## 3. İzin için çalışma günü takvimi

1. Açılır gün listesini, mevcut program takvimiyle aynı ay/hafta gezinmesini kullanan izin seçimine dönüştür. Yalnız öğrencinin onaylı planındaki izin almaya uygun tarihler seçilebilir olsun. Ders, sınav, eğitim, tatil, alınmış izin ve devam kaydı aynı gün ayrıntısında farklı simge ve metinle görünsün.
2. Tarihe tıklanınca çalışma saatleri/dilimi, kalan hak ve gerekçe alanı olan ayrıntı penceresi açılsın. Uygun olmayan tarihler nedenleriyle görünür ama seçilemez olsun. Klavyeyle erişilebilir görünüm sağla.
3. Anlık uyarılar kullanıcıya yol göstersin; kesin karar mevcut `ProgramDirectLeaveService` içindeki sunucu denetiminden geçsin. Başarıdan sonra takvim durumu, izin geçmişi ve bakiye tek yenilemede tutarlı güncellensin. İzin yine yetkili onayı beklemeden alınsın.

**Bitti ölçütü:** Öğrenci yalnız kendi uygun plan gününe izin alabiliyor; geçmiş/tatil/çakışan/devamlı günler ve yetersiz bakiye sunucuda reddediliyor; ay ve hafta görünümünde sonuç aynı.

## 4. Sorumlu Personel atamasını izleme

1. Birim yönetiminde dönem, tarih, bölüm, fiilî birim, personel, aktif/pasif ve “atanmamış / yakında bitiyor / çakışıyor” filtreleriyle bir izleme tablosu ekle.
2. Her öğrencide **o tarihte geçerli bireysel Sorumlu Personel** ile **birimden gelen sorumluyu** ayrı göster; hangi kuralın geçerli sorumluyu belirlediğini yaz. Başlangıç, bitiş, atayan kişi ve atama geçmişi görüntülensin. Birim değişikliği bireysel atamayı kapatıyorsa bu durum açık gösterilsin.
3. Sekreter Teknoloji Fakültesi kapsamını, Birim Sorumlusu yalnız kendi tarihli birim kapsamını görsün. Sorumlu Personel yalnız kendisine bağlı öğrencileri görsün; öğrenci kendi güncel sorumlusunu salt okunur görsün. URL/API üzerinde aynı kapsam uygulanmalı.
4. Boşluk, mükerrer etkin atama, pasif personel ve dönem geçişi için uyarı üret. Atama değişikliğinde eski tarihleri yeniden yazma; yeni kayıt ve işlem izi oluştur.

**Bitti ölçütü:** Bir öğrenci ve geçmiş bir tarih için sorumlu kişi açıklanabiliyor; atanmamış öğrenciler bulunuyor; yetkisiz rol başka birimin atamalarını okuyamıyor veya değiştiremiyor.

## 5. Fiziksel veritabanı adlarını Türkçeleştirme

1. Önce eşleme sözlüğünü ve mevcut veriye sahip test veritabanını tamamla. Ardından yeni EF Core migration'larında `RenameTable`/`RenameColumn` kullan; tabloyu düşürüp yeniden oluşturma. PK/FK, indeks ve CHECK kısıtlarını, migration geçmişlerini ve üç bağlamın ortak kullandığı tabloları birlikte ele al.
2. Ad değişimlerini hesaplar → güncel program → arşiv olarak küçük paketlere ayır. Doğrudan SQL, kurulum betikleri, rapor/CSV, SSMS sorgu örnekleri ve testleri aynı pakette güncelle. Dışarıdan kullanılan eski SQL adları varsa geçici salt okunur uyumluluk görünümleri tanımla.
3. Her paket için boş veritabanına sıfırdan kurulum ve dolu sentetik veritabanında migration dene. Öncesi/sonrası satır sayısı, kritik toplamlar, FK bütünlüğü ve örnek eski/yeni dönem sorgularını karşılaştır. Canlı geçişte uygulama kodu ile şema sürümünü aynı dağıtım adımında değiştir; geri dönüş betiği ve doğrulama kaydı hazır olsun.

**Bitti ölçütü:** SSMS'de kararlaştırılan güncel tablolar ve alanlar Türkçe adlarla görünüyor; veri sayısı ve ilişkiler korunuyor; yeni kurulum ve mevcut veritabanından yükseltme aynı testleri geçiyor.

## Uygulama sırası ve kontrol kapısı

Önce **envanter**, sonra **gerçek kullanıcı geçişi**, **izin takvimi**, **atama izleme**, en son **fiziksel veritabanı adları**. Böylece canlı hesap erişimi güvenceye alınır ve iş akışı hataları büyük şema değişikliğinden ayrı doğrulanır. Her aşamada rol/yetki, dönem sınırı, pasif hesap, çakışma ve geçmiş veri kontrolleri tamamlandıktan sonra bir sonraki aşamaya geçilir.
