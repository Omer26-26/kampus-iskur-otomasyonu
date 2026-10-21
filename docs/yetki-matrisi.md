# İŞKUR Otomasyonu Yetki Matrisi

Bu matris, `iskur.docx` içindeki dört rolün uygulanacak başlangıç kapsamıdır. Nihai idari yetkiler fakülte tarafından doğrulanmalıdır. Her işlemde rol kontrolüne ek olarak kayıt sahipliği, bölüm ve aktif danışman ataması sunucu tarafında denetlenir.

| İşlem | Öğrenci | Danışman | Bölüm başkanı | Dekanlık / fakülte sekreterliği |
| --- | --- | --- | --- | --- |
| Kendi profilini görüntüleme, izin verilen alanları düzenleme | Evet | — | — | Tüm öğrencileri yetkisi kapsamında görüntüleme/düzenleme |
| Aylık çalışma planı oluşturma ve düzeltme | Yalnızca kendi planı, açık dönem içinde | Atanmış öğrencilerinin planını görüntüleme | Kendi bölümünü görüntüleme | Tümünü görüntüleme, yetkili onay/düzeltme |
| QR ile devam kaydı | Yalnızca kendisi | Atanmış öğrencilerinin devamını görüntüleme/bildirme | Kendi bölümünü görüntüleme | Tümünü görüntüleme ve gerekçeli düzeltme |
| İzin talebi ve bakiye | Kendi talebini oluşturma/görüntüleme | Atanmış öğrencilerinin durumunu görüntüleme | Kendi bölümünü görüntüleme | Talebi onaylama/ret, bakiye ve uyarı yönetimi |
| Birim ve danışman ataması | Görüntüleme | Kendi atamasını görüntüleme | Kendi bölümünün danışmanını atama/değiştirme | Çalışma birimini atama/değiştirme |
| Görev ve değerlendirme | Kendi görevlerini görüntüleme | Atanmış öğrencilerine görev/not/durum girme | Kendi bölümündeki kayıtları görüntüleme | Gerektiğinde tüm kayıtları görüntüleme |
| Rapor ve dışa aktarma | Kendi geçmişini görüntüleme | Atanmış öğrencileri için görüntüleme | Kendi bölümü için rapor | Fakülte geneli, yetkili kişisel veri dışa aktarımı |
| İlişik kesme kararı | — | Sorunu bölüm başkanına bildirme | Dekanlığa bildirme | Mevzuat ve yetki sınırları içinde karar kaydı |

## Uygulama ilkeleri

- URL veya formdaki öğrenci/bölüm kimliği tek başına yetki vermez; sorgu kullanıcının kapsamına göre daraltılır.
- Danışman ataması tarihli tutulur. Eski danışman yeni dönemin verilerine otomatik erişim kazanmaz.
- Hassas alanlar (T.C. kimlik numarası, IBAN ve belgeler) yalnızca görevi gerektiren yetkililere gösterilir; erişim ve dışa aktarma denetlenir.
- `Coordinator` rolü yalnızca mevcut geliştirme demosuyla uyumluluk için geçici takma addır; gerçek hesaplarda kullanılmaz.
- Programdan ilişik kesme, yazılımın uyarısından bağımsız insan kararıdır.
