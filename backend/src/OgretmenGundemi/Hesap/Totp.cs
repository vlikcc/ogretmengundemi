using System.Buffers.Binary;
using System.Security.Cryptography;

namespace OgretmenGundemi.Hesap;

/// <summary>RFC 6238: 30 saniyelik, 6 haneli tek kullanımlık kod.</summary>
public static class Totp
{
    private const string Alfabe = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string YeniGiz() => RandomNumberGenerator.GetString(Alfabe, 32);

    public static string Kod(string giz, long adim)
    {
        Span<byte> sayac = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(sayac, adim);
        var ozet = HMACSHA1.HashData(Coz(giz), sayac);
        var k = ozet[^1] & 0xf;
        return ((BinaryPrimitives.ReadInt32BigEndian(ozet.AsSpan(k)) & 0x7fffffff) % 1_000_000).ToString("D6");
    }

    public static long SimdikiAdim => DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;

    /// <summary>Kod geçerliyse adımını döndürür. Daha önce kullanılan adım ve öncesi kabul edilmez.</summary>
    public static long? Dogrula(string giz, string? kod, long sonAdim)
    {
        if (kod is not { Length: 6 }) return null;
        for (var a = SimdikiAdim - 1; a <= SimdikiAdim + 1; a++)
            if (a > sonAdim && CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(Kod(giz, a)), System.Text.Encoding.UTF8.GetBytes(kod))) return a;
        return null;
    }

    private static byte[] Coz(string s)
    {
        var cikti = new byte[s.Length * 5 / 8];
        int tampon = 0, bit = 0, n = 0;
        foreach (var c in s)
        {
            tampon = (tampon << 5) | Alfabe.IndexOf(c);
            if ((bit += 5) < 8) continue;
            bit -= 8;
            cikti[n++] = (byte)(tampon >> bit);
            tampon &= (1 << bit) - 1;
        }
        return cikti;
    }
}
