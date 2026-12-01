# Pilot yerleştirme aktarımı

Yerleştirme kaynağının sütunları `Sıra`, `ADI SOYADI`, `CİNSİYET`, `ÇALIŞACAĞI BİRİM` ve `BÖLÜM` şeklindedir. T.C. kimlik, resmî öğrenci numarası, e-posta, telefon ve fakülte bu dosyada bulunmaz. Kaynaktaki 150 satır önce `ProgramPilotAktarimPaketleri` ve `ProgramPilotAktarimSatirlari` tablolarına alınır. Bu işlem öğrenci hesabı veya katılım açmaz.

## Mevcut canlı veritabanında yalnız hazırlık kaydı

Canlı sunucudaki `softetro_iskur` veritabanı kullanılacaksa önce
`20261201161239_PlacementCohortStaging` migration'ı uygulanır. Bu migration
yalnız `ProgramPilotAktarimPaketleri` ve `ProgramPilotAktarimSatirlari` tablolarını
ve bunlara ait anahtar/indeksleri ekler; mevcut öğrenci, hesap, katılım veya
puantaj satırlarını değiştirmez. Yayın paketindeki `App_Data` klasörüne
`apply-program-migrations-20261201.once` adlı boş işaretçi konduğunda uygulama
açılışta önce `20261130164924_TurkishPhysicalDatabaseNames` temelini doğrular,
yalnız kohort migration'ı bekliyorsa uygular ve işaretçiyi siler. Başka bekleyen
migration varsa işlem durur. Öncesi/sonrası için
`tools/Check-SharedPlacementStaging.sql` salt okunur sorgusu kullanılabilir.

Plesk üzerinde mevcut MSSQL veritabanında döküm içe aktarma seçeneği yoksa
`tools/Build-LivePlacementStagingPackage.ps1` beş dosyalık `App_Data`
paketini üretir: migration işaretçisi, aktarım işaretçisi, Excel kaynağı,
hash-only manifest ve şifresiz `placement-cohort-settings.json`. Paket açılırken
mevcut `appsettings.Production.json` ve `App_Data/keys` korunur. Uygulama
başlangıcında migration önce, 150 satırlık aktarım sonra çalışır. Aktarım
tek işlemde yapılır; çakışma veya bozuk dosyada geri alınır ve işaretçi
yeniden deneme için kalır. `placement-cohort-import-error.log` hata kaydını,
`placement-cohort-import-receipt.json` başarı kaydını taşır. Başarı kaydı
veritabanı adı, parti kimliği, kaynak SHA-256, 150 hazırlanan kayıt, 0 seçili,
0 aktif ve UTC zamanı içerir; öğrenci adı veya parola içermez. Başarıdan sonra
tek kullanımlık işaretçi ve kaynak dosyalar silinir.

Canlı ortamda `PlacementCohort:SharedDatabaseStagingEnabled=true`,
`PlacementCohort:ExpectedDatabase=softetro_iskur` ve bağlantı dizesindeki SQL
sunucusuyla birebir eşleşen `PlacementCohort:ExpectedServer` ayarlanır.
`PilotEnvironment:Enabled` kapalı kalır. Yetkili yönetici `/PlacementCohort`
üzerinden kaynak Excel'i yükler, ardından yalnız parola **özetlerini** içeren
manifesti hazırlar. Bu işlem 150 aktarım satırı ve 150 **inaktif** geçici giriş
numarası kaydeder; `Ogrenciler`, `ProgramOgrenciler`, katılım veya resmî ödeme
verisi oluşturmaz. Açık parolaları içeren Excel sunucuya yüklenmez. Aynı dosya
özeti ve dönem yeniden yüklenirse yeni paket oluşturulmaz. `softetro_iskur`
üzerinde pilot öğrenci hesabını etkinleştiren `Provision` işlemi kapalıdır.

Doğrudan SQL erişimi olan yetkili işletici, uygulama ekranı yerine aşağıdaki
CLI'yi kullanabilir. `--actor-id` canlı veritabanında etkin teknik yönetici veya
Teknoloji Fakültesi sekreteri kimliği olmalıdır; boş kimlik reddedilir.

```powershell
dotnet run --project Verification/Verification.csproj -- --placement-import `
  --shared-staging `
  --connection-file 'C:\Secure\iskur-live-connection.txt' `
  --expect-server '<CANLI_SQL_SERVER>' `
  --expect-database 'softetro_iskur' `
  --actor-id '<YETKILI_PERSONEL_GUID>' `
  --source-file 'C:\Users\omera\Desktop\iskur_yerlestirme.xlsx' `
  --period '2026-2027' `
  --manifest-file 'C:\Users\omera\Projects\Bitirme\outputs\pilot-20261201\iskur_pilot_hashed_manifest.json'
```

Mevcut canlı DB'de seçilen öğrencilerin tam test iş akışının açılması ayrı bir
geliştirme gerektirir. Pilot kimliklerin resmî hesap, devam, muhasebe ve dışa
aktarım kayıtlarından ayrılması doğrulanmadan `Provision` açılmaz. Bu sınır,
mevcut gerçek kayıtların sentetik kimliklerle karışmasını önler.

## Yerel pilot veritabanına aktarma

Önce ayrı `IskurPilot_` önekli SQL test veritabanı hazırlanır ve program migration'ları uygulanır. Plesk sağlayıcısı zorunlu ad öneki kullanıyorsa `softetro_IskurPilot_` öneki de kabul edilir. `softetro_iskur` canlı veritabanı ve diğer tüm adlar pilot hedefi olarak reddedilir. Bağlantı dizesi depo dışındaki erişimi kısıtlı bir dosyada tutulur. Komut açık sunucu ve veritabanı beklentilerini bağlantı dizesiyle birebir (büyük/küçük harf farkı olmadan) karşılaştırır; migration uygulamaz ve gerçek veritabanına aktarım yapmaz.

Yerel SQL Express kurulumu için `tools/Start-Pilot.ps1` ayrı pilot veritabanını hazırlar, güncel Program migration'ını uygular ve uygulamayı yalnız `127.0.0.1:5191` üzerinde pilot ayarlarıyla başlatır. Bu betik yönetici hesabı oluşturmaz; ilk gerçek yönetici ayrı bootstrap akışıyla açılır.

```powershell
dotnet run --project Verification/Verification.csproj -- --placement-parse `
  --source-file 'C:\Users\omera\Desktop\iskur_yerlestirme.xlsx'

dotnet run --project Verification/Verification.csproj -- --placement-import `
  --connection-file 'C:\Secure\iskur-pilot-connection.txt' `
  --expect-server '<PILOT_SQL_SERVER>' `
  --expect-database 'IskurPilot_20261201' `
  --source-file 'C:\Users\omera\Desktop\iskur_yerlestirme.xlsx' `
  --period '2026-2027' `
  --manifest-file 'C:\Users\omera\Projects\Bitirme\outputs\pilot-20261201\iskur_pilot_hashed_manifest.json'
```

`--actor-id <guid>` isteğe bağlıdır; yetkili gerçek personel kimliği verilirse SQL'de doğrulanır. Verilmezse yalnız yerel CLI aktarım izi `Guid.Empty` ile kaydedilir. Komut satırları veya parola içeriklerini yazdırmaz; yalnız satır sayısı, hata sayısı, SHA-256 ve parti kimliğini gösterir. Aynı dosya özeti ve dönem yeniden aktarılırsa mevcut parti döner.

## İnceleme ve pilot hesap açma

`/PlacementCohort` ekranını aktif teknik yönetici veya Teknoloji Fakültesi sekreteri kullanabilir. Parti ayrıntısında ham yerleştirme etiketleri korunur. Kaynakta fakülte bulunmadığından seçilecek her satır için kurumsal dayanak ayrı kaydedilir. Sağlık, turizm, İİBF ve sosyal bilimler gibi bölüm etiketleri ek uyarıyla gösterilir; otomatik olarak başka fakülte sayılmaz. Kaynak Sıra değeri hatalı veya zorunlu alanı eksik satır seçilemez.

Geçici giriş numarası ve parola özetleri açık paroladan ayrı JSON manifestinde tutulur. Örnek yapı:

```json
{
  "fileSha256": "<kaynak-dosya-sha256>",
  "accounts": [
    { "sourceOrdinal": 1, "studentNo": "269901001", "passwordHash": "PBKDF2$<salt>$<hash>" }
  ]
}
```

Manifest tüm kaynak Sıra değerlerini içermelidir. `Prepare` işlemi 150 geçici numara ve parola özetini **inaktif** olarak yalnız aktarım satırlarına yazar; seçim yapmaz ve hesap açmaz. Açık parolalar sunucuya yüklenmez. Yalnız seçilmiş, fakültesi gerekçeyle doğrulanmış satırlar `Provision` ile açıkça etkinleştirilir. Bu işlem sadece `PilotEnvironment:Enabled=true`, `ExpectedDatabase` değeri `IskurPilot_` veya barındırıcı önekli `softetro_IskurPilot_` ile başlayan, `ExpectedServer` değeri bağlantı dizesiyle eşleşen ayrı SQL test veritabanında çalışır. Pilot kayıtlar ve çıktılar resmî devam veya ödeme kararı için kullanılmaz.

Yeni boş veritabanına özgü `outputs/pilot-hosted-20261201/pilot-import.zip`
paketi mevcut `softetro_iskur` veritabanına **uygulanmaz**; şema yeniden kurar.
