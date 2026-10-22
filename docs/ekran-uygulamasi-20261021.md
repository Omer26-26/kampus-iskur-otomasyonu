# Gerçek uygulama ekranları — 21.10.2026

Önceki teslim gereksinim belgesi ve örnek verili taslaklardan oluşuyordu. Bu çalışmada tasarımlar gerçek ASP.NET Core MVC uygulamasına taşındı. Yerel adres: http://localhost:5188/Program. Eski http://localhost:5192/index.html artık bu uygulamaya yönlendirir; taslak taslak-arsiv.html altında korunur.

## Uygulanan ekranlar

- Genel bakış: SQL kayıtlarından rol kapsamı, dönem metrikleri, bekleyen işlemler ve son hareketler.
- Öğrenci kaydı: gerçek profil, katılım başlangıcı bekleyenler, mevcut kayıt ve belge ekranları, iletişim/birim/dönem işlemleri.
- Aylık plan: gerçek ay/yıl, kayıtlı günler, ders/sınav beyanı, canlı gün/saat toplamı, kaydetme ve yetkili değerlendirmesi.
- Danışman ataması: bağımsız ekran, bölüm başkanı atama formu, aynı fakülte/bölüm aktif danışman adayları, tarihli geçmiş; pasif personel geçmişte görülebilir fakat yeni aday değildir.
- İzin: mevcut talep, belge yükleme, bakiye ve gerekçeli yetkili kararı.
- Devam: gerçek devam geçmişi, yetkili QR penceresi ve öğrenci QR/kod doğrulaması.
- Görev: mevcut görev, değerlendirme, bildirim ve üst birime iletim işlemleri.
- Rapor: seçili ayın gerçek plan/devam özeti, kapsam filtreli ayrıntı ve CSV. Rapordan dönüşte ortak filtreler korunur.
- Program yönetimi: mevcut katalog, aktarım ve sistem yetkili işlemleri; yetkisiz doğrudan adres 403 verir.

Tüm roller aynı menü ve üst kimlik yerleşimini kullanır. Kurumsal lacivert/sarı korunur; boş durumlar, odak, dokunma alanları, kart ve tablo tipografisi tutarlıdır. Menü geçişleri başlık, içerik, adres, tarayıcı başlığı ve aktif menüyü birlikte değiştirir; geri/ileri ve eski rapor bağlantısı çalışır. Geniş takvim/tablo kendi alanında kayar. Mevcut API yetkileri, tarih kısıtları ve veri geçmişi korunur; sahte başarı veya rol seçici kullanılmaz.

## Doğrulama

- Derleme: 0 hata, 0 uyarı (`product-implementation-build.txt`).
- Temel mantık: 72 başarılı kontrol (`product-core-tests.txt`).
- Beş gerçek yerel hesap: 60 başarılı giriş, doğrudan görünüm, ortak menü ve yönetim sunucu yetkisi kontrolü (`product-role-tests.txt`). Gerçek kayıtlar değiştirilmedi.
- JavaScript gezinme: 18 başarılı kontrol (`product-navigation-tests.txt`).
- Sentetik SQL üzerinde gerçek HTTP: 38 QR/dosya/yetki kabul kontrolü (`product-http-acceptance.txt`).
- Gerçek tarayıcı: 390, 820 ve 1440 pikselde sekiz görünümün 24 kontrolünde sayfa yatay taşması görülmedi. Mobil takvim 820 piksel içeriğini kendi 265 piksel alanında kaydırdı.
- Gerçek tarayıcı kayıt işlemi: yalnız `IskurVerification_RelationalCore_R2_20261020` sentetik veritabanında Kabul Testi 79d319f4 öğrencisine Kasım 2026 için 2/9/16/23/30 tarihlerinde toplam 37,5 saat plan kaydedildi. Otomatik yenileme sonrası Bekliyor durumu ve beş tarih kalıcı olarak görüntülendi. Aynı öğrenci/ay filtreleriyle ayrıntılı rapor açıldı. Test sekmesindeki uyarı/hata günlükleri boştu.
- Görseller: `sistem-tasarimi/uygulama-genel-bakis.png`, `uygulama-plan-kayit.png`, `uygulama-plan-mobil.png`, `uygulama-raporlar.png`. Bunlar çalışan MVC ekranlarıdır.

## Sınırlar

Sekreterlik ve dekanlık mevcut uygulamada ortak FACULTY yetkisindedir; kurum kararı olmadan yeni bir onay zinciri üretilmedi. Belgedeki vize sonrası entegrasyon, resmi imza ve bildirim teslimi gibi öneriler uygulanmış sayılmaz. Fiziksel telefon kamerası/dosya kabulü kullanıcı isteğiyle ertelenmiştir. Canlıya dağıtım yapılmadı ve tam yayın onayı verilmedi.
