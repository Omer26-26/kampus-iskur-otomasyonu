# Yerel oturum REST kaynakları

`GET /api/v1/oturum/ben` mevcut öğrenci veya program personeli oturumunu okur. JSON yanıtı `kullaniciKimligi`, `roller`, `birimKimlikleri` ve `etkinMi` alanlarını içerir. Personel için güncel tarihli birim ataması; sekreter için etkin Teknoloji Fakültesi birimleri; öğrenci için kendi güncel fiilî birimi döner. Pasif öğrencinin geçmişi okunabilir, ancak `etkinMi` değeri `false` olur. Oturum yoksa `401` döner. Yanıt özel önbelleğe alınmaz.

`POST /api/v1/oturum/kapat` yerel oturumu temizler ve `204 No Content` döner. `RequestVerificationToken` CSRF başlığı zorunludur; başlık olmadan işlem reddedilir.

Bu kaynaklar mevcut yerel girişin durumunu bildirir. Belgedeki `GET /oturum/baslat` kurumsal OIDC yönlendirmesi, kurumun istemci kimliği, geri dönüş adresi ve sağlayıcı sözleşmesi sağlanınca bağlanacaktır.
