namespace RenderCantata.Web;

internal sealed record Region(double X, double Y, double Width, double Height, string Label)
{
    public bool Valid => X >= 0 && Y >= 0 && Width > 0 && Height > 0 &&
        X + Width <= 1.000001 && Y + Height <= 1.000001 && Label is { Length: <= 300 };
}
