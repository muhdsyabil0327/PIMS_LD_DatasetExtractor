using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PIMS_V5_ImageCuration
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }

    internal sealed class ImageRecord
    {
        public string ImagePath { get; set; } = "";
        public string FileName { get; set; } = "";
        public string BatchDate { get; set; } = "Unknown";
        public string ModuleID { get; set; } = "Unknown";
        public string InspectionTime { get; set; } = "Unknown";
        public string Channel { get; set; } = "Unknown";
        public string FilenameResult { get; set; } = "Unknown";
        public string LDType { get; set; } = "";
        public string ImageQuality { get; set; } = "";
        public string VerifiedResult { get; set; } = "Pending";
        public string ResultReviewStatus { get; set; } = "Pending";
        public bool BrokenWire { get; set; }
        public bool ChippingCrack { get; set; }
        public bool Contamination { get; set; }
        public string ReviewStatus { get; set; } = "Pending";
        public string LastReviewed { get; set; } = "";
        public string ExportStatus { get; set; } = "NotExported";
        public string Notes { get; set; } = "";
    }

    internal sealed class MainForm : Form
    {
        private const string PimsRoot = @"C:\PIMS";
        private const string ClassificationFolder = @"C:\PIMS\Classification";
        private const string ClassificationCsv = @"C:\PIMS\Classification\LD_Image_Classification.csv";

        private readonly Dictionary<string, ImageRecord> allRecords =
            new Dictionary<string, ImageRecord>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ImageRecord> currentRecords = new List<ImageRecord>();

        private DataGridView imageGrid;
        private ZoomPanImageControl previewBox;
        private Label zoomLabel;
        private Label folderLabel;
        private Label countLabel;
        private Label selectedLabel;
        private Label statusLabel;
        private Label filenameResultLabel;
        private ComboBox filterCombo;
        private ComboBox ldTypeCombo;
        private ComboBox qualityCombo;
        private ComboBox verifiedResultCombo;
        private CheckBox brokenWireCheck;
        private CheckBox chippingCrackCheck;
        private CheckBox contaminationCheck;
        private TextBox notesBox;
        private Button saveButton;
        private Button saveNextButton;
        private Button previousButton;
        private Button nextButton;
        private Button loadDatasetButton;
        private Button upgradeSchemaButton;
        private Button editSelectedButton;
        private Button cancelEditButton;
        private bool classificationCsvLoaded = true;
        private bool needsSchemaUpgrade;
        private bool isEditingCurrentRecord;

        private Image previewImage;
        private string currentRoot = "";
        private int currentIndex = -1;
        private bool updatingControls;
        private bool isRefreshingGrid;
        private bool isSelectingRecord;

        public MainForm()
        {
            Text = "PIMS V5.3.2 - Save Next Navigation Fix";
            Width = 1450;
            Height = 900;
            MinimumSize = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9F);
            BuildInterface();
            classificationCsvLoaded = LoadClassificationCsv();
            UpdateSchemaUpgradeButtonState();

            if (!classificationCsvLoaded)
            {
                // Fail safe: do not load a dataset or allow saving when the existing
                // master CSV could not be read. This prevents overwriting old records.
                loadDatasetButton.Enabled = false;
                upgradeSchemaButton.Enabled = false;
                saveButton.Enabled = false;
                saveNextButton.Enabled = false;
                editSelectedButton.Enabled = false;
                cancelEditButton.Enabled = false;
                SetStatus("CSV unavailable. Close Excel and restart V5.");
            }

            Shown += (_, __) =>
            {
                if (classificationCsvLoaded)
                    TryLoadDefaultDataset();
            };
            FormClosed += (_, __) =>
            {
                previewBox?.SetImage(null);
                if (previewImage != null)
                {
                    previewImage.Dispose();
                    previewImage = null;
                }
            };
        }

        private void BuildInterface()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(10)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(root);

            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(0, 6, 0, 0)
            };
            loadDatasetButton = MakeButton("Load Raw Dataset Folder", 180);
            loadDatasetButton.Click += (_, __) => ChooseDatasetFolder();
            toolbar.Controls.Add(loadDatasetButton);

            upgradeSchemaButton = MakeButton("Upgrade CSV Schema / Time", 190);
            upgradeSchemaButton.Enabled = false;
            upgradeSchemaButton.Click += (_, __) => UpgradeClassificationCsv();
            toolbar.Controls.Add(upgradeSchemaButton);

            var folderTitle = new Label
            {
                Text = "Dataset:", AutoSize = true,
                Margin = new Padding(14, 10, 4, 0), Font = new Font(Font, FontStyle.Bold)
            };
            toolbar.Controls.Add(folderTitle);
            folderLabel = new Label
            {
                Text = "Not loaded", AutoSize = true,
                Margin = new Padding(0, 10, 12, 0), ForeColor = Color.DimGray
            };
            toolbar.Controls.Add(folderLabel);

            var filterTitle = new Label { Text = "Show:", AutoSize = true, Margin = new Padding(8, 10, 4, 0) };
            toolbar.Controls.Add(filterTitle);
            filterCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 5, 0, 0) };
            filterCombo.Items.AddRange(new object[] { "All images", "Pending", "Completed", "NeedsReview" });
            filterCombo.SelectedIndex = 0;
            filterCombo.SelectedIndexChanged += (_, __) => RefreshGrid();
            toolbar.Controls.Add(filterCombo);
            root.Controls.Add(toolbar, 0, 0);

            var summary = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(2, 7, 0, 0)
            };
            countLabel = MakeSummaryLabel("Images: 0");
            selectedLabel = MakeSummaryLabel("Selected: -");
            statusLabel = MakeSummaryLabel("Ready");
            summary.Controls.Add(countLabel);
            summary.Controls.Add(selectedLabel);
            summary.Controls.Add(statusLabel);
            root.Controls.Add(summary, 0, 1);

            var split = new SplitContainer
            {
                Size = new Size(1300, 760),
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterDistance = 540,
                FixedPanel = FixedPanel.Panel1,
                IsSplitterFixed = false
            };
            root.Controls.Add(split, 0, 2);

            imageGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoGenerateColumns = false,
                RowHeadersVisible = false,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None
            };
            // Keep the displayed row order deterministic. Save & Next follows
            // this original dataset order, so disable interactive column sorting.
            imageGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "FileName", HeaderText = "Image", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 180, SortMode = DataGridViewColumnSortMode.NotSortable });
            imageGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Date", HeaderText = "Date", Width = 88, SortMode = DataGridViewColumnSortMode.NotSortable });
            imageGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Result", HeaderText = "Filename Result", Width = 92, SortMode = DataGridViewColumnSortMode.NotSortable });
            imageGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ResultCheck", HeaderText = "Result Check", Width = 105, SortMode = DataGridViewColumnSortMode.NotSortable });
            imageGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Review", HeaderText = "Review Status", Width = 100, SortMode = DataGridViewColumnSortMode.NotSortable });
            imageGrid.SelectionChanged += (_, __) => SelectGridRow();
            split.Panel1.Controls.Add(imageGrid);

            var right = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(8, 0, 0, 0)
            };
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            split.Panel2.Controls.Add(right);

            var previewPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(30, 30, 30)
            };

            var previewLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.FromArgb(38, 38, 38)
            };
            previewLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            previewLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            previewBox = new ZoomPanImageControl
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(30, 30, 30)
            };
            previewBox.ZoomChanged += (_, __) => UpdateZoomLabel();

            var zoomToolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.FromArgb(45, 45, 45),
                Padding = new Padding(6, 4, 4, 2)
            };

            var zoomOutButton = MakeButton("−", 42);
            zoomOutButton.Click += (_, __) => previewBox.ZoomOut();

            var zoomInButton = MakeButton("+", 42);
            zoomInButton.Click += (_, __) => previewBox.ZoomIn();

            var actualSizeButton = MakeButton("100%", 62);
            actualSizeButton.Click += (_, __) => previewBox.SetActualSize();

            var fitButton = MakeButton("Fit", 52);
            fitButton.Click += (_, __) => previewBox.FitToWindow();

            zoomLabel = new Label
            {
                Text = "Fit",
                AutoSize = true,
                ForeColor = Color.White,
                Margin = new Padding(12, 8, 8, 0),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };

            var zoomHelpLabel = new Label
            {
                Text = "Wheel: Zoom   |   Drag: Pan",
                AutoSize = true,
                ForeColor = Color.Gainsboro,
                Margin = new Padding(14, 9, 4, 0)
            };

            zoomToolbar.Controls.Add(zoomOutButton);
            zoomToolbar.Controls.Add(zoomInButton);
            zoomToolbar.Controls.Add(actualSizeButton);
            zoomToolbar.Controls.Add(fitButton);
            zoomToolbar.Controls.Add(zoomLabel);
            zoomToolbar.Controls.Add(zoomHelpLabel);

            previewLayout.Controls.Add(zoomToolbar, 0, 0);
            previewLayout.Controls.Add(previewBox, 0, 1);
            previewPanel.Controls.Add(previewLayout);
            right.Controls.Add(previewPanel, 0, 0);

            var classifyPanel = BuildClassificationPanel();
            right.Controls.Add(classifyPanel, 0, 1);

        }

        private Control BuildClassificationPanel()
        {
            var outer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(0, 8, 0, 0)
            };
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

            var fields = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 5,
                Padding = new Padding(2)
            };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
            fields.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            fields.Controls.Add(MakeFieldLabel("LD Type"), 0, 0);
            ldTypeCombo = MakeCombo(new[] { "", "LD_Type_A", "LD_Type_B", "NonTarget", "Unknown" });
            ldTypeCombo.SelectedIndexChanged += (_, __) => UpdateResultControls();
            fields.Controls.Add(ldTypeCombo, 1, 0);

            fields.Controls.Add(MakeFieldLabel("Image Quality"), 2, 0);
            qualityCombo = MakeCombo(new[] { "", "Usable", "Blurry", "OtherIssue", "NeedsReview" });
            fields.Controls.Add(qualityCombo, 3, 0);

            fields.Controls.Add(MakeFieldLabel("Filename Result"), 0, 1);
            filenameResultLabel = new Label { Text = "-", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray };
            fields.Controls.Add(filenameResultLabel, 1, 1);

            fields.Controls.Add(MakeFieldLabel("Verified Result"), 2, 1);
            verifiedResultCombo = MakeCombo(new[] { "Pending", "PASS", "FAIL", "Unknown", "N/A" });
            verifiedResultCombo.SelectedIndex = 0;
            verifiedResultCombo.SelectedIndexChanged += (_, __) => UpdateDefectControls();
            fields.Controls.Add(verifiedResultCombo, 3, 1);

            fields.Controls.Add(MakeFieldLabel("Defects (FAIL)"), 0, 2);
            var defectPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true };
            brokenWireCheck = new CheckBox { Text = "Broken Wire", AutoSize = true, Margin = new Padding(3, 8, 10, 0) };
            chippingCrackCheck = new CheckBox { Text = "Chipping Crack", AutoSize = true, Margin = new Padding(3, 8, 10, 0) };
            contaminationCheck = new CheckBox { Text = "Contamination", AutoSize = true, Margin = new Padding(3, 8, 10, 0) };
            defectPanel.Controls.Add(brokenWireCheck);
            defectPanel.Controls.Add(chippingCrackCheck);
            defectPanel.Controls.Add(contaminationCheck);
            fields.Controls.Add(defectPanel, 1, 2);
            fields.SetColumnSpan(defectPanel, 3);

            fields.Controls.Add(MakeFieldLabel("Review Notes"), 0, 3);
            notesBox = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical };
            fields.Controls.Add(notesBox, 1, 3);
            fields.SetColumnSpan(notesBox, 3);

            var help = new Label
            {
                Text = "Completed records are locked. Click Edit Selected to change an existing classification, then Save / Update. Cancel / Reload discards unsaved edits.",
                Dock = DockStyle.Fill,
                ForeColor = Color.DimGray,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(2, 5, 2, 0)
            };
            fields.Controls.Add(help, 0, 4);
            fields.SetColumnSpan(help, 4);
            outer.Controls.Add(fields, 0, 0);

            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoScroll = true,
                Padding = new Padding(0, 5, 0, 0)
            };
            previousButton = MakeButton("Previous", 88);
            previousButton.Click += (_, __) => MoveSelection(-1);
            nextButton = MakeButton("Next", 88);
            nextButton.Click += (_, __) => MoveSelection(1);
            editSelectedButton = MakeButton("Edit Selected", 112);
            editSelectedButton.Click += (_, __) => BeginEditSelectedRecord();
            cancelEditButton = MakeButton("Cancel / Reload", 126);
            cancelEditButton.Click += (_, __) => CancelCurrentEdit();
            saveButton = MakeButton("Save / Update", 125);
            saveButton.Click += (_, __) => SaveCurrent(false);
            saveNextButton = MakeButton("Save & Next", 108);
            saveNextButton.Click += (_, __) => SaveCurrent(true);
            actions.Controls.Add(previousButton);
            actions.Controls.Add(nextButton);
            actions.Controls.Add(editSelectedButton);
            actions.Controls.Add(cancelEditButton);
            actions.Controls.Add(saveButton);
            actions.Controls.Add(saveNextButton);
            outer.Controls.Add(actions, 0, 1);

            var csvStatus = new Label
            {
                Text = "Master CSV: " + ClassificationCsv,
                Dock = DockStyle.Fill,
                ForeColor = Color.DimGray,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            outer.Controls.Add(csvStatus, 0, 2);

            return outer;
        }

        private void TryLoadDefaultDataset()
        {
            if (!classificationCsvLoaded) return;

            string legacyFolder = Path.Combine(PimsRoot, "Dataset", "LD_Ridge");
            if (Directory.Exists(legacyFolder))
                LoadDatasetFolder(legacyFolder);
        }

        private void ChooseDatasetFolder()
        {
            if (!classificationCsvLoaded)
            {
                MessageBox.Show(this,
                    "The existing classification CSV was not loaded. Close Excel or any program using the CSV, then close and restart PIMS V5. Saving is disabled to protect existing records.",
                    "PIMS V5 - CSV Unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select a local raw LD dataset folder. The program only reads PNG images.";
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(currentRoot)) dialog.SelectedPath = currentRoot;
                else if (Directory.Exists(Path.Combine(PimsRoot, "Dataset"))) dialog.SelectedPath = Path.Combine(PimsRoot, "Dataset");

                if (dialog.ShowDialog(this) == DialogResult.OK)
                    LoadDatasetFolder(dialog.SelectedPath);
            }
        }

        private void LoadDatasetFolder(string folder)
        {
            if (!classificationCsvLoaded) return;

            try
            {
                SetStatus("Scanning folder...");
                Cursor = Cursors.WaitCursor;
                currentRoot = Path.GetFullPath(folder);

                string[] pngFiles = Directory.GetFiles(currentRoot, "*.*", SearchOption.AllDirectories)
                    .Where(p => string.Equals(Path.GetExtension(p), ".png", StringComparison.OrdinalIgnoreCase))
                    .Where(p => Path.GetFileName(p).IndexOf("_LD_Ridge_", StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                currentRecords.Clear();
                foreach (string path in pngFiles)
                {
                    string key = Path.GetFullPath(path);
                    if (allRecords.TryGetValue(key, out ImageRecord saved))
                    {
                        currentRecords.Add(saved);
                    }
                    else
                    {
                        ImageRecord record = CreateRecordFromFile(key);
                        currentRecords.Add(record);
                        allRecords[key] = record;
                    }
                }

                folderLabel.Text = currentRoot;
                currentIndex = currentRecords.Count > 0 ? 0 : -1;
                RefreshGrid();
                if (currentIndex >= 0)
                    SelectRecord(currentIndex);
                else
                    ClearPreviewAndEditor();

                SetStatus("Dataset loaded. " + currentRecords.Count + " LD_Ridge PNG images.");
                UpdateSummary();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Unable to scan dataset folder.\r\n\r\n" + ex.Message,
                    "PIMS V5 - Scan Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetStatus("Scan failed.");
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private static ImageRecord CreateRecordFromFile(string path)
        {
            string name = Path.GetFileName(path);
            string stem = Path.GetFileNameWithoutExtension(name);
            var record = new ImageRecord
            {
                ImagePath = path,
                FileName = name
            };

            Match match = Regex.Match(stem,
                @"^(?<module>.+?)_(?<date>\d{8})_(?<time>\d{6})_LD_Ridge_(?<channel>CH\d+)_(?<result>PASS|FAIL)(?:-(?<defect>.*?))?_Raw$",
                RegexOptions.IgnoreCase);

            if (match.Success)
            {
                record.ModuleID = match.Groups["module"].Value;
                record.BatchDate = FormatDate(match.Groups["date"].Value);
                record.InspectionTime = FormatInspectionTime(match.Groups["time"].Value);
                record.Channel = match.Groups["channel"].Value.ToUpperInvariant();
                record.FilenameResult = match.Groups["result"].Value.ToUpperInvariant();
            }
            else
            {
                Match dateMatch = Regex.Match(stem, @"_(?<date>\d{8})_(?<time>\d{6})_LD_Ridge_(?<channel>CH\d+)_(?<result>PASS|FAIL)", RegexOptions.IgnoreCase);
                if (dateMatch.Success)
                {
                    record.BatchDate = FormatDate(dateMatch.Groups["date"].Value);
                    record.InspectionTime = FormatInspectionTime(dateMatch.Groups["time"].Value);
                    record.Channel = dateMatch.Groups["channel"].Value.ToUpperInvariant();
                    record.FilenameResult = dateMatch.Groups["result"].Value.ToUpperInvariant();
                    record.ModuleID = stem.Substring(0, dateMatch.Index).TrimEnd('_');
                }
            }

            return record;
        }

        private static string FormatDate(string raw)
        {
            if (DateTime.TryParseExact(raw, "yyyyMMdd", null,
                System.Globalization.DateTimeStyles.None, out DateTime date))
                return date.ToString("yyyy-MM-dd");
            return "Unknown";
        }

        private static string FormatInspectionTime(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Unknown";

            string value = raw.Trim();
            if (value.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
                return "Unknown";

            if (DateTime.TryParseExact(value,
                new[] { "H:mm:ss", "HH:mm:ss", "H:mm", "HH:mm" },
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out DateTime alreadyFormatted))
                return alreadyFormatted.ToString("HH:mm:ss");

            // Legacy CSV values may have lost leading zeroes when viewed or
            // re-saved through spreadsheet software (for example, 955).
            if (value.All(char.IsDigit) && value.Length <= 6)
            {
                value = value.PadLeft(6, '0');
                if (DateTime.TryParseExact(value, "HHmmss",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None,
                    out DateTime parsed))
                    return parsed.ToString("HH:mm:ss");
            }

            return value;
        }

        private static string GetInspectionTimeFromFileName(string fileName)
        {
            string stem = Path.GetFileNameWithoutExtension(fileName ?? "");
            Match match = Regex.Match(stem, @"_\d{8}_(?<time>\d{6})_LD_Ridge_", RegexOptions.IgnoreCase);
            return match.Success ? FormatInspectionTime(match.Groups["time"].Value) : "";
        }

        private static string NormalizeBatchDate(string raw, string fileName)
        {
            // Prefer the date embedded in the production filename. This avoids
            // ambiguous locale-specific dates such as 12/2/2026.
            string stem = Path.GetFileNameWithoutExtension(fileName ?? "");
            Match match = Regex.Match(stem, @"_(?<date>\d{8})_");
            if (match.Success)
                return FormatDate(match.Groups["date"].Value);

            if (string.IsNullOrWhiteSpace(raw)) return "Unknown";
            string value = raw.Trim();
            if (DateTime.TryParseExact(value,
                new[] { "yyyy-MM-dd", "yyyyMMdd", "yyyy/MM/dd" },
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out DateTime parsed))
                return parsed.ToString("yyyy-MM-dd");

            // Preserve unrecognized/ambiguous legacy text rather than guessing
            // whether a value such as 12/2/2026 means 2 December or 12 February.
            return value;
        }

        private void RefreshGrid()
        {
            if (imageGrid == null) return;

            // Clearing/rebuilding the grid raises SelectionChanged events. Ignore
            // those transient events so they cannot reset currentIndex to the
            // first visible row while Save & Next is processing the current item.
            bool previousRefreshState = isRefreshingGrid;
            isRefreshingGrid = true;
            try
            {
                string filter = filterCombo?.SelectedItem?.ToString() ?? "All images";
                IEnumerable<ImageRecord> filtered = currentRecords;

                if (filter == "Pending") filtered = filtered.Where(r => r.ReviewStatus == "Pending");
                else if (filter == "Completed") filtered = filtered.Where(r => r.ReviewStatus == "Completed");
                else if (filter == "NeedsReview") filtered = filtered.Where(r => r.ReviewStatus == "NeedsReview");

                imageGrid.Rows.Clear();
                foreach (ImageRecord record in filtered)
                {
                    int row = imageGrid.Rows.Add(record.FileName, record.BatchDate,
                        record.FilenameResult, record.ResultReviewStatus, record.ReviewStatus);
                    imageGrid.Rows[row].Tag = record;
                    imageGrid.Rows[row].Height = 26;
                }
            }
            finally
            {
                isRefreshingGrid = previousRefreshState;
            }

            UpdateSummary();
        }

        private void SelectGridRow()
        {
            if (isRefreshingGrid || isSelectingRecord) return;

            if (imageGrid.CurrentRow?.Tag is ImageRecord record)
            {
                int index = currentRecords.IndexOf(record);
                if (index >= 0)
                {
                    currentIndex = index;
                    ShowRecord(record);
                }
            }
        }

        private void SelectRecord(int index)
        {
            if (index < 0 || index >= currentRecords.Count) return;

            currentIndex = index;
            ImageRecord record = currentRecords[index];
            int visibleRow = -1;
            foreach (DataGridViewRow row in imageGrid.Rows)
            {
                if (ReferenceEquals(row.Tag, record))
                {
                    visibleRow = row.Index;
                    break;
                }
            }

            // Programmatic selection should not be interpreted as a new user
            // selection during a Save & Next transition.
            bool previousSelectingState = isSelectingRecord;
            isSelectingRecord = true;
            try
            {
                if (visibleRow >= 0)
                {
                    imageGrid.ClearSelection();
                    imageGrid.Rows[visibleRow].Selected = true;
                    imageGrid.CurrentCell = imageGrid.Rows[visibleRow].Cells[0];
                }
            }
            finally
            {
                isSelectingRecord = previousSelectingState;
            }

            ShowRecord(record);
        }

        private void ShowRecord(ImageRecord record)
        {
            // Completed records open read-only. Pending and NeedsReview records
            // remain editable so the reviewer can finish or resolve them.
            isEditingCurrentRecord = !string.Equals(record.ReviewStatus, "Completed", StringComparison.OrdinalIgnoreCase);
            updatingControls = true;
            try
            {
                ldTypeCombo.SelectedItem = record.LDType;
                qualityCombo.SelectedItem = record.ImageQuality;
                verifiedResultCombo.SelectedItem = record.VerifiedResult;
                if (verifiedResultCombo.SelectedIndex < 0) verifiedResultCombo.SelectedItem = "Pending";
                brokenWireCheck.Checked = record.BrokenWire;
                chippingCrackCheck.Checked = record.ChippingCrack;
                contaminationCheck.Checked = record.Contamination;
                notesBox.Text = record.Notes;
                filenameResultLabel.Text = record.FilenameResult;
                selectedLabel.Text = "Selected: " + (currentIndex + 1) + " / " + currentRecords.Count;
                UpdateResultControls();
                ApplyEditorControlState();
                LoadPreview(record.ImagePath);
            }
            finally
            {
                updatingControls = false;
                ApplyEditorControlState();
            }
        }

        private void LoadPreview(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var source = Image.FromStream(stream))
                {
                    var newBitmap = new Bitmap(source);
                    Image old = previewImage;
                    previewImage = newBitmap;
                    previewBox.SetImage(previewImage);
                    old?.Dispose();
                    UpdateZoomLabel();
                }
            }
            catch (Exception ex)
            {
                Image old = previewImage;
                previewImage = null;
                previewBox.SetImage(null);
                old?.Dispose();
                UpdateZoomLabel();
                SetStatus("Preview error: " + ex.Message);
            }
        }

        private void ClearPreviewAndEditor()
        {
            Image old = previewImage;
            previewImage = null;
            previewBox.SetImage(null);
            old?.Dispose();
            UpdateZoomLabel();
            ldTypeCombo.SelectedIndex = 0;
            qualityCombo.SelectedIndex = 0;
            verifiedResultCombo.SelectedItem = "Pending";
            brokenWireCheck.Checked = false;
            chippingCrackCheck.Checked = false;
            contaminationCheck.Checked = false;
            notesBox.Clear();
            filenameResultLabel.Text = "-";
            selectedLabel.Text = "Selected: -";
            isEditingCurrentRecord = false;
            ApplyEditorControlState();
        }

        private void BeginEditSelectedRecord()
        {
            if (currentIndex < 0 || currentIndex >= currentRecords.Count)
                return;

            isEditingCurrentRecord = true;
            ApplyEditorControlState();
            SetStatus("Editing existing record: " + currentRecords[currentIndex].FileName);
        }

        private void CancelCurrentEdit()
        {
            if (currentIndex < 0 || currentIndex >= currentRecords.Count)
                return;

            // Reload controls from the last saved in-memory record.
            ShowRecord(currentRecords[currentIndex]);
            SetStatus("Unsaved changes discarded. Loaded the last saved values.");
        }

        private void ApplyEditorControlState()
        {
            bool hasSelection = currentIndex >= 0 && currentIndex < currentRecords.Count;
            bool canEdit = classificationCsvLoaded && hasSelection && isEditingCurrentRecord;
            bool nonTarget = ldTypeCombo?.SelectedItem?.ToString() == "NonTarget";
            bool isFail = verifiedResultCombo?.SelectedItem?.ToString() == "FAIL";

            if (ldTypeCombo != null) ldTypeCombo.Enabled = canEdit;
            if (qualityCombo != null) qualityCombo.Enabled = canEdit;
            if (verifiedResultCombo != null) verifiedResultCombo.Enabled = canEdit && !nonTarget;
            if (brokenWireCheck != null) brokenWireCheck.Enabled = canEdit && isFail;
            if (chippingCrackCheck != null) chippingCrackCheck.Enabled = canEdit && isFail;
            if (contaminationCheck != null) contaminationCheck.Enabled = canEdit && isFail;
            if (notesBox != null) notesBox.ReadOnly = !canEdit;

            if (editSelectedButton != null)
                editSelectedButton.Enabled = hasSelection && !isEditingCurrentRecord && classificationCsvLoaded;
            if (cancelEditButton != null)
                cancelEditButton.Enabled = hasSelection && isEditingCurrentRecord && classificationCsvLoaded;
            if (saveButton != null) saveButton.Enabled = canEdit;
            if (saveNextButton != null) saveNextButton.Enabled = canEdit;
        }

        private void SaveCurrent(bool moveNext)
        {
            if (!classificationCsvLoaded)
            {
                MessageBox.Show(this,
                    "Saving is blocked because the existing classification CSV could not be loaded. Close Excel or any program using the CSV, then restart PIMS V5.",
                    "PIMS V5 - Save Blocked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (currentIndex < 0 || currentIndex >= currentRecords.Count)
            {
                MessageBox.Show(this, "Load a dataset folder and select an image first.",
                    "PIMS V5", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!isEditingCurrentRecord)
            {
                MessageBox.Show(this,
                    "This record is currently in read-only mode. Click Edit Selected before changing a completed classification.",
                    "PIMS V5.3.2 - Edit Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Capture the selected image by its stable identity BEFORE writing or
            // rebuilding the grid. Grid refresh events must not change the origin
            // from which Save & Next searches for the next reviewable image.
            string savedImagePath = Path.GetFullPath(currentRecords[currentIndex].ImagePath);
            ImageRecord record = currentRecords[currentIndex];
            ImageRecord previousRecord = CloneRecord(record);

            record.LDType = ldTypeCombo.SelectedItem?.ToString() ?? "";
            record.ImageQuality = qualityCombo.SelectedItem?.ToString() ?? "";
            record.VerifiedResult = verifiedResultCombo.SelectedItem?.ToString() ?? "Pending";
            record.BrokenWire = brokenWireCheck.Checked;
            record.ChippingCrack = chippingCrackCheck.Checked;
            record.Contamination = contaminationCheck.Checked;
            record.Notes = notesBox.Text.Trim();

            bool isNonTarget = record.LDType == "NonTarget";
            if (isNonTarget)
            {
                record.VerifiedResult = "N/A";
                record.BrokenWire = false;
                record.ChippingCrack = false;
                record.Contamination = false;
            }
            else if (record.VerifiedResult == "PASS")
            {
                record.BrokenWire = false;
                record.ChippingCrack = false;
                record.Contamination = false;
            }

            record.ResultReviewStatus = DetermineResultReviewStatus(record);
            record.ReviewStatus = DetermineReviewStatus(record);
            record.LastReviewed = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            if (string.IsNullOrWhiteSpace(record.ExportStatus))
                record.ExportStatus = "NotExported";

            allRecords[savedImagePath] = record;

            try
            {
                Directory.CreateDirectory(ClassificationFolder);
                WriteClassificationCsv();
            }
            catch (Exception ex)
            {
                // Restore the last saved in-memory state if the disk save fails.
                allRecords[savedImagePath] = previousRecord;
                int originalIndex = FindRecordIndexByPath(savedImagePath);
                if (originalIndex >= 0)
                {
                    currentRecords[originalIndex] = previousRecord;
                    currentIndex = originalIndex;
                }
                RefreshGrid();
                if (originalIndex >= 0) SelectRecord(originalIndex);

                MessageBox.Show(this,
                    "Unable to save classification CSV. Your previous saved record has been restored in the dashboard.\r\n\r\n" + ex.Message,
                    "PIMS V5 - Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // Resolve the saved record again by ImagePath. This avoids using a
            // possibly stale currentIndex after RefreshGrid/SelectionChanged.
            int savedIndex = FindRecordIndexByPath(savedImagePath);
            RefreshGrid();
            if (savedIndex >= 0)
                SelectRecord(savedIndex);

            string savedStatus = "Saved: " + record.FileName +
                " | Result: " + record.ResultReviewStatus +
                " | Review: " + record.ReviewStatus;

            if (!moveNext)
            {
                SetStatus(savedStatus);
                return;
            }

            int nextIndex = FindNextReviewableIndexAfter(savedIndex);
            if (nextIndex < 0)
            {
                if (savedIndex >= 0)
                    SelectRecord(savedIndex);

                SetStatus(savedStatus +
                    " | No more Pending/NeedsReview images after this position. List did not wrap to the beginning.");
                return;
            }

            ImageRecord nextRecord = currentRecords[nextIndex];
            bool nextRecordVisible = imageGrid.Rows
                .Cast<DataGridViewRow>()
                .Any(row => ReferenceEquals(row.Tag, nextRecord));

            // If the current filter hides the next actionable record (for
            // example, NeedsReview while the filter is Pending), switch to All
            // images so the selected row and image preview remain in sync.
            if (!nextRecordVisible && filterCombo.SelectedItem?.ToString() != "All images")
            {
                filterCombo.SelectedItem = "All images";
                RefreshGrid();
            }

            SelectRecord(nextIndex);
            SetStatus(savedStatus + " | Next reviewable image: " + nextRecord.FileName);
        }

        private int FindRecordIndexByPath(string imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath)) return -1;
            string normalizedPath;
            try { normalizedPath = Path.GetFullPath(imagePath); }
            catch { normalizedPath = imagePath; }

            for (int i = 0; i < currentRecords.Count; i++)
            {
                string candidate;
                try { candidate = Path.GetFullPath(currentRecords[i].ImagePath); }
                catch { candidate = currentRecords[i].ImagePath; }

                if (string.Equals(candidate, normalizedPath, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        private int FindNextReviewableIndexAfter(int savedIndex)
        {
            if (savedIndex < 0 || savedIndex >= currentRecords.Count)
                return -1;

            // Search only FORWARD from the image just saved. Completed records
            // are skipped; Pending and NeedsReview records are actionable.
            // Deliberately do not wrap to index 0 when the end is reached.
            for (int i = savedIndex + 1; i < currentRecords.Count; i++)
            {
                string status = currentRecords[i].ReviewStatus;
                if (string.Equals(status, "Pending", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(status, "NeedsReview", StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        private static ImageRecord CloneRecord(ImageRecord source)
        {
            return new ImageRecord
            {
                ImagePath = source.ImagePath,
                FileName = source.FileName,
                BatchDate = source.BatchDate,
                ModuleID = source.ModuleID,
                InspectionTime = source.InspectionTime,
                Channel = source.Channel,
                FilenameResult = source.FilenameResult,
                LDType = source.LDType,
                ImageQuality = source.ImageQuality,
                VerifiedResult = source.VerifiedResult,
                ResultReviewStatus = source.ResultReviewStatus,
                BrokenWire = source.BrokenWire,
                ChippingCrack = source.ChippingCrack,
                Contamination = source.Contamination,
                ReviewStatus = source.ReviewStatus,
                LastReviewed = source.LastReviewed,
                ExportStatus = source.ExportStatus,
                Notes = source.Notes
            };
        }

        private static string DetermineResultReviewStatus(ImageRecord record)
        {
            if (record.LDType == "NonTarget" || record.VerifiedResult == "N/A")
                return "NotApplicable";

            if (record.VerifiedResult == "Pending" || string.IsNullOrWhiteSpace(record.VerifiedResult))
                return "Pending";

            if (record.VerifiedResult == "Unknown")
                return "NeedsReview";

            if (record.VerifiedResult != "PASS" && record.VerifiedResult != "FAIL")
                return "NeedsReview";

            if (record.FilenameResult != "PASS" && record.FilenameResult != "FAIL")
                return "ManuallySet";

            return string.Equals(record.FilenameResult, record.VerifiedResult,
                StringComparison.OrdinalIgnoreCase) ? "Confirmed" : "Corrected";
        }

        private static string DetermineReviewStatus(ImageRecord record)
        {
            bool isNonTarget = record.LDType == "NonTarget";

            // Missing selections mean the review has not been completed yet.
            if (string.IsNullOrWhiteSpace(record.LDType) ||
                string.IsNullOrWhiteSpace(record.ImageQuality) ||
                (!isNonTarget && (record.VerifiedResult == "Pending" || string.IsNullOrWhiteSpace(record.VerifiedResult))))
                return "Pending";

            // Explicitly uncertain values or an unresolved defect selection
            // require a follow-up review rather than being marked complete.
            if (record.LDType == "Unknown" ||
                record.ImageQuality == "NeedsReview" ||
                record.VerifiedResult == "Unknown")
                return "NeedsReview";

            if (!isNonTarget && record.VerifiedResult == "FAIL" &&
                !record.BrokenWire && !record.ChippingCrack && !record.Contamination)
                return "NeedsReview";

            if (!isNonTarget && record.VerifiedResult != "PASS" && record.VerifiedResult != "FAIL")
                return "NeedsReview";

            return "Completed";
        }

        private void MoveSelection(int offset)
        {
            if (currentRecords.Count == 0) return;
            int target = Math.Max(0, Math.Min(currentRecords.Count - 1, currentIndex + offset));
            SelectRecord(target);
        }

        private void UpdateResultControls()
        {
            if (verifiedResultCombo == null || ldTypeCombo == null) return;
            bool nonTarget = ldTypeCombo.SelectedItem?.ToString() == "NonTarget";

            if (nonTarget)
                verifiedResultCombo.SelectedItem = "N/A";
            else if (verifiedResultCombo.SelectedItem?.ToString() == "N/A")
                verifiedResultCombo.SelectedItem = "Pending";

            UpdateDefectControls();
            ApplyEditorControlState();
        }

        private void UpdateDefectControls()
        {
            if (verifiedResultCombo == null) return;
            bool fail = verifiedResultCombo.SelectedItem?.ToString() == "FAIL";
            if (!fail && !updatingControls)
            {
                brokenWireCheck.Checked = false;
                chippingCrackCheck.Checked = false;
                contaminationCheck.Checked = false;
            }
            ApplyEditorControlState();
        }

        private void UpdateSummary()
        {
            int total = currentRecords.Count;
            int completed = currentRecords.Count(r => r.ReviewStatus == "Completed");
            int pending = currentRecords.Count(r => r.ReviewStatus == "Pending");
            int needsReview = currentRecords.Count(r => r.ReviewStatus == "NeedsReview");
            if (countLabel != null)
                countLabel.Text = "Images: " + total + " | Completed: " + completed + " | Pending: " + pending + " | NeedsReview: " + needsReview;
        }

        private void UpdateSchemaUpgradeButtonState()
        {
            if (upgradeSchemaButton == null) return;
            upgradeSchemaButton.Enabled = classificationCsvLoaded && needsSchemaUpgrade;
            upgradeSchemaButton.Text = needsSchemaUpgrade ? "Upgrade CSV Schema / Time" : "CSV Schema Up To Date";
        }

        private void UpgradeClassificationCsv()
        {
            if (!classificationCsvLoaded)
            {
                MessageBox.Show(this, "CSV loading is blocked. Close the application using the master CSV and restart PIMS.",
                    "PIMS V5.3.2 - Upgrade Blocked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!needsSchemaUpgrade)
            {
                MessageBox.Show(this, "The master CSV already has the current schema and normalized date/time values.",
                    "PIMS V5.3.2", MessageBoxButtons.OK, MessageBoxIcon.Information);
                UpdateSchemaUpgradeButtonState();
                return;
            }

            DialogResult confirm = MessageBox.Show(this,
                "PIMS will create a backup of the current master CSV, then rewrite the master CSV with ResultReviewStatus and normalized BatchDate / InspectionTime values. Existing classification selections will be preserved. Continue?",
                "Upgrade Master CSV", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            try
            {
                WriteClassificationCsv();
                if (!CsvHasColumn(ClassificationCsv, "ResultReviewStatus"))
                    throw new InvalidDataException("The upgraded CSV header could not be verified.");

                needsSchemaUpgrade = false;
                UpdateSchemaUpgradeButtonState();
                RefreshGrid();
                if (currentIndex >= 0 && currentIndex < currentRecords.Count)
                    SelectRecord(currentIndex);

                SetStatus("Master CSV upgraded. ResultReviewStatus and normalized date/time values are now saved.");
                MessageBox.Show(this,
                    "Master CSV upgrade completed.\r\n\r\nThe master file now includes ResultReviewStatus and normalized date/time values. A pre-upgrade backup is kept in C:\\PIMS\\Classification.",
                    "PIMS V5.3.2 - Upgrade Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                UpdateSchemaUpgradeButtonState();
                MessageBox.Show(this,
                    "CSV upgrade failed. The original master CSV has not been intentionally overwritten. Close Excel or any other program using the file, then retry.\r\n\r\nDetails: " + ex.Message,
                    "PIMS V5.3.2 - Upgrade Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetStatus("CSV upgrade failed; current master file must be checked before continuing.");
            }
        }

        private static bool CsvHasColumn(string path, string columnName)
        {
            if (!File.Exists(path)) return false;
            using (var reader = new StreamReader(path, Encoding.UTF8, true))
            {
                string headerLine = reader.ReadLine();
                if (headerLine == null) return false;
                string[] headers = ParseCsvLine(headerLine);
                return headers.Any(h => string.Equals(h.Trim(), columnName, StringComparison.OrdinalIgnoreCase));
            }
        }

        private bool LoadClassificationCsv()
        {
            try
            {
                if (!File.Exists(ClassificationCsv))
                {
                    needsSchemaUpgrade = false;
                    return true;
                }

                List<string[]> rows = ReadCsv(ClassificationCsv);
                if (rows.Count == 0)
                {
                    needsSchemaUpgrade = true;
                    return true;
                }

                string[] header = rows[0];
                var index = header.Select((value, i) => new { value = value.Trim(), i })
                    .Where(x => !string.IsNullOrWhiteSpace(x.value))
                    .GroupBy(x => x.value, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().i, StringComparer.OrdinalIgnoreCase);

                needsSchemaUpgrade = !index.ContainsKey("ResultReviewStatus");

                for (int rowIndex = 1; rowIndex < rows.Count; rowIndex++)
                {
                    string[] row = rows[rowIndex];
                    string Get(string name)
                    {
                        return index.TryGetValue(name, out int i) && i < row.Length ? row[i] : "";
                    }

                    string path = Get("ImagePath");
                    if (string.IsNullOrWhiteSpace(path)) continue;

                    string csvFileName = string.IsNullOrWhiteSpace(Get("FileName")) ? Path.GetFileName(path) : Get("FileName");
                    string normalizedTime = GetInspectionTimeFromFileName(csvFileName);
                    if (string.IsNullOrWhiteSpace(normalizedTime))
                        normalizedTime = FormatInspectionTime(Get("InspectionTime"));

                    string normalizedDate = NormalizeBatchDate(Get("BatchDate"), csvFileName);
                    if (!string.Equals(normalizedTime, Get("InspectionTime"), StringComparison.Ordinal) ||
                        !string.Equals(normalizedDate, Get("BatchDate"), StringComparison.Ordinal))
                        needsSchemaUpgrade = true;

                    var record = new ImageRecord
                    {
                        ImagePath = path,
                        FileName = csvFileName,
                        BatchDate = normalizedDate,
                        ModuleID = Get("ModuleID"),
                        InspectionTime = normalizedTime,
                        Channel = Get("Channel"),
                        FilenameResult = string.IsNullOrWhiteSpace(Get("FilenameResult")) ? "Unknown" : Get("FilenameResult").ToUpperInvariant(),
                        LDType = Get("LDType"),
                        ImageQuality = Get("ImageQuality"),
                        VerifiedResult = string.IsNullOrWhiteSpace(Get("VerifiedResult")) ? "Pending" : Get("VerifiedResult"),
                        BrokenWire = string.Equals(Get("BrokenWire"), "Yes", StringComparison.OrdinalIgnoreCase),
                        ChippingCrack = string.Equals(Get("ChippingCrack"), "Yes", StringComparison.OrdinalIgnoreCase),
                        Contamination = string.Equals(Get("Contamination"), "Yes", StringComparison.OrdinalIgnoreCase),
                        ReviewStatus = string.IsNullOrWhiteSpace(Get("ReviewStatus")) ? "Pending" : Get("ReviewStatus"),
                        LastReviewed = Get("LastReviewed"),
                        ExportStatus = string.IsNullOrWhiteSpace(Get("ExportStatus")) ? "NotExported" : Get("ExportStatus"),
                        Notes = Get("Notes")
                    };

                    // These two statuses are derived from the saved classification
                    // fields. Recalculate them on load so legacy CSV rows follow the
                    // same rules as records saved by V5.3.
                    if (record.LDType == "NonTarget")
                        record.VerifiedResult = "N/A";

                    record.ResultReviewStatus = DetermineResultReviewStatus(record);
                    record.ReviewStatus = DetermineReviewStatus(record);

                    string key = Path.GetFullPath(path);
                    allRecords[key] = record;
                }

                return true;
            }
            catch (Exception ex)
            {
                // Discard any partially loaded rows and block all dataset/save actions.
                // Never continue with an empty in-memory collection when a master CSV exists.
                allRecords.Clear();
                MessageBox.Show(this,
                    "The existing classification CSV could not be loaded.\r\n\r\n" +
                    "Close Excel or any other program using this CSV, then close and restart PIMS V5.\r\n" +
                    "Dataset loading and saving will remain disabled to protect your existing classification records.\r\n\r\n" +
                    "Details: " + ex.Message,
                    "PIMS V5 - CSV Load Blocked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        private void WriteClassificationCsv()
        {
            Directory.CreateDirectory(ClassificationFolder);
            string tempPath = ClassificationCsv + ".tmp";

            var lines = new List<string>
            {
                "ImagePath,FileName,BatchDate,ModuleID,InspectionTime,Channel,FilenameResult,LDType,ImageQuality,VerifiedResult,ResultReviewStatus,BrokenWire,ChippingCrack,Contamination,ReviewStatus,LastReviewed,ExportStatus,Notes"
            };

            foreach (ImageRecord r in allRecords.Values.OrderBy(x => x.BatchDate).ThenBy(x => x.FileName, StringComparer.OrdinalIgnoreCase))
            {
                string[] values =
                {
                    r.ImagePath, r.FileName, NormalizeBatchDate(r.BatchDate, r.FileName), r.ModuleID, FormatInspectionTime(r.InspectionTime),
                    r.Channel, r.FilenameResult, r.LDType, r.ImageQuality, r.VerifiedResult, r.ResultReviewStatus,
                    r.BrokenWire ? "Yes" : "No",
                    r.ChippingCrack ? "Yes" : "No",
                    r.Contamination ? "Yes" : "No",
                    r.ReviewStatus, r.LastReviewed, r.ExportStatus, r.Notes
                };
                lines.Add(string.Join(",", values.Select(CsvEscape)));
            }

            try
            {
                // Build the complete replacement first. The existing master CSV
                // remains untouched if writing the temporary file fails.
                File.WriteAllLines(tempPath, lines, new UTF8Encoding(true));

                if (needsSchemaUpgrade && File.Exists(ClassificationCsv))
                {
                    bool backupAlreadyExists = Directory.GetFiles(
                        ClassificationFolder,
                        "LD_Image_Classification_PreV531_Backup_*.csv").Length > 0;

                    if (!backupAlreadyExists)
                    {
                        string backupName = "LD_Image_Classification_PreV531_Backup_" +
                            DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".csv";
                        string backupPath = Path.Combine(ClassificationFolder, backupName);
                        File.Copy(ClassificationCsv, backupPath, false);
                    }
                }

                if (File.Exists(ClassificationCsv))
                    File.Replace(tempPath, ClassificationCsv, null);
                else
                    File.Move(tempPath, ClassificationCsv);

                if (!CsvHasColumn(ClassificationCsv, "ResultReviewStatus"))
                    throw new InvalidDataException("ResultReviewStatus column was not found after writing the master CSV.");

                needsSchemaUpgrade = false;
                UpdateSchemaUpgradeButtonState();
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); }
                    catch { /* Leave the temporary file for manual inspection if locked. */ }
                }
            }
        }

        private static string CsvEscape(string value)
        {
            value = value ?? "";
            value = value.Replace("\r", " ").Replace("\n", " ");
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static List<string[]> ReadCsv(string path)
        {
            var result = new List<string[]>();
            using (var reader = new StreamReader(path, Encoding.UTF8, true))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                    result.Add(ParseCsvLine(line));
            }
            return result;
        }

        private static string[] ParseCsvLine(string line)
        {
            var fields = new List<string>();
            var current = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == ',' && !inQuotes)
                {
                    fields.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
            fields.Add(current.ToString());
            return fields.ToArray();
        }

        private void UpdateZoomLabel()
        {
            if (zoomLabel == null || previewBox == null) return;
            zoomLabel.Text = previewBox.HasImage
                ? previewBox.ZoomPercent.ToString("0") + "%"
                : "Fit";
        }

        private void SetStatus(string message)
        {
            if (statusLabel != null) statusLabel.Text = message;
        }

        private static Button MakeButton(string text, int width)
        {
            return new Button
            {
                Text = text,
                Width = width,
                Height = 32,
                Margin = new Padding(4, 2, 4, 2),
                FlatStyle = FlatStyle.System
            };
        }

        private static Label MakeSummaryLabel(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(4, 0, 24, 0), ForeColor = Color.DimGray };
        }

        private static Label MakeFieldLabel(string text)
        {
            return new Label { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 9F, FontStyle.Bold) };
        }

        private static ComboBox MakeCombo(string[] values)
        {
            var combo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(3, 5, 8, 5) };
            combo.Items.AddRange(values.Cast<object>().ToArray());
            combo.SelectedIndex = 0;
            return combo;
        }
    }

    /// <summary>
    /// Image viewer with fit-to-window, 100% actual size, button zoom,
    /// mouse-wheel zoom anchored at the cursor, and click-and-drag panning.
    /// The control only changes how the image is displayed; it never edits the source file.
    /// </summary>
    internal sealed class ZoomPanImageControl : Control
    {
        private const float MinimumScale = 0.05f;
        private const float MaximumScale = 8.0f;
        private const float ZoomStep = 1.25f;

        private Image currentImage;
        private float scale = 1.0f;
        private float panX;
        private float panY;
        private bool fitMode = true;
        private bool dragging;
        private Point lastMousePosition;

        public event EventHandler ZoomChanged;

        public bool HasImage => currentImage != null;
        public float ZoomPercent => scale * 100.0f;

        public ZoomPanImageControl()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);

            TabStop = true;
            BackColor = Color.FromArgb(30, 30, 30);
            Cursor = Cursors.Default;
        }

        public void SetImage(Image image)
        {
            currentImage = image;
            panX = 0;
            panY = 0;
            fitMode = true;
            RecalculateFitScale();
            Invalidate();
            RaiseZoomChanged();
        }

        public void ZoomIn()
        {
            if (currentImage == null) return;
            ZoomAt(new Point(ClientSize.Width / 2, ClientSize.Height / 2), scale * ZoomStep);
        }

        public void ZoomOut()
        {
            if (currentImage == null) return;
            ZoomAt(new Point(ClientSize.Width / 2, ClientSize.Height / 2), scale / ZoomStep);
        }

        public void SetActualSize()
        {
            if (currentImage == null) return;
            fitMode = false;
            scale = 1.0f;
            panX = 0;
            panY = 0;
            ClampPan();
            Invalidate();
            RaiseZoomChanged();
        }

        public void FitToWindow()
        {
            fitMode = true;
            panX = 0;
            panY = 0;
            RecalculateFitScale();
            Invalidate();
            RaiseZoomChanged();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (fitMode)
                RecalculateFitScale();
            else
                ClampPan();
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Focus();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (currentImage == null || e.Delta == 0) return;

            int notches = Math.Max(1, Math.Abs(e.Delta) / 120);
            float factor = (float)Math.Pow(1.15, notches);
            float targetScale = e.Delta > 0 ? scale * factor : scale / factor;
            ZoomAt(e.Location, targetScale);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();

            if (e.Button == MouseButtons.Left && currentImage != null)
            {
                dragging = true;
                lastMousePosition = e.Location;
                Capture = true;
                Cursor = Cursors.SizeAll;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging) return;

            int deltaX = e.X - lastMousePosition.X;
            int deltaY = e.Y - lastMousePosition.Y;
            lastMousePosition = e.Location;

            panX += deltaX;
            panY += deltaY;
            ClampPan();
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left)
            {
                dragging = false;
                Capture = false;
                Cursor = Cursors.Default;
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture)
            {
                dragging = false;
                Cursor = Cursors.Default;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.Clear(BackColor);

            if (currentImage == null)
            {
                const string message = "Select an image to preview";
                using (var font = new Font("Segoe UI", 10F))
                using (var brush = new SolidBrush(Color.Gainsboro))
                {
                    SizeF size = e.Graphics.MeasureString(message, font);
                    e.Graphics.DrawString(
                        message,
                        font,
                        brush,
                        (ClientSize.Width - size.Width) / 2F,
                        (ClientSize.Height - size.Height) / 2F);
                }
                return;
            }

            float drawnWidth = currentImage.Width * scale;
            float drawnHeight = currentImage.Height * scale;
            float x = (ClientSize.Width - drawnWidth) / 2F + panX;
            float y = (ClientSize.Height - drawnHeight) / 2F + panY;
            var destination = new RectangleF(x, y, drawnWidth, drawnHeight);

            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            e.Graphics.DrawImage(currentImage, destination);
        }

        private void ZoomAt(Point anchor, float requestedScale)
        {
            if (currentImage == null) return;

            float newScale = Math.Max(MinimumScale, Math.Min(MaximumScale, requestedScale));
            if (Math.Abs(newScale - scale) < 0.0001f) return;

            float oldOriginX = (ClientSize.Width - currentImage.Width * scale) / 2F + panX;
            float oldOriginY = (ClientSize.Height - currentImage.Height * scale) / 2F + panY;

            // Keep the image point under the cursor fixed while changing zoom.
            float imagePointX = (anchor.X - oldOriginX) / scale;
            float imagePointY = (anchor.Y - oldOriginY) / scale;

            scale = newScale;
            fitMode = false;

            float newOriginX = anchor.X - imagePointX * scale;
            float newOriginY = anchor.Y - imagePointY * scale;
            panX = newOriginX - (ClientSize.Width - currentImage.Width * scale) / 2F;
            panY = newOriginY - (ClientSize.Height - currentImage.Height * scale) / 2F;

            ClampPan();
            Invalidate();
            RaiseZoomChanged();
        }

        private void RecalculateFitScale()
        {
            if (currentImage == null || ClientSize.Width <= 0 || ClientSize.Height <= 0)
                return;

            float widthScale = (float)ClientSize.Width / currentImage.Width;
            float heightScale = (float)ClientSize.Height / currentImage.Height;
            scale = Math.Max(MinimumScale, Math.Min(MaximumScale, Math.Min(widthScale, heightScale)));
            panX = 0;
            panY = 0;
        }

        private void ClampPan()
        {
            if (currentImage == null || ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                panX = 0;
                panY = 0;
                return;
            }

            float drawnWidth = currentImage.Width * scale;
            float drawnHeight = currentImage.Height * scale;

            if (drawnWidth <= ClientSize.Width)
                panX = 0;
            else
            {
                float horizontalLimit = (drawnWidth - ClientSize.Width) / 2F;
                panX = Math.Max(-horizontalLimit, Math.Min(horizontalLimit, panX));
            }

            if (drawnHeight <= ClientSize.Height)
                panY = 0;
            else
            {
                float verticalLimit = (drawnHeight - ClientSize.Height) / 2F;
                panY = Math.Max(-verticalLimit, Math.Min(verticalLimit, panY));
            }
        }

        private void RaiseZoomChanged()
        {
            ZoomChanged?.Invoke(this, EventArgs.Empty);
        }
    }

}
