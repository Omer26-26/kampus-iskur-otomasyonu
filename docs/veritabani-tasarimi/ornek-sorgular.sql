-- Salt okunur SSMS örnekleri. Fiziksel adlar 30.11.2026 Türkçe şemasına göredir.
-- Örnek öğrenci numarasını sorgulayacağınız kayıtla değiştirin.
DECLARE @StudentNo nvarchar(30)=N'990000101',@Year int=2026,@Month int=10;

-- 1) Aynı öğrencinin bütün ayları, yılları ve katılım dönemleri.
SELECT s.OgrenciNo,s.Ad,t.Id AS KatilimId,t.Baslangic,t.Bitis,
       p.Id AS PlanId,p.Yil,p.Ay,p.Durum,SUM(d.Saat) AS PlanlananSaat
FROM dbo.ProgramOgrenciler AS s
JOIN dbo.ProgramKatilimlar AS t ON t.OgrenciId=s.Id
JOIN dbo.ProgramAylikPlanlar AS p ON p.KatilimId=t.Id
LEFT JOIN dbo.ProgramPlanliGunler AS d ON d.PlanId=p.Id
WHERE s.OgrenciNo=@StudentNo
GROUP BY s.OgrenciNo,s.Ad,t.Id,t.Baslangic,t.Bitis,p.Id,p.Yil,p.Ay,p.Durum
ORDER BY p.Yil,p.Ay,t.Baslangic;

-- 2) Belirli yıl ve ay. Yalnız ay ile filtrelemek geçmiş yılları karıştırır.
SELECT p.Id AS PlanId,t.Id AS KatilimId,p.Yil,p.Ay,d.Tarih,d.Dilim,d.Saat
FROM dbo.ProgramOgrenciler AS s
JOIN dbo.ProgramKatilimlar AS t ON t.OgrenciId=s.Id
JOIN dbo.ProgramAylikPlanlar AS p ON p.KatilimId=t.Id
JOIN dbo.ProgramPlanliGunler AS d ON d.PlanId=p.Id
WHERE s.OgrenciNo=@StudentNo AND p.Yil=@Year AND p.Ay=@Month
ORDER BY t.Baslangic,d.Tarih;

-- 3) Yıllık toplam: kişi bilgisini her ay için çoğaltmadan hesaplanır.
SELECT p.Yil,COUNT(DISTINCT p.Id) AS PlanSayisi,SUM(d.Saat) AS PlanlananSaat
FROM dbo.ProgramOgrenciler AS s
JOIN dbo.ProgramKatilimlar AS t ON t.OgrenciId=s.Id
JOIN dbo.ProgramAylikPlanlar AS p ON p.KatilimId=t.Id
JOIN dbo.ProgramPlanliGunler AS d ON d.PlanId=p.Id
WHERE s.OgrenciNo=@StudentNo
GROUP BY p.Yil ORDER BY p.Yil;

-- 4) Pasif personel dahil öğrencinin bireysel Sorumlu Personel atama geçmişi.
SELECT t.Id AS KatilimId,a.GecerliBaslangic,a.GecerliBitis,
       u.AdSoyad AS SorumluPersonel,u.AktifMi,
       atayan.AdSoyad AS Atayan,a.AtandiZaman
FROM dbo.ProgramOgrenciler AS s
JOIN dbo.ProgramKatilimlar AS t ON t.OgrenciId=s.Id
JOIN dbo.ProgramOgrenciSorumluAtamalari AS a ON a.KatilimId=t.Id
JOIN dbo.Personeller AS u ON u.Id=a.PersonelId
LEFT JOIN dbo.Personeller AS atayan ON atayan.Id=a.AtayanId
WHERE s.OgrenciNo=@StudentNo ORDER BY a.GecerliBaslangic;

-- 5) Tarihi profil anlık görüntüsü ile güncel öğrenci adının ayrılması.
-- JSON içindeki Name anahtarı geçmiş veri biçimidir; SQL sütunu değildir.
SELECT p.Yil,p.Ay,s.Ad AS GuncelAd,
       JSON_VALUE(p.ProfilAnlikGoruntu,'$.Name') AS TarihselAd
FROM dbo.ProgramOgrenciler AS s
JOIN dbo.ProgramKatilimlar AS t ON t.OgrenciId=s.Id
JOIN dbo.ProgramAylikPlanlar AS p ON p.KatilimId=t.Id
WHERE s.OgrenciNo=@StudentNo ORDER BY p.Yil,p.Ay;
