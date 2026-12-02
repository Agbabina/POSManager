using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace POSManager.Application.Import;

/// <summary>Shared helpers for reading Office Open XML (.xlsx / .docx) packages safely.</summary>
internal static class OfficePackage
{
    private const long MaxEntryBytes = 60_000_000;

    public static ZipArchive Open(byte[] content, string kind)
    {
        try
        {
            return new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
        }
        catch (InvalidDataException)
        {
            throw new ArgumentException(
                $"This is not a valid {kind} file. If it is an older .xls/.doc file, " +
                "re-save it as .xlsx/.docx first.");
        }
    }

    public static XDocument LoadXml(ZipArchiveEntry entry)
    {
        if (entry.Length > MaxEntryBytes)
            throw new ArgumentException("The contents of this file are too large to import.");

        try
        {
            using var stream = entry.Open();
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };
            using var reader = XmlReader.Create(stream, settings);
            return XDocument.Load(reader);
        }
        catch (XmlException)
        {
            throw new ArgumentException("The file is damaged and could not be read.");
        }
    }
}

/// <summary>Reads the first worksheet of an .xlsx workbook without any third-party package.</summary>
internal static class XlsxTableReader
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRel = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static List<TableRow> Read(byte[] content)
    {
        using var zip = OfficePackage.Open(content, "Excel (.xlsx)");

        var sheetPath = FindFirstSheetPath(zip);
        var sheetEntry = zip.GetEntry(sheetPath)
            ?? throw new ArgumentException("The workbook has no readable worksheet.");

        var shared = ReadSharedStrings(zip);
        var sheet = OfficePackage.LoadXml(sheetEntry);

        var rows = new List<TableRow>();
        foreach (var row in sheet.Descendants(Main + "row"))
        {
            var number = (int?)row.Attribute("r") ?? rows.Count + 1;
            var cells = new List<string>();

            foreach (var cell in row.Elements(Main + "c"))
            {
                var index = ColumnIndex((string?)cell.Attribute("r"), cells.Count);
                while (cells.Count < index)
                    cells.Add(string.Empty);
                cells.Add(ReadCell(cell, shared));
            }

            if (cells.All(string.IsNullOrWhiteSpace))
                continue;

            rows.Add(new TableRow(number, cells));

            if (rows.Count > TableReader.MaxRows + 10)
                break;
        }

        return rows;
    }

    private static string FindFirstSheetPath(ZipArchive zip)
    {
        var workbookEntry = zip.GetEntry("xl/workbook.xml")
            ?? throw new ArgumentException("This does not look like a valid .xlsx workbook.");

        var workbook = OfficePackage.LoadXml(workbookEntry);
        var firstSheet = workbook.Descendants(Main + "sheet").FirstOrDefault()
            ?? throw new ArgumentException("The workbook does not contain any worksheets.");

        var relationshipId = (string?)firstSheet.Attribute(Rel + "id");
        var relsEntry = zip.GetEntry("xl/_rels/workbook.xml.rels");

        if (relationshipId is not null && relsEntry is not null)
        {
            var rels = OfficePackage.LoadXml(relsEntry);
            var target = rels.Descendants(PackageRel + "Relationship")
                .FirstOrDefault(r => (string?)r.Attribute("Id") == relationshipId)
                ?.Attribute("Target")?.Value;

            if (!string.IsNullOrEmpty(target))
            {
                target = target.TrimStart('/');
                return target.StartsWith("xl/", StringComparison.Ordinal) ? target : "xl/" + target;
            }
        }

        return "xl/worksheets/sheet1.xml";
    }

    private static List<string> ReadSharedStrings(ZipArchive zip)
    {
        var entry = zip.GetEntry("xl/sharedStrings.xml");
        if (entry is null)
            return [];

        var doc = OfficePackage.LoadXml(entry);
        var strings = new List<string>();

        foreach (var item in doc.Descendants(Main + "si"))
        {
            // Skip phonetic (furigana) runs; keep ordinary and rich-text runs.
            var text = string.Concat(item.Descendants(Main + "t")
                .Where(t => t.Parent?.Name != Main + "rPh")
                .Select(t => t.Value));
            strings.Add(text);
        }

        return strings;
    }

    private static string ReadCell(XElement cell, List<string> shared)
    {
        var type = (string?)cell.Attribute("t");
        var value = cell.Element(Main + "v")?.Value;

        switch (type)
        {
            case "s":
                return int.TryParse(value, out var index) && index >= 0 && index < shared.Count
                    ? shared[index]
                    : string.Empty;
            case "inlineStr":
                return string.Concat(cell.Descendants(Main + "t").Select(t => t.Value));
            case "b":
                return value == "1" ? "TRUE" : "FALSE";
            default:
                return value ?? string.Empty;
        }
    }

    private static int ColumnIndex(string? reference, int fallback)
    {
        if (string.IsNullOrEmpty(reference))
            return fallback;

        var index = 0;
        var found = false;

        foreach (var ch in reference)
        {
            var upper = char.ToUpperInvariant(ch);
            if (upper is < 'A' or > 'Z')
                break;
            index = index * 26 + (upper - 'A' + 1);
            found = true;
        }

        return found ? index - 1 : fallback;
    }
}

/// <summary>Reads the first table (with at least two rows) of a .docx document.</summary>
internal static class DocxTableReader
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    public static List<TableRow> Read(byte[] content)
    {
        using var zip = OfficePackage.Open(content, "Word (.docx)");

        var entry = zip.GetEntry("word/document.xml")
            ?? throw new ArgumentException("This does not look like a valid .docx document.");

        var document = OfficePackage.LoadXml(entry);
        var table = document.Descendants(W + "tbl")
            .FirstOrDefault(t => t.Elements(W + "tr").Count() >= 2)
            ?? throw new ArgumentException(
                "No table was found in this Word document. Put the products in a table " +
                "with a header row (Name, Barcode, Price, ...) and one product per row.");

        var rows = new List<TableRow>();
        var number = 0;

        foreach (var tr in table.Elements(W + "tr"))
        {
            number++;
            var cells = tr.Elements(W + "tc").Select(ReadCell).ToList();
            if (cells.All(string.IsNullOrWhiteSpace))
                continue;
            rows.Add(new TableRow(number, cells));
        }

        return rows;
    }

    private static string ReadCell(XElement cell)
    {
        var paragraphs = cell.Descendants(W + "p")
            .Select(p => string.Concat(p.Descendants(W + "t").Select(t => t.Value)))
            .Where(text => text.Length > 0);

        return string.Join(" ", paragraphs).Trim();
    }
}
