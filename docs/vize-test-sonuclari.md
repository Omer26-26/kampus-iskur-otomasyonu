# Vize kabul testi — 22 Ekim 2026

Test ortamı: .NET 9 geliştirme profili, yerel SQLite (`App_Data/iskur-vize.db`), kurgusal hesaplar. Üretim SQL Server ve gerçek üniversite servisleri bu çalıştırmada test edilmedi.

| Kontrol | Sonuç |
| --- | --- |
| `dotnet restore --ignore-failed-sources` | Başarılı |
| `dotnet build --no-restore` | Başarılı; 0 uyarı, 0 hata |
| Yönetici demo girişi ve Öğrenciler GET | Başarılı, HTTP 200 |
| Öğrenci demo girişi; Profil, Plan, Ödemeler GET | Başarılı, üçü de HTTP 200 |
| Yeni kurgusal öğrenci oluşturma | Başarılı; detay sayfasında yeni ID ve kayıt görüldü |
| Oluşturulan öğrencinin ad/telefon güncellemesi | Başarılı; filtreli listede güncel ad bulundu |
| Elif için çalışma günü ekleme ve saat güncelleme | Başarılı; takvim yeniden açıldığında güncel saat görüldü |
| Uygulama yeniden başlatıldıktan sonra öğrenci ve vardiya kaydı | Başarılı; aynı kayıtlar SQLite dosyasında korundu |
| Danışman hesabının öğrenci kapsamı | Yalnızca atanmış Elif listelendi; başka bölümden Mehmet listelenmedi |
| Bölüm başkanının öğrenci kapsamı | Yalnızca kendi bölümündeki kayıtlar listelendi |
| Danışman için genel yönetim paneli | Yetki reddi akışına yönlendirildi |

Bu testler gerçek SSO, SÜMOB, SQL Server dağıtımı, izin/QR/görev süreçleri veya gerçek ödeme hesabının doğrulaması değildir. Yerel test sırasında eklenen kurgusal öğrenci ve çalışma günü yalnızca Git tarafından yok sayılan SQLite dosyasındadır; GitHub'a gönderilmez. Temiz klonda başlangıç örnekleri yeniden oluşturulur.
