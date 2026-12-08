using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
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
        public string MachineType { get; set; } = "Unknown";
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
        private const string DatasetRoot = @"C:\PIMS\Dataset\LD_Ridge";
        private const string ClassificationFolder = @"C:\PIMS\Classification";
        private const string ClassificationBackupFolder = @"C:\PIMS\Classification\Backups";
        private const string ClassificationCsv = @"C:\PIMS\Classification\LD_Image_Classification.csv";
        private const string CuratedDatasetRoot = @"C:\PIMS\CuratedDataset";
        private const string TeachingExportLogFolder = @"C:\PIMS\Logs\Export";
        private const string ImportLogFolder = @"C:\PIMS\Logs\Import";
        private const string MigrationLogFolder = @"C:\PIMS\Logs\Migration";
        private const string BatchHistoryFolder = @"C:\PIMS\BatchHistory";
        private const string BatchHistoryCsv = @"C:\PIMS\BatchHistory\LD_Batch_Import_History.csv";
        private const string LegacyBatchHistoryCsv = @"C:\PIMS\Reports\LD_Batch_Import_History.csv";
        private const string ReportsRoot = @"C:\PIMS\Reports";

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
        private ComboBox batchCombo;
        private bool isUpdatingBatchCombo;
        private string lastStableBatchKey = "";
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
        private Button importBatchButton;
        private Button batchHistoryButton;
        private Button datasetOverviewButton;
        private Button folderOrganizationButton;
        private Button teachingExportWorkspaceButton;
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
            Text = "PIMS V5.6.0 - Dataset Overview & Teaching Dataset Management";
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
                importBatchButton.Enabled = false;
                teachingExportWorkspaceButton.Enabled = false;
                datasetOverviewButton.Enabled = false;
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

            importBatchButton = MakeButton("Import New Batch", 135);
            importBatchButton.Click += (_, __) => ImportNewBatch();
            toolbar.Controls.Add(importBatchButton);

            batchHistoryButton = MakeButton("Batch History", 110);
            batchHistoryButton.Click += (_, __) => OpenBatchHistory();
            toolbar.Controls.Add(batchHistoryButton);

            datasetOverviewButton = MakeButton("Dataset Overview", 140);
            datasetOverviewButton.Click += (_, __) => OpenDatasetOverview();
            toolbar.Controls.Add(datasetOverviewButton);

            folderOrganizationButton = MakeButton("Folder Organization", 145);
            folderOrganizationButton.Click += (_, __) => OpenFolderOrganization();
            toolbar.Controls.Add(folderOrganizationButton);

            // Unified workspace: preview, filters, exclusions report and export actions
            // are available from one place. Preview is shown automatically before any copy.
            teachingExportWorkspaceButton = MakeButton("Teaching Dataset - Filter & Export", 225);
            teachingExportWorkspaceButton.Click += (_, __) => OpenTeachingExportWorkspace();
            toolbar.Controls.Add(teachingExportWorkspaceButton);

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

            // Review-status filtering is available in the Teaching Dataset - Filter & Export
            // workspace. Keep this internal selector at All images for existing navigation logic.
            filterCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 5, 0, 0) };
            filterCombo.Items.AddRange(new object[] { "All images", "Pending", "Completed", "NeedsReview" });
            filterCombo.SelectedIndex = 0;
            filterCombo.SelectedIndexChanged += (_, __) => RefreshGrid();

            var batchTitle = new Label
            {
                Text = "Batch:", AutoSize = true,
                Margin = new Padding(12, 10, 4, 0), Font = new Font(Font, FontStyle.Bold)
            };
            toolbar.Controls.Add(batchTitle);
            batchCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 360,
                Margin = new Padding(0, 5, 0, 0),
                Enabled = false
            };
            batchCombo.SelectedIndexChanged += (_, __) => HandleBatchSelectionChanged();
            toolbar.Controls.Add(batchCombo);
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
            imageGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Machine", HeaderText = "Machine Type", Width = 112, SortMode = DataGridViewColumnSortMode.NotSortable });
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

            string legacyFolder = DatasetRoot;
            if (Directory.Exists(legacyFolder))
                LoadDatasetFolder(legacyFolder);
        }

        private sealed class TeachingExportJob
        {
            public ImageRecord Record { get; set; }
            public string TargetLabel { get; set; } = "";
            public string DestinationPath { get; set; } = "";
        }

        private sealed class TeachingExportPreviewRow
        {
            public ImageRecord Record { get; set; }
            public List<string> ExclusionReasons { get; set; } = new List<string>();
            public bool IsEligible => ExclusionReasons.Count == 0;
            public string BatchKey { get; set; } = "";
            public string BatchLabel { get; set; } = "";
            public string BatchDate { get; set; } = "";
            public string MachineType { get; set; } = "";
            public string BatchFolder { get; set; } = "";
            public string DefectLabels { get; set; } = "";
            public int PlannedCopyOperations { get; set; }
        }

        private sealed class TeachingExportPlan
        {
            public string ScopeLabel { get; set; } = "";
            public int RecordsInScope { get; set; }
            public List<ImageRecord> EligibleRecords { get; } = new List<ImageRecord>();
            public List<TeachingExportPreviewRow> Rows { get; } = new List<TeachingExportPreviewRow>();
            public List<TeachingExportJob> Jobs { get; } = new List<TeachingExportJob>();
            public Dictionary<string, int> ExcludedReasons { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, int> TargetCounts { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            public int ExcludedRecordCount => Rows.Count(row => !row.IsEligible);
        }

        private void OpenTeachingExportWorkspace()
        {
            if (!classificationCsvLoaded)
            {
                MessageBox.Show(this,
                    "The master classification CSV is unavailable. Close Excel or any program using it, then restart PIMS before exporting.",
                    "PIMS V5.5.6 - Export Blocked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (currentRecords.Count == 0)
            {
                MessageBox.Show(this, "Load the local LD_Ridge dataset before creating a teaching export.",
                    "PIMS V5.5.6 - No Dataset", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (HasUnsavedEditorChanges())
            {
                MessageBox.Show(this,
                    "The current image has unsaved changes. Click Save / Update or Cancel / Reload before creating an export preview.",
                    "PIMS V5.5.6 - Unsaved Changes", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            TeachingExportPlan plan = BuildTeachingExportPlan();
            using (var dialog = new TeachingExportPreviewDialog(plan))
            {
                DialogResult result = dialog.ShowDialog(this);

                if (result == DialogResult.OK)
                {
                    List<ImageRecord> selectedRecords = dialog.SelectedEligibleRecords;
                    if (selectedRecords.Count == 0)
                    {
                        MessageBox.Show(this, "There are no eligible images matching the current filters.",
                            "PIMS V5.5.6 - Nothing to Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    string filterDescription = dialog.CurrentFilterDescription;
                    TeachingExportPlan filteredPlan = BuildTeachingExportPlanForRecords(
                        selectedRecords,
                        plan.ScopeLabel + " | Filtered: " + filterDescription);
                    ConfirmAndExecuteTeachingExport(filteredPlan, "Eligible images matching the current filters: " + filterDescription);
                }
            }
        }

        private void ConfirmAndExecuteTeachingExport(TeachingExportPlan plan, string selectionDescription)
        {
            if (plan.Jobs.Count == 0)
            {
                MessageBox.Show(this, "No eligible copy operations are available for this selection.",
                    "PIMS V5.5.6 - Nothing to Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string message =
                "Scope: " + plan.ScopeLabel + "\r\n" +
                selectionDescription + "\r\n\r\n" +
                "Eligible source images: " + plan.EligibleRecords.Count + "\r\n" +
                "Planned copy operations: " + plan.Jobs.Count + "\r\n\r\n" +
                "Continue copying these images to the curated teaching dataset?\r\n\r\n" +
                "Raw images will not be moved, deleted, or overwritten.";

            DialogResult confirm = MessageBox.Show(this, message,
                "PIMS V5.5.6 - Confirm Teaching Export", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm == DialogResult.Yes)
                ExecuteTeachingExport(plan);
            else
                SetStatus("Teaching export cancelled. No files were copied.");
        }

        private TeachingExportPlan BuildTeachingExportPlan()
        {
            List<ImageRecord> scopedRecords = GetBatchScopedRecords();
            string scopeLabel = IsAllBatchesSelected() ? "All loaded batches" : GetSelectedBatchLabel();
            return BuildTeachingExportPlanForRecords(scopedRecords, scopeLabel);
        }

        private TeachingExportPlan BuildTeachingExportPlanForRecords(IEnumerable<ImageRecord> sourceRecords, string scopeLabel)
        {
            List<ImageRecord> scopedRecords = (sourceRecords ?? Enumerable.Empty<ImageRecord>())
                .Where(record => record != null)
                .ToList();

            var plan = new TeachingExportPlan
            {
                ScopeLabel = scopeLabel ?? "Selected records",
                RecordsInScope = scopedRecords.Count
            };

            foreach (ImageRecord record in scopedRecords)
            {
                List<string> exclusionReasons = GetTeachingExportExclusionReasons(record);
                BatchIdentity identity = GetBatchIdentity(record);
                var row = new TeachingExportPreviewRow
                {
                    Record = record,
                    ExclusionReasons = exclusionReasons,
                    BatchKey = identity.Key,
                    BatchLabel = identity.DisplayLabel,
                    BatchDate = NormalizeBatchDate(record.BatchDate, record.FileName),
                    MachineType = identity.MachineType,
                    BatchFolder = identity.BatchFolder,
                    DefectLabels = GetDefectLabels(record)
                };
                plan.Rows.Add(row);

                if (exclusionReasons.Count > 0)
                {
                    foreach (string reason in exclusionReasons)
                    {
                        if (!plan.ExcludedReasons.ContainsKey(reason))
                            plan.ExcludedReasons[reason] = 0;
                        plan.ExcludedReasons[reason]++;
                    }
                    continue;
                }

                plan.EligibleRecords.Add(record);
                int jobsBefore = plan.Jobs.Count;
                if (record.VerifiedResult == "PASS")
                {
                    AddTeachingExportJob(plan, record, "PASS", "LD_Type_A / PASS", "LD_Type_B / PASS");
                }
                else
                {
                    if (record.BrokenWire)
                        AddTeachingExportJob(plan, record, "BrokenWire", "LD_Type_A / FAIL / BrokenWire", "LD_Type_B / FAIL / BrokenWire");
                    if (record.ChippingCrack)
                        AddTeachingExportJob(plan, record, "ChippingCrack", "LD_Type_A / FAIL / ChippingCrack", "LD_Type_B / FAIL / ChippingCrack");
                    if (record.Contamination)
                        AddTeachingExportJob(plan, record, "Contamination", "LD_Type_A / FAIL / Contamination", "LD_Type_B / FAIL / Contamination");
                }
                row.PlannedCopyOperations = plan.Jobs.Count - jobsBefore;
            }

            return plan;
        }

        private static List<string> GetTeachingExportExclusionReasons(ImageRecord record)
        {
            var reasons = new List<string>();
            if (record == null)
            {
                reasons.Add("InvalidRecord");
                return reasons;
            }

            if (string.IsNullOrWhiteSpace(record.ImagePath) || !File.Exists(record.ImagePath))
                reasons.Add("SourceFileMissing");
            if (record.LDType != "LD_Type_A" && record.LDType != "LD_Type_B")
                reasons.Add("NotTargetLDType");
            if (record.ImageQuality != "Usable")
                reasons.Add("ImageQualityNotUsable");
            if (record.ReviewStatus != "Completed")
                reasons.Add("ReviewNotCompleted");
            if (record.VerifiedResult != "PASS" && record.VerifiedResult != "FAIL")
                reasons.Add("VerifiedResultNotPASSorFAIL");
            if (record.ResultReviewStatus != "Confirmed" &&
                record.ResultReviewStatus != "Corrected" &&
                record.ResultReviewStatus != "ManuallySet")
                reasons.Add("ResultNotVerified");
            if (record.VerifiedResult == "FAIL" &&
                !record.BrokenWire && !record.ChippingCrack && !record.Contamination)
                reasons.Add("FAILWithoutDefectLabel");
            if (!DateTime.TryParseExact(NormalizeBatchDate(record.BatchDate, record.FileName), "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out _))
                reasons.Add("BatchDateUnknown");

            return reasons.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static string GetDefectLabels(ImageRecord record)
        {
            if (record == null) return "";
            var labels = new List<string>();
            if (record.BrokenWire) labels.Add("BrokenWire");
            if (record.ChippingCrack) labels.Add("ChippingCrack");
            if (record.Contamination) labels.Add("Contamination");
            return string.Join("; ", labels);
        }

        private static void AddTeachingExportJob(TeachingExportPlan plan, ImageRecord record,
            string defectFolder, string typeALabel, string typeBLabel)
        {
            string targetLabel = record.LDType == "LD_Type_A" ? typeALabel : typeBLabel;
            BatchIdentity identity = GetBatchIdentity(record);
            string machineForPath = record.MachineType;
            if (string.IsNullOrWhiteSpace(machineForPath) || machineForPath.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
                machineForPath = identity.MachineType;
            string machineFolder = SanitizePathSegment(machineForPath);
            if (string.IsNullOrWhiteSpace(machineFolder) || machineFolder.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ||
                machineFolder.Equals("Unknown machine", StringComparison.OrdinalIgnoreCase))
                machineFolder = "UnknownMachine";

            if (!DateTime.TryParseExact(identity.DateLabel, "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out DateTime batchDate))
            {
                batchDate = DateTime.ParseExact(NormalizeBatchDate(record.BatchDate, record.FileName), "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture);
            }

            string batchFolder = SanitizePathSegment(identity.BatchFolder);
            if (string.IsNullOrWhiteSpace(batchFolder)) batchFolder = "LegacyRoot";
            string fileName = Path.GetFileName(record.FileName);
            if (string.IsNullOrWhiteSpace(fileName)) fileName = Path.GetFileName(record.ImagePath);

            string destinationDirectory;
            if (record.VerifiedResult == "PASS")
            {
                destinationDirectory = Path.Combine(CuratedDatasetRoot, record.LDType, "PASS",
                    machineFolder, batchDate.ToString("yyyy"), batchDate.ToString("MM"),
                    batchDate.ToString("dd"), batchFolder);
            }
            else
            {
                destinationDirectory = Path.Combine(CuratedDatasetRoot, record.LDType, "FAIL",
                    defectFolder, machineFolder, batchDate.ToString("yyyy"), batchDate.ToString("MM"),
                    batchDate.ToString("dd"), batchFolder);
            }

            string destinationPath = Path.GetFullPath(Path.Combine(destinationDirectory, fileName));
            plan.Jobs.Add(new TeachingExportJob
            {
                Record = record,
                TargetLabel = targetLabel,
                DestinationPath = destinationPath
            });

            if (!plan.TargetCounts.ContainsKey(targetLabel))
                plan.TargetCounts[targetLabel] = 0;
            plan.TargetCounts[targetLabel]++;
        }

        private sealed class TeachingExportPreviewDialog : Form
        {
            private sealed class FilterChoice
            {
                public string Label { get; }
                public string Value { get; }
                public FilterChoice(string label, string value) { Label = label; Value = value; }
                public override string ToString() => Label;
            }

            private readonly TeachingExportPlan plan;
            private readonly ComboBox viewCombo = new ComboBox();
            private readonly ComboBox reviewStatusCombo = new ComboBox();
            private readonly ComboBox verifiedResultCombo = new ComboBox();
            private readonly ComboBox filenameResultCombo = new ComboBox();
            private readonly ComboBox ldTypeCombo = new ComboBox();
            private readonly ComboBox imageQualityCombo = new ComboBox();
            private readonly ComboBox batchCombo = new ComboBox();
            private readonly CheckedListBox defectFilterList = new CheckedListBox();
            private readonly TextBox searchBox = new TextBox();
            private readonly DataGridView previewGrid = new DataGridView();
            private readonly Label summaryLabel = new Label();
            private readonly Label hintLabel = new Label();
            private readonly Label activeFilterLabel = new Label();
            private readonly Button exportFilteredButton = new Button();
            private readonly Button refreshPreviewButton = new Button();
            private readonly Button resetFiltersButton = new Button();
            private readonly List<TeachingExportPreviewRow> visibleRows = new List<TeachingExportPreviewRow>();
            private bool suppressFilterRefresh;
            private bool previewRefreshQueued;

            public List<ImageRecord> SelectedEligibleRecords { get; private set; } = new List<ImageRecord>();
            public string CurrentFilterDescription => BuildFilterDescription();

            public TeachingExportPreviewDialog(TeachingExportPlan exportPlan)
            {
                plan = exportPlan;
                Text = "PIMS V5.5.6 - Teaching Dataset Filter & Export";
                Width = 1540;
                Height = 930;
                MinimumSize = new Size(1180, 740);
                StartPosition = FormStartPosition.CenterParent;
                Font = new Font("Segoe UI", 9F);
                BuildDialogInterface();
                PopulateDynamicFilters();
                RefreshPreviewRows();
            }

            private void BuildDialogInterface()
            {
                var root = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 4,
                    Padding = new Padding(10)
                };
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 176));
                root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
                Controls.Add(root);

                var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
                header.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
                header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                var title = new Label
                {
                    Text = "Teaching Dataset - Filter & Export",
                    Dock = DockStyle.Fill,
                    Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                    TextAlign = ContentAlignment.MiddleLeft
                };
                summaryLabel.Dock = DockStyle.Fill;
                summaryLabel.TextAlign = ContentAlignment.MiddleLeft;
                summaryLabel.AutoEllipsis = true;
                summaryLabel.ForeColor = Color.DimGray;
                header.Controls.Add(title, 0, 0);
                header.Controls.Add(summaryLabel, 0, 1);
                root.Controls.Add(header, 0, 0);

                var filtersOuter = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
                filtersOuter.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                filtersOuter.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
                var filters = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = true,
                    AutoScroll = true,
                    Padding = new Padding(0, 2, 0, 0)
                };

                ConfigureCombo(viewCombo, new[] { "All images", "Eligible only", "Excluded only" });
                ConfigureCombo(reviewStatusCombo, new[] { "All", "Pending", "Completed", "NeedsReview" });
                ConfigureCombo(verifiedResultCombo, new[] { "All", "PASS", "FAIL", "Unknown / Pending" });
                ConfigureCombo(filenameResultCombo, new[] { "All", "PASS", "FAIL", "Unknown" });
                ConfigureCombo(ldTypeCombo, new[] { "All", "LD_Type_A", "LD_Type_B", "NonTarget", "Unknown", "Unassigned" });
                ConfigureCombo(imageQualityCombo, new[] { "All", "Usable", "Blurry", "OtherIssue", "NeedsReview", "Unassigned" });
                ConfigureCombo(batchCombo, Array.Empty<string>());

                AddFilterControl(filters, "View", viewCombo, 115);
                AddFilterControl(filters, "Review status", reviewStatusCombo, 125);
                AddFilterControl(filters, "Verified result", verifiedResultCombo, 120);
                AddFilterControl(filters, "Filename result (compare)", filenameResultCombo, 145);
                AddFilterControl(filters, "LD type", ldTypeCombo, 125);
                AddFilterControl(filters, "Image quality", imageQualityCombo, 125);
                AddFilterControl(filters, "Batch", batchCombo, 290);

                var defectHost = new FlowLayoutPanel
                {
                    FlowDirection = FlowDirection.TopDown,
                    Width = 220,
                    Height = 92,
                    Margin = new Padding(4, 1, 4, 2)
                };
                defectHost.Controls.Add(new Label { Text = "Defect (any selected)", AutoSize = true, ForeColor = Color.DimGray });
                defectFilterList.CheckOnClick = true;
                defectFilterList.BorderStyle = BorderStyle.FixedSingle;
                defectFilterList.IntegralHeight = false;
                defectFilterList.Width = 210;
                defectFilterList.Height = 66;
                defectFilterList.Items.AddRange(new object[] { "BrokenWire", "ChippingCrack", "Contamination" });
                defectHost.Controls.Add(defectFilterList);
                filters.Controls.Add(defectHost);

                var searchHost = new FlowLayoutPanel
                {
                    FlowDirection = FlowDirection.TopDown,
                    Width = 245,
                    Height = 64,
                    Margin = new Padding(5, 1, 8, 2)
                };
                searchHost.Controls.Add(new Label { Text = "Search filename / module / channel / path", AutoSize = true, ForeColor = Color.DimGray });
                searchBox.Width = 235;
                searchBox.Margin = new Padding(0, 2, 0, 0);
                searchHost.Controls.Add(searchBox);
                filters.Controls.Add(searchHost);

                filtersOuter.Controls.Add(filters, 0, 0);

                hintLabel.Dock = DockStyle.Fill;
                hintLabel.Text = "Filter changes update the preview automatically. Refresh Preview recalculates the current view without clearing filters. Reset Filters restores the preview filters to their defaults; the selected batch scope outside this window is unchanged.";
                hintLabel.ForeColor = Color.DimGray;
                hintLabel.TextAlign = ContentAlignment.MiddleLeft;
                hintLabel.AutoEllipsis = true;
                filtersOuter.Controls.Add(hintLabel, 0, 1);
                root.Controls.Add(filtersOuter, 0, 1);

                previewGrid.Dock = DockStyle.Fill;
                previewGrid.ReadOnly = true;
                previewGrid.AllowUserToAddRows = false;
                previewGrid.AllowUserToDeleteRows = false;
                previewGrid.AllowUserToResizeRows = false;
                previewGrid.MultiSelect = false;
                previewGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                previewGrid.RowHeadersVisible = false;
                previewGrid.AutoGenerateColumns = false;
                previewGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
                previewGrid.ScrollBars = ScrollBars.Both;
                previewGrid.BackgroundColor = SystemColors.Window;
                previewGrid.Columns.Add(CreateColumn("FileName", "File name", 220));
                previewGrid.Columns.Add(CreateColumn("BatchDate", "Batch date", 92));
                previewGrid.Columns.Add(CreateColumn("Machine", "Machine", 130));
                previewGrid.Columns.Add(CreateColumn("BatchFolder", "Batch folder", 155));
                previewGrid.Columns.Add(CreateColumn("ModuleID", "Module ID", 105));
                previewGrid.Columns.Add(CreateColumn("Channel", "Channel", 65));
                previewGrid.Columns.Add(CreateColumn("FilenameResult", "Filename", 75));
                previewGrid.Columns.Add(CreateColumn("VerifiedResult", "Verified", 75));
                previewGrid.Columns.Add(CreateColumn("LDType", "LD type", 105));
                previewGrid.Columns.Add(CreateColumn("Quality", "Quality", 95));
                previewGrid.Columns.Add(CreateColumn("ReviewStatus", "Review status", 105));
                previewGrid.Columns.Add(CreateColumn("Defects", "Defects", 170));
                previewGrid.Columns.Add(CreateColumn("Eligibility", "Eligibility", 78));
                previewGrid.Columns.Add(CreateColumn("CopyOps", "Copy ops", 65));
                previewGrid.Columns.Add(CreateColumn("ExportStatus", "Export status", 120));
                root.Controls.Add(previewGrid, 0, 2);

                var footer = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = false,
                    AutoScroll = true,
                    Padding = new Padding(0, 8, 0, 0)
                };

                activeFilterLabel.Width = 160;
                activeFilterLabel.Height = 34;
                activeFilterLabel.Margin = new Padding(5, 0, 8, 0);
                activeFilterLabel.TextAlign = ContentAlignment.MiddleLeft;
                activeFilterLabel.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                activeFilterLabel.ForeColor = Color.SteelBlue;
                activeFilterLabel.Text = "Active filters: 0";
                footer.Controls.Add(activeFilterLabel);

                resetFiltersButton.Text = "Reset Filters";
                resetFiltersButton.Width = 125;
                resetFiltersButton.Height = 34;
                resetFiltersButton.Click += (_, __) => ResetFilters();
                footer.Controls.Add(resetFiltersButton);

                refreshPreviewButton.Text = "Refresh Preview";
                refreshPreviewButton.Width = 145;
                refreshPreviewButton.Height = 34;
                refreshPreviewButton.Click += (_, __) => RefreshPreviewRows();
                footer.Controls.Add(refreshPreviewButton);

                exportFilteredButton.Text = "Export Eligible (0)";
                exportFilteredButton.Width = 205;
                exportFilteredButton.Height = 34;
                exportFilteredButton.Enabled = false;
                exportFilteredButton.Click += (_, __) => SelectFilteredExport();
                footer.Controls.Add(exportFilteredButton);

                var closeButton = new Button { Text = "Close", Width = 100, Height = 34, DialogResult = DialogResult.Cancel };
                footer.Controls.Add(closeButton);
                CancelButton = closeButton;
                root.Controls.Add(footer, 0, 3);

                viewCombo.SelectedIndexChanged += (_, __) => RequestPreviewRefresh();
                reviewStatusCombo.SelectedIndexChanged += (_, __) => RequestPreviewRefresh();
                verifiedResultCombo.SelectedIndexChanged += (_, __) => RequestPreviewRefresh();
                filenameResultCombo.SelectedIndexChanged += (_, __) => RequestPreviewRefresh();
                ldTypeCombo.SelectedIndexChanged += (_, __) => RequestPreviewRefresh();
                imageQualityCombo.SelectedIndexChanged += (_, __) => RequestPreviewRefresh();
                batchCombo.SelectedIndexChanged += (_, __) => RequestPreviewRefresh();
                defectFilterList.ItemCheck += (_, __) => RequestPreviewRefresh();
                searchBox.TextChanged += (_, __) => RequestPreviewRefresh();
            }

            private static void ConfigureCombo(ComboBox combo, IEnumerable<string> values)
            {
                combo.DropDownStyle = ComboBoxStyle.DropDownList;
                combo.Width = 125;
                combo.Height = 28;
                combo.Margin = new Padding(0, 2, 8, 0);
                foreach (string value in values ?? Enumerable.Empty<string>())
                    combo.Items.Add(value);
                if (combo.Items.Count > 0) combo.SelectedIndex = 0;
            }

            private static void AddFilterControl(FlowLayoutPanel parent, string label, ComboBox combo, int width)
            {
                var host = new FlowLayoutPanel
                {
                    FlowDirection = FlowDirection.TopDown,
                    Width = width + 4,
                    Height = 64,
                    Margin = new Padding(4, 1, 4, 2)
                };
                host.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Color.DimGray });
                combo.Width = width;
                host.Controls.Add(combo);
                parent.Controls.Add(host);
            }

            private static DataGridViewTextBoxColumn CreateColumn(string name, string header, int width)
            {
                return new DataGridViewTextBoxColumn
                {
                    Name = name,
                    HeaderText = header,
                    Width = width,
                    SortMode = DataGridViewColumnSortMode.Automatic,
                    ReadOnly = true
                };
            }

            private void PopulateDynamicFilters()
            {
                string currentBatchValue = (batchCombo.SelectedItem as FilterChoice)?.Value ?? "*";

                batchCombo.Items.Clear();
                batchCombo.Items.Add(new FilterChoice("All batches in scope", "*"));
                foreach (var group in plan.Rows
                    .GroupBy(row => row.BatchKey, StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(group => group.Select(row => row.BatchDate).FirstOrDefault()))
                {
                    TeachingExportPreviewRow first = group.First();
                    batchCombo.Items.Add(new FilterChoice(first.BatchLabel, first.BatchKey));
                }
                SelectFilterValue(batchCombo, currentBatchValue);
            }

            private static void SelectFilterValue(ComboBox combo, string value)
            {
                for (int i = 0; i < combo.Items.Count; i++)
                {
                    if (combo.Items[i] is FilterChoice choice &&
                        string.Equals(choice.Value, value, StringComparison.OrdinalIgnoreCase))
                    {
                        combo.SelectedIndex = i;
                        return;
                    }
                }
                if (combo.Items.Count > 0) combo.SelectedIndex = 0;
            }

            private void ResetFilters()
            {
                if (suppressFilterRefresh || IsDisposed)
                    return;

                suppressFilterRefresh = true;
                try
                {
                    SelectComboText(viewCombo, "All images");
                    SelectComboText(reviewStatusCombo, "All");
                    SelectComboText(verifiedResultCombo, "All");
                    SelectComboText(filenameResultCombo, "All");
                    SelectComboText(ldTypeCombo, "All");
                    SelectComboText(imageQualityCombo, "All");
                    SelectFilterValue(batchCombo, "*");
                    searchBox.Clear();

                    for (int i = 0; i < defectFilterList.Items.Count; i++)
                    {
                        if (defectFilterList.GetItemChecked(i))
                            defectFilterList.SetItemChecked(i, false);
                    }
                }
                finally
                {
                    suppressFilterRefresh = false;
                    previewRefreshQueued = false;
                }

                RefreshPreviewRows();
                hintLabel.Text = "Filters reset. Showing all records in the current batch scope. The batch scope selected before opening this workspace has not changed.";
            }

            private static void SelectComboText(ComboBox combo, string value)
            {
                int index = combo.Items.IndexOf(value);
                if (index >= 0)
                    combo.SelectedIndex = index;
            }

            private void RequestPreviewRefresh()
            {
                if (suppressFilterRefresh || previewRefreshQueued || IsDisposed || !IsHandleCreated)
                    return;

                previewRefreshQueued = true;
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        previewRefreshQueued = false;
                        if (!suppressFilterRefresh && !IsDisposed)
                            RefreshPreviewRows();
                    }));
                }
                catch (InvalidOperationException)
                {
                    previewRefreshQueued = false;
                }
            }

            private void UpdateActiveFilterCounter()
            {
                int activeCount = 0;
                if ((viewCombo.SelectedItem?.ToString() ?? "All images") != "All images") activeCount++;
                if ((reviewStatusCombo.SelectedItem?.ToString() ?? "All") != "All") activeCount++;
                if ((verifiedResultCombo.SelectedItem?.ToString() ?? "All") != "All") activeCount++;
                if ((filenameResultCombo.SelectedItem?.ToString() ?? "All") != "All") activeCount++;
                if ((ldTypeCombo.SelectedItem?.ToString() ?? "All") != "All") activeCount++;
                if ((imageQualityCombo.SelectedItem?.ToString() ?? "All") != "All") activeCount++;
                if (batchCombo.SelectedItem is FilterChoice batchChoice && batchChoice.Value != "*") activeCount++;
                int selectedDefectCount = defectFilterList.CheckedItems.Count;
                if (selectedDefectCount > 0) activeCount++;
                if (!string.IsNullOrWhiteSpace(searchBox.Text)) activeCount++;

                activeFilterLabel.Text = "Active filters: " + activeCount +
                    (selectedDefectCount > 0 ? " (" + selectedDefectCount + " defect selections)" : "");
                resetFiltersButton.Enabled = activeCount > 0;
            }

            private void RefreshPreviewRows()
            {
                if (viewCombo.Items.Count == 0) return;
                IEnumerable<TeachingExportPreviewRow> filtered = plan.Rows;
                string view = viewCombo.SelectedItem?.ToString() ?? "All images";
                string reviewStatusFilter = reviewStatusCombo.SelectedItem?.ToString() ?? "All";
                string verifiedFilter = verifiedResultCombo.SelectedItem?.ToString() ?? "All";
                string filenameFilter = filenameResultCombo.SelectedItem?.ToString() ?? "All";
                string ldTypeFilter = ldTypeCombo.SelectedItem?.ToString() ?? "All";
                string qualityFilter = imageQualityCombo.SelectedItem?.ToString() ?? "All";
                string search = searchBox.Text.Trim();
                var selectedDefects = defectFilterList.CheckedItems.Cast<string>().ToList();

                if (view == "Eligible only") filtered = filtered.Where(row => row.IsEligible);
                else if (view == "Excluded only") filtered = filtered.Where(row => !row.IsEligible);

                if (reviewStatusFilter != "All")
                    filtered = filtered.Where(row => string.Equals(row.Record.ReviewStatus, reviewStatusFilter, StringComparison.OrdinalIgnoreCase));

                if (verifiedFilter == "PASS" || verifiedFilter == "FAIL")
                    filtered = filtered.Where(row => string.Equals(row.Record.VerifiedResult, verifiedFilter, StringComparison.OrdinalIgnoreCase));
                else if (verifiedFilter == "Unknown / Pending")
                    filtered = filtered.Where(row => !string.Equals(row.Record.VerifiedResult, "PASS", StringComparison.OrdinalIgnoreCase) &&
                                                     !string.Equals(row.Record.VerifiedResult, "FAIL", StringComparison.OrdinalIgnoreCase));

                if (filenameFilter == "PASS" || filenameFilter == "FAIL")
                    filtered = filtered.Where(row => string.Equals(row.Record.FilenameResult, filenameFilter, StringComparison.OrdinalIgnoreCase));
                else if (filenameFilter == "Unknown")
                    filtered = filtered.Where(row => !string.Equals(row.Record.FilenameResult, "PASS", StringComparison.OrdinalIgnoreCase) &&
                                                     !string.Equals(row.Record.FilenameResult, "FAIL", StringComparison.OrdinalIgnoreCase));

                if (ldTypeFilter != "All")
                {
                    if (ldTypeFilter == "Unassigned")
                        filtered = filtered.Where(row => string.IsNullOrWhiteSpace(row.Record.LDType));
                    else
                        filtered = filtered.Where(row => string.Equals(row.Record.LDType, ldTypeFilter, StringComparison.OrdinalIgnoreCase));
                }

                if (qualityFilter != "All")
                {
                    if (qualityFilter == "Unassigned")
                        filtered = filtered.Where(row => string.IsNullOrWhiteSpace(row.Record.ImageQuality));
                    else
                        filtered = filtered.Where(row => string.Equals(row.Record.ImageQuality, qualityFilter, StringComparison.OrdinalIgnoreCase));
                }

                if (selectedDefects.Count > 0)
                {
                    filtered = filtered.Where(row => selectedDefects.Any(defect =>
                        defect == "BrokenWire" ? row.Record.BrokenWire :
                        defect == "ChippingCrack" ? row.Record.ChippingCrack :
                        defect == "Contamination" ? row.Record.Contamination : false));
                }

                if (batchCombo.SelectedItem is FilterChoice batchChoice && batchChoice.Value != "*")
                    filtered = filtered.Where(row => string.Equals(row.BatchKey, batchChoice.Value, StringComparison.OrdinalIgnoreCase));

                if (!string.IsNullOrWhiteSpace(search))
                {
                    filtered = filtered.Where(row =>
                        ContainsIgnoreCase(row.Record.FileName, search) ||
                        ContainsIgnoreCase(row.Record.ImagePath, search) ||
                        ContainsIgnoreCase(row.Record.ModuleID, search) ||
                        ContainsIgnoreCase(row.Record.Channel, search));
                }

                visibleRows.Clear();
                visibleRows.AddRange(filtered.ToList());
                previewGrid.Rows.Clear();
                previewGrid.SuspendLayout();
                try
                {
                    foreach (TeachingExportPreviewRow row in visibleRows)
                    {
                        int index = previewGrid.Rows.Add(
                            row.Record.FileName,
                            row.BatchDate,
                            row.MachineType,
                            row.BatchFolder,
                            row.Record.ModuleID,
                            row.Record.Channel,
                            row.Record.FilenameResult,
                            row.Record.VerifiedResult,
                            row.Record.LDType,
                            row.Record.ImageQuality,
                            row.Record.ReviewStatus,
                            row.DefectLabels,
                            row.IsEligible ? "Eligible" : "Excluded",
                            row.PlannedCopyOperations,
                            row.Record.ExportStatus);
                        previewGrid.Rows[index].Tag = row;
                        previewGrid.Rows[index].Height = 24;
                    }
                }
                finally
                {
                    previewGrid.ResumeLayout();
                }

                int visibleEligible = visibleRows.Count(row => row.IsEligible);
                int visibleExcluded = visibleRows.Count - visibleEligible;
                int visibleCopyOperations = visibleRows.Where(row => row.IsEligible).Sum(row => row.PlannedCopyOperations);
                summaryLabel.Text =
                    "Scope: " + plan.ScopeLabel +
                    " | Scope records: " + plan.RecordsInScope +
                    " | Scope eligible: " + plan.EligibleRecords.Count +
                    " | Scope excluded: " + plan.ExcludedRecordCount +
                    " | Visible: " + visibleRows.Count +
                    " (eligible " + visibleEligible + ", excluded " + visibleExcluded + ")" +
                    " | Visible copy operations: " + visibleCopyOperations;

                exportFilteredButton.Text = "Export Eligible (" + visibleEligible + ")";
                exportFilteredButton.Enabled = visibleEligible > 0;
                UpdateActiveFilterCounter();
                hintLabel.Text = "Refresh Preview recalculates the current in-memory records and preserves all active filters. Reset Filters restores defaults. Export Eligible copies only visible eligible rows. The selected batch scope outside this workspace is unchanged.";
            }

            private static bool ContainsIgnoreCase(string value, string search)
            {
                return !string.IsNullOrEmpty(value) &&
                    value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
            }

            private string BuildFilterDescription()
            {
                var parts = new List<string>();
                string view = viewCombo.SelectedItem?.ToString() ?? "All images";
                string review = reviewStatusCombo.SelectedItem?.ToString() ?? "All";
                string verified = verifiedResultCombo.SelectedItem?.ToString() ?? "All";
                string filename = filenameResultCombo.SelectedItem?.ToString() ?? "All";
                string ldType = ldTypeCombo.SelectedItem?.ToString() ?? "All";
                string quality = imageQualityCombo.SelectedItem?.ToString() ?? "All";
                string batch = batchCombo.SelectedItem?.ToString() ?? "All batches in scope";
                var defects = defectFilterList.CheckedItems.Cast<string>().ToList();

                if (view != "All images") parts.Add("View=" + view);
                if (review != "All") parts.Add("ReviewStatus=" + review);
                if (verified != "All") parts.Add("Verified=" + verified);
                if (filename != "All") parts.Add("Filename=" + filename);
                if (ldType != "All") parts.Add("LDType=" + ldType);
                if (quality != "All") parts.Add("Quality=" + quality);
                if (batch != "All batches in scope") parts.Add("Batch=" + batch);
                if (defects.Count > 0) parts.Add("Defect=" + string.Join("|", defects));
                if (!string.IsNullOrWhiteSpace(searchBox.Text)) parts.Add("Search=" + searchBox.Text.Trim());
                return parts.Count == 0 ? "All filters" : string.Join("; ", parts);
            }

            private void SelectFilteredExport()
            {
                SelectedEligibleRecords = visibleRows.Where(row => row.IsEligible)
                    .Select(row => row.Record).ToList();
                if (SelectedEligibleRecords.Count == 0) return;
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        private void ExecuteTeachingExport(TeachingExportPlan plan)
        {
            if (!classificationCsvLoaded || !CanAccessMasterCsvForWrite())
            {
                MessageBox.Show(this,
                    "Teaching export is blocked because the master classification CSV is locked or unavailable. Close Excel or any other program using the CSV, then restart PIMS before exporting.",
                    "PIMS V5.5.6 - Master CSV Locked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SetStatus("Teaching export blocked because the master CSV is unavailable.");
                return;
            }

            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(TeachingExportLogFolder);
            string logPath = Path.Combine(TeachingExportLogFolder, "LD_Teaching_Export_Log_" + timestamp + ".csv");
            var outcomesByImage = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var oldExportStatuses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int copied = 0;
            int skipped = 0;
            int conflicts = 0;
            int failed = 0;

            Cursor = Cursors.WaitCursor;
            SetStatus("Exporting eligible teaching images...");
            try
            {
                using (var writer = new StreamWriter(logPath, false, new UTF8Encoding(true)))
                {
                    writer.WriteLine("ExportTimestamp,BatchDate,MachineType,BatchFolder,FileName,LDType,VerifiedResult,TargetCategory,SourcePath,DestinationPath,ExportAction,ErrorMessage");
                    writer.Flush();

                    foreach (TeachingExportJob job in plan.Jobs)
                    {
                        string action = "CopyFailed";
                        string error = "";
                        string sourcePath = job.Record.ImagePath;
                        string imageKey = Path.GetFullPath(sourcePath);

                        if (!outcomesByImage.ContainsKey(imageKey))
                        {
                            outcomesByImage[imageKey] = new List<string>();
                            oldExportStatuses[imageKey] = job.Record.ExportStatus;
                        }

                        try
                        {
                            if (!File.Exists(sourcePath))
                                throw new FileNotFoundException("Source image no longer exists.", sourcePath);

                            string destinationDirectory = Path.GetDirectoryName(job.DestinationPath);
                            Directory.CreateDirectory(destinationDirectory);

                            if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(job.DestinationPath), StringComparison.OrdinalIgnoreCase))
                                throw new IOException("Source and destination paths are identical. Copy was blocked.");

                            if (File.Exists(job.DestinationPath))
                            {
                                if (FilesHaveSameSha256(sourcePath, job.DestinationPath))
                                {
                                    action = "Skipped_AlreadyExists_Validated";
                                    skipped++;
                                }
                                else
                                {
                                    action = "Conflict_ExistingDifferentContent";
                                    error = "A destination file already exists but its content differs from the source. PIMS did not overwrite it.";
                                    conflicts++;
                                }
                            }
                            else
                            {
                                string temporaryPath = job.DestinationPath + ".pims_export_tmp_" + Guid.NewGuid().ToString("N");
                                long sourceLengthBefore = new FileInfo(sourcePath).Length;
                                DateTime sourceWriteBefore = File.GetLastWriteTimeUtc(sourcePath);
                                try
                                {
                                    File.Copy(sourcePath, temporaryPath, false);
                                    long sourceLengthAfter = new FileInfo(sourcePath).Length;
                                    DateTime sourceWriteAfter = File.GetLastWriteTimeUtc(sourcePath);
                                    long copiedLength = new FileInfo(temporaryPath).Length;

                                    if (sourceLengthBefore != sourceLengthAfter ||
                                        sourceWriteBefore != sourceWriteAfter ||
                                        sourceLengthBefore != copiedLength)
                                        throw new IOException("Source changed during export or copied file size did not match.");

                                    if (!FilesHaveSameSha256(sourcePath, temporaryPath))
                                        throw new IOException("SHA-256 verification failed for the copied teaching image.");

                                    File.Move(temporaryPath, job.DestinationPath, false);
                                    action = "Copied";
                                    copied++;
                                }
                                finally
                                {
                                    if (File.Exists(temporaryPath))
                                    {
                                        try { File.Delete(temporaryPath); }
                                        catch { /* Leave an incomplete temporary file for manual inspection if locked. */ }
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            if (action != "Conflict_ExistingDifferentContent")
                            {
                                action = "CopyFailed";
                                failed++;
                            }
                            error = ex.Message;
                        }

                        outcomesByImage[imageKey].Add(action);
                        string batchFolder = GetBatchIdentity(job.Record).BatchFolder;
                        string logLine = string.Join(",", new[]
                        {
                            CsvEscape(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
                            CsvEscape(NormalizeBatchDate(job.Record.BatchDate, job.Record.FileName)),
                            CsvEscape(GetBatchIdentity(job.Record).MachineType),
                            CsvEscape(batchFolder),
                            CsvEscape(job.Record.FileName),
                            CsvEscape(job.Record.LDType),
                            CsvEscape(job.Record.VerifiedResult),
                            CsvEscape(job.TargetLabel),
                            CsvEscape(sourcePath),
                            CsvEscape(job.DestinationPath),
                            CsvEscape(action),
                            CsvEscape(error)
                        });
                        writer.WriteLine(logLine);
                        writer.Flush();
                    }
                }

                foreach (var outcome in outcomesByImage)
                {
                    ImageRecord record = allRecords.TryGetValue(outcome.Key, out ImageRecord found)
                        ? found
                        : plan.EligibleRecords.FirstOrDefault(r => string.Equals(Path.GetFullPath(r.ImagePath), outcome.Key, StringComparison.OrdinalIgnoreCase));
                    if (record == null) continue;

                    bool allSuccessful = outcome.Value.All(v => v == "Copied" || v == "Skipped_AlreadyExists_Validated");
                    bool anySuccessful = outcome.Value.Any(v => v == "Copied" || v == "Skipped_AlreadyExists_Validated");
                    bool anyConflict = outcome.Value.Any(v => v == "Conflict_ExistingDifferentContent");
                    if (allSuccessful)
                        record.ExportStatus = "Exported";
                    else if (anySuccessful)
                        record.ExportStatus = "PartiallyExported";
                    else if (anyConflict)
                        record.ExportStatus = "ExportConflict";
                    else
                        record.ExportStatus = "CopyFailed";
                }

                try
                {
                    WriteClassificationCsv();
                }
                catch (Exception csvEx)
                {
                    foreach (var oldStatus in oldExportStatuses)
                    {
                        if (allRecords.TryGetValue(oldStatus.Key, out ImageRecord record))
                            record.ExportStatus = oldStatus.Value;
                    }

                    MessageBox.Show(this,
                        "Teaching image copy operations finished, but export statuses could not be saved to the master CSV. The export log is available and a retry is safe because identical destination files will be skipped.\r\n\r\nExport log: " + logPath + "\r\n\r\nDetails: " + csvEx.Message,
                        "PIMS V5.5.6 - Export Status Save Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

                RefreshGrid();
                if (currentIndex >= 0 && currentIndex < currentRecords.Count)
                    SelectRecord(currentIndex);

                string summary = "Teaching export completed.\r\n\r\n" +
                    "Scope: " + plan.ScopeLabel + "\r\n" +
                    "Eligible source images: " + plan.EligibleRecords.Count + "\r\n" +
                    "Copy operations: " + plan.Jobs.Count + "\r\n" +
                    "Copied: " + copied + "\r\n" +
                    "Skipped (identical files already exist): " + skipped + "\r\n" +
                    "Conflicts (not overwritten): " + conflicts + "\r\n" +
                    "Copy failed: " + failed + "\r\n\r\n" +
                    "Export log: " + logPath + "\r\n" +
                    "Destination: " + CuratedDatasetRoot;

                MessageBox.Show(this, summary, "PIMS V5.5.6 - Export Summary",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                SetStatus("Teaching export finished. Copied: " + copied + "; skipped: " + skipped +
                    "; conflicts: " + conflicts + "; failed: " + failed + ".");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Teaching export stopped. Check the export log and destination files before retrying.\r\n\r\nDetails: " + ex.Message,
                    "PIMS V5.5.6 - Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetStatus("Teaching export encountered an error.");
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void ImportNewBatch()
        {
            if (!classificationCsvLoaded)
            {
                MessageBox.Show(this,
                    "The master classification CSV is unavailable. Close Excel or any program using it, then restart PIMS before importing a batch.",
                    "PIMS V5.4 - Import Blocked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string datasetRoot = DatasetRoot;
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select ONE production DAY folder (YYYY\\MM\\DD), or one batch folder inside that day. Do not select a machine, year, or month folder. PIMS scans PNG files recursively and imports only filenames containing _LD_Ridge_.";
                dialog.ShowNewFolderButton = false;

                if (Directory.Exists(currentRoot) && IsNetworkPath(currentRoot))
                    dialog.SelectedPath = currentRoot;

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                string sourceRoot = Path.GetFullPath(dialog.SelectedPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string normalizedDatasetRoot = Path.GetFullPath(datasetRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                string normalizedPimsRoot = Path.GetFullPath(PimsRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (sourceRoot.StartsWith(normalizedPimsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(sourceRoot, normalizedPimsRoot, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(this,
                        "Please select the production source folder on the network server, not a folder inside the local C:\\PIMS working directory.",
                        "PIMS V5.4 - Invalid Source", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!Directory.Exists(sourceRoot))
                {
                    MessageBox.Show(this, "The selected source folder is no longer accessible. Check the network connection and try again.",
                        "PIMS V5.4 - Source Unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                RunBatchImportPreviewAndCopy(sourceRoot, datasetRoot);
            }
        }

        private void RunBatchImportPreviewAndCopy(string sourceRoot, string datasetRoot)
        {
            DateTime startedAt = DateTime.Now;
            Cursor = Cursors.WaitCursor;
            SetStatus("Scanning production batch...");

            List<string> allPngFiles;
            List<string> ldFiles;
            List<string> scanErrors = new List<string>();
            try
            {
                allPngFiles = new List<string>();
                CollectPngFiles(sourceRoot, allPngFiles, scanErrors);
                ldFiles = allPngFiles
                    .Where(path => Path.GetFileName(path).IndexOf("_LD_Ridge_", StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                MessageBox.Show(this, "Unable to scan the selected production folder.\r\n\r\n" + ex.Message,
                    "PIMS V5.4 - Scan Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetStatus("Batch scan failed.");
                return;
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            if (scanErrors.Count > 0)
            {
                string scanErrorPath = Path.Combine(ImportLogFolder,
                    "LD_Batch_Import_ScanErrors_" + startedAt.ToString("yyyyMMdd_HHmmss_fff") + ".csv");
                string scanErrorReportNote = "";
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(scanErrorPath));
                    var scanErrorLines = new List<string> { "ScanError" };
                    scanErrorLines.AddRange(scanErrors.Select(CsvEscape));
                    File.WriteAllLines(scanErrorPath, scanErrorLines, new UTF8Encoding(true));
                    scanErrorReportNote = "\r\nScan error report: " + scanErrorPath;
                }
                catch (Exception logEx)
                {
                    scanErrorReportNote = "\r\nCould not write scan error report: " + logEx.Message;
                }

                string scanErrorPreview = string.Join("\r\n", scanErrors.Take(5));
                MessageBox.Show(this,
                    "PIMS could not scan every folder in the selected production batch. To avoid importing an incomplete batch, no images were copied.\r\n\r\n" +
                    "Scan errors: " + scanErrors.Count + "\r\n" + scanErrorPreview +
                    (scanErrors.Count > 5 ? "\r\n..." : "") +
                    "\r\n\r\nCheck network access and retry." + scanErrorReportNote,
                    "PIMS V5.4 - Incomplete Folder Scan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SetStatus("Import stopped because some source folders could not be scanned.");
                return;
            }

            if (ldFiles.Count == 0)
            {
                MessageBox.Show(this,
                    "No filenames containing _LD_Ridge_ were found in the selected folder. No files were copied.",
                    "PIMS V5.4 - No LD Images", MessageBoxButtons.OK, MessageBoxIcon.Information);
                SetStatus("No LD_Ridge images found in selected batch.");
                return;
            }

            BatchPathInfo pathInfo = ResolveBatchPathInfo(sourceRoot, ldFiles);
            if (pathInfo == null)
            {
                MessageBox.Show(this,
                    "PIMS could not determine a single production date. Please select a folder inside the YYYY\\MM\\DD hierarchy, or select a folder whose LD filenames all contain the same date.",
                    "PIMS V5.4 - Batch Date Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SetStatus("Batch date could not be determined.");
                return;
            }

            string destinationBase = BuildDestinationBase(datasetRoot, pathInfo, sourceRoot);
            int nonLdCount = allPngFiles.Count - ldFiles.Count;
            int parseWarnings = ldFiles.Count(path => !IsFilenameFullyParsed(path));
            int filenameDateMismatches = ldFiles.Count(path => !FilenameDateMatches(path, pathInfo.BatchDate));

            // Index local PNGs by filename so a legacy image stored flat in the
            // original LD_Ridge root is not imported again into the new date tree.
            var existingLocalPathsByName = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(datasetRoot))
            {
                var localPngFiles = new List<string>();
                var localScanErrors = new List<string>();
                CollectPngFiles(datasetRoot, localPngFiles, localScanErrors);
                if (localScanErrors.Count > 0)
                {
                    MessageBox.Show(this,
                        "PIMS could not scan the existing local dataset completely. Import was stopped to avoid creating duplicate or untracked files.\r\n\r\n" +
                        string.Join("\r\n", localScanErrors.Take(5)),
                        "PIMS V5.4 - Local Dataset Scan Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    SetStatus("Import stopped because the existing local dataset could not be scanned.");
                    return;
                }

                foreach (string localPath in localPngFiles)
                {
                    string localName = Path.GetFileName(localPath);
                    if (!existingLocalPathsByName.TryGetValue(localName, out List<string> matches))
                    {
                        matches = new List<string>();
                        existingLocalPathsByName[localName] = matches;
                    }
                    matches.Add(localPath);
                }
            }

            int possibleExistingFilenameMatches = ldFiles.Count(path =>
                existingLocalPathsByName.ContainsKey(Path.GetFileName(path)));

            string preview =
                "Production batch scan completed. Review the details before importing.\r\n\r\n" +
                "Machine type: " + pathInfo.MachineType + "\r\n" +
                "Production date: " + pathInfo.BatchDate.ToString("yyyy-MM-dd") + "\r\n" +
                "Selected source: " + sourceRoot + "\r\n\r\n" +
                "Total PNG files: " + allPngFiles.Count + "\r\n" +
                "LD_Ridge candidates: " + ldFiles.Count + "\r\n" +
                "Non-LD PNG files: " + nonLdCount + "\r\n" +
                "LD filename parse warnings: " + parseWarnings + "\r\n" +
                "Filename date mismatches: " + filenameDateMismatches + "\r\n" +
                "Possible existing filename matches in local dataset: " + possibleExistingFilenameMatches + "\r\n" +
                "Folder scan errors: " + scanErrors.Count + "\r\n\r\n" +
                "Destination: " + destinationBase + "\r\n\r\n" +
                "Only LD_Ridge images will be copied. Source images will not be moved or deleted.\r\n" +
                (filenameDateMismatches > 0 ? "WARNING: Some filename dates do not match the selected folder date. Review this before continuing.\r\n" : "") +
                "Continue with import?";

            DialogResult confirm = MessageBox.Show(this, preview, "PIMS V5.4 - Batch Import Preview",
                MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (confirm != DialogResult.Yes)
            {
                SetStatus("Batch import cancelled.");
                return;
            }

            if (!CanAccessMasterCsvForWrite())
            {
                MessageBox.Show(this,
                    "The master classification CSV is currently in use or cannot be accessed for writing. Close Excel or any program using it, then restart PIMS before importing. No images were copied.",
                    "PIMS V5.4 - Master CSV Locked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SetStatus("Import blocked because master CSV is locked.");
                return;
            }

            int copied = 0;
            int skipped = 0;
            int failed = 0;
            var fileLogRows = new List<string>();
            var importedDestinationPaths = new List<string>();
            Cursor = Cursors.WaitCursor;
            SetStatus("Copying LD_Ridge images...");

            foreach (string sourceFile in ldFiles)
            {
                string plannedDestinationFile = GetDestinationFilePath(sourceFile, sourceRoot, destinationBase);
                string loggedDestinationFile = plannedDestinationFile;
                string status;
                string error = "";
                long fileSize = 0;

                try
                {
                    fileSize = new FileInfo(sourceFile).Length;
                    string destinationDirectory = Path.GetDirectoryName(plannedDestinationFile);
                    if (!string.IsNullOrWhiteSpace(destinationDirectory))
                        Directory.CreateDirectory(destinationDirectory);

                    if (File.Exists(plannedDestinationFile))
                    {
                        long existingLength = new FileInfo(plannedDestinationFile).Length;
                        bool sameContent = false;
                        if (existingLength == fileSize)
                        {
                            DateTime sourceWrite = File.GetLastWriteTimeUtc(sourceFile);
                            DateTime destinationWrite = File.GetLastWriteTimeUtc(plannedDestinationFile);
                            sameContent = sourceWrite == destinationWrite ||
                                FilesHaveSameSha256(sourceFile, plannedDestinationFile);
                        }

                        if (sameContent)
                        {
                            skipped++;
                            status = "Skipped_AlreadyExists_Validated";
                        }
                        else
                        {
                            throw new IOException("A destination file with the same path already exists, but it could not be validated as identical to the source. PIMS did not overwrite it; inspect the destination before retrying.");
                        }
                    }
                    else
                    {
                        string identicalExistingPath = null;
                        if (existingLocalPathsByName.TryGetValue(Path.GetFileName(sourceFile), out List<string> sameNameCandidates))
                        {
                            foreach (string candidate in sameNameCandidates)
                            {
                                try
                                {
                                    if (new FileInfo(candidate).Length == fileSize && FilesHaveSameSha256(sourceFile, candidate))
                                    {
                                        identicalExistingPath = candidate;
                                        break;
                                    }
                                }
                                catch
                                {
                                    // A candidate that cannot be read is not treated as a confirmed duplicate.
                                }
                            }
                        }

                        if (!string.IsNullOrWhiteSpace(identicalExistingPath))
                        {
                            loggedDestinationFile = identicalExistingPath;
                            skipped++;
                            status = "Skipped_AlreadyImported_IdenticalContent";
                            importedDestinationPaths.Add(identicalExistingPath);
                        }
                        else
                        {
                            string temporaryDestination = plannedDestinationFile + ".pims_tmp";
                            DateTime sourceWriteTimeBefore = File.GetLastWriteTimeUtc(sourceFile);
                            long sourceLengthBefore = new FileInfo(sourceFile).Length;

                            try
                            {
                                if (File.Exists(temporaryDestination))
                                    File.Delete(temporaryDestination);

                                File.Copy(sourceFile, temporaryDestination, false);

                                long sourceLengthAfter = new FileInfo(sourceFile).Length;
                                DateTime sourceWriteTimeAfter = File.GetLastWriteTimeUtc(sourceFile);
                                long copiedLength = new FileInfo(temporaryDestination).Length;

                                if (sourceLengthBefore != sourceLengthAfter ||
                                    sourceLengthBefore != copiedLength ||
                                    sourceWriteTimeBefore != sourceWriteTimeAfter)
                                {
                                    throw new IOException("Source file changed during copy or copied size did not match. Retry after production has finished writing this batch.");
                                }

                                File.Move(temporaryDestination, plannedDestinationFile, false);
                                copied++;
                                status = "Copied";
                                importedDestinationPaths.Add(plannedDestinationFile);

                                string newName = Path.GetFileName(plannedDestinationFile);
                                if (!existingLocalPathsByName.TryGetValue(newName, out List<string> newMatches))
                                {
                                    newMatches = new List<string>();
                                    existingLocalPathsByName[newName] = newMatches;
                                }
                                newMatches.Add(plannedDestinationFile);
                            }
                            finally
                            {
                                if (File.Exists(temporaryDestination))
                                {
                                    try { File.Delete(temporaryDestination); }
                                    catch { /* Leave a partial temp file for troubleshooting if it is still locked. */ }
                                }
                            }
                        }
                    }

                    if (status == "Skipped_AlreadyExists_Validated")
                        importedDestinationPaths.Add(plannedDestinationFile);
                }
                catch (Exception ex)
                {
                    failed++;
                    status = "CopyFailed";
                    error = ex.Message;
                }

                fileLogRows.Add(string.Join(",", new[]
                {
                    CsvEscape(Path.GetFileName(sourceFile)),
                    CsvEscape(sourceFile),
                    CsvEscape(loggedDestinationFile),
                    CsvEscape(fileSize.ToString()),
                    CsvEscape(status),
                    CsvEscape(error)
                }));
            }
            Cursor = Cursors.Default;

            // Create master classification rows for each successfully copied or already-existing
            // destination file. Existing classifications are never replaced.
            foreach (string destinationFile in importedDestinationPaths)
            {
                try
                {
                    string key = Path.GetFullPath(destinationFile);
                    if (!allRecords.ContainsKey(key))
                    {
                        ImageRecord importedRecord = CreateRecordFromFile(key);
                        importedRecord.MachineType = pathInfo.MachineType;
                        allRecords[key] = importedRecord;
                    }
                }
                catch
                {
                    // The per-file import log records copy status. The next dataset reload can
                    // rebuild a missing pending row from the copied image if necessary.
                }
            }

            string csvSaveWarning = "";
            try
            {
                WriteClassificationCsv();
                classificationCsvLoaded = true;
            }
            catch (Exception ex)
            {
                csvSaveWarning = "\r\nWARNING: Images were copied, but the master classification CSV could not be updated. Close any program using the CSV, then restart PIMS and load the dataset again.\r\nDetails: " + ex.Message;
            }

            string timestamp = startedAt.ToString("yyyyMMdd_HHmmss_fff");
            string fileLogPath = Path.Combine(ImportLogFolder, "LD_Batch_Import_FileLog_" + timestamp + ".csv");
            string historyStatus = !string.IsNullOrEmpty(csvSaveWarning) ? "ClassificationSaveFailed" :
                (failed > 0 || scanErrors.Count > 0 ? (copied + skipped > 0 ? "PartiallyCompleted" : "Failed") :
                (filenameDateMismatches > 0 ? "CompletedWithDateWarnings" : "Completed"));
            string historyAppendWarning = "";

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(fileLogPath));
                var fileLog = new List<string>
                {
                    "FileName,SourcePath,DestinationPath,FileSizeBytes,ImportStatus,ErrorMessage"
                };
                fileLog.AddRange(fileLogRows);
                File.WriteAllLines(fileLogPath, fileLog, new UTF8Encoding(true));

                if (scanErrors.Count > 0)
                {
                    string scanErrorPath = Path.Combine(ImportLogFolder, "LD_Batch_Import_ScanErrors_" + timestamp + ".csv");
                    var scanErrorLines = new List<string> { "ScanError" };
                    scanErrorLines.AddRange(scanErrors.Select(CsvEscape));
                    File.WriteAllLines(scanErrorPath, scanErrorLines, new UTF8Encoding(true));
                }

                AppendBatchHistory(new[]
                {
                    timestamp,
                    pathInfo.MachineType,
                    pathInfo.BatchDate.ToString("yyyy-MM-dd"),
                    sourceRoot,
                    destinationBase,
                    allPngFiles.Count.ToString(),
                    ldFiles.Count.ToString(),
                    nonLdCount.ToString(),
                    parseWarnings.ToString(),
                    filenameDateMismatches.ToString(),
                    possibleExistingFilenameMatches.ToString(),
                    copied.ToString(),
                    skipped.ToString(),
                    failed.ToString(),
                    scanErrors.Count.ToString(),
                    historyStatus,
                    fileLogPath
                });
            }
            catch (Exception ex)
            {
                historyAppendWarning = "\r\nWARNING: The import history/file log could not be written. Details: " + ex.Message;
            }

            // Reload the complete local dataset recursively so new images appear together
            // with the existing 2 December images and saved classifications remain attached.
            if (Directory.Exists(datasetRoot))
            {
                string preferredBatchImagePath = importedDestinationPaths.FirstOrDefault(path =>
                {
                    try
                    {
                        string fullPath = Path.GetFullPath(path);
                        string fullDestination = Path.GetFullPath(destinationBase)
                            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                        return fullPath.StartsWith(fullDestination + Path.DirectorySeparatorChar,
                            StringComparison.OrdinalIgnoreCase);
                    }
                    catch { return false; }
                }) ?? importedDestinationPaths.FirstOrDefault();

                LoadDatasetFolder(datasetRoot, preferredBatchImagePath);

                string firstActionableImportedPath = importedDestinationPaths
                    .Select(path => Path.GetFullPath(path))
                    .FirstOrDefault(path => allRecords.TryGetValue(path, out ImageRecord rec) &&
                        (rec.ReviewStatus == "Pending" || rec.ReviewStatus == "NeedsReview"));

                string firstImportedPath = firstActionableImportedPath ??
                    importedDestinationPaths.Select(path => Path.GetFullPath(path)).FirstOrDefault();

                if (!string.IsNullOrWhiteSpace(firstImportedPath))
                {
                    int importedIndex = FindRecordIndexByPath(firstImportedPath);
                    if (importedIndex >= 0)
                    {
                        if (filterCombo.SelectedItem?.ToString() != "All images")
                        {
                            ImageRecord nextImported = currentRecords[importedIndex];
                            bool visible = imageGrid.Rows.Cast<DataGridViewRow>()
                                .Any(row => ReferenceEquals(row.Tag, nextImported));
                            if (!visible)
                            {
                                filterCombo.SelectedItem = "All images";
                                RefreshGrid();
                            }
                        }
                        SelectRecord(importedIndex);
                    }
                }
            }

            string resultMessage =
                "Batch import finished.\r\n\r\n" +
                "Production date: " + pathInfo.BatchDate.ToString("yyyy-MM-dd") + "\r\n" +
                "Total PNG files scanned: " + allPngFiles.Count + "\r\n" +
                "LD_Ridge candidates: " + ldFiles.Count + "\r\n" +
                "Images copied: " + copied + "\r\n" +
                "Existing files skipped: " + skipped + "\r\n" +
                "Copy failed: " + failed + "\r\n" +
                "Filename date mismatches: " + filenameDateMismatches + "\r\n" +
                "Folder scan errors: " + scanErrors.Count + "\r\n\r\n" +
                "Destination: " + destinationBase + "\r\n" +
                "File log: " + fileLogPath + csvSaveWarning + historyAppendWarning;

            MessageBox.Show(this, resultMessage, "PIMS V5.4 - Import Summary",
                MessageBoxButtons.OK, failed == 0 && string.IsNullOrEmpty(csvSaveWarning) ? MessageBoxIcon.Information : MessageBoxIcon.Warning);

            SetStatus(failed == 0 && filenameDateMismatches == 0
                ? "Batch import completed."
                : "Batch import completed with warnings or copy errors.");
        }

        private void OpenFolderOrganization()
        {
            if (!classificationCsvLoaded || !CanAccessMasterCsvForWrite())
            {
                MessageBox.Show(this,
                    "Folder organization is blocked because the master classification CSV is locked or unavailable. Close Excel or any other program using the CSV, then restart PIMS.",
                    "PIMS V5.5.6 - Migration Blocked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var dialog = new PimsFolderMigrationDialog())
            {
                dialog.ShowDialog(this);
                if (dialog.MigrationCompleted)
                    SetStatus("PIMS folder organization completed. Raw images and classification paths were preserved.");
            }
        }

        private void OpenBatchHistory()
        {
            using (var dialog = new BatchHistoryDialog(ResolveBatchHistoryCsvPath()))
            {
                dialog.ShowDialog(this);
            }
        }

        private void OpenDatasetOverview()
        {
            if (!classificationCsvLoaded)
            {
                MessageBox.Show(this,
                    "Dataset Overview is unavailable because the master classification CSV could not be loaded. Close Excel or any other program using the CSV, then restart PIMS.",
                    "PIMS V5.6.0 - Dashboard Unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var dialog = new DatasetOverviewForm(ClassificationCsv))
            {
                dialog.ShowDialog(this);
            }
        }

        private static string ResolveBatchHistoryCsvPath()
        {
            if (File.Exists(BatchHistoryCsv)) return BatchHistoryCsv;
            if (File.Exists(LegacyBatchHistoryCsv)) return LegacyBatchHistoryCsv;
            return BatchHistoryCsv;
        }

        private static void CollectPngFiles(string directory, List<string> files, List<string> errors)
        {
            try
            {
                foreach (string file in Directory.GetFiles(directory))
                {
                    if (string.Equals(Path.GetExtension(file), ".png", StringComparison.OrdinalIgnoreCase))
                        files.Add(file);
                }
            }
            catch (Exception ex)
            {
                errors.Add(directory + " | " + ex.Message);
            }

            try
            {
                foreach (string subDirectory in Directory.GetDirectories(directory))
                    CollectPngFiles(subDirectory, files, errors);
            }
            catch (Exception ex)
            {
                errors.Add(directory + " | " + ex.Message);
            }
        }

        private static bool IsFilenameFullyParsed(string path)
        {
            ImageRecord record = CreateRecordFromFile(path);
            return !string.IsNullOrWhiteSpace(record.ModuleID) && record.ModuleID != "Unknown" &&
                   record.BatchDate != "Unknown" && record.InspectionTime != "Unknown" &&
                   record.Channel != "Unknown" && (record.FilenameResult == "PASS" || record.FilenameResult == "FAIL");
        }

        private static bool FilenameDateMatches(string path, DateTime folderDate)
        {
            string stem = Path.GetFileNameWithoutExtension(path);
            Match match = Regex.Match(stem, @"_(?<date>\d{8})_\d{6}_LD_Ridge_", RegexOptions.IgnoreCase);
            if (!match.Success) return false;
            return DateTime.TryParseExact(match.Groups["date"].Value, "yyyyMMdd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out DateTime filenameDate) &&
                filenameDate.Date == folderDate.Date;
        }

        private static BatchPathInfo ResolveBatchPathInfo(string sourceRoot, List<string> ldFiles)
        {
            string[] segments = sourceRoot.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i + 2 < segments.Length; i++)
            {
                if (segments[i].Length == 4 && int.TryParse(segments[i], out int year) &&
                    int.TryParse(segments[i + 1], out int month) &&
                    int.TryParse(segments[i + 2], out int day) &&
                    DateTime.TryParseExact(year.ToString("0000") + month.ToString("00") + day.ToString("00"),
                        "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out DateTime folderDate))
                {
                    string machine = i > 0 && !segments[i - 1].EndsWith(":", StringComparison.Ordinal)
                        ? segments[i - 1]
                        : "Unknown";
                    string dayRelativePath = string.Join(Path.DirectorySeparatorChar.ToString(), segments.Skip(i + 3));
                    return new BatchPathInfo(folderDate, machine, dayRelativePath);
                }
            }

            var filenameDates = new HashSet<DateTime>();
            foreach (string file in ldFiles)
            {
                string stem = Path.GetFileNameWithoutExtension(file);
                Match match = Regex.Match(stem, @"_(?<date>\d{8})_\d{6}_LD_Ridge_", RegexOptions.IgnoreCase);
                if (match.Success && DateTime.TryParseExact(match.Groups["date"].Value, "yyyyMMdd",
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime date))
                    filenameDates.Add(date.Date);
            }

            if (filenameDates.Count == 1)
                return new BatchPathInfo(filenameDates.First(), "Unknown", Path.GetFileName(sourceRoot));

            return null;
        }

        private static string BuildDestinationBase(string datasetRoot, BatchPathInfo info, string sourceRoot)
        {
            string machineFolder = SanitizePathSegment(
                string.IsNullOrWhiteSpace(info.MachineType) ? "UnknownMachine" : info.MachineType);
            string basePath = Path.Combine(datasetRoot,
                machineFolder,
                info.BatchDate.ToString("yyyy"),
                info.BatchDate.ToString("MM"),
                info.BatchDate.ToString("dd"));

            if (!string.IsNullOrWhiteSpace(info.RelativePathAfterDay))
            {
                string safeRelative = info.RelativePathAfterDay.Trim(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (safeRelative.Length > 0)
                    basePath = Path.Combine(basePath, safeRelative);
            }
            else if (info.MachineType == "Unknown")
            {
                basePath = Path.Combine(basePath, SanitizePathSegment(Path.GetFileName(sourceRoot)));
            }

            return basePath;
        }

        private static bool FilesHaveSameSha256(string firstPath, string secondPath)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream first = new FileStream(firstPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (FileStream second = new FileStream(secondPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] firstHash = sha.ComputeHash(first);
                sha.Initialize();
                byte[] secondHash = sha.ComputeHash(second);
                return firstHash.SequenceEqual(secondHash);
            }
        }

        private static string SanitizePathSegment(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Unknown";
            foreach (char invalid in Path.GetInvalidFileNameChars())
                value = value.Replace(invalid, '_');
            return value.Trim().TrimEnd('.', ' ');
        }

        private static string GetDestinationFilePath(string sourceFile, string selectedSourceRoot, string destinationBase)
        {
            string relative = Path.GetRelativePath(selectedSourceRoot, sourceFile);
            return Path.GetFullPath(Path.Combine(destinationBase, relative));
        }

        private static bool IsNetworkPath(string path)
        {
            return path != null && path.StartsWith("\\\\", StringComparison.OrdinalIgnoreCase);
        }

        private static bool CanAccessMasterCsvForWrite()
        {
            try
            {
                Directory.CreateDirectory(ClassificationFolder);
                if (!File.Exists(ClassificationCsv))
                {
                    using (File.Create(ClassificationCsv)) { }
                    return true;
                }

                using (var stream = new FileStream(ClassificationCsv, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static void AppendBatchHistory(string[] values)
        {
            string historyPath = ResolveBatchHistoryCsvPath();
            Directory.CreateDirectory(Path.GetDirectoryName(historyPath));
            bool writeHeader = !File.Exists(historyPath) || new FileInfo(historyPath).Length == 0;
            using (var writer = new StreamWriter(historyPath, true, new UTF8Encoding(true)))
            {
                if (writeHeader)
                    writer.WriteLine("ImportTimestamp,MachineType,BatchDate,SourceFolder,DestinationFolder,TotalPng,LDMatched,NonLD,LDParseWarnings,FilenameDateMismatches,PossibleExistingFilenameMatches,Copied,SkippedExisting,CopyFailed,FolderScanErrors,Status,FileLogPath");
                writer.WriteLine(string.Join(",", values.Select(CsvEscape)));
            }
        }

        private sealed class BatchPathInfo
        {
            public DateTime BatchDate { get; }
            public string MachineType { get; }
            public string RelativePathAfterDay { get; }

            public BatchPathInfo(DateTime batchDate, string machineType, string relativePathAfterDay)
            {
                BatchDate = batchDate;
                MachineType = string.IsNullOrWhiteSpace(machineType) ? "Unknown" : machineType;
                RelativePathAfterDay = relativePathAfterDay ?? "";
            }
        }

        private sealed class BatchOption
        {
            public string Key { get; set; } = "";
            public string Label { get; set; } = "";
            public int Count { get; set; }
            public DateTime SortDate { get; set; } = DateTime.MinValue;
            public bool IsAllBatches { get; set; }
            public override string ToString() => Label;
        }

        private sealed class BatchIdentity
        {
            public string Key { get; set; } = "";
            public string DateLabel { get; set; } = "Unknown date";
            public string MachineType { get; set; } = "Unknown machine";
            public string BatchFolder { get; set; } = "Legacy root";
            public DateTime SortDate { get; set; } = DateTime.MinValue;
            public string DisplayLabel => DateLabel + " | " + MachineType + " | " + BatchFolder;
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

        private void LoadDatasetFolder(string folder, string preferredImagePath = null)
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
                        // Re-read machine/date path metadata for older CSV rows too.
                        ApplyLocalDatasetPathMetadata(saved, key);
                        currentRecords.Add(saved);
                    }
                    else
                    {
                        ImageRecord record = CreateRecordFromFile(key);
                        ApplyLocalDatasetPathMetadata(record, key);
                        currentRecords.Add(record);
                        allRecords[key] = record;
                    }
                }

                folderLabel.Text = currentRoot;
                RefreshBatchSelector(preferredImagePath);

                List<ImageRecord> activeBatch = GetBatchScopedRecords();
                ImageRecord firstRecord = activeBatch
                    .FirstOrDefault(r => r.ReviewStatus == "Pending" || r.ReviewStatus == "NeedsReview")
                    ?? activeBatch.FirstOrDefault();

                if (firstRecord != null)
                {
                    currentIndex = currentRecords.IndexOf(firstRecord);
                    RefreshGrid();
                    bool firstRecordVisible = imageGrid.Rows.Cast<DataGridViewRow>()
                        .Any(row => ReferenceEquals(row.Tag, firstRecord));
                    if (!firstRecordVisible && filterCombo.SelectedItem?.ToString() != "All images")
                    {
                        filterCombo.SelectedItem = "All images";
                        RefreshGrid();
                    }
                    SelectRecord(currentIndex);
                }
                else
                {
                    currentIndex = -1;
                    RefreshGrid();
                    ClearPreviewAndEditor();
                }

                SetStatus("Dataset loaded. " + currentRecords.Count + " LD_Ridge PNG images across " +
                    GetBatchOptions().Count + " batch group(s). Active batch: " + GetSelectedBatchLabel() + ".");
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

        private static void ApplyLocalDatasetPathMetadata(ImageRecord record, string imagePath)
        {
            try
            {
                string datasetRoot = Path.GetFullPath(DatasetRoot);
                string fullPath = Path.GetFullPath(imagePath);
                if (!fullPath.StartsWith(datasetRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    return;

                string relative = Path.GetRelativePath(datasetRoot, fullPath);
                string[] parts = relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                    StringSplitOptions.RemoveEmptyEntries);

                // New V5.4 destination layout: MachineType\YYYY\MM\DD\...
                if (parts.Length >= 5 && parts[1].Length == 4 && int.TryParse(parts[1], out int year) &&
                    int.TryParse(parts[2], out int month) && int.TryParse(parts[3], out int day) &&
                    DateTime.TryParseExact(year.ToString("0000") + month.ToString("00") + day.ToString("00"),
                        "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out DateTime folderDate))
                {
                    record.MachineType = parts[0];
                    if (record.BatchDate == "Unknown")
                        record.BatchDate = folderDate.ToString("yyyy-MM-dd");
                }
            }
            catch
            {
                // Keep filename-derived metadata when folder metadata cannot be read.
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

        private List<BatchOption> GetBatchOptions()
        {
            return currentRecords
                .GroupBy(record => GetBatchIdentity(record).Key, StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    BatchIdentity identity = GetBatchIdentity(group.First());
                    return new BatchOption
                    {
                        Key = identity.Key,
                        Label = identity.DisplayLabel + " (" + group.Count() + " images)",
                        Count = group.Count(),
                        SortDate = identity.SortDate
                    };
                })
                .OrderByDescending(option => option.SortDate)
                .ThenBy(option => option.Label, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private void RefreshBatchSelector(string preferredImagePath = null)
        {
            if (batchCombo == null) return;

            string previousKey = (batchCombo.SelectedItem as BatchOption)?.Key;
            string preferredKey = null;

            if (!string.IsNullOrWhiteSpace(preferredImagePath))
            {
                string normalizedPreferred;
                try { normalizedPreferred = Path.GetFullPath(preferredImagePath); }
                catch { normalizedPreferred = preferredImagePath; }

                ImageRecord preferredRecord = currentRecords.FirstOrDefault(record =>
                {
                    try { return string.Equals(Path.GetFullPath(record.ImagePath), normalizedPreferred, StringComparison.OrdinalIgnoreCase); }
                    catch { return string.Equals(record.ImagePath, normalizedPreferred, StringComparison.OrdinalIgnoreCase); }
                });

                if (preferredRecord != null)
                    preferredKey = GetBatchIdentity(preferredRecord).Key;
            }

            List<BatchOption> batches = GetBatchOptions();
            isUpdatingBatchCombo = true;
            try
            {
                batchCombo.BeginUpdate();
                batchCombo.Items.Clear();
                batchCombo.Items.Add(new BatchOption
                {
                    Key = "*",
                    Label = "All batches (view only) - " + currentRecords.Count + " images",
                    Count = currentRecords.Count,
                    IsAllBatches = true
                });

                foreach (BatchOption option in batches)
                    batchCombo.Items.Add(option);

                // Prefer the newly imported batch; otherwise keep the previous
                // selection; on first load choose the newest available batch.
                string desiredKey = preferredKey ?? previousKey;
                int selectedIndex = 0;

                bool desiredSelectionFound = false;
                if (!string.IsNullOrWhiteSpace(desiredKey))
                {
                    for (int i = 0; i < batchCombo.Items.Count; i++)
                    {
                        if (batchCombo.Items[i] is BatchOption option &&
                            string.Equals(option.Key, desiredKey, StringComparison.OrdinalIgnoreCase))
                        {
                            selectedIndex = i;
                            desiredSelectionFound = true;
                            break;
                        }
                    }
                }

                if (!desiredSelectionFound && batches.Count > 0)
                {
                    selectedIndex = 1; // fall back to the newest batch
                }

                batchCombo.SelectedIndex = batchCombo.Items.Count > 0 ? selectedIndex : -1;
                batchCombo.Enabled = batches.Count > 0;
                lastStableBatchKey = (batchCombo.SelectedItem as BatchOption)?.Key ?? "";
            }
            finally
            {
                batchCombo.EndUpdate();
                isUpdatingBatchCombo = false;
            }
        }

        private void HandleBatchSelectionChanged()
        {
            if (isUpdatingBatchCombo || currentRecords.Count == 0) return;

            if (HasUnsavedEditorChanges())
            {
                MessageBox.Show(this,
                    "The current image has unsaved classification changes. Click Save / Update to keep them, or Cancel / Reload to discard them before switching batches.",
                    "PIMS V5.4.1 - Unsaved Changes", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RestoreLastStableBatchSelection();
                return;
            }

            lastStableBatchKey = (batchCombo.SelectedItem as BatchOption)?.Key ?? "";
            if (filterCombo.SelectedItem?.ToString() != "All images")
                filterCombo.SelectedItem = "All images";

            RefreshGrid();
            List<ImageRecord> activeBatch = GetBatchScopedRecords();
            if (activeBatch.Count == 0)
            {
                currentIndex = -1;
                ClearPreviewAndEditor();
                UpdateSummary();
                return;
            }

            ImageRecord target = activeBatch.FirstOrDefault(record =>
                    record.ReviewStatus == "Pending" || record.ReviewStatus == "NeedsReview")
                ?? activeBatch.FirstOrDefault();

            if (target == null) return;

            int targetIndex = currentRecords.IndexOf(target);
            if (targetIndex >= 0)
                SelectRecord(targetIndex);

            SetStatus(IsAllBatchesSelected()
                ? "All batches selected for overview only. Select one batch to classify images."
                : "Selected batch: " + GetSelectedBatchLabel());
            UpdateSummary();
        }

        private bool HasUnsavedEditorChanges()
        {
            if (!isEditingCurrentRecord || currentIndex < 0 || currentIndex >= currentRecords.Count)
                return false;

            ImageRecord record = currentRecords[currentIndex];
            string selectedLdType = ldTypeCombo?.SelectedItem?.ToString() ?? "";
            string selectedQuality = qualityCombo?.SelectedItem?.ToString() ?? "";
            string selectedResult = verifiedResultCombo?.SelectedItem?.ToString() ?? "Pending";
            string selectedNotes = notesBox?.Text?.Trim() ?? "";

            return !string.Equals(selectedLdType, record.LDType ?? "", StringComparison.Ordinal) ||
                   !string.Equals(selectedQuality, record.ImageQuality ?? "", StringComparison.Ordinal) ||
                   !string.Equals(selectedResult, record.VerifiedResult ?? "Pending", StringComparison.Ordinal) ||
                   brokenWireCheck?.Checked != record.BrokenWire ||
                   chippingCrackCheck?.Checked != record.ChippingCrack ||
                   contaminationCheck?.Checked != record.Contamination ||
                   !string.Equals(selectedNotes, record.Notes ?? "", StringComparison.Ordinal);
        }

        private void RestoreLastStableBatchSelection()
        {
            isUpdatingBatchCombo = true;
            try
            {
                for (int i = 0; i < batchCombo.Items.Count; i++)
                {
                    if (batchCombo.Items[i] is BatchOption option &&
                        string.Equals(option.Key, lastStableBatchKey, StringComparison.OrdinalIgnoreCase))
                    {
                        batchCombo.SelectedIndex = i;
                        break;
                    }
                }
            }
            finally
            {
                isUpdatingBatchCombo = false;
            }
        }

        private List<ImageRecord> GetBatchScopedRecords()
        {
            BatchOption selected = batchCombo?.SelectedItem as BatchOption;
            if (selected == null || selected.IsAllBatches || selected.Key == "*")
                return currentRecords.ToList();

            return currentRecords
                .Where(record => string.Equals(GetBatchIdentity(record).Key, selected.Key, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        private bool IsAllBatchesSelected()
        {
            BatchOption selected = batchCombo?.SelectedItem as BatchOption;
            return selected == null || selected.IsAllBatches || selected.Key == "*";
        }

        private string GetSelectedBatchLabel()
        {
            return (batchCombo?.SelectedItem as BatchOption)?.Label ?? "No batch selected";
        }

        private static BatchIdentity GetBatchIdentity(ImageRecord record)
        {
            var identity = new BatchIdentity();
            string dateLabel = NormalizeBatchDate(record.BatchDate, record.FileName);
            string machine = string.IsNullOrWhiteSpace(record.MachineType) ? "Unknown machine" : record.MachineType.Trim();
            string batchFolder = "Legacy root";
            DateTime sortDate = DateTime.MinValue;

            if (DateTime.TryParseExact(dateLabel, "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out DateTime parsedRecordDate))
            {
                sortDate = parsedRecordDate.Date;
            }

            try
            {
                string datasetRoot = Path.GetFullPath(DatasetRoot)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string fullPath = Path.GetFullPath(record.ImagePath);
                if (fullPath.StartsWith(datasetRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    string relative = Path.GetRelativePath(datasetRoot, fullPath);
                    string[] parts = relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                        StringSplitOptions.RemoveEmptyEntries);

                    // V5.4 destination: MachineType\YYYY\MM\DD\[BatchFolder\]Image.png
                    if (parts.Length >= 5 && parts[1].Length == 4 && int.TryParse(parts[1], out int year) &&
                        int.TryParse(parts[2], out int month) && int.TryParse(parts[3], out int day) &&
                        DateTime.TryParseExact(year.ToString("0000") + month.ToString("00") + day.ToString("00"),
                            "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.None, out DateTime folderDate))
                    {
                        if (machine == "Unknown" || machine == "Unknown machine")
                            machine = parts[0];

                        // If the image is under a named batch folder, keep that
                        // folder as part of the batch identity. Files placed
                        // directly in the day folder are grouped as Daily images.
                        batchFolder = parts.Length >= 6 ? parts[4] : "Daily images";
                        sortDate = folderDate.Date;
                        dateLabel = folderDate.ToString("yyyy-MM-dd");
                    }
                }
            }
            catch
            {
                // Use filename/CSV metadata as fallback for legacy flat images.
            }

            if (string.IsNullOrWhiteSpace(machine)) machine = "Unknown machine";
            if (string.IsNullOrWhiteSpace(batchFolder)) batchFolder = "Legacy root";

            identity.DateLabel = dateLabel;
            identity.MachineType = machine;
            identity.BatchFolder = batchFolder;
            identity.SortDate = sortDate;
            identity.Key = dateLabel + "|" + machine + "|" + batchFolder;
            return identity;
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
                IEnumerable<ImageRecord> filtered = GetBatchScopedRecords();

                if (filter == "Pending") filtered = filtered.Where(r => r.ReviewStatus == "Pending");
                else if (filter == "Completed") filtered = filtered.Where(r => r.ReviewStatus == "Completed");
                else if (filter == "NeedsReview") filtered = filtered.Where(r => r.ReviewStatus == "NeedsReview");

                imageGrid.Rows.Clear();
                foreach (ImageRecord record in filtered)
                {
                    int row = imageGrid.Rows.Add(record.FileName, record.BatchDate, record.MachineType,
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
            if (teachingExportWorkspaceButton != null)
                teachingExportWorkspaceButton.Enabled = classificationCsvLoaded && currentRecords.Count > 0;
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
                List<ImageRecord> activeBatch = GetBatchScopedRecords();
                int batchPosition = activeBatch.IndexOf(record) + 1;
                selectedLabel.Text = "Selected: " + batchPosition + " / " + activeBatch.Count;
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

            if (IsAllBatchesSelected())
            {
                MessageBox.Show(this, "All batches is an overview mode. Select one production batch before editing or classifying images.",
                    "PIMS V5.4.1 - Select One Batch", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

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
            bool allBatchesViewOnly = IsAllBatchesSelected();
            bool canEdit = classificationCsvLoaded && hasSelection && isEditingCurrentRecord && !allBatchesViewOnly;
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
                editSelectedButton.Enabled = hasSelection && !isEditingCurrentRecord && classificationCsvLoaded && !allBatchesViewOnly;
            if (cancelEditButton != null)
                cancelEditButton.Enabled = hasSelection && isEditingCurrentRecord && classificationCsvLoaded && !allBatchesViewOnly;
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

            if (IsAllBatchesSelected())
            {
                MessageBox.Show(this, "All batches is view-only. Select a specific production batch before saving a classification.",
                    "PIMS V5.4.1 - Select One Batch", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!isEditingCurrentRecord)
            {
                MessageBox.Show(this,
                    "This record is currently in read-only mode. Click Edit Selected before changing a completed classification.",
                    "PIMS V5.4 - Edit Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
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

            int nextIndex = FindNextPendingIndexAfter(savedIndex);
            if (nextIndex < 0)
            {
                if (savedIndex >= 0)
                    SelectRecord(savedIndex);

                SetStatus(savedStatus +
                    " | No more Pending images in the selected batch. NeedsReview items are left for manual re-review. It did not move to another date or wrap to the beginning.");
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

        private int FindNextPendingIndexAfter(int savedIndex)
        {
            if (savedIndex < 0 || savedIndex >= currentRecords.Count || IsAllBatchesSelected())
                return -1;

            List<ImageRecord> activeBatch = GetBatchScopedRecords();
            ImageRecord savedRecord = currentRecords[savedIndex];
            int positionInBatch = activeBatch.IndexOf(savedRecord);
            if (positionInBatch < 0) return -1;

            // Save & Next is intentionally a first-pass workflow:
            // search forward only for Pending images in the selected batch.
            // NeedsReview records have already been classified and are reserved
            // for a separate manual re-review workflow. Completed records are skipped.
            // Never cross into another date/machine/batch folder and never wrap.
            for (int i = positionInBatch + 1; i < activeBatch.Count; i++)
            {
                string status = activeBatch[i].ReviewStatus;
                if (string.Equals(status, "Pending", StringComparison.OrdinalIgnoreCase))
                    return currentRecords.IndexOf(activeBatch[i]);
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
                MachineType = source.MachineType,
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
            List<ImageRecord> activeBatch = GetBatchScopedRecords();
            if (activeBatch.Count == 0) return;

            ImageRecord current = currentIndex >= 0 && currentIndex < currentRecords.Count
                ? currentRecords[currentIndex]
                : null;
            int batchIndex = current != null ? activeBatch.IndexOf(current) : -1;
            int targetBatchIndex = Math.Max(0, Math.Min(activeBatch.Count - 1, batchIndex + offset));
            int targetGlobalIndex = currentRecords.IndexOf(activeBatch[targetBatchIndex]);
            if (targetGlobalIndex >= 0)
                SelectRecord(targetGlobalIndex);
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
            List<ImageRecord> activeBatch = GetBatchScopedRecords();
            int total = activeBatch.Count;
            int completed = activeBatch.Count(r => r.ReviewStatus == "Completed");
            int pending = activeBatch.Count(r => r.ReviewStatus == "Pending");
            int needsReview = activeBatch.Count(r => r.ReviewStatus == "NeedsReview");
            if (countLabel != null)
            {
                string scopeLabel = IsAllBatchesSelected() ? "All batches" : "Selected batch";
                countLabel.Text = scopeLabel + " | Images: " + total + " | Completed: " + completed +
                    " | Pending: " + pending + " | NeedsReview: " + needsReview;
            }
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
                    "PIMS V5.4 - Upgrade Blocked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!needsSchemaUpgrade)
            {
                MessageBox.Show(this, "The master CSV already has the current schema and normalized date/time values.",
                    "PIMS V5.4", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                    "PIMS V5.4 - Upgrade Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                UpdateSchemaUpgradeButtonState();
                MessageBox.Show(this,
                    "CSV upgrade failed. The original master CSV has not been intentionally overwritten. Close Excel or any other program using the file, then retry.\r\n\r\nDetails: " + ex.Message,
                    "PIMS V5.4 - Upgrade Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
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

                needsSchemaUpgrade = !index.ContainsKey("ResultReviewStatus") || !index.ContainsKey("MachineType");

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
                        MachineType = string.IsNullOrWhiteSpace(Get("MachineType")) ? "Unknown" : Get("MachineType"),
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
                "ImagePath,FileName,BatchDate,MachineType,ModuleID,InspectionTime,Channel,FilenameResult,LDType,ImageQuality,VerifiedResult,ResultReviewStatus,BrokenWire,ChippingCrack,Contamination,ReviewStatus,LastReviewed,ExportStatus,Notes"
            };

            foreach (ImageRecord r in allRecords.Values.OrderBy(x => x.BatchDate).ThenBy(x => x.FileName, StringComparer.OrdinalIgnoreCase))
            {
                string[] values =
                {
                    r.ImagePath, r.FileName, NormalizeBatchDate(r.BatchDate, r.FileName), r.MachineType, r.ModuleID, FormatInspectionTime(r.InspectionTime),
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
                    Directory.CreateDirectory(ClassificationBackupFolder);
                    bool backupAlreadyExists = Directory.GetFiles(
                        ClassificationBackupFolder,
                        "LD_Image_Classification_PreV54_Backup_*.csv").Length > 0;

                    if (!backupAlreadyExists)
                    {
                        string backupName = "LD_Image_Classification_PreV54_Backup_" +
                            DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".csv";
                        string backupPath = Path.Combine(ClassificationBackupFolder, backupName);
                        File.Copy(ClassificationCsv, backupPath, false);
                    }
                }

                if (File.Exists(ClassificationCsv))
                    File.Replace(tempPath, ClassificationCsv, null);
                else
                    File.Move(tempPath, ClassificationCsv);

                if (!CsvHasColumn(ClassificationCsv, "ResultReviewStatus"))
                    throw new InvalidDataException("ResultReviewStatus column was not found after writing the master CSV.");
                if (!CsvHasColumn(ClassificationCsv, "MachineType"))
                    throw new InvalidDataException("MachineType column was not found after writing the master CSV.");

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
    /// In-app batch history viewer. Reads the existing import-history CSV without
    /// changing its schema or launching Excel. Each row represents one import run;
    /// repeated attempts for the same source folder remain visible as separate runs.
    /// </summary>
    internal sealed class BatchHistoryDialog : Form
    {
        private readonly string csvPath;
        private readonly DataGridView historyGrid;
        private readonly TextBox searchBox;
        private readonly ComboBox statusFilter;
        private readonly TextBox detailsBox;
        private readonly Label totalValueLabel;
        private readonly Label successfulValueLabel;
        private readonly Label partialValueLabel;
        private readonly Label attentionValueLabel;
        private readonly Label footerLabel;
        private readonly Button openSourceButton;
        private readonly Button openDestinationButton;
        private readonly Button openFileLogButton;
        private readonly List<BatchHistoryRecord> allRows = new List<BatchHistoryRecord>();
        private BatchHistoryRecord selectedRecord;
        private bool isBinding;

        public BatchHistoryDialog(string historyCsvPath)
        {
            csvPath = historyCsvPath ?? "";
            Text = "PIMS V5.5.6 - Batch History";
            Width = 1320;
            Height = 850;
            MinimumSize = new Size(1050, 680);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9F);
            BackColor = Color.WhiteSmoke;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                Padding = new Padding(12)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            Controls.Add(root);

            var titlePanel = new Panel { Dock = DockStyle.Fill };
            var titleLabel = new Label
            {
                Text = "Batch History",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                ForeColor = Color.FromArgb(35, 45, 60)
            };
            var subtitleLabel = new Label
            {
                Text = "Import runs recorded by PIMS. Select a row to view details and open its folders.",
                Dock = DockStyle.Right,
                AutoSize = true,
                ForeColor = Color.DimGray,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 12, 4, 0)
            };
            titlePanel.Controls.Add(subtitleLabel);
            titlePanel.Controls.Add(titleLabel);
            root.Controls.Add(titlePanel, 0, 0);

            var summary = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(0, 4, 0, 4)
            };
            for (int i = 0; i < 4; i++)
                summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));

            totalValueLabel = AddSummaryCard(summary, 0, "Total import runs", "0", Color.FromArgb(45, 85, 125));
            successfulValueLabel = AddSummaryCard(summary, 1, "Successful", "0", Color.SeaGreen);
            partialValueLabel = AddSummaryCard(summary, 2, "Partial / warnings", "0", Color.DarkOrange);
            attentionValueLabel = AddSummaryCard(summary, 3, "Failed / action required", "0", Color.Firebrick);
            root.Controls.Add(summary, 0, 1);

            var filters = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(0, 7, 0, 0)
            };
            filters.Controls.Add(new Label
            {
                Text = "Search:", AutoSize = true, Margin = new Padding(4, 7, 4, 0),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            });
            searchBox = new TextBox { Width = 420, Margin = new Padding(2, 3, 14, 0) };
            searchBox.PlaceholderText = "Batch date, machine, folder or status...";
            searchBox.TextChanged += (_, __) => ApplyFilters();
            filters.Controls.Add(searchBox);
            filters.Controls.Add(new Label
            {
                Text = "Status:", AutoSize = true, Margin = new Padding(4, 7, 4, 0),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            });
            statusFilter = new ComboBox
            {
                Width = 190,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(2, 3, 10, 0)
            };
            statusFilter.Items.AddRange(new object[]
            {
                "All statuses", "Successful", "Partial / warnings", "Failed", "Action required"
            });
            statusFilter.SelectedIndex = 0;
            statusFilter.SelectedIndexChanged += (_, __) => ApplyFilters();
            filters.Controls.Add(statusFilter);

            var refreshButton = MakeHistoryButton("Refresh", 92);
            refreshButton.Click += (_, __) => LoadHistory(true);
            filters.Controls.Add(refreshButton);
            root.Controls.Add(filters, 0, 2);

            historyGrid = new DataGridView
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
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
                AllowUserToOrderColumns = true
            };
            historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ImportTimestamp", HeaderText = "Import Date / Time", Width = 150, SortMode = DataGridViewColumnSortMode.NotSortable });
            historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "BatchDate", HeaderText = "Production Date", Width = 115, SortMode = DataGridViewColumnSortMode.NotSortable });
            historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "MachineType", HeaderText = "Machine", Width = 145, SortMode = DataGridViewColumnSortMode.NotSortable });
            historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "BatchFolder", HeaderText = "Batch Folder", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 170, SortMode = DataGridViewColumnSortMode.NotSortable });
            historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalPng", HeaderText = "PNG", Width = 72, SortMode = DataGridViewColumnSortMode.NotSortable });
            historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "LDMatched", HeaderText = "LD Matched", Width = 88, SortMode = DataGridViewColumnSortMode.NotSortable });
            historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Copied", HeaderText = "Copied", Width = 78, SortMode = DataGridViewColumnSortMode.NotSortable });
            historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "SkippedExisting", HeaderText = "Skipped", Width = 78, SortMode = DataGridViewColumnSortMode.NotSortable });
            historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CopyFailed", HeaderText = "Failed", Width = 72, SortMode = DataGridViewColumnSortMode.NotSortable });
            historyGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", Width = 145, SortMode = DataGridViewColumnSortMode.NotSortable });
            historyGrid.SelectionChanged += (_, __) => HandleSelectedRowChanged();
            historyGrid.CellDoubleClick += (_, e) =>
            {
                if (e.RowIndex >= 0) OpenSelectedSourceFolder();
            };
            root.Controls.Add(historyGrid, 0, 3);

            var detailsGroup = new GroupBox
            {
                Text = "Selected Import Run Details",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            detailsBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                BackColor = Color.White,
                Font = new Font("Consolas", 9F)
            };
            detailsGroup.Controls.Add(detailsBox);
            root.Controls.Add(detailsGroup, 0, 4);

            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(0, 6, 0, 0)
            };
            openSourceButton = MakeHistoryButton("Open Source Folder", 145);
            openSourceButton.Click += (_, __) => OpenSelectedSourceFolder();
            openDestinationButton = MakeHistoryButton("Open Dataset Folder", 150);
            openDestinationButton.Click += (_, __) => OpenSelectedDestinationFolder();
            openFileLogButton = MakeHistoryButton("Open File Log", 112);
            openFileLogButton.Click += (_, __) => OpenSelectedFileLog();
            var closeButton = MakeHistoryButton("Close", 90);
            closeButton.Click += (_, __) => Close();
            actions.Controls.Add(openSourceButton);
            actions.Controls.Add(openDestinationButton);
            actions.Controls.Add(openFileLogButton);
            actions.Controls.Add(closeButton);
            footerLabel = new Label
            {
                Text = "Ready",
                AutoSize = true,
                ForeColor = Color.DimGray,
                Margin = new Padding(14, 9, 4, 0)
            };
            actions.Controls.Add(footerLabel);
            root.Controls.Add(actions, 0, 5);

            Load += (_, __) => LoadHistory(false);
            UpdateActionButtons();
        }

        private static Label AddSummaryCard(TableLayoutPanel parent, int column, string title, string value, Color accent)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(4)
            };
            var titleLabel = new Label
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 25,
                Padding = new Padding(8, 5, 4, 0),
                ForeColor = Color.DimGray
            };
            var valueLabel = new Label
            {
                Text = value,
                Dock = DockStyle.Fill,
                Padding = new Padding(8, 0, 4, 4),
                Font = new Font("Segoe UI", 19F, FontStyle.Bold),
                ForeColor = accent
            };
            card.Controls.Add(valueLabel);
            card.Controls.Add(titleLabel);
            parent.Controls.Add(card, column, 0);
            return valueLabel;
        }

        private static Button MakeHistoryButton(string text, int width)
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

        private void LoadHistory(bool showMessageOnError)
        {
            string keepKey = selectedRecord == null ? null : selectedRecord.UniqueKey;
            allRows.Clear();

            if (!File.Exists(csvPath))
            {
                ApplyFilters();
                footerLabel.Text = "No import history yet. Import a production batch to create the first history record.";
                return;
            }

            try
            {
                // Allow read access while another process has the file open for appending.
                // This is a read-only view; it never writes to the history CSV.
                using (var stream = new FileStream(csvPath, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    string headerLine = reader.ReadLine();
                    if (string.IsNullOrWhiteSpace(headerLine))
                        throw new InvalidDataException("The batch history CSV is empty or has no header.");

                    string[] headers = ParseCsvLine(headerLine);
                    var headerIndex = headers.Select((name, index) => new { Name = name.Trim().TrimStart('\uFEFF'), Index = index })
                        .Where(x => !string.IsNullOrWhiteSpace(x.Name))
                        .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                        .ToDictionary(g => g.Key, g => g.First().Index, StringComparer.OrdinalIgnoreCase);

                    string line;
                    int lineNumber = 1;
                    while ((line = reader.ReadLine()) != null)
                    {
                        lineNumber++;
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        string[] fields = ParseCsvLine(line);

                        string Get(string column)
                        {
                            return headerIndex.TryGetValue(column, out int index) && index < fields.Length
                                ? fields[index].Trim()
                                : "";
                        }

                        // A malformed row is skipped, but valid rows remain visible.
                        string timestamp = Get("ImportTimestamp");
                        string batchDate = Get("BatchDate");
                        string source = Get("SourceFolder");
                        string destination = Get("DestinationFolder");
                        if (string.IsNullOrWhiteSpace(timestamp) && string.IsNullOrWhiteSpace(source) &&
                            string.IsNullOrWhiteSpace(destination))
                            continue;

                        allRows.Add(new BatchHistoryRecord
                        {
                            ImportTimestamp = timestamp,
                            MachineType = EmptyAsUnknown(Get("MachineType")),
                            BatchDate = EmptyAsUnknown(batchDate),
                            SourceFolder = source,
                            DestinationFolder = destination,
                            TotalPng = ParseCount(Get("TotalPng")),
                            LDMatched = ParseCount(Get("LDMatched")),
                            NonLD = ParseCount(Get("NonLD")),
                            LDParseWarnings = ParseCount(Get("LDParseWarnings")),
                            FilenameDateMismatches = ParseCount(Get("FilenameDateMismatches")),
                            PossibleExistingFilenameMatches = ParseCount(Get("PossibleExistingFilenameMatches")),
                            Copied = ParseCount(Get("Copied")),
                            SkippedExisting = ParseCount(Get("SkippedExisting")),
                            CopyFailed = ParseCount(Get("CopyFailed")),
                            FolderScanErrors = ParseCount(Get("FolderScanErrors")),
                            Status = Get("Status"),
                            FileLogPath = Get("FileLogPath"),
                            SourceLine = lineNumber
                        });
                    }
                }

                allRows.Sort((a, b) => GetImportSortTime(b).CompareTo(GetImportSortTime(a)));
                UpdateSummaryCards();
                ApplyFilters(keepKey);
                footerLabel.Text = "Loaded " + allRows.Count + " import run(s) from " + csvPath;
            }
            catch (Exception ex)
            {
                UpdateSummaryCards();
                ApplyFilters();
                footerLabel.Text = "Unable to read batch history.";
                if (showMessageOnError)
                {
                    MessageBox.Show(this,
                        "PIMS could not read the batch history CSV. Check whether it is accessible and try Refresh.\r\n\r\nDetails: " + ex.Message,
                        "Batch History Load Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void UpdateSummaryCards()
        {
            totalValueLabel.Text = allRows.Count.ToString("N0");
            successfulValueLabel.Text = allRows.Count(r => GetStatusCategory(r.Status) == "Successful").ToString("N0");
            partialValueLabel.Text = allRows.Count(r => GetStatusCategory(r.Status) == "Partial / warnings").ToString("N0");
            attentionValueLabel.Text = allRows.Count(r =>
                GetStatusCategory(r.Status) == "Failed" || GetStatusCategory(r.Status) == "Action required").ToString("N0");
        }

        private void ApplyFilters(string keepKey = null)
        {
            if (historyGrid == null) return;
            string search = searchBox?.Text?.Trim() ?? "";
            string category = statusFilter?.SelectedItem?.ToString() ?? "All statuses";

            IEnumerable<BatchHistoryRecord> query = allRows;
            if (!string.Equals(category, "All statuses", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(r => string.Equals(GetStatusCategory(r.Status), category, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(r =>
                    ContainsIgnoreCase(r.ImportTimestamp, search) ||
                    ContainsIgnoreCase(r.BatchDate, search) ||
                    ContainsIgnoreCase(r.MachineType, search) ||
                    ContainsIgnoreCase(r.SourceFolder, search) ||
                    ContainsIgnoreCase(r.DestinationFolder, search) ||
                    ContainsIgnoreCase(r.Status, search) ||
                    ContainsIgnoreCase(Path.GetFileName(TrimPath(r.SourceFolder)), search));
            }

            List<BatchHistoryRecord> filtered = query.ToList();
            isBinding = true;
            try
            {
                historyGrid.Rows.Clear();
                foreach (BatchHistoryRecord record in filtered)
                {
                    int rowIndex = historyGrid.Rows.Add(
                        DisplayImportTimestamp(record.ImportTimestamp),
                        record.BatchDate,
                        record.MachineType,
                        Path.GetFileName(TrimPath(record.SourceFolder)),
                        record.TotalPng.ToString("N0"),
                        record.LDMatched.ToString("N0"),
                        record.Copied.ToString("N0"),
                        record.SkippedExisting.ToString("N0"),
                        record.CopyFailed.ToString("N0"),
                        FriendlyStatus(record.Status));
                    historyGrid.Rows[rowIndex].Tag = record;
                    historyGrid.Rows[rowIndex].DefaultCellStyle.BackColor = GetStatusBackColor(record.Status);
                }

                int selectedRowIndex = -1;
                if (!string.IsNullOrWhiteSpace(keepKey))
                {
                    for (int i = 0; i < historyGrid.Rows.Count; i++)
                    {
                        if (historyGrid.Rows[i].Tag is BatchHistoryRecord rowRecord && rowRecord.UniqueKey == keepKey)
                        {
                            selectedRowIndex = i;
                            break;
                        }
                    }
                }
                if (selectedRowIndex < 0 && historyGrid.Rows.Count > 0)
                    selectedRowIndex = 0;

                if (selectedRowIndex >= 0)
                {
                    historyGrid.Rows[selectedRowIndex].Selected = true;
                    historyGrid.CurrentCell = historyGrid.Rows[selectedRowIndex].Cells[0];
                }
                else
                {
                    selectedRecord = null;
                    detailsBox.Text = "No batch records match the current search and status filter.";
                }
            }
            finally
            {
                isBinding = false;
            }

            HandleSelectedRowChanged();
        }

        private void HandleSelectedRowChanged()
        {
            if (isBinding) return;
            selectedRecord = historyGrid.SelectedRows.Count > 0
                ? historyGrid.SelectedRows[0].Tag as BatchHistoryRecord
                : null;
            detailsBox.Text = selectedRecord == null ?
                "Select a batch record to view its details." : BuildDetails(selectedRecord);
            UpdateActionButtons();
        }

        private void UpdateActionButtons()
        {
            bool hasRecord = selectedRecord != null;
            openSourceButton.Enabled = hasRecord && Directory.Exists(selectedRecord.SourceFolder);
            openDestinationButton.Enabled = hasRecord && Directory.Exists(selectedRecord.DestinationFolder);
            openFileLogButton.Enabled = hasRecord && File.Exists(selectedRecord.FileLogPath);
        }

        private static string BuildDetails(BatchHistoryRecord r)
        {
            var lines = new List<string>
            {
                "Import timestamp             : " + DisplayImportTimestamp(r.ImportTimestamp),
                "Production date              : " + r.BatchDate,
                "Machine type                 : " + r.MachineType,
                "Import status                : " + FriendlyStatus(r.Status) + " (" + r.Status + ")",
                "",
                "TOTAL COUNTS",
                "  PNG scanned                 : " + r.TotalPng.ToString("N0"),
                "  LD_Ridge matched            : " + r.LDMatched.ToString("N0"),
                "  Non-LD                      : " + r.NonLD.ToString("N0"),
                "  LD parse warnings           : " + r.LDParseWarnings.ToString("N0"),
                "  Filename date mismatches    : " + r.FilenameDateMismatches.ToString("N0"),
                "  Possible existing filename matches: " + r.PossibleExistingFilenameMatches.ToString("N0"),
                "  Images copied               : " + r.Copied.ToString("N0"),
                "  Existing files skipped      : " + r.SkippedExisting.ToString("N0"),
                "  Copy failed                 : " + r.CopyFailed.ToString("N0"),
                "  Folder scan errors          : " + r.FolderScanErrors.ToString("N0"),
                "",
                "SOURCE FOLDER",
                r.SourceFolder,
                "",
                "DESTINATION FOLDER",
                r.DestinationFolder,
                "",
                "FILE LOG",
                r.FileLogPath
            };
            return string.Join(Environment.NewLine, lines);
        }

        private void OpenSelectedSourceFolder()
        {
            if (selectedRecord == null) return;
            OpenPath(selectedRecord.SourceFolder, true);
        }

        private void OpenSelectedDestinationFolder()
        {
            if (selectedRecord == null) return;
            OpenPath(selectedRecord.DestinationFolder, true);
        }

        private void OpenSelectedFileLog()
        {
            if (selectedRecord == null) return;
            OpenPath(selectedRecord.FileLogPath, false);
        }

        private void OpenPath(string path, bool directory)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                MessageBox.Show(this, "The selected record does not contain this path.",
                    "Batch History", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool exists = directory ? Directory.Exists(path) : File.Exists(path);
            if (!exists)
            {
                MessageBox.Show(this,
                    "The recorded path is not currently accessible:\r\n\r\n" + path +
                    "\r\n\r\nCheck network access or whether the file/folder has been moved.",
                    "Path Not Available", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Unable to open the selected path.\r\n\r\n" + ex.Message,
                    "Open Path Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static Color GetStatusBackColor(string status)
        {
            string category = GetStatusCategory(status);
            if (category == "Successful") return Color.FromArgb(239, 250, 242);
            if (category == "Partial / warnings") return Color.FromArgb(255, 248, 230);
            if (category == "Failed" || category == "Action required") return Color.FromArgb(255, 239, 239);
            return Color.White;
        }

        private static string GetStatusCategory(string status)
        {
            string value = (status ?? "").Trim();
            if (value.Equals("Completed", StringComparison.OrdinalIgnoreCase)) return "Successful";
            if (value.Equals("PartiallyCompleted", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("CompletedWithDateWarnings", StringComparison.OrdinalIgnoreCase)) return "Partial / warnings";
            if (value.Equals("ClassificationSaveFailed", StringComparison.OrdinalIgnoreCase)) return "Action required";
            if (value.Equals("Failed", StringComparison.OrdinalIgnoreCase)) return "Failed";
            return string.IsNullOrWhiteSpace(value) ? "Unknown" : "Action required";
        }

        private static string FriendlyStatus(string status)
        {
            switch ((status ?? "").Trim())
            {
                case "Completed": return "Successful";
                case "PartiallyCompleted": return "Partially completed";
                case "CompletedWithDateWarnings": return "Completed with date warnings";
                case "ClassificationSaveFailed": return "CSV save failed - action required";
                case "Failed": return "Failed";
                default: return string.IsNullOrWhiteSpace(status) ? "Unknown" : status;
            }
        }

        private static bool ContainsIgnoreCase(string value, string search)
        {
            return !string.IsNullOrEmpty(value) && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string EmptyAsUnknown(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "Unknown" : value.Trim();
        }

        private static int ParseCount(string value)
        {
            return int.TryParse(value, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int result) ? result : 0;
        }

        private static DateTime GetImportSortTime(BatchHistoryRecord record)
        {
            if (DateTime.TryParseExact(record.ImportTimestamp,
                new[] { "yyyyMMdd_HHmmss_fff", "yyyyMMdd_HHmmss", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss" },
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeLocal, out DateTime parsed))
                return parsed;
            if (DateTime.TryParseExact(record.BatchDate, "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out parsed))
                return parsed;
            return DateTime.MinValue;
        }

        private static string DisplayImportTimestamp(string raw)
        {
            if (DateTime.TryParseExact(raw,
                new[] { "yyyyMMdd_HHmmss_fff", "yyyyMMdd_HHmmss" },
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeLocal, out DateTime parsed))
                return parsed.ToString("yyyy-MM-dd HH:mm:ss");
            return raw;
        }

        private static string TrimPath(string path)
        {
            return (path ?? "").TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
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
    }

    internal sealed class BatchHistoryRecord
    {
        public string ImportTimestamp { get; set; } = "";
        public string MachineType { get; set; } = "Unknown";
        public string BatchDate { get; set; } = "Unknown";
        public string SourceFolder { get; set; } = "";
        public string DestinationFolder { get; set; } = "";
        public int TotalPng { get; set; }
        public int LDMatched { get; set; }
        public int NonLD { get; set; }
        public int LDParseWarnings { get; set; }
        public int FilenameDateMismatches { get; set; }
        public int PossibleExistingFilenameMatches { get; set; }
        public int Copied { get; set; }
        public int SkippedExisting { get; set; }
        public int CopyFailed { get; set; }
        public int FolderScanErrors { get; set; }
        public string Status { get; set; } = "";
        public string FileLogPath { get; set; } = "";
        public int SourceLine { get; set; }

        public string UniqueKey => ImportTimestamp + "|" + SourceFolder + "|" + SourceLine;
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
