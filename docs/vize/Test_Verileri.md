# Vize için test verileri

Canlı sunumda yalnız kurgusal kişiler kullanın. Bu depo yerel veritabanını ve mevcut giriş hesaplarını içermez.

- Örnek öğrenci numarası: `233301033` (23 giriş yılı, 33 bölüm, 01 normal öğretim, 033 sıra).
- Öğrenci test parolası: altı rakam; örneğin `123456`.
- Personel kullanıcı adı: `isim_soyisim@selcuk.edu.tr`; girişte alan adı yazılmadan da kullanılabilir.
- Personel test parolası: altı küçük harf; örneğin `abcdef`.
- Roller: öğrenci, danışman, bölüm başkanı, dekan, fakülte sekreteri ve sistem yöneticisi.
- Dekan ve fakülte sekreteri ayrı hesaplara ve unvanlara sahip olur; kendi fakültelerindeki yönetim yetkileri aynıdır.

İlk sistem yöneticisi `tools/New-StaffAccount.ps1` ile oluşturulur. Sonraki personel hesapları sistem yöneticisinin kullanıcı yönetiminden eklenir. Öğrenci hesabı ve kazanan öğrenci kaydı ayrı kavramlardır; canlı gösterimden önce hesabın doğru program profiline bağlandığını kontrol edin.

Ayrı bir sentetik SQL ortamı için `Verification/RegistrationDecisionTests.cs` içindeki test kurulumunu inceleyin. `--registration-decision-tests` yalnız `IskurVerification_RegistrationDecisions` adlı, bu koşu için hazırlanmış boş test veritabanında kullanılmalıdır; aynı sabit test kullanıcıları mevcutsa yeniden kayıt eklemeye çalışır. Asıl veritabanında test verisi üretmez.
