# Yerel hesap yenileme — 21 Ekim 2026

Kullanıcının talebiyle IskurOtomasyonuDb üzerinde dört personel rolü ve bir öğrenci hesabı oluşturuldu. Öncesinde CHECKSUM ile COPY_ONLY yedek alındı ve RESTORE VERIFYONLY başarılı oldu. İşlem Serializable transaction içinde uygulandı. Eski personel hesabı devre dışı bırakıldı; dört eski öğrenci giriş kaydı ve hesap bağlantısı kaldırıldı; program/üye geçmişi korundu. Yeni öğrenci Deniz Örnek (900000027), kullanıcı isteğiyle oluşturulan sentetik kişidir; TC/telefon örnek ve gerçek dışıdır. Teknoloji Fakültesi / Bilgisayar Mühendisliği kapsamı kullanıldı. Program kabulü veya danışman ataması oluşturulmadı.

Şifreler metin dosyasına yazılmadı; App_Data altında Windows DPAPI ile korunan CLIXML kimlik bilgileri bulunmaktadır. Kullanıcıya sohbet içinde teslim edildi.

LegacyRoleFilter artık kaldırılmış öğrenci hesaplarının eski oturumlarını 401 ile reddeder ve oturumu temizler. İki regresyon testi eklendi. Build: 0 uyarı, 0 hata. 72 çekirdek kontrol başarılı. Beş rolün gerçek yerel HTTP girişi ve Program ekranı başarılı; öğrenci profil bağlantısı ilk girişte mevcut kimlik servisiyle oluşturuldu. Yerel uygulama localhost:5188 üzerinde yeniden başlatıldı. İnternete dağıtım yapılmadı. Fiziksel QR kabul testi önceki kapsamdan ertelenmiş durumdadır.
