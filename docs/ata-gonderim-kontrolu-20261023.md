# Ata dalı gönderim kontrolü — 23 Ekim 2026

- Etkin devam yöntemi: fakülteye asılan sabit QR. Kod periyodik olarak yeniden oluşturulmaz.
- Gönderilecek kopya derlendi: 0 hata, 0 uyarı. İlk derlemede NuGet güvenlik verisine erişim uyarısı alınmıştı; bağımlılık geri yükleme ve son derleme başarılı oldu.
- 176 iş kuralı/controller kontrolü başarılı.
- 23 sabit QR kontrolü başarılı.
- İstemci testleri: 18 gezinme, 5 sabit kamera okuyucu kontrolü ve 7 eski istemci regresyon kontrolü başarılı. Eski dinamik QR uçları aktif uygulamada kapalıdır.
- ProgramDbContext migration modeliyle kaynak modeli arasında fark yok.
- Kurulum betiği ayrı IskurVerification_Push_20261023 veritabanında sıfırdan ve ikinci kez çalıştırıldı. Her iki işlem başarılı; asıl veritabanı değiştirilmedi.
- Program ve arşiv FK bağımlılıkları için kurulum sırası program başlangıç şeması → arşiv şeması → güncel program ilişkileri olarak düzeltildi.
- Yerel veritabanı, yüklenmiş kişisel belgeler, yedekler ve bulut erişim anahtarları gönderime dahil edilmedi.
- Vize raporu, Türkçe draw.io şeması ve PNG görseli, ayrıntılı Excel test planı depoya eklendi.
- Figma: depo yönergesindeki dosyaya düzenleme erişimi sağlanamadı; eşitleme tamamlanmadı. Bekleyen ekranlar design/figma-transfer-state.json dosyasında kayıtlı.
