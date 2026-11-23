# Geçmiş dönem CSV/XLSX aktarımı

Bu şablon, Teknoloji Fakültesi İŞKUR programının **tamamlanmış dönem** kayıtlarını ayrı arşiv tablolarına alır. Güncel öğrenci hesabı, çalışma planı, izin, QR, eğitim katılımı ve ödeme kaydı oluşturmaz. Eski SQL/Yoklama arşivi ayrı kalır.

1. CSV şablonunu UTF-8 ve noktalı virgül ayraçlarıyla, Excel şablonunu tek çalışma sayfası olarak kullanın. Sütun adlarını ve sırasını koruyun. Yer tutucu satırını gerçek kaynak satırıyla değiştirin.
2. Her satır için `Tarih` alanını `YYYY-AA-GG`, öğrenci numarası ve 11 haneli T.C. alanlarını doldurun. Kimliksiz verileri ad-soyaddan otomatik eşleştirmeyin; doğrulanmış kaynakla tamamlayın.
3. Kaynakta olmayan dakika, çalışma birimi veya sorumlu bilgilerini uydurmayın; ilgili hücreyi boş bırakın. Bölüm ve birim adlarını kaynak dosyadaki biçimiyle koruyun.
4. Yükleme ekranında kaynak sahibini, her sütunun anlamını ve güvenilirlik/doğrulama bilgisini kaydedin. En çok 500 satırlı, 2 MB veya daha küçük CSV/XLSX yükleyin. Excel hücrelerinde formül ve makro kullanmayın.
5. Önizlemedeki kimlik, dönem, tekrar ve mevcut arşiv çakışmalarını düzeltin. Sekreter onayından sonra tüm satırlar tek işlemde içe alınır. Aynı dosyanın SHA-256 özeti ikinci onayı engeller.

Küçük tarihsel düzeltmeler için sekreter **Tek tarihsel kayıt ekle** formunu kullanabilir. Kimlik, tarih, dönem ve kaynak notları dosya aktarımıyla aynı doğrulamadan geçer; kayıt önce önizlenir, ikinci onaydan sonra ayrı bir arşiv partisi olarak saklanır. Mevcut bir kaydın değiştirilmesi gerekiyorsa ilgili parti gerekçeyle geri alınmalı ve doğrulanmış kaynak yeniden aktarılmalıdır.

Birim Sorumlusu arşivi salt okunur açabilir. Yalnızca kendi personel kimliğine, ilgili akademik döneme, kayıt tarihine ve arşivde yazılı fiilî birim adına uyan tarihsel birim atamalarının kayıtları listelenir. Eşleşmeyen eski etiketler otomatik tahmin edilmez; T.C. ve kaynak referansı bu rolde gösterilmez. Parti bilgileri, içe aktarma, tek kayıt ve geri alma işlemleri sekreterle sınırlıdır.

`Çalışma`, `İzin` ve `Eğitim` türleri ayrı aktarılır. Şablon dışındaki Excel kaynaklarının ham sütunları yalnız önizlenir; eksik öğrenci no/T.C. ad soyadla otomatik tamamlanmaz ve onay anahtarı üretilmez. Kaynağın anlamı doğrulandıktan sonra satırlar şablona taşınabilir. Arşivdeki satırların güncel hak veya muhasebe hesabına taşınması için ayrı mutabakat süreci gerekir.
