using System.Text;
using System.Text.Encodings.Web;

namespace RenderCantata.Web;

// JSON only. Razor must still encode HTML and attributes independently.
internal sealed class UnicodeJsonEncoder : JavaScriptEncoder
{
    public override int MaxOutputCharactersPerInputCharacter => 6;
    public override bool WillEncode(int scalar) =>
        scalar is < 32 or '"' or '\\' || !Rune.IsValid(scalar);

    public override unsafe int FindFirstCharacterToEncode(char* text, int length)
    {
        var chars = new ReadOnlySpan<char>(text, length);
        for (int i = 0; i < chars.Length; i++)
        {
            if (char.IsHighSurrogate(chars[i]) && i + 1 < chars.Length && char.IsLowSurrogate(chars[i + 1]))
                i++;
            else if (WillEncode(chars[i]))
                return i;
        }
        return -1;
    }

    public override unsafe bool TryEncodeUnicodeScalar(int scalar, char* buffer, int length, out int written)
    {
        if (WillEncode(scalar))
            return UnsafeRelaxedJsonEscaping.TryEncodeUnicodeScalar(
                Rune.IsValid(scalar) ? scalar : Rune.ReplacementChar.Value, buffer, length, out written);
        return new Rune(scalar).TryEncodeToUtf16(new Span<char>(buffer, length), out written);
    }
}
