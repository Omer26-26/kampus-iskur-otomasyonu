using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
namespace IskurOtomasyonu.Services;
// HTML number alanları kültürden bağımsız noktalı sayı gönderir.
public class InvariantDecimalBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext context)
    {
        var value=context.ValueProvider.GetValue(context.ModelName);context.ModelState.SetModelValue(context.ModelName,value);
        if(decimal.TryParse(value.FirstValue,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var number))context.Result=ModelBindingResult.Success(number);
        else {context.ModelState.TryAddModelError(context.ModelName,"Geçerli bir sayı giriniz.");context.Result=ModelBindingResult.Failed();}
        return Task.CompletedTask;
    }
}
