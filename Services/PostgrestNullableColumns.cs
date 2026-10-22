using System.Linq.Expressions;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;

namespace IskurOtomasyonu.Services;

public static class PostgrestNullableColumns
{
    // Postgrest 8.1.1 accepts null values, but its selector is declared as Func<T, object>.
    // Build the same member/boxing expression without asserting that a nullable column is non-null.
    public static IPostgrestTable<T> SetColumn<T, TValue>(this IPostgrestTable<T> table,
        Expression<Func<T, TValue>> column, TValue value) where T : BaseModel, new()
    {
        var selector = Expression.Lambda<Func<T, object>>(
            Expression.Convert(column.Body, typeof(object)), column.Parameters);
        return table.Set(selector, value);
    }
}
