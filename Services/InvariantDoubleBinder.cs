using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
namespace IskurOtomasyonu.Services;

public sealed class InvariantDoubleBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext context)
    {
        var value = context.ValueProvider.GetValue(context.ModelName);
        context.ModelState.SetModelValue(context.ModelName, value);
        if (string.IsNullOrEmpty(value.FirstValue) && context.ModelType == typeof(double?))
            context.Result = ModelBindingResult.Success(null);
        else if (double.TryParse(value.FirstValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number))
            context.Result = ModelBindingResult.Success(number);
        else context.ModelState.TryAddModelError(context.ModelName, "Geçerli bir konum sayısı giriniz.");
        return Task.CompletedTask;
    }
}
