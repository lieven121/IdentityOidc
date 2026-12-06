using System.Globalization;
using System.Text;

namespace Identity.App.Helpers;

/// <summary>
/// Builds a CSV file (RFC 4180, comma-separated, UTF-8 with BOM so Excel detects the encoding).
/// Cells that a spreadsheet would run as a formula (=, +, -, @, tab, CR) get a leading quote.
/// </summary>
public sealed class Csv
{
    public const string ContentType = "text/csv; charset=utf-8";

    private readonly StringBuilder _builder = new();

    public Csv(params string[] header) => Row(header);

    public Csv Row(params object?[] cells)
    {
        for (var i = 0; i < cells.Length; i++)
        {
            if (i > 0)
                _builder.Append(',');
            _builder.Append(Escape(Format(cells[i])));
        }
        _builder.Append("\r\n");
        return this;
    }

    public byte[] ToBytes() => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(_builder.ToString())];

    /// <summary>A file name with the current UTC date, e.g. audit-log-2026-12-06.csv.</summary>
    public static string FileName(string prefix) => $"{prefix}-{DateTime.UtcNow:yyyy-MM-dd}.csv";

    private static string Format(object? value) => value switch
    {
        null => string.Empty,
        DateTime dateTime => dateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "Z",
        DateTimeOffset dateTimeOffset => dateTimeOffset.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "Z",
        bool boolean => boolean ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    private static string Escape(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }
}
