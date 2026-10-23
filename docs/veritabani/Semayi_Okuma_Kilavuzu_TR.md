# Veritabanı şeması ve ilişkiler
46 tablo, 334 sütun ve 42 SQL FK kısıtı gerçek veritabanı kataloğundan okunmuştur. Diyagramdaki adlar Türkçedir; gerçek SQL tablo adı şeklin açıklama alanında korunur.
PK birincil anahtar, FK yabancı anahtar, UK benzersiz anahtardır. “İkincil anahtar” FK ile aynı kavram değildir. PK dışındaki benzersiz alanlar UK olarak gösterilmiştir. Birden fazla UK işareti, bu alanların ayrı ayrı benzersiz olduğu anlamına gelmeyebilir; bileşik anahtarlar aşağıdaki listede birlikte yazılmıştır.
1–N: bir üst kayda sıfır veya birden çok alt kayıt bağlanabilir. 1–0..1: en fazla bir alt kayıt. Zorunlu/isteğe bağlı üst kayıt seçimi, FK sütununun boş bırakılabilmesine göre gösterilir.
N–N ilişkileri danışman atama geçmişi ve görev değerlendirmeleri gibi ara tablolarla kurulur; bunlar iki adet 1–N FK ilişkisidir. Hesap bağlantısı tablosu, benzersizlik kısıtları nedeniyle N–N değildir.
Kesikli bağlantılar mantıksal uygulama eşleştirmeleridir. Özellikle belge ret kararının belge, başvuru ve personel kimlikleri SQL FK kısıtı taşımaz. Denetim kaydındaki kullanıcı ve ilgili kayıt metinleri de FK değildir.
## Sayfalar
- 01 — Hesaplar ve katılım
- 02 — Başvuru ve belgeler
- 03 — Plan, izin ve görevler
- 04 — QR ve devam takibi
- 05 — Puantaj arşivi
- 06 — Denetim ve sistem kayıtları
- 07 — N–N ilişkilerinin açıklaması

## SQL tabloları ve Türkçe karşılıkları
| SQL tablo adı | Diyagramdaki Türkçe ad |
|---|---|
| ApplicationDocuments | Yüklenen belgeler |
| Applications | Evrak başvuruları |
| LegacyCell | Arşiv günlük puantaj hücreleri |
| LegacyChange | Arşiv değişiklik geçmişi |
| LegacyCompletion | Arşiv gün tamamlama kayıtları |
| LegacyCorrection | Arşiv düzeltme talepleri |
| LegacyEntry | Arşiv devam kayıtları |
| LegacyMember | Kazanan öğrenciler |
| LegacyMigrationHistory | Arşiv şema sürümleri |
| LegacyMonth | Arşiv aylık puantajları |
| LegacyProfile | Arşiv katılımcı profilleri |
| LegacyProfileDay | Arşiv sabit çalışma günleri |
| LegacySnapshot | Arşiv dondurulmuş öğrenci kayıtları |
| LegacyState | Arşiv aktarım durumu |
| LegacyTraining | Arşiv eğitim günleri |
| LegacyWeek | Arşiv haftalık planları |
| LegacyWeekDay | Arşiv haftalık çalışma günleri |
| LegacyWorkdayChange | Arşiv çalışma günü talepleri |
| ProgramAdvisorAssignment | Danışman atama geçmişi |
| ProgramAttendanceCampus | Yerleşkeler |
| ProgramDocumentReview | Belge ret kararları |
| ProgramEnrollmentOverride | Belge beklemeden başlangıç kararları |
| ProgramFacultyCampus | Fakülte ve yerleşke eşleştirmesi |
| ProgramIntegrityHistory | İlişki kuralı sürümleri |
| ProgramMigrationHistory | Program şema sürümleri |
| ProgramMonthlyPlan | Aylık çalışma planları |
| ProgramParticipation | Katılım dönemleri |
| ProgramPlanExcludedDay | Plan dışı günler |
| ProgramPlannedDay | Planlanan çalışma günleri |
| ProgramProgramAttendance | Giriş, çıkış ve devam kayıtları |
| ProgramProgramAudit | İşlem denetim kayıtları |
| ProgramProgramDepartment | Bölümler |
| ProgramProgramHoliday | Resmî tatiller |
| ProgramProgramLeave | İzin talepleri |
| ProgramProgramNotice | Öğrenci bildirimleri |
| ProgramProgramPolicy | Program kuralları |
| ProgramProgramStudent | Program öğrenci profilleri |
| ProgramProgramTask | Görevler |
| ProgramProgramWorkUnit | Program çalışma birimleri |
| ProgramQrSchedule | QR saat ayarları |
| ProgramQrWindow | Giriş ve çıkış zaman aralıkları |
| ProgramTaskEvaluation | Görev değerlendirmeleri |
| Staff | Personel hesapları |
| StudentAccountLink | Hesap ve öğrenci bağlantısı |
| Students | Öğrenci hesapları |
| Units | Başvuru çalışma birimleri |

## Gerçek yabancı anahtar ilişkileri
| Üst tablo | Alt tablo | İlişki | Alt tablodaki FK alanları |
|---|---|---|---|
| Evrak başvuruları | Yüklenen belgeler | 1 — 0..N | Başvuru kimliği |
| Başvuru çalışma birimleri | Evrak başvuruları | 0..1 — 0..N | Atanan birim kimliği |
| Arşiv dondurulmuş öğrenci kayıtları | Arşiv günlük puantaj hücreleri | 1 — 0..N | Dondurulmuş kayıt kimliği |
| Kazanan öğrenciler | Arşiv değişiklik geçmişi | 0..1 — 0..N | Kazanan öğrenci kimliği |
| Kazanan öğrenciler | Arşiv düzeltme talepleri | 1 — 0..N | Kazanan öğrenci kimliği |
| Kazanan öğrenciler | Arşiv devam kayıtları | 1 — 0..N | Kazanan öğrenci kimliği |
| Kazanan öğrenciler | Arşiv katılımcı profilleri | 1 — 0..1 | Kazanan öğrenci kimliği |
| Arşiv katılımcı profilleri | Arşiv sabit çalışma günleri | 1 — 0..N | Kazanan öğrenci kimliği |
| Arşiv aylık puantajları | Arşiv dondurulmuş öğrenci kayıtları | 1 — 0..N | Ay kimliği |
| Arşiv katılımcı profilleri | Arşiv haftalık planları | 1 — 0..N | Kazanan öğrenci kimliği |
| Arşiv haftalık planları | Arşiv haftalık çalışma günleri | 1 — 0..N | Kazanan öğrenci kimliği, Hafta başlangıcı |
| Kazanan öğrenciler | Arşiv çalışma günü talepleri | 1 — 0..N | Kazanan öğrenci kimliği |
| Katılım dönemleri | Danışman atama geçmişi | 1 — 0..N | Katılım kimliği |
| Personel hesapları | Danışman atama geçmişi | 1 — 0..N | Danışman kimliği |
| Kazanan öğrenciler | Belge beklemeden başlangıç kararları | 1 — 0..1 | Kazanan öğrenci kimliği |
| Katılım dönemleri | Belge beklemeden başlangıç kararları | 1 — 0..1 | Katılım kimliği |
| Yerleşkeler | Fakülte ve yerleşke eşleştirmesi | 1 — 0..N | Yerleşke kimliği |
| Katılım dönemleri | Aylık çalışma planları | 1 — 0..N | Katılım kimliği |
| Personel hesapları | Aylık çalışma planları | 0..1 — 0..N | Onaylayan personel kimliği |
| Program öğrenci profilleri | Katılım dönemleri | 1 — 0..N | Öğrenci kimliği |
| Program çalışma birimleri | Katılım dönemleri | 0..1 — 0..N | Çalışma birimi kimliği |
| Personel hesapları | Katılım dönemleri | 0..1 — 0..N | Danışman kimliği |
| Aylık çalışma planları | Plan dışı günler | 1 — 0..N | Plan kimliği |
| Aylık çalışma planları | Planlanan çalışma günleri | 1 — 0..N | Plan kimliği |
| Yerleşkeler | Giriş, çıkış ve devam kayıtları | 0..1 — 0..N | Yerleşke kimliği |
| Planlanan çalışma günleri | Giriş, çıkış ve devam kayıtları | 1 — 0..1 | Plan günü kimliği |
| Giriş ve çıkış zaman aralıkları | Giriş, çıkış ve devam kayıtları | 0..1 — 0..N | Çıkış aralığı kimliği |
| Giriş ve çıkış zaman aralıkları | Giriş, çıkış ve devam kayıtları | 0..1 — 0..N | Giriş aralığı kimliği |
| Personel hesapları | Giriş, çıkış ve devam kayıtları | 0..1 — 0..N | Düzelten personel kimliği |
| Katılım dönemleri | İzin talepleri | 1 — 0..N | Katılım kimliği |
| Personel hesapları | İzin talepleri | 0..1 — 0..N | Değerlendiren personel kimliği |
| Katılım dönemleri | Öğrenci bildirimleri | 1 — 0..N | Katılım kimliği |
| Personel hesapları | Öğrenci bildirimleri | 1 — 0..N | İşlemi yapan personel kimliği |
| Bölümler | Program öğrenci profilleri | 0..1 — 0..N | Bölüm kimliği |
| Katılım dönemleri | Görevler | 1 — 0..N | Katılım kimliği |
| Personel hesapları | Görevler | 1 — 0..N | Atayan personel kimliği |
| Personel hesapları | Giriş ve çıkış zaman aralıkları | 1 — 0..N | Oluşturan personel kimliği |
| Görevler | Görev değerlendirmeleri | 1 — 0..N | Görev kimliği |
| Personel hesapları | Görev değerlendirmeleri | 1 — 0..N | İşlemi yapan personel kimliği |
| Kazanan öğrenciler | Hesap ve öğrenci bağlantısı | 1 — 0..1 | Kazanan öğrenci kimliği |
| Program öğrenci profilleri | Hesap ve öğrenci bağlantısı | 1 — 0..1 | Program öğrenci kimliği |
| Öğrenci hesapları | Hesap ve öğrenci bağlantısı | 1 — 0..1 | Hesap kimliği |

## Benzersiz alanlar ve bileşik anahtarlar
- Yüklenen belgeler: Kimlik
- Evrak başvuruları: Kimlik
- Evrak başvuruları: Takip kodu
- Arşiv günlük puantaj hücreleri: Tarih, Dondurulmuş kayıt kimliği
- Arşiv değişiklik geçmişi: Kimlik
- Arşiv gün tamamlama kayıtları: Tarih, Fakülte
- Arşiv düzeltme talepleri: Kimlik
- Arşiv devam kayıtları: Tarih, Kazanan öğrenci kimliği
- Kazanan öğrenciler: Öğrenci numarası
- Kazanan öğrenciler: T.C. kimlik numarası
- Kazanan öğrenciler: Kimlik
- Arşiv şema sürümleri: Şema değişikliği kimliği
- Arşiv aylık puantajları: Fakülte, Ay
- Arşiv aylık puantajları: Kimlik
- Arşiv katılımcı profilleri: Kazanan öğrenci kimliği
- Arşiv sabit çalışma günleri: Gün, Kazanan öğrenci kimliği
- Arşiv dondurulmuş öğrenci kayıtları: Kazanan öğrenci kimliği, Ay kimliği
- Arşiv dondurulmuş öğrenci kayıtları: Kimlik
- Arşiv aktarım durumu: Kimlik
- Arşiv eğitim günleri: Kimlik
- Arşiv haftalık planları: Kazanan öğrenci kimliği, Hafta başlangıcı
- Arşiv haftalık çalışma günleri: Gün, Kazanan öğrenci kimliği, Hafta başlangıcı
- Arşiv çalışma günü talepleri: Kimlik
- Danışman atama geçmişi: Kimlik
- Yerleşkeler: Ad
- Yerleşkeler: Kimlik
- Belge ret kararları: Belge kimliği
- Belge beklemeden başlangıç kararları: Katılım kimliği
- Belge beklemeden başlangıç kararları: Kazanan öğrenci kimliği
- Fakülte ve yerleşke eşleştirmesi: Sabit QR kimliği
- Fakülte ve yerleşke eşleştirmesi: Fakülte
- İlişki kuralı sürümleri: Sürüm kimliği
- Program şema sürümleri: Şema değişikliği kimliği
- Aylık çalışma planları: Ay, Katılım kimliği, Yıl
- Aylık çalışma planları: Kimlik
- Katılım dönemleri: Kimlik
- Plan dışı günler: Tarih, Plan kimliği
- Plan dışı günler: Kimlik
- Planlanan çalışma günleri: Tarih, Plan kimliği
- Planlanan çalışma günleri: Kimlik
- Giriş, çıkış ve devam kayıtları: Plan günü kimliği
- Giriş, çıkış ve devam kayıtları: Kimlik
- İşlem denetim kayıtları: Kimlik
- Bölümler: Fakülte, Ad
- Bölümler: Kimlik
- Resmî tatiller: Tarih
- İzin talepleri: Kimlik
- Öğrenci bildirimleri: Kimlik
- Program kuralları: Kimlik
- Program öğrenci profilleri: E-posta
- Program öğrenci profilleri: Öğrenci numarası
- Program öğrenci profilleri: T.C. kimlik numarası
- Program öğrenci profilleri: Kimlik
- Görevler: Kimlik
- Program çalışma birimleri: Fakülte, Ad
- Program çalışma birimleri: Kimlik
- QR saat ayarları: Gün anahtarı, Yetki kapsamı
- QR saat ayarları: Kimlik
- Giriş ve çıkış zaman aralıkları: Kimlik
- Görev değerlendirmeleri: Kimlik
- Personel hesapları: Kimlik
- Personel hesapları: Kullanıcı adı
- Hesap ve öğrenci bağlantısı: Kazanan öğrenci kimliği
- Hesap ve öğrenci bağlantısı: Program öğrenci kimliği
- Hesap ve öğrenci bağlantısı: Hesap kimliği
- Öğrenci hesapları: Kimlik
- Öğrenci hesapları: Öğrenci e-postası
- Öğrenci hesapları: Öğrenci numarası
- Öğrenci hesapları: T.C. kimlik numarası
- Başvuru çalışma birimleri: Kimlik
- Başvuru çalışma birimleri: Birim kodu
