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

    /// <summary>
    /// Parses CSV text (RFC 4180: quoted cells may hold delimiters, quotes and line breaks). The
    /// delimiter is a comma, or a semicolon when the first line has more semicolons than commas
    /// outside quotes (Excel in a Belgian locale). A leading BOM is skipped, and the leading quote
    /// that <see cref="Row"/> adds against formula injection is removed again.
    /// </summary>
    /// <exception cref="FormatException">A quoted cell is not closed.</exception>
    public static List<string[]> Parse(string text)
    {
        if (text.Length > 0 && text[0] == '﻿')
            text = text[1..];
        var delimiter = DetectDelimiter(text);

        var rows = new List<string[]>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        cell.Append('"');
                        i += 2;
                        continue;
                    }
                    quoted = false;
                }
                else
                {
                    cell.Append(c);
                }
                i++;
                continue;
            }

            if (c == '"' && cell.Length == 0)
            {
                quoted = true;
            }
            else if (c == delimiter)
            {
                row.Add(Unguard(cell.ToString()));
                cell.Clear();
            }
            else if (c is '\r' or '\n')
            {
                row.Add(Unguard(cell.ToString()));
                cell.Clear();
                rows.Add([.. row]);
                row.Clear();
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i++;
            }
            else
            {
                cell.Append(c);
            }
            i++;
        }
        if (quoted)
            throw new FormatException("A quoted CSV cell is not closed.");
        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(Unguard(cell.ToString()));
            rows.Add([.. row]);
        }
        return rows;
    }

    private static char DetectDelimiter(string text)
    {
        int commas = 0, semicolons = 0;
        var quoted = false;
        foreach (var c in text)
        {
            if (c == '"')
                quoted = !quoted;
            else if (!quoted && c is '\r' or '\n')
                break;
            else if (!quoted && c == ',')
                commas++;
            else if (!quoted && c == ';')
                semicolons++;
        }
        return semicolons > commas ? ';' : ',';
    }

    private static string Unguard(string value)
        => value.Length > 1 && value[0] == '\'' && value[1] is '=' or '+' or '-' or '@' or '\t' or '\r'
            ? value[1..]
            : value;

    private static string Escape(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }
}
