using System.Security.Cryptography;
using System.Text;
namespace IskurOtomasyonu.Services;
public static class StudentPassword
{
    private const string Prefix="PBKDF2$";
    public static bool IsHash(string value)=>value.StartsWith(Prefix,StringComparison.Ordinal);
    public static string Hash(string password)
    {
        var salt=RandomNumberGenerator.GetBytes(16);
        return Prefix+Convert.ToBase64String(salt)+"$"+Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password,salt,210_000,HashAlgorithmName.SHA256,32));
    }
    public static bool Verify(string stored,string supplied)
    {
        if(!IsHash(stored)) return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(stored),Encoding.UTF8.GetBytes(supplied));
        try {var parts=stored.Split('$');var salt=Convert.FromBase64String(parts[1]);var expected=Convert.FromBase64String(parts[2]);return salt.Length==16&&expected.Length==32&&CryptographicOperations.FixedTimeEquals(expected,Rfc2898DeriveBytes.Pbkdf2(supplied,salt,210_000,HashAlgorithmName.SHA256,32));}
        catch(FormatException){return false;}catch(IndexOutOfRangeException){return false;}
    }
}
