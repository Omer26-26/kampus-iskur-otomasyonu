using System.Text.RegularExpressions;

namespace IskurOtomasyonu.Services;

public static partial class TurkishIban
{
    // TR + two check digits + five provider digits + one reserve digit + 16 alphanumeric account characters.
    [GeneratedRegex(@"^TR[0-9]{8}[A-Z0-9]{16}$", RegexOptions.CultureInvariant)]
    private static partial Regex Shape();

    public static string Normalize(string? value) =>
        string.Concat((value ?? "").Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    public static bool IsValid(string? value)
    {
        var iban = Normalize(value);
        if (!Shape().IsMatch(iban)) return false;
        var rearranged = iban[4..] + iban[..4];
        var remainder = 0;
        foreach (var character in rearranged)
        {
            if (character is >= '0' and <= '9')
                remainder = (remainder * 10 + character - '0') % 97;
            else
                remainder = (remainder * 100 + character - 'A' + 10) % 97;
        }
        return remainder == 1;
    }
}
