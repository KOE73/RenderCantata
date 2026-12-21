namespace RenderCantata.Web;

internal sealed record EditorText(string Original, string Translation, bool UseTranslation)
{
    public bool Valid(int limit) => Original != null && Translation != null &&
        Original.Length <= limit && Translation.Length <= limit && (!UseTranslation || !string.IsNullOrWhiteSpace(Translation));
}
