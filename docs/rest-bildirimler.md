# Program bildirimleri

Teknoloji Fakültesi programının mesaj ve bildirim kutusu mevcut oturumla çalışır. REST yolları `/api/v1` altında yer alır.

| Yöntem ve yol | Davranış |
| --- | --- |
| `GET /bildirimler` | Alıcısı oturumdaki kişi olan, mesaj tarihindeki katılım ve birim yetkisine uyan en yeni 100 bildirimi döndürür. Yanıt konu ve içerikte T.C. kimlik numarası ile IBAN'ı maskeler. |
| `PATCH /bildirimler/{id}` | Alıcının yetkili olduğu bildirimi okundu olarak işaretler; `RequestVerificationToken` başlığı zorunludur. Tekrarlı istek ek denetim izi üretmez. |

Başkasına ait veya tarihi itibarıyla kapsam dışı bildirime erişim `404` döndürür. Oturumsuz istek `401` döndürür. Pasif öğrenci kendi tarihli bildirimlerini okuyabilir; okundu durumunu değiştiremez (`403`). Program mesajları kişi ve rol kimliğiyle eşleşir. Yönetici dışındaki personel kapsamı tarihli birim ve öğrenci atamasından hesaplanır. Eski `UnitId` eşleşmesi yalnız güncel gün için yedek olarak kullanılır.

MVC mesaj kutusu da gelen mesajlar için aynı görünürlük ve maskeleme kuralını uygular. Kullanıcının kendi gönderdiği mesajlar geçmişte görüntülenebilir. Mesaj gönderme, mevcut MVC formunda kalır; REST'te yeni mesaj oluşturma ucu yoktur. Kurum içi anlık bildirim kanalı ve haricî iletişim entegrasyonu tanımlı değildir.

Odak denetimleri: `dotnet run --project Verification/Verification.csproj -c Release -- --notification-api-tests`; MVC mesaj akışı genel doğrulama içinde `ProgramMessagesTests` ile sınanır.
