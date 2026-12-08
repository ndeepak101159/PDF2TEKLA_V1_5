using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;

namespace PDF2TEKLA
{
    public class PdfRow
    {
        public string FilePath { get; set; }
        public string FileName { get { return Path.GetFileName(FilePath); } }
        public int PageCount { get; set; }
        public int TextPages { get; set; }
        public int ImagePages { get; set; }
        public string Status { get; set; }
    }

    public class PageRecord
    {
        public string File { get; set; }
        public int Page { get; set; }
        public string Classification { get; set; }
        public string TextStatus { get; set; }
        public string ExtractedText { get; set; }
        public string Grids { get; set; }
        public string Levels { get; set; }
        public string Dimensions { get; set; }
        public string Profiles { get; set; }
        public string ReviewFlag { get; set; }
    }

    public static class PdfAnalyzer
    {
        public static List<PageRecord> Analyze(string pdfPath)
        {
            var records = new List<PageRecord>();
            using (var document = PdfDocument.Open(pdfPath))
            {
                int pageNo = 0;
                foreach (var page in document.GetPages())
                {
                    pageNo++;
                    string text = page.Text ?? "";
                    string normalized = Regex.Replace(text, @"\s+", " ").Trim();
                    bool hasText = normalized.Length >= 35;
                    records.Add(new PageRecord {
                        File = Path.GetFileName(pdfPath), Page = pageNo,
                        Classification = Classify(normalized),
                        TextStatus = hasText ? "Embedded text found" : "Low/no embedded text - OCR candidate",
                        ExtractedText = normalized,
                        Grids = FindMatches(normalized, @"\b(?:GRID|GRIDS?)\s*[:\-]?\s*[A-Z0-9, /-]{1,50}"),
                        Levels = FindMatches(normalized, @"\b(?:EL\.?|ELEV(?:ATION)?|TOS|TOB|FFL|LEVEL)\s*[:=]?\s*[-+]?\d+(?:\.\d+)?\s*(?:mm|m)?"),
                        Dimensions = FindMatches(normalized, @"(?<![A-Z])\b\d{2,5}(?:\.\d+)?\s*(?:mm)?\b"),
                        Profiles = FindMatches(normalized, @"\b(?:ISMB|ISMC|ISHB|HEA|HEB|IPE|UB|UC|CHS|SHS|RHS)\s*[-xX ]?\s*\d{2,4}(?:\s*[xX]\s*\d{1,4}(?:\.\d+)?)?"),
                        ReviewFlag = hasText ? "Text extraction only; verify drawing geometry manually" : "OCR required; geometry not interpreted"
                    });
                }
            }
            return records;
        }

        private static string Classify(string t)
        {
            if (String.IsNullOrWhiteSpace(t)) return "Unclassified / scanned";
            string u = t.ToUpperInvariant();
            if (HasAny(u, "BILL OF MATERIAL", "MATERIAL LIST", "STEEL TAKE OFF", "MEMBER SCHEDULE", "SECTION SCHEDULE")) return "Schedule";
            if (HasAny(u, "SECTION", "TYPICAL DETAIL", "CONNECTION DETAIL", "BASE PLATE", "GUSSET")) return "Section / Detail";
            if (HasAny(u, "ELEVATION", "FRONT VIEW", "SIDE VIEW", "NORTH ELEV", "SOUTH ELEV")) return "Elevation";
            if (HasAny(u, "PLAN", "ROOF FRAMING", "FLOOR FRAMING", "GRID LINE")) return "Plan";
            return "Unclassified - review";
        }
        private static bool HasAny(string s, params string[] terms) { return terms.Any(x => s.Contains(x)); }
        private static string FindMatches(string input, string pattern)
        {
            var values = Regex.Matches(input ?? "", pattern, RegexOptions.IgnoreCase)
                .Cast<Match>().Select(m => m.Value.Trim()).Distinct().Take(30);
            return String.Join("; ", values);
        }
        public static void WriteCsv(string path, IEnumerable<PageRecord> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine("PDF,Page,Classification,Text Status,Grid Candidates,Level Candidates,Dimension Candidates,Profile Candidates,Review Flag,Extracted Text");
            foreach (var r in rows)
                sb.AppendLine(String.Join(",", new[] {r.File,r.Page.ToString(),r.Classification,r.TextStatus,r.Grids,r.Levels,r.Dimensions,r.Profiles,r.ReviewFlag,r.ExtractedText}.Select(Csv)));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }
        private static string Csv(string s) { return "\"" + (s ?? "").Replace("\"", "\"\"") + "\""; }
    }
}