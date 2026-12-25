using Amazon.S3;
using Amazon.S3.Model;

namespace OgretmenGundemi.Ortak;

/// <summary>PDF ve görseller veritabanı dışında tutulur: geliştirmede yerel klasör, canlıda S3 uyumlu nesne deposu.</summary>
public interface IDosyaDeposu
{
    Task Yaz(string yol, byte[] veri, string tur, CancellationToken iptal = default);
    Task<Stream?> Oku(string yol, CancellationToken iptal = default);
    Task Sil(string yol, CancellationToken iptal = default);
}

public class YerelDepo(string kok) : IDosyaDeposu
{
    private readonly string _kok = Path.GetFullPath(kok);

    private string Tam(string yol)
    {
        var tam = Path.GetFullPath(Path.Combine(_kok, yol));
        return tam.StartsWith(_kok + Path.DirectorySeparatorChar) ? tam : throw new InvalidOperationException("Geçersiz dosya yolu.");
    }

    public async Task Yaz(string yol, byte[] veri, string tur, CancellationToken iptal)
    {
        var tam = Tam(yol);
        Directory.CreateDirectory(Path.GetDirectoryName(tam)!);
        await File.WriteAllBytesAsync(tam, veri, iptal);
    }

    public Task<Stream?> Oku(string yol, CancellationToken iptal)
    {
        var tam = Tam(yol);
        return Task.FromResult<Stream?>(File.Exists(tam) ? File.OpenRead(tam) : null);
    }

    public Task Sil(string yol, CancellationToken iptal)
    {
        File.Delete(Tam(yol));
        return Task.CompletedTask;
    }
}

public class S3Depo(IAmazonS3 s3, string kova) : IDosyaDeposu
{
    public Task Yaz(string yol, byte[] veri, string tur, CancellationToken iptal) =>
        s3.PutObjectAsync(new PutObjectRequest { BucketName = kova, Key = yol, InputStream = new MemoryStream(veri), ContentType = tur }, iptal);

    public async Task<Stream?> Oku(string yol, CancellationToken iptal)
    {
        try { return (await s3.GetObjectAsync(kova, yol, iptal)).ResponseStream; }
        catch (AmazonS3Exception h) when (h.StatusCode == System.Net.HttpStatusCode.NotFound) { return null; }
    }

    public Task Sil(string yol, CancellationToken iptal) => s3.DeleteObjectAsync(kova, yol, iptal);
}
