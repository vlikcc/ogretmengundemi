using System.Text.RegularExpressions;

namespace OgretmenGundemi.Hat;

/// <summary>Yazıdaki sayıların kaynak metinde geçip geçmediğine kodla bakar; bulunamayanlar yapay zeka denetçisine bildirilir.</summary>
public static partial class SayiDenetimi
{
    public static List<string> Bulunamayanlar(string yazi, string kaynak)
    {
        var var = Sayi().Matches(kaynak).SelectMany(m => Bicimler(m.Value)).ToHashSet();
        return Sayi().Matches(yazi).Select(m => m.Value).Distinct()
            .Where(s => !(s.Length == 1 && s[0] is >= '0' and <= '9'))   // tek haneliler metinde çoğu kez yazıyla geçer
            .Where(s => !Bicimler(s).Any(var.Contains)).ToList();
    }

    /// <summary>1.500 / 1,500 / 1500 ve 3,5 / 3.5 aynı sayılır.</summary>
    private static IEnumerable<string> Bicimler(string s)
    {
        s = s.Trim('.', ',');
        yield return s.Replace(".", "").Replace(",", "");
        if (Ondalik().IsMatch(s)) yield return s.Replace(',', '.').TrimEnd('0').TrimEnd('.');
    }

    [GeneratedRegex(@"\d+(?:[.,]\d+)*")] private static partial Regex Sayi();
    [GeneratedRegex(@"^\d+[.,]\d{1,2}$")] private static partial Regex Ondalik();
}
