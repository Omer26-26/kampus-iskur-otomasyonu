# Geçmiş veri kaynakları envanteri

Bu liste, 22 Kasım 2026 tarihinde çalışma alanında görülebilen kaynaklara dayanır. Belge veya sistemin varlığı, kimlik ve tarih bilgilerinin doğrulandığı anlamına gelmez.

| Kaynak | Erişim / mevcut akış | Bilinen alanlar | Eksik doğrulama |
| --- | --- | --- | --- |
| Eski SQL öğrenci ve puantaj arşivi | `ProgramLegacyBridge`, `LegacySqlImporter`, `RelationalLegacyImporter` ve salt okunur `Yoklama` ekranı | Profil, dönem ve geçmiş gün olayları kodda ayrı okunuyor. | Kaynak sorumlusu, akademik dönem eşlemesi, eski durum kodları ve öğrenci kimliklerinin doğruluğu. |
| Teknoloji Fakültesi geçmiş yıl dosyaları | Bu çalışma alanında örnek CSV/XLSX bulunamadı. Şablonlu CSV/XLSX için önizleme/onay yolu var. | Henüz gerçek kaynak için teyit edilmiş sütun sözleşmesi yok. | Kaynak dosyalar, sahip, tarih/kod anlamı, birim ve sorumlu adları. |
| `iskur_yerlestirme.xlsx` yerleştirme kaynağı | Gereksinim belgesinde anılıyor; çalışma alanında dosyanın kendisi bulunamadı. Şablona uymayan XLSX ham satırları yalnız önizlenir. | Belgede öğrenci numarası ile T.C. bulunmadığı belirtiliyor. | Doğrulanmış kimlik ve birim eşlemesi olmadan hesap veya katılım açılmamalı. |
| Yeni tarihsel CSV/XLSX | `ProgramArchive` önizleme/onay akışı ve CSV/Excel şablonları | Öğrenci no, T.C., tarih, tür, ham bölüm/birim/sorumlu etiketleri, varsa dakika ve kaynak referansı. | Gerçek kaynağın sahibi, sütun anlamı ve güvenilirliği yükleme sırasında sekreter tarafından kaydedilmeli. |

Arşiv aktarımı ve sekreterin tek tarihsel kayıt girişi güncel çalışma, izin, eğitim, QR, 140 gün ve ödeme tablolarına yazmaz. Yerleştirme kaynağı için gerçek sütun ve kimlik eşlemesi kurum kararı bekler; kimliksiz satırlar aktif katılım oluşturmaz.
