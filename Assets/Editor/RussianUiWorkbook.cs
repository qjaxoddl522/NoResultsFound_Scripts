using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

internal static class RussianUiWorkbook
{
    internal sealed class Row
    {
        public int Number;
        public string Table, Id, Key, Korean, Russian;
    }

    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    internal static List<Row> Read(string path)
    {
        using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var zip = new ZipArchive(file, ZipArchiveMode.Read);
        var sheet = ReadXml(zip, "xl/workbook.xml").Descendants(Main + "sheet")
            .SingleOrDefault(s => (string)s.Attribute("name") == "Dialogues_and_UI");
        if (sheet == null) throw new InvalidDataException("Dialogues_and_UI 시트가 없습니다.");
        string relationshipId = (string)sheet.Attribute(Relations + "id");
        var rel = ReadXml(zip, "xl/_rels/workbook.xml.rels").Root.Elements()
            .Single(r => (string)r.Attribute("Id") == relationshipId);
        if ((string)rel.Attribute("TargetMode") == "External")
            throw new InvalidDataException("외부 시트는 지원하지 않습니다.");
        var target = new Uri(new Uri("http://xlsx/xl/workbook.xml"), (string)rel.Attribute("Target"));
        string sheetPath = Uri.UnescapeDataString(target.AbsolutePath.TrimStart('/'));
        var shared = zip.GetEntry("xl/sharedStrings.xml") == null
            ? new List<string>()
            : ReadXml(zip, "xl/sharedStrings.xml").Root.Elements(Main + "si").Select(ReadText).ToList();
        var xmlRows = ReadXml(zip, sheetPath).Descendants(Main + "sheetData").Elements(Main + "row").ToList();
        if (xmlRows.Count == 0) throw new InvalidDataException("빈 시트입니다.");
        var headers = Cells(xmlRows[0], shared);
        string[] required = { "Table", "Entry_ID", "String_Key", "Korean_Original (ko)", "Russian_Translation (ru)" };
        var columns = required.ToDictionary(h => h, h =>
        {
            var matches = headers.Where(c => c.Value == h).ToList();
            if (matches.Count != 1) throw new InvalidDataException("필수 열 누락 또는 중복: " + h);
            return matches[0].Key;
        });
        var result = new List<Row>();
        foreach (var xmlRow in xmlRows.Skip(1))
        {
            var cells = Cells(xmlRow, shared);
            if (cells.Values.All(string.IsNullOrEmpty)) continue;
            string Get(string h) => cells.TryGetValue(columns[h], out var value) ? value : string.Empty;
            result.Add(new Row
            {
                Number = (int?)xmlRow.Attribute("r") ?? 0,
                Table = Get("Table"), Id = Get("Entry_ID"), Key = Get("String_Key"),
                Korean = Get("Korean_Original (ko)"), Russian = Get("Russian_Translation (ru)")
            });
        }
        return result;
    }

    private static XDocument ReadXml(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path) ?? throw new InvalidDataException("엑셀 내부 파일이 없습니다: " + path);
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 50000000
        });
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }

    private static Dictionary<string, string> Cells(XElement row, List<string> shared)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var cell in row.Elements(Main + "c"))
        {
            string address = (string)cell.Attribute("r") ?? "";
            string column = new string(address.TakeWhile(char.IsLetter).ToArray());
            if (column.Length == 0 || result.ContainsKey(column))
                throw new InvalidDataException("중복 또는 잘못된 셀 주소: " + address);
            if (cell.Element(Main + "f") != null)
                throw new InvalidDataException(address + ": 수식이 있습니다. 값으로 확정된 엑셀을 사용하세요.");
            string type = (string)cell.Attribute("t");
            string value = cell.Element(Main + "v")?.Value ?? "";
            if (type == "s")
            {
                if (!int.TryParse(value, out int index) || index < 0 || index >= shared.Count)
                    throw new InvalidDataException("잘못된 문자열 참조: " + address);
                value = shared[index];
            }
            else if (type == "inlineStr") value = ReadText(cell.Element(Main + "is"));
            else if (type == "str") value = Decode(value);
            else if (!string.IsNullOrEmpty(type) && type != "n")
                throw new InvalidDataException(address + ": 지원하지 않는 셀 형식 " + type);
            result.Add(column, value);
        }
        return result;
    }

    private static string ReadText(XElement element)
    {
        if (element == null) return "";
        return Decode(string.Concat(element.Elements().Select(e => e.Name == Main + "t"
            ? e.Value : e.Name == Main + "r" ? e.Element(Main + "t")?.Value ?? "" : "")));
    }

    private static string Decode(string value) => Regex.Replace(value, @"_x([0-9a-fA-F]{4})_",
        m => ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());
}
