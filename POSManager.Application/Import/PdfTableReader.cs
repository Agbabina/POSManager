using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace POSManager.Application.Import;

/// <summary>
/// Reads text-based PDFs by grouping words into lines and splitting each line
/// into cells wherever there is a wide horizontal gap (a table column break).
/// Scanned, image-only PDFs have no text and need OCR first.
/// </summary>
internal static class PdfTableReader
{
    // Gap (in PDF points) between two words that is treated as a column break.
    private const double ColumnGap = 8.0;

    // Words whose baselines are closer than this belong to the same line.
    private const double LineTolerance = 3.5;

    public static List<TableRow> Read(byte[] content)
    {
        PdfDocument document;
        try
        {
            document = PdfDocument.Open(content);
        }
        catch (Exception ex)
        {
            throw new ArgumentException(
                "The PDF could not be opened. It may be damaged or password protected.", ex);
        }

        var rows = new List<TableRow>();

        using (document)
        {
            var lineNumber = 0;

            foreach (var page in document.GetPages())
            {
                var words = page.GetWords()
                    .Where(w => !string.IsNullOrWhiteSpace(w.Text))
                    .OrderByDescending(w => w.BoundingBox.Bottom)
                    .ToList();

                var lines = new List<List<Word>>();
                var lineY = 0.0;

                foreach (var word in words)
                {
                    var y = word.BoundingBox.Bottom;
                    if (lines.Count == 0 || Math.Abs(lineY - y) > LineTolerance)
                    {
                        lines.Add([]);
                        lineY = y;
                    }
                    lines[^1].Add(word);
                }

                foreach (var line in lines)
                {
                    lineNumber++;
                    var cells = SplitIntoCells(line);
                    if (cells.Count > 0)
                        rows.Add(new TableRow(lineNumber, cells));
                }

                if (rows.Count > TableReader.MaxRows + 10)
                    break;
            }
        }

        if (rows.Count == 0)
        {
            throw new ArgumentException(
                "No text could be read from this PDF. Scanned or image-only PDFs need OCR first. " +
                "Export a text-based PDF, or use Excel/CSV instead.");
        }

        return rows;
    }

    private static List<string> SplitIntoCells(List<Word> line)
    {
        var ordered = line.OrderBy(w => w.BoundingBox.Left).ToList();
        var cells = new List<string>();
        var current = new StringBuilder(ordered[0].Text);
        var previous = ordered[0];

        for (var i = 1; i < ordered.Count; i++)
        {
            var word = ordered[i];
            var gap = word.BoundingBox.Left - previous.BoundingBox.Right;

            if (gap > ColumnGap)
            {
                cells.Add(current.ToString());
                current.Clear();
                current.Append(word.Text);
            }
            else
            {
                current.Append(' ').Append(word.Text);
            }

            previous = word;
        }

        cells.Add(current.ToString());
        return cells;
    }
}
