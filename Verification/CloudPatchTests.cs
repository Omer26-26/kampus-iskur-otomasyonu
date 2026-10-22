using System.Net;
using System.Text;
using System.Text.Json;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

static class CloudPatchTests
{
    public static async Task Run(Action<bool,string> check)
    {
        using var handler = new CaptureHandler();
        using var http = new HttpClient(handler);
        var client = new Supabase.Postgrest.Client("https://adapter-test.invalid/rest/v1",
            new Supabase.Postgrest.ClientOptions { HttpClient = http });
        var id = Guid.NewGuid();
        var unit = Guid.NewGuid();
        var date = new DateTime(2026,10,21,10,0,0,DateTimeKind.Utc);
        await client.Table<ApplicationEntity>().Where(x => x.Id == id)
            .SetColumn(x => x.AdminNotes, (string?)null)
            .SetColumn(x => x.AssignedUnitId, (Guid?)unit)
            .SetColumn(x => x.AssignedUnitName, (string?)"Türkçe Birim")
            .SetColumn(x => x.AssignmentDate, (DateTime?)date)
            .SetColumn(x => x.AssignmentNotes, (string?)null)
            .SetColumn(x => x.WorkStartDate, (DateTime?)date).Update();
        using(var doc = JsonDocument.Parse(handler.Body))
        {
            var data=doc.RootElement;
            check(handler.Method==HttpMethod.Patch && handler.Url.Contains(id.ToString()),"Bulut PATCH yalnız hedef kayıt filtresini kullanır");
            check(data.GetProperty("admin_notes").ValueKind==JsonValueKind.Null && data.GetProperty("assignment_notes").ValueKind==JsonValueKind.Null,"Nullable kolonlar boş metne dönüşmeden JSON null taşır");
            check(data.GetProperty("assigned_unit_id").GetGuid()==unit && data.GetProperty("assigned_unit_name").GetString()=="Türkçe Birim","Nullable GUID ve Türkçe metin PATCH gövdesinde korunur");
            check(data.GetProperty("assignment_date").GetDateTime()==date && data.GetProperty("work_start_date").GetDateTime()==date,"Nullable tarihler PATCH gövdesinde korunur");
        }
        await client.Table<ApplicationEntity>().Where(x=>x.Id==id)
            .SetColumn(x=>x.AssignedUnitId,(Guid?)null).SetColumn(x=>x.AssignedUnitName,(string?)null)
            .SetColumn(x=>x.AssignmentDate,(DateTime?)null).SetColumn(x=>x.WorkStartDate,(DateTime?)null).Update();
        using(var doc=JsonDocument.Parse(handler.Body))
            check(new[]{"assigned_unit_id","assigned_unit_name","assignment_date","work_start_date"}.All(key=>doc.RootElement.GetProperty(key).ValueKind==JsonValueKind.Null),"Atama kaldırma PATCH gövdesi kolonları null yapar");
        handler.Fail=true;
        try { await client.Table<StudentEntity>().Where(x=>x.Id==id).SetColumn(x=>x.LastLogin,(DateTime?)date).Update();check(false,"Bulut hatası yayılır"); }
        catch(Supabase.Postgrest.Exceptions.PostgrestException) {check(true,"Bulut hata yanıtı sahte başarıya dönüşmez");}
    }
    sealed class CaptureHandler:HttpMessageHandler
    {
        public string Body="",Url="";
        public HttpMethod? Method;
        public bool Fail;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
        {
            Body=request.Content==null?"":await request.Content.ReadAsStringAsync(cancellationToken);
            Url=request.RequestUri!.ToString();Method=request.Method;
            return new(Fail?HttpStatusCode.BadRequest:HttpStatusCode.OK){Content=new StringContent(Fail?"{\"message\":\"synthetic failure\",\"code\":\"TEST\"}":"[]",Encoding.UTF8,"application/json")};
        }
    }
}
