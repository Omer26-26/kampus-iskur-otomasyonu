using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
namespace IskurOtomasyonu.Models;

public record StudentNumberParts(int EntryYear,string DepartmentCode,string EducationCode,string EntryOrder)
{
    public string Education => EducationCode=="11"?"İkinci öğretim":"Normal öğretim";
}
public static class AccountConventions
{
    public const string StudentNumberPattern=@"^[0-9]{4}(01|11)[0-9]{3}$";
    public const string StudentPasswordPattern=@"^[0-9]{6}$";
    public const string StaffPasswordPattern=@"^[a-z]{6}$";
    public const string StudentNumberMessage="Öğrenci numarası 9 haneli olmalı: giriş yılı (2), bölüm (2), öğretim türü (01/11) ve sıra (3).";
    public static bool TryParseStudentNumber(string? number,out StudentNumberParts? parts)
    {
        parts=null;if(number==null||!Regex.IsMatch(number,StudentNumberPattern))return false;
        parts=new(2000+int.Parse(number[..2],CultureInfo.InvariantCulture),number.Substring(2,2),number.Substring(4,2),number.Substring(6,3));return true;
    }
    public static bool ValidStudentPassword(string? value)=>value!=null&&Regex.IsMatch(value,StudentPasswordPattern);
    public static bool ValidStaffPassword(string? value)=>value!=null&&Regex.IsMatch(value,StaffPasswordPattern);
    public static string? NormalizeStaffUsername(string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return null;
        var normalized=new string(value.Trim().Normalize(NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant().Replace('ı','i').Normalize(NormalizationForm.FormC);
        if(!normalized.Contains('@'))
        {
            if(!Regex.IsMatch(normalized,@"^[a-z]+(?:_[a-z]+)+$"))return null;
            normalized+="@selcuk.edu.tr";
        }
        return normalized.Length <= 150 &&
            Regex.IsMatch(normalized,@"^[a-z0-9]+(?:[._-][a-z0-9]+)*@selcuk\.edu\.tr$")
                ? normalized : null;
    }
}
