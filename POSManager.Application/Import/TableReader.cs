using System.Text;

namespace POSManager.Application.Import;

/// <summary>One row of an uploaded file. <see cref="Number"/> is the row/line number shown to the user.</summary>
public sealed record TableRow(int Number, List<string> Cells);

public sealed record ParsedTable(string Format, List<TableRow> Rows);

/// <summary>
/// Turns an uploaded CSV, Excel (.xlsx), Word (.docx) or PDF file into plain rows of text.
/// Column mapping and validation happen later in <c>ImportService</c>.
/// </summary>
public static class TableReader
{
    public const long MaxFileBytes = 10 * 1024 * 1024;
    public const int MaxRows = 5000;

    public static ParsedTable Read(string fileName, byte[] content)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();

        var (format, rows) = extension switch
        {
            ".csv" or ".tsv" or ".txt" => ("CSV", CsvTableReader.Parse(DecodeText(content))),
            ".xlsx" or ".xlsm" => ("Excel", XlsxTableReader.Read(content)),
            ".docx" => ("Word", DocxTableReader.Read(content)),
            ".pdf" => ("PDF", PdfTableReader.Read(content)),
            ".xls" or ".doc" => throw new ArgumentException(
                "Old .xls/.doc files are not supported. Open the file in Excel or Word, " +
                "save it as .xlsx / .docx (or .csv), and upload it again."),
            _ => throw new ArgumentException(
                $"Unsupported file type '{extension}'. Use a .csv, .xlsx, .docx or .pdf file.")
        };

        if (rows.Count == 0)
            throw new ArgumentException("No rows were found in this file.");

        if (rows.Count > MaxRows + 10)
            throw new ArgumentException($"This file has too many rows. The limit is {MaxRows:N0} products per import.");

        return new ParsedTable(format, rows);
    }

    private static string DecodeText(byte[] content)
    {
        using var reader = new StreamReader(
            new MemoryStream(content), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}

/// <summary>A small RFC 4180 CSV parser that also understands ; and tab separators.</summary>
internal static class CsvTableReader
{
    public static List<TableRow> Parse(string text)
    {
        var delimiter = DetectDelimiter(text);
        var rows = new List<TableRow>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var inQuotes = false;
        var rowNumber = 1;

        void EndRow()
        {
            row.Add(cell.ToString());
            cell.Clear();
            if (!row.All(string.IsNullOrWhiteSpace))
                rows.Add(new TableRow(rowNumber, row));
            row = new List<string>();
            rowNumber++;
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        cell.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    cell.Append(c);
                }
                continue;
            }

            if (c == '"' && cell.Length == 0)
            {
                inQuotes = true;
            }
            else if (c == delimiter)
            {
                row.Add(cell.ToString());
                cell.Clear();
            }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i++;
                EndRow();
            }
            else
            {
                cell.Append(c);
            }
        }

        if (cell.Length > 0 || row.Count > 0)
            EndRow();

        return rows;
    }

    private static char DetectDelimiter(string text)
    {
        var comma = 0;
        var semicolon = 0;
        var tab = 0;
        var inQuotes = false;

        foreach (var c in text)
        {
            if (c == '"') inQuotes = !inQuotes;
            if (inQuotes) continue;
            if (c == '\n' || c == '\r')
            {
                if (comma + semicolon + tab > 0) break;
                continue;
            }
            if (c == ',') comma++;
            else if (c == ';') semicolon++;
            else if (c == '\t') tab++;
        }

        if (tab > comma && tab > semicolon) return '\t';
        if (semicolon > comma) return ';';
        return ',';
    }
}
