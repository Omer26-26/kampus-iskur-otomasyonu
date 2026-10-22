# Program önyüzü — 20 Ekim 2026

Mevcut Selçuk Üniversitesi logo dosyaları değiştirilmedi. Projedeki lacivert/sarı renk değişkenleri ve kurumsal üst/alt bilgi düzeni korundu. Üniversitenin görsel kimlik sayfası referans alındı: https://selcuk.edu.tr/anasayfa/detay/39868 . Bu çalışma kurum tarafından verilmiş bir tasarım onayı değildir.

Program ekranına gerçek verilerden dönem özeti, anlaşılır rol adları, filtre/rapor kısayolları ve öğrenci kartları eklendi. İzin, devam ve görev geçmişleri açılır bölümlere ayrıldı. Yönetim menüsü rol kapsamında sadeleştirildi. Öğrenci ve danışman filtreleri adla seçilebilir; kayıt anahtarları gizli form alanlarında korunur.

Takvim kayıtlı günleri, çalışma dilimlerini, ders ve sınav beyanlarını yükler. Hafta sonu/tatil ve katılım dönemi dışındaki günler kapalıdır. Sınav seçimi aynı gündeki çalışma seçimini kaldırır. Renklerin yanında metinsel açıklama bulunur. Rapor ve QR ekranları aynı tasarım diline taşındı; CSV ve sunucu yetki kontrolleri korunur.

Doğrulama:
- Derleme: 0 hata; önceden bulunan Supabase nullable uyarıları devam ediyor.
- Beş sentetik rolle 30 HTTP kontrolü başarılı (`frontend-http.txt`). Gerçek öğrenci kayıtları test için kullanılmadı.
- Tarayıcıda masaüstü ve 390 px mobil görünüm incelendi; ana sayfa genişliğinde yatay taşma görülmedi.
- Kayıtlı 20 Ekim tam gün / 21 Ekim yarım gün seçimleri ve sınav seçiminin çalışma kutusunu kapatması doğrulandı.
- Ekran görüntüleri: `frontend-desktop.png`, `frontend-mobile.png`.

Tüm işlemlerin gerçek telefon/kamera ile kurumsal kullanıcı kabulü bu kontrolün kapsamında tamamlanmış sayılmaz.
