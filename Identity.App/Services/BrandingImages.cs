using System.Text;
using System.Xml;

namespace Identity.App.Services;

/// <summary>
/// Checks the logo and favicon uploads (admin center, Branding): the type is taken from the
/// content, not from the upload, and an SVG must be a plain image: no scripts, event handlers,
/// foreign objects, external references or DTDs. On top of that the images are served with a
/// restrictive Content-Security-Policy (EndPoints/BrandingEndpoints).
/// </summary>
public static class BrandingImages
{
    public const string Png = "image/png";
    public const string Svg = "image/svg+xml";
    public const string WebP = "image/webp";
    public const string Ico = "image/x-icon";

    /// <summary>The content-type of the image, or null when it is not an allowed, safe image.</summary>
    public static string? Detect(byte[] bytes, bool allowIco)
    {
        if (bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return Png;
        if (bytes.Length >= 12 && Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" && Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP")
            return WebP;
        if (allowIco && bytes.Length >= 6 && bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 1 && bytes[3] == 0)
            return Ico;
        return IsSafeSvg(bytes) ? Svg : null;
    }

    private static readonly HashSet<string> ForbiddenElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "foreignObject", "iframe", "embed", "object", "audio", "video", "animate", "set",
        "animateMotion", "animateTransform", "handler", "listener",
    };

    /// <summary>Whether the bytes are an SVG document without active or external content.</summary>
    public static bool IsSafeSvg(byte[] bytes)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
        };
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(bytes), settings);
            var sawRoot = false;
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element)
                {
                    if (!sawRoot)
                    {
                        if (reader.LocalName != "svg")
                            return false;
                        sawRoot = true;
                    }
                    if (ForbiddenElements.Contains(reader.LocalName))
                        return false;

                    if (reader.HasAttributes)
                    {
                        while (reader.MoveToNextAttribute())
                        {
                            var name = reader.LocalName;
                            var value = reader.Value.Trim();
                            if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase))
                                return false;
                            // Only references inside the document (#id) or embedded raster images.
                            if (name is "href" or "src" &&
                                !value.StartsWith('#') &&
                                !value.StartsWith("data:image/png", StringComparison.OrdinalIgnoreCase) &&
                                !value.StartsWith("data:image/jpeg", StringComparison.OrdinalIgnoreCase) &&
                                !value.StartsWith("data:image/webp", StringComparison.OrdinalIgnoreCase))
                                return false;
                            if (HasExternalCss(value))
                                return false;
                        }
                        reader.MoveToElement();
                    }
                }
                else if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA && HasExternalCss(reader.Value))
                {
                    return false;
                }
            }
            return sawRoot;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    /// <summary>CSS that loads something: @import, or url() pointing anywhere but #id.</summary>
    private static bool HasExternalCss(string text)
    {
        if (text.Contains("@import", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("javascript:", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("expression(", StringComparison.OrdinalIgnoreCase))
            return true;

        var index = 0;
        while ((index = text.IndexOf("url(", index, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            index += 4;
            var rest = text[index..].TrimStart().TrimStart('\'', '"');
            if (!rest.StartsWith('#'))
                return true;
        }
        return false;
    }
}
