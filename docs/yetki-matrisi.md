# İŞKUR Otomasyonu Yetki Matrisi

Bu matris, `iskur.docx` ve `iskur_vize.docx` kapsamındaki öğrenci, danışman, bölüm başkanı, fakülte sekreterliği ve dekanlık rollerinin hedef yetkilerini gösterir. Nihai idari yetkiler fakülte tarafından doğrulanmalıdır. Vizede gerçekten çalışan işlemler [vize teslim belgesinde](vize-teslim.md) ayrıca işaretlenmiştir; aşağıdaki QR, izin, görev ve ayrıntılı rapor yetkileri henüz tasarımdır.

| İşlem | Öğrenci | Danışman | Bölüm başkanı | Fakülte sekreterliği | Dekanlık |
| --- | --- | --- | --- | --- | --- |
| Profil / öğrenci kaydı | Kendi profilini görüntüleme, telefonunu düzenleme | Atanmış öğrencileri görüntüleme | Kendi bölümünü görüntüleme/düzenleme | Fakülte kayıtlarını görüntüleme/düzenleme | Fakülte kayıtlarını görüntüleme/düzenleme |
| Aylık çalışma planı | Yalnızca kendi taslak planını ekleme/düzenleme/kaldırma | Atanmış öğrencilerinin plan gün sayılarını görüntüleme | Kendi bölümünün plan gün sayılarını görüntüleme | Fakülte plan gün sayılarını görüntüleme | Fakülte plan gün sayılarını görüntüleme |
| Öğrenci listesi filtreleri | — | Kendi öğrencilerinde arama/ay-yıl | Kendi bölümünde arama/danışman/ay-yıl | Fakülte genelinde filtreleme | Fakülte genelinde filtreleme |
| Demo başvuru ön incelemesi | Kendi başvurusunu görüntüleme | — | — | Görüntüleme ve karar | Görüntüleme ve karar |
| Tam rapor / dışa aktarma (final hedefi) | Kendi geçmişi | Atanmış öğrenciler | Kendi bölümü | Yetkili fakülte raporları | Üst düzey fakülte raporları |
| QR ile devam kaydı (final hedefi) | Yalnızca kendisi | Atanmış öğrencilerinin devamını görüntüleme/bildirme | Kendi bölümünü görüntüleme | Tümünü görüntüleme ve gerekçeli düzeltme | Tümünü görüntüleme |
| İzin talebi ve bakiye (final hedefi) | Kendi talebini oluşturma/görüntüleme | Atanmış öğrencilerinin durumunu görüntüleme | Kendi bölümünü görüntüleme | Talebi değerlendirme ve bakiye yönetimi | Üst düzey onay |
| Birim ve danışman ataması (final hedefi) | Görüntüleme | Kendi atamasını görüntüleme | Kendi bölümünün danışmanını atama/değiştirme | Çalışma birimini atama/değiştirme | Gerektiğinde tüm atamaları görüntüleme |
| Görev ve değerlendirme (final hedefi) | Kendi görevlerini görüntüleme | Atanmış öğrencilerine görev/not/durum girme | Kendi bölümündeki kayıtları görüntüleme | Gerektiğinde kayıtları görüntüleme | Üst düzey rapor |
| İlişik kesme kararı (final hedefi) | — | Sorunu bölüm başkanına bildirme | Dekanlığa bildirme | Süreci kayıt altına alma | Mevzuat ve yetki sınırları içinde karar kaydı |

## Uygulama ilkeleri

- URL veya formdaki öğrenci/bölüm kimliği tek başına yetki vermez; sorgu kullanıcının kapsamına göre daraltılır.
- Danışman ataması tarihli tutulur. Eski danışman yeni dönemin verilerine otomatik erişim kazanmaz.
- Hassas alanlar (T.C. kimlik numarası, IBAN ve belgeler) yalnızca görevi gerektiren yetkililere gösterilir; erişim ve dışa aktarma denetlenir.
- `Coordinator` rolü yalnızca mevcut geliştirme demosuyla uyumluluk için geçici takma addır; gerçek hesaplarda kullanılmaz.
- Programdan ilişik kesme, yazılımın uyarısından bağımsız insan kararıdır.
