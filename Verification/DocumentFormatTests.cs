using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
static class DocumentFormatTests
{
    public static void Run(Action<bool,string> check)
    {
        foreach(var extension in new[]{".pdf",".jpg",".jpeg",".png",".docx",".PDF",".JPEG",".DOCX"}){
            using var stream=new MemoryStream(new byte[]{1,2,3});
            var file=new FormFile(stream,0,stream.Length,"File","belge"+extension){Headers=new HeaderDictionary(),ContentType="application/octet-stream"};
            check(RegistrationService.ValidateFile(file)==null,$"{extension} dosyası içerik okunaklılığına göre otomatik reddedilmez");
        }
        foreach(var extension in new[]{".svg",".exe",".html",".zip",".pdf.svg",""}){
            using var stream=new MemoryStream(new byte[]{1,2,3});var file=new FormFile(stream,0,stream.Length,"File","belge"+extension);
            check(RegistrationService.ValidateFile(file)!=null,$"Desteklenmeyen uzantı reddi: {extension}");
        }
        using var empty=new MemoryStream();
        check(RegistrationService.ValidateFile(new FormFile(empty,0,0,"File","belge.pdf"))!=null,"Boş belge reddedilir");
        check(RegistrationService.ValidateFile(new FormFile(empty,0,10*1024*1024+1,"File","belge.docx"))!=null,"10 MB üzeri belge reddedilir");
    }
}
