# Birim personeli ataması REST sözleşmesi

`POST /api/v1/birimler/{id}/personel-atamalari` mevcut oturum ve `RequestVerificationToken` antiforgery başlığıyla çalışır. JSON gövdesi:

```json
{
  "personelKimligi": "00000000-0000-0000-0000-000000000000",
  "donem": "2026-2027",
  "baslangic": "2026-11-24",
  "bitis": "2026-11-30"
}
```

Başarılı işlem `201` ile atama kimliği, birim, personel, rol, dönem ve tarih aralığını döner. `bitis` boş bırakılabilir; Birim Sorumlusu ancak kendi üst birim yetkisi açık uçluysa alt birimde açık uçlu atama yapabilir. Bu uç hesap veya parola oluşturmaz; yalnız önceden kayıtlı, aktif ve Teknoloji Fakültesi rolüne uygun personeli atar.

Sekreter yalnız üst birime **Birim Sorumlusu**, tarihli üst birim yetkisi olan Birim Sorumlusu yalnız kendi alt birimine **Sorumlu Personel** atar. Birim Sorumlusu geçmişe atama yapamaz ve atama aralığı kendi dönemlik yetki aralığını aşamaz. Sekreterin tarihsel düzeltme yetkisi MVC ile aynıdır. Üst birimde yeni sorumlu başlarken önceki sorumlunun bitiş tarihi bir gün önceye çekilir. Alt birimde birden fazla farklı Sorumlu Personel bulunabilir; aynı personelin çakışan ataması reddedilir.

`400` geçersiz dönem/tarih veya uygun olmayan personel hesabını, `401` oturumsuz isteği, `403` rol/tarihli birim yetkisi ihlalini, `404` bulunmayan veya Teknoloji Fakültesi dışında kalan birimi, `409` çakışan atamayı belirtir. İşlem ve denetim izi aynı veritabanı transaction'ında kaydedilir. Uç yalnız yerel kayıtları kullanır; kurumsal dizin/OIDC entegrasyonu varmış gibi davranmaz.
