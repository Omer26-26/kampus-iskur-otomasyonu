# Vize kabul testi — 22 Ekim 2026

## SQL Server geçişi sonrası doğrulama

SQL Server 2025 Express `SQLEXPRESS` örneği kuruldu; `sqlcmd` ile sürüm `17.0.1000.7`, Express Edition ve hizmetin çalıştığı doğrulandı. Eski yerel dosya salt okunur açılarak 3 bölüm, 3 çalışma birimi, 9 kullanıcı, 4 öğrenci, 4 katılım dönemi, 1 danışman ataması, 1 aylık plan, 3 çalışma günü ve 4 denetim kaydı SQL Server'a taşındı. Kaynak dosya silinmedi. SQL Server'da `InitialCore` migration kaydı ve öğrenci/plan/gün sayıları tekrar sorgulandı.

`dotnet test tests/IskurOtomasyonu.Tests/IskurOtomasyonu.Tests.csproj` başarılı: seçilen ayda planlı günü olan öğrencileri listeleme, başka yılın aynı ayını dışlama ve geçmiş ay için doğru katılım dönemini seçme testleri geçti (3/3). SQL Server bağlantılı uygulama `http://127.0.0.1:5063` üzerinde başladı. Yönetici oturumuyla HTTP kontrolünde filtresiz liste 4, Ekim 2026 filtresi 1, Eylül 2026 filtresi 0 öğrenci döndürdü; üç yanıt da HTTP 200 idi. Bu, ay/yıl filtrelemesinin artık yalnızca sayıyı değil listeyi de daralttığını doğrular.

## İlk vize kabul testi (SQLite kullanılan önceki sürüm)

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

Bu ilk testler gerçek SSO, SÜMOB, SQL Server dağıtımı, izin/QR/görev süreçleri veya gerçek ödeme hesabının doğrulaması değildi. O sırada yerel testte eklenen kurgusal öğrenci ve çalışma günü yalnızca Git tarafından yok sayılan SQLite dosyasındaydı; yukarıda anlatılan geçişte SQL Server'a aktarıldı. Kaynak dosya GitHub'a gönderilmez.
