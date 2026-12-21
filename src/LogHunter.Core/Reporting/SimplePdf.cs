using System.Globalization;
using System.Text;

namespace LogHunter.Core.Reporting;

public readonly record struct PdfColor(byte R, byte G, byte B)
{
    public static readonly PdfColor Black = new(17, 24, 39);
    public static readonly PdfColor White = new(255, 255, 255);
    public static readonly PdfColor Slate = new(71, 85, 105);
    public static readonly PdfColor LightSlate = new(148, 163, 184);
    public static readonly PdfColor Navy = new(11, 18, 32);
    public static readonly PdfColor Accent = new(56, 189, 248);
    public static readonly PdfColor Panel = new(241, 245, 249);
    public static readonly PdfColor Border = new(203, 213, 225);
    public static readonly PdfColor Critical = new(220, 38, 38);
    public static readonly PdfColor High = new(234, 88, 12);
    public static readonly PdfColor Medium = new(202, 138, 4);
    public static readonly PdfColor Low = new(37, 99, 235);
    public static readonly PdfColor Info = new(100, 116, 139);
    public static readonly PdfColor Green = new(22, 163, 74);

    public static PdfColor FromHex(string hex)
    {
        var s = hex.TrimStart('#');
        return new PdfColor(
            byte.Parse(s.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(s.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(s.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }

    public string ToPdf() => string.Create(CultureInfo.InvariantCulture, $"{R / 255f:0.###} {G / 255f:0.###} {B / 255f:0.###}");
}

/// <summary>
/// A small, dependency-free PDF 1.4 writer that supports text (Helvetica / Helvetica-Bold, WinAnsi),
/// filled rectangles and lines – everything the LogHunter report needs.
/// Coordinates passed to drawing methods are measured from the top-left corner of the page.
/// </summary>
public sealed class SimplePdfDocument
{
    public const float DefaultPageWidth = 595.28f;   // A4
    public const float DefaultPageHeight = 841.89f;

    private static readonly int[] HelveticaWidths =
    {
        278,278,355,556,556,889,667,191,333,333,389,584,278,333,278,278,
        556,556,556,556,556,556,556,556,556,556,278,278,584,584,584,556,
        1015,667,667,722,722,667,611,778,722,278,500,667,556,833,722,778,
        667,778,722,667,611,722,667,944,667,667,611,278,278,278,469,556,
        333,556,556,500,556,556,278,556,556,222,222,500,222,833,556,556,
        556,556,333,500,278,556,500,722,500,500,500,334,260,334,584
    };

    private static readonly int[] HelveticaBoldWidths =
    {
        278,333,474,556,556,889,722,238,333,333,389,584,278,333,278,278,
        556,556,556,556,556,556,556,556,556,556,333,333,584,584,584,611,
        975,722,722,722,722,667,611,778,722,278,556,722,611,833,722,778,
        667,778,722,667,611,722,667,944,667,667,611,333,278,333,584,556,
        333,556,611,556,611,556,333,611,611,278,278,556,278,889,611,611,
        611,611,389,556,333,611,556,778,556,556,500,389,280,389,584
    };

    private readonly List<Page> _pages = new();
    private Page? _current;

    public float PageWidth { get; }
    public float PageHeight { get; }
    public int PageCount => _pages.Count;

    private sealed class Page
    {
        public StringBuilder Content { get; } = new();
    }

    public SimplePdfDocument(float pageWidth = DefaultPageWidth, float pageHeight = DefaultPageHeight)
    {
        PageWidth = pageWidth;
        PageHeight = pageHeight;
    }

    public void AddPage()
    {
        _current = new Page();
        _pages.Add(_current);
    }

    /// <summary>Appends raw drawing operators to the current page (used for footers added after layout).</summary>
    public void AppendRawToPage(int pageIndex, Action<PageWriter> draw)
    {
        if (pageIndex < 0 || pageIndex >= _pages.Count) return;
        var previous = _current;
        _current = _pages[pageIndex];
        draw(new PageWriter(this));
        _current = previous;
    }

    public PageWriter Writer
    {
        get
        {
            if (_current == null) AddPage();
            return new PageWriter(this);
        }
    }

    public sealed class PageWriter
    {
        private readonly SimplePdfDocument _doc;
        internal PageWriter(SimplePdfDocument doc) => _doc = doc;

        public void FillRect(float x, float y, float w, float h, PdfColor color)
        {
            var sb = _doc.EnsurePage();
            sb.Append(color.ToPdf()).Append(" rg ")
              .Append(string.Create(CultureInfo.InvariantCulture, $"{x:0.##} {_doc.PageHeight - y - h:0.##} {w:0.##} {h:0.##} re f\n"));
        }

        public void StrokeRect(float x, float y, float w, float h, PdfColor color, float lineWidth = 0.6f)
        {
            var sb = _doc.EnsurePage();
            sb.Append(color.ToPdf()).Append(" RG ")
              .Append(string.Create(CultureInfo.InvariantCulture, $"{lineWidth:0.##} w {x:0.##} {_doc.PageHeight - y - h:0.##} {w:0.##} {h:0.##} re S\n"));
        }

        public void Line(float x1, float y1, float x2, float y2, PdfColor color, float width = 0.6f)
        {
            var sb = _doc.EnsurePage();
            sb.Append(color.ToPdf()).Append(" RG ")
              .Append(string.Create(CultureInfo.InvariantCulture, $"{width:0.##} w {x1:0.##} {_doc.PageHeight - y1:0.##} m {x2:0.##} {_doc.PageHeight - y2:0.##} l S\n"));
        }

        public void Text(string? text, float x, float y, float size, PdfColor color, bool bold = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            var sb = _doc.EnsurePage();
            var font = bold ? "/F2" : "/F1";
            var baseline = _doc.PageHeight - y - size * 0.78f;
            sb.Append("BT ").Append(font).Append(' ').Append(size.ToString("0.##", CultureInfo.InvariantCulture)).Append(" Tf ")
              .Append(color.ToPdf()).Append(" rg ")
              .Append(string.Create(CultureInfo.InvariantCulture, $"1 0 0 1 {x:0.##} {baseline:0.##} Tm "))
              .Append('(').Append(EscapeWinAnsi(text)).Append(") Tj ET\n");
        }

        public void TextRight(string? text, float rightX, float y, float size, PdfColor color, bool bold = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            Text(text, rightX - MeasureText(text, size, bold), y, size, color, bold);
        }

        public void TextCentered(string? text, float centerX, float y, float size, PdfColor color, bool bold = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            Text(text, centerX - MeasureText(text, size, bold) / 2f, y, size, color, bold);
        }

        public float MeasureText(string? text, float size, bool bold = false) => SimplePdfDocument.MeasureText(text, size, bold);

        public List<string> WrapText(string? text, float maxWidth, float size, bool bold = false) => SimplePdfDocument.WrapText(text, maxWidth, size, bold);
    }

    private StringBuilder EnsurePage()
    {
        if (_current == null) AddPage();
        return _current!.Content;
    }

    public static float MeasureText(string? text, float size, bool bold = false)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var table = bold ? HelveticaBoldWidths : HelveticaWidths;
        var width = 0f;
        foreach (var ch in text)
        {
            var code = ch is >= (char)32 and <= (char)126 ? ch - 32 : 63 - 32; // unknown characters render as '?'
            width += table[code];
        }
        return width * size / 1000f;
    }

    public static List<string> WrapText(string? text, float maxWidth, float size, bool bold = false)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text)) return lines;
        foreach (var paragraph in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                lines.Add("");
                continue;
            }
            var line = new StringBuilder();
            foreach (var word in words)
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (MeasureText(candidate, size, bold) <= maxWidth)
                {
                    line.Clear().Append(candidate);
                }
                else
                {
                    if (line.Length > 0) lines.Add(line.ToString());
                    line.Clear().Append(word);
                }
            }
            if (line.Length > 0) lines.Add(line.ToString());
        }
        return lines;
    }

    /// <summary>Escapes text for a PDF literal string using WinAnsi (Windows-1252) bytes.</summary>
    internal static string EscapeWinAnsi(string text)
    {
        var bytes = ToWinAnsi(text);
        var sb = new StringBuilder(bytes.Length + 8);
        foreach (var b in bytes)
        {
            switch (b)
            {
                case (byte)'(': sb.Append("\\("); break;
                case (byte)')': sb.Append("\\)"); break;
                case (byte)'\\': sb.Append("\\\\"); break;
                default:
                    if (b < 32 || b > 126) sb.Append('\\').Append(Convert.ToString(b, 8).PadLeft(3, '0'));
                    else sb.Append((char)b);
                    break;
            }
        }
        return sb.ToString();
    }

    internal static byte[] ToWinAnsi(string text)
    {
        var list = new List<byte>(text.Length);
        foreach (var ch in text)
        {
            if (ch < 128)
            {
                list.Add((byte)ch);
            }
            else if (ch <= 255)
            {
                list.Add((byte)ch);
            }
            else
            {
                var mapped = ch switch
                {
                    '€' => 0x80, '‚' => 0x82, 'ƒ' => 0x83, '„' => 0x84, '…' => 0x85, '†' => 0x86, '‡' => 0x87,
                    'ˆ' => 0x88, '‰' => 0x89, 'Š' => 0x8A, '‹' => 0x8B, 'Œ' => 0x8C, 'Ž' => 0x8E, '‘' => 0x91,
                    '’' => 0x92, '“' => 0x93, '”' => 0x94, '•' => 0x95, '–' => 0x96, '—' => 0x97, '˜' => 0x98,
                    '™' => 0x99, 'š' => 0x9A, '›' => 0x9B, 'œ' => 0x9C, 'ž' => 0x9E, 'Ÿ' => 0x9F,
                    _ => 0x3F // '?'
                };
                list.Add((byte)mapped);
            }
        }
        return list.ToArray();
    }

    public byte[] Build(string title, string author, DateTime creationUtc)
    {
        if (_pages.Count == 0) AddPage();

        // Object numbering: 1 catalog, 2 pages, 3 font regular, 4 font bold, 5 info,
        // then two objects per page (page dictionary + content stream).
        const int firstPageObject = 6;
        var totalObjects = 5 + _pages.Count * 2;
        var objects = new List<byte[]>(totalObjects + 1) { Array.Empty<byte>() };

        objects.Add(Ascii("<< /Type /Catalog /Pages 2 0 R >>"));
        var kids = string.Join(" ", Enumerable.Range(0, _pages.Count).Select(i => $"{firstPageObject + i * 2} 0 R"));
        objects.Add(Ascii($"<< /Type /Pages /Kids [{kids}] /Count {_pages.Count} >>"));
        objects.Add(Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
        objects.Add(Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"));
        var created = creationUtc.ToUniversalTime().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + "Z";
        objects.Add(Ascii($"<< /Title ({EscapeWinAnsi(title)}) /Author ({EscapeWinAnsi(author)}) /Producer (LogHunter {EscapeWinAnsi(AppInfo.Version)}) /Creator (LogHunter) /CreationDate (D:{created}) >>"));

        for (var i = 0; i < _pages.Count; i++)
        {
            var pageObj = firstPageObject + i * 2;
            var contentObj = pageObj + 1;
            objects.Add(Ascii(string.Create(CultureInfo.InvariantCulture,
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageWidth:0.##} {PageHeight:0.##}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentObj} 0 R >>")));
            var content = Ascii(_pages[i].Content.ToString());
            using var ms = new MemoryStream();
            var header = Ascii($"<< /Length {content.Length} >>\nstream\n");
            ms.Write(header);
            ms.Write(content);
            ms.Write(Ascii("\nendstream"));
            objects.Add(ms.ToArray());
        }

        using var output = new MemoryStream();
        output.Write(Ascii("%PDF-1.4\n%\u00e2\u00e3\u00cf\u00d3\n"));
        var offsets = new long[totalObjects + 1];
        for (var i = 1; i <= totalObjects; i++)
        {
            offsets[i] = output.Position;
            output.Write(Ascii($"{i} 0 obj\n"));
            output.Write(objects[i]);
            output.Write(Ascii("\nendobj\n"));
        }
        var xrefOffset = output.Position;
        output.Write(Ascii($"xref\n0 {totalObjects + 1}\n"));
        output.Write(Ascii("0000000000 65535 f \n"));
        for (var i = 1; i <= totalObjects; i++)
        {
            output.Write(Ascii($"{offsets[i]:0000000000} 00000 n \n"));
        }
        output.Write(Ascii($"trailer\n<< /Size {totalObjects + 1} /Root 1 0 R /Info 5 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n"));
        return output.ToArray();
    }

    private static byte[] Ascii(string text) => Encoding.Latin1.GetBytes(text);
}
