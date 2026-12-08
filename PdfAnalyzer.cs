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
        public string Confidence { get; set; }
    }

    public static class PdfAnalyzer
    {
        private static readonly RegexOptions Rx = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        public static List<PageRecord> Analyze(string pdfPath)
        {
            var records = new List<PageRecord>();
            using (var document = PdfDocument.Open(pdfPath))
            {
                int pageNo = 0;
                foreach (var page in document.GetPages())
                {
                    pageNo++;
                    string raw = page.Text ?? "";
                    string normalized = Regex.Replace(raw, @"\s+", " ").Trim();
                    bool hasText = normalized.Length >= 35;

                    var grids = ExtractGrids(normalized);
                    var levels = ExtractLevels(normalized);
                    var dimensions = ExtractDimensions(normalized);
                    var profiles = ExtractProfiles(normalized);
                    string classification = Classify(normalized);

                    int score = 0;
                    if (hasText) score += 25;
                    if (grids.Count > 0) score += 20;
                    if (levels.Count > 0) score += 15;
                    if (dimensions.Count > 0) score += 15;
                    if (profiles.Count > 0) score += 25;
                    score = Math.Min(score, 95);

                    records.Add(new PageRecord
                    {
                        File = Path.GetFileName(pdfPath),
                        Page = pageNo,
                        Classification = classification,
                        TextStatus = hasText ? "Embedded text found" : "Low/no embedded text - OCR candidate",
                        ExtractedText = normalized,
                        Grids = JoinCandidates(grids),
                        Levels = JoinCandidates(levels),
                        Dimensions = JoinCandidates(dimensions),
                        Profiles = JoinCandidates(profiles),
                        Confidence = hasText ? score + "%" : "Low",
                        ReviewFlag = hasText
                            ? "Candidate extraction only; verify all values and drawing geometry"
                            : "OCR required; geometry not interpreted"
                    });
                }
            }
            return records;
        }

        private static List<string> ExtractProfiles(string text)
        {
            var patterns = new[]
            {
                // Common rolled sections and hollow sections
                @"\b(?:UB|UC|UBP|PFC|CHS|SHS|RHS|EA|UA|HEA|HEB|HEM|IPE|IPN|ISMB|ISMC|ISHB|ISWB)\s*[- ]?\s*\d{2,4}(?:\s*[xX×]\s*\d{1,4}(?:\.\d+)?)?(?:\s*(?:x|X|×)\s*\d{1,3}(?:\.\d+)?)?",
                // Tees: T146x16, T 165 x 20
                @"(?<![A-Z0-9])T\s*[- ]?\s*\d{2,4}\s*[xX×]\s*\d{1,4}(?:\.\d+)?(?!\d)",
                // Angles: L75x75x6, ISA 75x75x6
                @"(?<![A-Z0-9])(?:L|ISA)\s*[- ]?\s*\d{2,4}\s*[xX×]\s*\d{2,4}\s*[xX×]\s*\d{1,3}(?:\.\d+)?(?!\d)",
                // Flat bars / plates (candidate only, deliberately conservative)
                @"\b(?:PL|PLATE)\s*\d{1,4}\s*[xX×]\s*\d{1,4}(?:\.\d+)?\b"
            };

            var found = new List<string>();
            foreach (string pattern in patterns)
            {
                foreach (Match m in Regex.Matches(text ?? "", pattern, Rx))
                {
                    string value = NormalizeToken(m.Value);
                    if (value.Length > 0 && !found.Contains(value, StringComparer.OrdinalIgnoreCase))
                        found.Add(value);
                }
            }
            return found.Take(100).ToList();
        }

        private static List<string> ExtractGrids(string text)
        {
            var found = new List<string>();
            // Do not treat geodetic "GRID ZONE 39,2" as a structural grid.
            var patterns = new[]
            {
                @"\bGRID\s*[-:]?\s*(?:LINE\s*)?([A-Z]{1,3}\d{0,2}|\d{1,3}[A-Z]{0,2})\b",
                @"\b(?:ALONG|ON|AT)\s+GRID\s*[-:]?\s*([A-Z]{1,3}\d{0,2}|\d{1,3}[A-Z]{0,2})\b",
                @"\bGRID\s+([A-Z]{1,3}\s*(?:TO|[-/&])\s*[A-Z]{1,3}|\d{1,3}\s*(?:TO|[-/&])\s*\d{1,3})\b"
            };
            foreach (string pattern in patterns)
            {
                foreach (Match m in Regex.Matches(text ?? "", pattern, Rx))
                {
                    string value = Regex.Replace(m.Groups[1].Value, @"\s+", "");
                    if (value.Length > 0 && !found.Contains(value, StringComparer.OrdinalIgnoreCase))
                        found.Add(value);
                }
            }
            return found.Take(60).ToList();
        }

        private static List<string> ExtractLevels(string text)
        {
            var found = new List<string>();
            var patterns = new[]
            {
                // Keep level tag and numeric value together.
                @"\b(?:TOS|TOB|BOB|BOP|BOBP|TOC|FFL|SSL|FGL|EL(?:EV(?:ATION)?)?\.?)\s*[:=.]?\s*[-+]?\d{1,4}(?:\.\d{1,3})?\s*(?:mm|m)?",
                @"(?<![A-Z0-9])[-+]\d{2,4}\.\d{2,3}\b"
            };
            foreach (string pattern in patterns)
            {
                foreach (Match m in Regex.Matches(text ?? "", pattern, Rx))
                {
                    string value = NormalizeToken(m.Value);
                    if (value.Length > 0 && !found.Contains(value, StringComparer.OrdinalIgnoreCase))
                        found.Add(value);
                }
            }
            return found.Take(80).ToList();
        }

        private static List<string> ExtractDimensions(string text)
        {
            var found = new List<string>();
            // Restrict to explicit dimension units, dimension symbols, and common drawing dimension contexts.
            var patterns = new[]
            {
                @"(?<![A-Z0-9])\d{2,5}(?:\.\d{1,2})?\s*(?:mm|MM)\b",
                @"(?<![A-Z0-9])\d{1,3}(?:\.\d{1,2})?\s*[mM]\b",
                @"(?<![A-Z0-9])\d{2,5}\s*[xX×]\s*\d{2,5}(?:\s*[xX×]\s*\d{1,4})?(?![A-Z0-9])"
            };
            foreach (string pattern in patterns)
            {
                foreach (Match m in Regex.Matches(text ?? "", pattern, Rx))
                {
                    string value = NormalizeToken(m.Value);
                    if (value.Length > 0 && !found.Contains(value, StringComparer.OrdinalIgnoreCase))
                        found.Add(value);
                }
            }
            return found.Take(100).ToList();
        }

        private static string NormalizeToken(string value)
        {
            return Regex.Replace((value ?? "").Trim(), @"\s+", " ")
                .Replace('×', 'x');
        }

        private static string JoinCandidates(List<string> values)
        {
            return values == null || values.Count == 0 ? "" : String.Join("; ", values);
        }

        private static string Classify(string text)
        {
            if (String.IsNullOrWhiteSpace(text)) return "Unclassified / scanned";
            string u = text.ToUpperInvariant();
            var labels = new List<string>();

            if (HasAny(u, "FRAMING PLAN", "ROOF PLAN", "FLOOR PLAN", "FOUNDATION PLAN", "GENERAL ARRANGEMENT PLAN"))
                labels.Add("Framing / GA Plan");
            else if (HasAny(u, "PLAN", "GRID PLAN"))
                labels.Add("Plan");

            if (HasAny(u, "ELEVATION", "FRONT VIEW", "SIDE VIEW", "NORTH ELEV", "SOUTH ELEV", "EAST ELEV", "WEST ELEV"))
                labels.Add("Elevation");

            if (HasAny(u, "SECTION", "CROSS SECTION", "LONGITUDINAL SECTION"))
                labels.Add("Section");

            if (HasAny(u, "BASE PLATE", "CONNECTION DETAIL", "TYPICAL DETAIL", "GUSSET", "STIFFENER", "WELD DETAIL", "ANCHOR BOLT"))
                labels.Add("Connection / Fabrication Detail");

            if (HasAny(u, "BILL OF MATERIAL", "MATERIAL LIST", "STEEL TAKE OFF", "MEMBER SCHEDULE", "SECTION SCHEDULE"))
                labels.Add("Material Schedule");

            if (labels.Count == 0) return "Unclassified - review";
            return String.Join(" + ", labels.Distinct());
        }

        private static bool HasAny(string value, params string[] terms)
        {
            return terms.Any(t => value.Contains(t));
        }

        public static void WriteReports(string outputFolder, IEnumerable<PageRecord> sourceRows)
        {
            var rows = sourceRows.ToList();
            Directory.CreateDirectory(outputFolder);

            WriteCsv(Path.Combine(outputFolder, "PDF2TEKLA_Summary.csv"), rows,
                new[] { "PDF", "Page", "Classification", "Text Status", "Confidence", "Review Flag" },
                r => new[] { r.File, r.Page.ToString(), r.Classification, r.TextStatus, r.Confidence, r.ReviewFlag });

            WriteCsv(Path.Combine(outputFolder, "PDF2TEKLA_Grids.csv"), rows,
                new[] { "PDF", "Page", "Grid Candidates" }, r => new[] { r.File, r.Page.ToString(), r.Grids });

            WriteCsv(Path.Combine(outputFolder, "PDF2TEKLA_Levels.csv"), rows,
                new[] { "PDF", "Page", "Level Candidates" }, r => new[] { r.File, r.Page.ToString(), r.Levels });

            WriteCsv(Path.Combine(outputFolder, "PDF2TEKLA_Dimensions.csv"), rows,
                new[] { "PDF", "Page", "Dimension Candidates" }, r => new[] { r.File, r.Page.ToString(), r.Dimensions });

            WriteCsv(Path.Combine(outputFolder, "PDF2TEKLA_Profiles.csv"), rows,
                new[] { "PDF", "Page", "Profile Candidates" }, r => new[] { r.File, r.Page.ToString(), r.Profiles });

            var text = new StringBuilder();
            foreach (var r in rows)
            {
                text.AppendLine("PDF: " + r.File + " | Page: " + r.Page);
                text.AppendLine("Classification: " + r.Classification);
                text.AppendLine("Extracted text:");
                text.AppendLine(r.ExtractedText ?? "");
                text.AppendLine(new string('-', 70));
            }
            File.WriteAllText(Path.Combine(outputFolder, "PDF2TEKLA_Extracted_Text.txt"), text.ToString(), new UTF8Encoding(true));

            // Keep the V1.5 report filename for compatibility, but make it a compact summary.
            WriteCsv(Path.Combine(outputFolder, "PDF2TEKLA_Extraction_Report.csv"), rows,
                new[] { "PDF", "Page", "Classification", "Text Status", "Grid Candidates", "Level Candidates", "Dimension Candidates", "Profile Candidates", "Confidence", "Review Flag" },
                r => new[] { r.File, r.Page.ToString(), r.Classification, r.TextStatus, r.Grids, r.Levels, r.Dimensions, r.Profiles, r.Confidence, r.ReviewFlag });
        }

        public static void WriteCsv(string path, IEnumerable<PageRecord> rows)
        {
            WriteReports(Path.GetDirectoryName(path), rows);
        }

        private static void WriteCsv(string path, IEnumerable<PageRecord> rows, string[] headers,
            Func<PageRecord, string[]> selector)
        {
            var sb = new StringBuilder();
            sb.AppendLine(String.Join(",", headers.Select(Csv)));
            foreach (var row in rows)
                sb.AppendLine(String.Join(",", selector(row).Select(Csv)));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        private static string Csv(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
        }
    }
}
