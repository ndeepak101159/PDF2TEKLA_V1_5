using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;

namespace PDF2TEKLA
{
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<PdfRow> _pdfs = new ObservableCollection<PdfRow>();
        private string _outputFolder = "";

        public MainWindow()
        {
            InitializeComponent();
            PdfGrid.ItemsSource = _pdfs;
            _outputFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PDF2TEKLA_Output");
            OutputPathBox.Text = _outputFolder;
            WriteOcrSettings();
            Title = "PDF2TEKLA V1.6";
        }

        private void AddFiles_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "PDF files (*.pdf)|*.pdf", Multiselect = true, Title = "Select structural PDF drawings" };
            if (dlg.ShowDialog() != true) return;
            foreach (var f in dlg.FileNames)
                if (!_pdfs.Any(x => String.Equals(x.FilePath, f, StringComparison.OrdinalIgnoreCase)))
                    _pdfs.Add(new PdfRow { FilePath = f, Status = "Ready" });
            StatusText.Text = _pdfs.Count + " PDF file(s) selected.";
        }

        private void ChooseOutput_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Select analysis output folder" };
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                _outputFolder = dlg.SelectedPath;
                OutputPathBox.Text = _outputFolder;
            }
        }

        private void Remove_Click(object sender, RoutedEventArgs e)
        {
            var selected = PdfGrid.SelectedItems.Cast<PdfRow>().ToList();
            foreach (var row in selected) _pdfs.Remove(row);
            StatusText.Text = selected.Count + " file(s) removed.";
        }

        private void Analyze_Click(object sender, RoutedEventArgs e)
        {
            if (_pdfs.Count == 0) { MessageBox.Show("Please add one or more PDF files."); return; }
            try
            {
                Directory.CreateDirectory(_outputFolder);
                var all = new System.Collections.Generic.List<PageRecord>();
                foreach (var item in _pdfs)
                {
                    try
                    {
                        var rows = PdfAnalyzer.Analyze(item.FilePath);
                        all.AddRange(rows);
                        item.PageCount = rows.Count;
                        item.TextPages = rows.Count(x => x.TextStatus == "Embedded text found");
                        item.ImagePages = rows.Count - item.TextPages;
                        item.Status = "Analyzed";
                    }
                    catch (Exception ex) { item.Status = "Error: " + ex.Message; }
                }

                PdfAnalyzer.WriteReports(_outputFolder, all);
                File.WriteAllText(Path.Combine(_outputFolder, "PDF2TEKLA_Extraction_Report.txt"), BuildSummary(all), Encoding.UTF8);
                PdfGrid.Items.Refresh();
                StatusText.Text = "Analysis complete. " + all.Count + " page(s) reported.";
                MessageBox.Show(
                    "Analysis completed.\n\nOutput folder: " + _outputFolder +
                    "\n\nSeparate CSV files were created for grids, levels, dimensions and profiles." +
                    "\n\nScanned pages are only flagged as OCR candidates. No member geometry or Tekla model has been created.",
                    "PDF2TEKLA V1.6");
            }
            catch (Exception ex) { MessageBox.Show(ex.ToString(), "Analysis error"); }
        }

        private string BuildSummary(System.Collections.Generic.List<PageRecord> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine("PDF2TEKLA V1.6 - Extraction Summary");
            sb.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            sb.AppendLine("Pages analyzed: " + rows.Count);
            sb.AppendLine("Pages with embedded text: " + rows.Count(x => x.TextStatus == "Embedded text found"));
            sb.AppendLine("OCR candidates: " + rows.Count(x => x.TextStatus != "Embedded text found"));
            sb.AppendLine();
            foreach (var group in rows.GroupBy(x => x.File))
            {
                sb.AppendLine(group.Key);
                foreach (var r in group)
                    sb.AppendLine(" Page " + r.Page + ": " + r.Classification + " | " + r.TextStatus +
                        " | Profiles: " + (String.IsNullOrWhiteSpace(r.Profiles) ? "None detected" : r.Profiles));
                sb.AppendLine();
            }
            sb.AppendLine("IMPORTANT: All extracted values are candidates only. Text matching does not establish drawing geometry, member coordinates, connectivity, orientation, or connection design. Verify every result against the original drawing. No Tekla model is created.");
            return sb.ToString();
        }

        private void OpenOutput_Click(object sender, RoutedEventArgs e)
        {
            Directory.CreateDirectory(_outputFolder);
            Process.Start(new ProcessStartInfo("explorer.exe", _outputFolder) { UseShellExecute = true });
        }

        private void WriteOcrSettings()
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PDF2TEKLA");
            Directory.CreateDirectory(p);
            string f = Path.Combine(p, "ocr-tools.txt");
            if (!File.Exists(f))
                File.WriteAllText(f,
                    "OCR tool configuration (optional)\r\nPoppler pdftoppm.exe path=\r\nTesseract tesseract.exe path=\r\nLanguage=eng\r\n\r\nV1.6 still detects likely scanned pages but does not execute OCR. Third-party tools must be installed/configured separately; OCR integration is a later stage.");
        }
    }
}
