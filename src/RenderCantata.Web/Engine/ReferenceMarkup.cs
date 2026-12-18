using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.Versioning;
namespace RenderCantata.Web;

[SupportedOSPlatform("windows")]
internal static class ReferenceMarkup
{
    public static MemoryStream Mask(string path, Region[] regions)
    {
        using var source = Image.FromFile(path);
        if ((long)source.Width * source.Height > 40000000) throw new InvalidOperationException("Слишком большой исходник.");
        using var bitmap = new Bitmap(source.Width, source.Height);
        using var canvas = Graphics.FromImage(bitmap);
        canvas.Clear(Color.Black);
        foreach (var r in regions)
            canvas.FillRectangle(Brushes.White,(float)r.X*bitmap.Width,(float)r.Y*bitmap.Height,
                (float)r.Width*bitmap.Width,(float)r.Height*bitmap.Height);
        var output = new MemoryStream();
        bitmap.Save(output,ImageFormat.Png);
        output.Position=0;
        return output;
    }

    public static MemoryStream Render(string path, Region[] regions)
    {
        using var source = Image.FromFile(path);
        if ((long)source.Width * source.Height > 40000000) throw new InvalidOperationException("Слишком большой исходник.");
        using var bitmap = new Bitmap(source);
        using var canvas = Graphics.FromImage(bitmap);
        float scale = Math.Max(2, Math.Min(source.Width,source.Height) / 320f);
        using var pen = new Pen(Color.Red,scale);
        using var font = new Font(FontFamily.GenericSansSerif, scale*6, FontStyle.Bold,GraphicsUnit.Pixel);
        for (var i=0; i<regions.Length; i++)
        {
            var r = regions[i];
            float x = (float)r.X * bitmap.Width, y = (float)r.Y * bitmap.Height;
            canvas.DrawRectangle(pen,x,y,(float)r.Width*bitmap.Width,(float)r.Height*bitmap.Height);
            canvas.DrawString((i+1).ToString(),font,Brushes.Red,x+scale,y+scale);
        }
        var stream = new MemoryStream();
        bitmap.Save(stream,ImageFormat.Png);
        stream.Position=0;
        return stream;
    }
}
