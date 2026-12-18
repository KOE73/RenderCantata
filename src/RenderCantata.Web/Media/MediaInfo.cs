using System.Buffers.Binary;
namespace RenderCantata.Web;

internal static class MediaInfo
{
    public static string? Ratio(int width, int height)
    {
        if (width <= 0 || height <= 0) return null;
        int a = width, b = height;
        while (b != 0) (a,b) = (b,a%b);
        return $"{width/a}:{height/a}";
    }

    public static void ReadPng(Attempt job, string path)
    {
        using var input = File.OpenRead(path);
        Span<byte> header = stackalloc byte[24];
        input.ReadExactly(header);
        if (!header[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) || !header[12..16].SequenceEqual("IHDR"u8))
            throw new InvalidDataException("Ожидался PNG.");
        job.Width = BinaryPrimitives.ReadInt32BigEndian(header[16..]);
        job.Height = BinaryPrimitives.ReadInt32BigEndian(header[20..]);
        job.MediaType = "image/png";
    }
}
