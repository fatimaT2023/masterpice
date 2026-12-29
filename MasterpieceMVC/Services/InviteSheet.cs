using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace MasterpieceMVC.Services;

/// <summary>
/// The Excel file of people to invite. An .xlsx file is a zip of XML parts, so .NET reads and writes it without a package.
/// The file is read in memory and never kept.
/// </summary>
public static class InviteSheet
{
    public const int MostRows = 500;
    public const long MostBytes = 2 * 1024 * 1024;
    private const long MostUnpacked = 20 * 1024 * 1024;   // a small zip can unpack to something huge

    private static readonly Words Unreadable = new("This file could not be read. In Excel, save it as .xlsx without a password, then try again.", "تعذّرت قراءة هذا الملف. احفظه من Excel بصيغة ‎.xlsx بدون كلمة سر، ثم حاول مجددًا.");

    /// <summary>One line for each person, "name &lt;email&gt;", from the first sheet. A row without a proper email is returned as it is written.</summary>
    public static (List<string> Lines, Words? Problem) Read(Stream file)
    {
        List<(int Column, string Text)[]> rows;
        try { using var zip = new ZipArchive(file, ZipArchiveMode.Read); rows = Rows(zip); }
        catch (Exception e) when (e is InvalidDataException or XmlException or FormatException or IOException or ArgumentException or NotSupportedException or OverflowException) { return ([], Unreadable); }
        if (rows.Count > MostRows) return ([], new($"The file has more than {MostRows} rows. Split it into smaller files.", $"في الملف أكثر من {MostRows} صف. قسّمه إلى ملفات أصغر."));

        var lines = new List<string>();
        int? nameColumn = null;
        bool started = false, titled = false;
        foreach (var row in rows)
        {
            var emails = row.Where(c => c.Text.Contains('@')).ToArray();
            if (emails.Length == 0 && !started)
            {
                // Titles above the list. A child's name is not the name of the person we write to.
                if (row.Length > 1) titled = true;
                foreach (var (column, text) in row)
                    if (nameColumn == null && (text.Contains("name", StringComparison.OrdinalIgnoreCase) || text.Contains("اسم")) && !text.Contains("child", StringComparison.OrdinalIgnoreCase) && !text.Contains("طفل")) nameColumn = column;
                continue;
            }
            started = true;
            var name = nameColumn != null ? row.FirstOrDefault(c => c.Column == nameColumn).Text : titled ? null : row.FirstOrDefault(c => !c.Text.Contains('@') && c.Text.Any(char.IsLetter)).Text;
            // Without an email only the name is shown: the other cells can be about the child.
            if (emails.Length == 0) lines.Add(string.IsNullOrEmpty(name) ? row[0].Text : name);
            foreach (var (_, email) in emails) lines.Add(string.IsNullOrEmpty(name) || name.Contains('@') ? email : $"{name} <{email}>");
        }
        return lines.Count == 0 ? (lines, new("No email was found in the first sheet of this file.", "لم نجد أي بريد في الورقة الأولى من الملف.")) : (lines, null);
    }

    private static List<(int Column, string Text)[]> Rows(ZipArchive zip)
    {
        var book = Part(zip, "xl/workbook.xml") ?? throw new InvalidDataException();
        var first = Named(book, "sheet").FirstOrDefault() ?? throw new InvalidDataException();
        var link = first.Attributes().FirstOrDefault(a => a.Name.LocalName == "id" && a.Name.Namespace != XNamespace.None)?.Value;
        var target = Named(Part(zip, "xl/_rels/workbook.xml.rels") ?? throw new InvalidDataException(), "Relationship").FirstOrDefault(r => (string?)r.Attribute("Id") == link)?.Attribute("Target")?.Value ?? throw new InvalidDataException();
        var sheet = Part(zip, target.StartsWith('/') ? target[1..] : "xl/" + target) ?? throw new InvalidDataException();
        var shared = Part(zip, "xl/sharedStrings.xml") is { } strings ? Named(strings, "si").Select(Written).ToArray() : [];

        var rows = new List<(int, string)[]>();
        foreach (var row in Named(sheet, "row"))
        {
            var cells = new List<(int, string)>();
            var column = 0;
            foreach (var cell in row.Elements().Where(e => e.Name.LocalName == "c"))
            {
                column = ((string?)cell.Attribute("r"))?.TakeWhile(char.IsAsciiLetterUpper).Aggregate(0, (n, c) => checked(n * 26 + c - 'A' + 1)) is > 0 and var at ? at : column + 1;
                var value = cell.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value ?? "";
                var text = (string?)cell.Attribute("t") switch
                {
                    "s" => int.TryParse(value, out var i) && i >= 0 && i < shared.Length ? shared[i] : "",
                    "inlineStr" => Written(cell),
                    _ => value
                };
                text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));   // a cell can hold several lines
                if (text != "") cells.Add((column, text));
            }
            if (cells.Count > 0) rows.Add(cells.ToArray());
            if (rows.Count > MostRows) break;
        }
        return rows;
    }

    // The text of a cell can be cut into styled pieces; "rPh" holds pronunciation, not text.
    private static string Written(XElement e) => string.Concat(e.Descendants().Where(x => x.Name.LocalName == "t" && x.Parent?.Name.LocalName != "rPh").Select(x => x.Value));
    private static IEnumerable<XElement> Named(XDocument d, string name) => d.Descendants().Where(e => e.Name.LocalName == name);

    private static XDocument? Part(ZipArchive zip, string path)
    {
        if (zip.GetEntry(path) is not { } entry) return null;
        using var packed = entry.Open();
        using var plain = new MemoryStream();
        var buffer = new byte[81920];
        for (int n; (n = packed.Read(buffer)) > 0;) { if (plain.Length + n > MostUnpacked) throw new InvalidDataException(); plain.Write(buffer, 0, n); }
        plain.Position = 0;
        using var reader = XmlReader.Create(plain, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(reader);
    }

    /// <summary>An empty file with the two titles, ready to fill in.</summary>
    public static byte[] Template()
    {
        using var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, true))
        {
            void Add(string path, string xml) { using var w = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false)); w.Write("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""" + xml); }
            Add("[Content_Types].xml", """<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/></Types>""");
            Add("_rels/.rels", """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
            Add("xl/_rels/workbook.xml.rels", """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>""");
            Add("xl/workbook.xml", """<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="RAFIQ" sheetId="1" r:id="rId1"/></sheets></workbook>""");
            Add("xl/styles.xml", """<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><fonts count="2"><font><sz val="12"/><name val="Calibri"/></font><font><b/><sz val="12"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font></fonts><fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FF0F5C4D"/></patternFill></fill></fills><borders count="1"><border/></borders><cellStyleXfs count="1"><xf/></cellStyleXfs><cellXfs count="2"><xf/><xf fontId="1" fillId="2" applyFont="1" applyFill="1"/></cellXfs></styleSheet>""");
            Add("xl/worksheets/sheet1.xml", """<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><cols><col min="1" max="1" width="32" customWidth="1"/><col min="2" max="2" width="40" customWidth="1"/></cols><sheetData><row r="1"><c r="A1" s="1" t="inlineStr"><is><t>Name / الاسم</t></is></c><c r="B1" s="1" t="inlineStr"><is><t>Email / البريد الإلكتروني</t></is></c></row></sheetData></worksheet>""");
        }
        return file.ToArray();
    }
}

/// <summary>The review page: who was found, in the file or typed in, before anything is sent.</summary>
public record InviteReviewModel(string Role, string? File, List<AdminPeopleService.Invitee> Found)
{
    public List<AdminPeopleService.Invitee> Ready { get; } = Found.Where(p => p.Ready).Take(AdminPeopleService.MostInvitations).ToList();
    public int Later => Found.Count(p => p.Ready) - Ready.Count;
    public List<AdminPeopleService.Invitee> Stopped { get; } = Found.Where(p => !p.Ready).ToList();
}
