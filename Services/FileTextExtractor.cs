using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Tadreebi.Services;

public enum AttachmentKind { Text, Image, Pdf }

/// <summary>ملف جاهز للإرسال للذكاء الاصطناعي: نص مستخرج، أو صورة/PDF بصيغة base64.</summary>
public record Attachment(string Name, AttachmentKind Kind, string? Text, string? Base64, string? MediaType);

public static class FileTextExtractor
{
    public static readonly string[] AllowedExtensions = { ".docx", ".pptx", ".xlsx", ".pdf", ".txt", ".sql", ".png", ".jpg", ".jpeg" };
    public const string AllowedText = "DOCX, PPTX, XLSX, PDF, SQL, TXT, PNG, JPG";

    private const int MaxCharsPerFile = 40_000;
    private const long MaxEntryBytes = 30 * 1024 * 1024;
    private const long MaxImageBytes = 5 * 1024 * 1024;

    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";

    /// <summary>يقرأ الملف ويتحقق من صحته. يرمي InvalidDataException برسالة عربية عند وجود مشكلة.</summary>
    public static Attachment Read(string name, byte[] data)
    {
        var ext = Path.GetExtension(name).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new InvalidDataException($"صيغة الملف «{name}» غير مدعومة. الصيغ المدعومة: {AllowedText}.");
        if (data.Length == 0)
            throw new InvalidDataException($"الملف «{name}» فارغ.");

        switch (ext)
        {
            case ".docx":
                return new Attachment(name, AttachmentKind.Text, Truncate(ReadDocx(name, data)), null, null);
            case ".pptx":
                return new Attachment(name, AttachmentKind.Text, Truncate(ReadPptx(name, data)), null, null);
            case ".xlsx":
                return new Attachment(name, AttachmentKind.Text, Truncate(ReadXlsx(name, data)), null, null);
            case ".txt":
            case ".sql":
                var take = Math.Min(data.Length, 200_000);
                return new Attachment(name, AttachmentKind.Text, Truncate(Encoding.UTF8.GetString(data, 0, take)), null, null);
            case ".pdf":
                if (!StartsWith(data, 0x25, 0x50, 0x44, 0x46))
                    throw new InvalidDataException($"الملف «{name}» ليس PDF صحيحًا.");
                return new Attachment(name, AttachmentKind.Pdf, null, Convert.ToBase64String(data), "application/pdf");
            case ".png":
                if (!StartsWith(data, 0x89, 0x50, 0x4E, 0x47))
                    throw new InvalidDataException($"الملف «{name}» ليس صورة PNG صحيحة.");
                CheckImageSize(name, data);
                return new Attachment(name, AttachmentKind.Image, null, Convert.ToBase64String(data), "image/png");
            default: // jpg / jpeg
                if (!StartsWith(data, 0xFF, 0xD8))
                    throw new InvalidDataException($"الملف «{name}» ليس صورة JPG صحيحة.");
                CheckImageSize(name, data);
                return new Attachment(name, AttachmentKind.Image, null, Convert.ToBase64String(data), "image/jpeg");
        }
    }

    private static string ReadDocx(string name, byte[] data)
    {
        using var zip = OpenZip(name, data);
        var entry = zip.GetEntry("word/document.xml")
            ?? throw new InvalidDataException($"الملف «{name}» ليس ملف Word (docx) صحيحًا. إن كان بصيغة doc القديمة فاحفظه بصيغة docx.");

        var doc = LoadXml(entry, name);
        var sb = new StringBuilder();
        foreach (var p in doc.Descendants(W + "p"))
        {
            foreach (var node in p.Descendants())
            {
                if (node.Name == W + "t") sb.Append(node.Value);
                else if (node.Name == W + "tab") sb.Append('\t');
                else if (node.Name == W + "br") sb.Append('\n');
            }
            sb.AppendLine();
        }
        return sb.ToString().Trim();
    }

    private static string ReadPptx(string name, byte[] data)
    {
        using var zip = OpenZip(name, data);
        var slides = zip.Entries
            .Where(e => Regex.IsMatch(e.FullName, @"^ppt/slides/slide\d+\.xml$"))
            .OrderBy(e => int.Parse(Regex.Match(e.Name, @"\d+").Value))
            .Take(150)
            .ToList();

        if (slides.Count == 0)
            throw new InvalidDataException($"الملف «{name}» ليس ملف PowerPoint (pptx) صحيحًا. إن كان بصيغة ppt القديمة فاحفظه بصيغة pptx.");

        var sb = new StringBuilder();
        var n = 1;
        foreach (var slide in slides)
        {
            sb.AppendLine($"--- شريحة {n++} ---");
            var doc = LoadXml(slide, name);
            foreach (var p in doc.Descendants(A + "p"))
            {
                var line = string.Concat(p.Descendants(A + "t").Select(t => t.Value));
                if (!string.IsNullOrWhiteSpace(line)) sb.AppendLine(line);
            }
        }
        return sb.ToString().Trim();
    }

    private static string ReadXlsx(string name, byte[] data)
    {
        using var zip = OpenZip(name, data);
        var wb = zip.GetEntry("xl/workbook.xml")
            ?? throw new InvalidDataException($"الملف «{name}» ليس ملف Excel (xlsx) صحيحًا. إن كان بصيغة xls القديمة فاحفظه بصيغة xlsx.");

        var shared = new List<string>();
        if (zip.GetEntry("xl/sharedStrings.xml") is { } ssEntry)
        {
            foreach (var si in LoadXml(ssEntry, name).Descendants(S + "si"))
                shared.Add(string.Concat(si.Descendants(S + "t").Select(t => t.Value)));
        }

        var sheetNames = LoadXml(wb, name).Descendants(S + "sheet").Select(x => (string?)x.Attribute("name")).ToList();
        var sheets = zip.Entries
            .Where(e => Regex.IsMatch(e.FullName, @"^xl/worksheets/sheet\d+\.xml$"))
            .OrderBy(e => int.Parse(Regex.Match(e.Name, @"\d+").Value))
            .Take(10)
            .ToList();

        if (sheets.Count == 0)
            throw new InvalidDataException($"الملف «{name}» لا يحتوي أوراق Excel قابلة للقراءة.");

        var sb = new StringBuilder();
        var i = 0;
        foreach (var sheet in sheets)
        {
            sb.AppendLine($"--- ورقة: {(i < sheetNames.Count ? sheetNames[i] : (i + 1).ToString())} ---");
            i++;
            var rows = 0;
            foreach (var row in LoadXml(sheet, name).Descendants(S + "row"))
            {
                if (++rows > 500) { sb.AppendLine("[... تم اقتطاع باقي الصفوف]"); break; }
                var cells = new List<string>();
                foreach (var c in row.Elements(S + "c"))
                {
                    var type = (string?)c.Attribute("t");
                    var v = c.Element(S + "v")?.Value;
                    string val;
                    if (type == "s" && int.TryParse(v, out var idx) && idx >= 0 && idx < shared.Count) val = shared[idx];
                    else if (type == "inlineStr") val = string.Concat(c.Descendants(S + "t").Select(t => t.Value));
                    else val = v ?? "";
                    var f = c.Element(S + "f")?.Value;
                    if (!string.IsNullOrEmpty(f)) val += $" [={f}]";
                    cells.Add(val);
                }
                if (cells.Any(x => !string.IsNullOrWhiteSpace(x))) sb.AppendLine(string.Join("\t", cells));
            }
        }
        return sb.ToString().Trim();
    }

    private static ZipArchive OpenZip(string name, byte[] data)
    {
        try
        {
            return new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
        }
        catch (InvalidDataException)
        {
            throw new InvalidDataException($"الملف «{name}» تالف أو ليس بالصيغة التي يدّعيها.");
        }
    }

    private static XDocument LoadXml(ZipArchiveEntry entry, string name)
    {
        if (entry.Length > MaxEntryBytes)
            throw new InvalidDataException($"الملف «{name}» كبير جدًا بعد فك الضغط.");
        try
        {
            using var stream = entry.Open();
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 60_000_000
            });
            return XDocument.Load(reader);
        }
        catch (XmlException)
        {
            throw new InvalidDataException($"تعذر قراءة محتوى الملف «{name}».");
        }
    }

    private static void CheckImageSize(string name, byte[] data)
    {
        if (data.Length > MaxImageBytes)
            throw new InvalidDataException($"الصورة «{name}» أكبر من 5 MB. صغّر حجمها وأعد الرفع.");
    }

    private static bool StartsWith(byte[] data, params byte[] magic) =>
        data.Length >= magic.Length && magic.Select((b, i) => data[i] == b).All(x => x);

    private static string Truncate(string text) =>
        text.Length > MaxCharsPerFile ? text[..MaxCharsPerFile] + "\n[... تم اقتطاع باقي الملف]" : text;
}
