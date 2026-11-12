using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

internal static class RussianReportWorkbook
{
    internal sealed class Row
    {
        public int Number;
        public Dictionary<string, string> Values;
        public string this[string key] => Values[key];
    }

    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    internal static List<Row> Read(byte[] bytes, string sheetName, params string[] required)
    {
        using var stream = new MemoryStream(bytes, false);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var sheet = Xml(zip, "xl/workbook.xml").Descendants(Main + "sheet")
            .SingleOrDefault(s => (string)s.Attribute("name") == sheetName)
            ?? throw new InvalidDataException("시트 누락: " + sheetName);
        string id = (string)sheet.Attribute(Relations + "id");
        var rel = Xml(zip, "xl/_rels/workbook.xml.rels").Root.Elements()
            .Single(r => (string)r.Attribute("Id") == id);
        if ((string)rel.Attribute("TargetMode") == "External")
            throw new InvalidDataException("외부 시트는 지원하지 않습니다.");
        var uri = new Uri(new Uri("http://xlsx/xl/workbook.xml"), (string)rel.Attribute("Target"));
        string path = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
        var shared = zip.GetEntry("xl/sharedStrings.xml") == null ? new List<string>()
            : Xml(zip, "xl/sharedStrings.xml").Root.Elements(Main + "si").Select(Text).ToList();
        var rows = Xml(zip, path).Descendants(Main + "sheetData").Elements(Main + "row").ToList();
        if (rows.Count == 0) throw new InvalidDataException("빈 시트: " + sheetName);
        var headers = Cells(rows[0], shared, null);
        var columns = required.ToDictionary(h => h, h =>
        {
            var matches = headers.Where(c => c.Value == h).ToList();
            if (matches.Count != 1) throw new InvalidDataException(sheetName + ": 열 누락/중복 " + h);
            return matches[0].Key;
        });
        var selected = new HashSet<string>(columns.Values);
        var result = new List<Row>();
        foreach (var row in rows.Skip(1))
        {
            var cells = Cells(row, shared, selected);
            if (cells.Values.All(string.IsNullOrEmpty)) continue;
            result.Add(new Row
            {
                Number = (int?)row.Attribute("r") ?? 0,
                Values = columns.ToDictionary(c => c.Key,
                    c => cells.TryGetValue(c.Value, out var value) ? value : "")
            });
        }
        return result;
    }

    private static XDocument Xml(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path) ?? throw new InvalidDataException("엑셀 내부 파일 누락: " + path);
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 50000000
        });
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }

    private static Dictionary<string, string> Cells(XElement row, List<string> shared, HashSet<string> selected)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var cell in row.Elements(Main + "c"))
        {
            string address = (string)cell.Attribute("r") ?? "";
            string column = new string(address.TakeWhile(char.IsLetter).ToArray());
            if (selected != null && !selected.Contains(column)) continue;
            if (column.Length == 0 || result.ContainsKey(column))
                throw new InvalidDataException("중복/잘못된 셀 주소: " + address);
            if (cell.Element(Main + "f") != null)
                throw new InvalidDataException(address + ": 수식 대신 확정된 값이 필요합니다.");
            string type = (string)cell.Attribute("t");
            string value = cell.Element(Main + "v")?.Value ?? "";
            if (type == "s")
            {
                if (!int.TryParse(value, out int index) || index < 0 || index >= shared.Count)
                    throw new InvalidDataException("잘못된 문자열 참조: " + address);
                value = shared[index];
            }
            else if (type == "inlineStr") value = Text(cell.Element(Main + "is"));
            else if (type == "str") value = Decode(value);
            else if (!string.IsNullOrEmpty(type) && type != "n")
                throw new InvalidDataException("지원하지 않는 셀 형식: " + address + " / " + type);
            result.Add(column, value);
        }
        return result;
    }

    private static string Text(XElement element) => element == null ? "" : Decode(string.Concat(
        element.Elements().Select(e => e.Name == Main + "t" ? e.Value
            : e.Name == Main + "r" ? e.Element(Main + "t")?.Value ?? "" : "")));

    private static string Decode(string value) => Regex.Replace(value, @"_x([0-9a-fA-F]{4})_",
        m => ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());
}
