using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace PIMS_V5_ImageCuration
{
    /// <summary>
    /// Read-only V5.6.0 dashboard. Reads the existing classification CSV and
    /// calculates summary metrics in memory. This form never writes to the CSV
    /// and does not move, rename, or modify image files.
    /// </summary>
    internal sealed class DatasetOverviewForm : Form
    {
        private readonly string csvPath;
        private Label totalValueLabel;
        private Label typeAValueLabel;
        private Label typeBValueLabel;
        private Label failValueLabel;
        private readonly Label statusLabel;
        private readonly DataGridView metricsGrid;
        private readonly DataGridView defectsGrid;

        public DatasetOverviewForm(string classificationCsvPath)
        {
            csvPath = classificationCsvPath ?? string.Empty;

            Text = "PIMS V5.6.0 - Dataset Overview";
            Width = 1180;
            Height = 780;
            MinimumSize = new Size(960, 650);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9F);
            BackColor = Color.WhiteSmoke;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(12)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            Controls.Add(root);

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Margin = new Padding(0)
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var titleLabel = new Label
            {
                Text = "Dataset Overview",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            header.Controls.Add(titleLabel, 0, 0);

            var refreshButton = new Button
            {
                Text = "Refresh",
                Dock = DockStyle.Fill,
                Height = 32,
                Margin = new Padding(6, 2, 0, 2),
                FlatStyle = FlatStyle.System
            };
            refreshButton.Click += (_, __) => RefreshDashboard();
            header.Controls.Add(refreshButton, 1, 0);
            header.SetRowSpan(refreshButton, 2);

            var pathLabel = new Label
            {
                Text = "Source (read-only): " + csvPath,
                Dock = DockStyle.Fill,
                ForeColor = Color.DimGray,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            header.Controls.Add(pathLabel, 0, 1);
            root.Controls.Add(header, 0, 0);

            var cards = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                Margin = new Padding(0, 4, 0, 8)
            };
            for (int i = 0; i < 4; i++)
                cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            cards.Controls.Add(CreateMetricCard("CLASSIFICATION RECORDS", out totalValueLabel), 0, 0);
            cards.Controls.Add(CreateMetricCard("LD TYPE A", out typeAValueLabel), 1, 0);
            cards.Controls.Add(CreateMetricCard("LD TYPE B", out typeBValueLabel), 2, 0);
            cards.Controls.Add(CreateMetricCard("LD FAIL RECORDS", out failValueLabel), 3, 0);
            root.Controls.Add(cards, 0, 1);

            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0)
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56F));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44F));

            metricsGrid = CreateReadOnlyGrid();
            metricsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Category", FillWeight = 34 });
            metricsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Metric", HeaderText = "Metric", FillWeight = 47 });
            metricsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Count", HeaderText = "Count", FillWeight = 19 });
            content.Controls.Add(CreateGridGroup("Dataset & Review Breakdown", metricsGrid), 0, 0);

            defectsGrid = CreateReadOnlyGrid();
            defectsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Defect", HeaderText = "Defect", FillWeight = 48 });
            defectsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Images", HeaderText = "FAIL Images", FillWeight = 27 });
            defectsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Share", HeaderText = "% of FAIL", FillWeight = 25 });
            content.Controls.Add(CreateDefectGridGroup(defectsGrid), 1, 0);
            root.Controls.Add(content, 0, 2);

            statusLabel = new Label
            {
                Text = "Ready",
                Dock = DockStyle.Fill,
                ForeColor = Color.DimGray,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            root.Controls.Add(statusLabel, 0, 3);

            RefreshDashboard();
        }

        private static Panel CreateMetricCard(string title, out Label valueLabel)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.White,
                Margin = new Padding(3, 2, 7, 2),
                Padding = new Padding(10, 8, 8, 6)
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var titleLabel = new Label
            {
                Text = title,
                Dock = DockStyle.Fill,
                ForeColor = Color.DimGray,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            valueLabel = new Label
            {
                Text = "0",
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(35, 48, 66),
                Font = new Font("Segoe UI", 22F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };

            layout.Controls.Add(titleLabel, 0, 0);
            layout.Controls.Add(valueLabel, 0, 1);
            card.Controls.Add(layout);
            return card;
        }

        private static DataGridView CreateReadOnlyGrid()
        {
            return new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                EditMode = DataGridViewEditMode.EditProgrammatically
            };
        }

        private static GroupBox CreateGridGroup(string title, DataGridView grid)
        {
            var group = new GroupBox
            {
                Text = title,
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
                Margin = new Padding(3, 3, 8, 3),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            grid.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            group.Controls.Add(grid);
            return group;
        }

        private static GroupBox CreateDefectGridGroup(DataGridView grid)
        {
            var group = new GroupBox
            {
                Text = "Defect Distribution",
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
                Margin = new Padding(3),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

            grid.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            layout.Controls.Add(grid, 0, 0);
            var note = new Label
            {
                Text = "Categories are non-exclusive: one FAIL image may be counted under multiple defects.",
                Dock = DockStyle.Fill,
                ForeColor = Color.DimGray,
                Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleLeft
            };
            layout.Controls.Add(note, 0, 1);
            group.Controls.Add(layout);
            return group;
        }

        private void RefreshDashboard()
        {
            try
            {
                if (!File.Exists(csvPath))
                {
                    totalValueLabel.Text = "0";
                    typeAValueLabel.Text = "0";
                    typeBValueLabel.Text = "0";
                    failValueLabel.Text = "0";
                    metricsGrid.Rows.Clear();
                    defectsGrid.Rows.Clear();
                    statusLabel.Text = "Master classification CSV was not found. No data was changed.";
                    return;
                }

                OverviewData data = ReadOverviewData(csvPath);
                List<OverviewRecord> records = data.Records;

                int typeA = records.Count(r => IsType(r.LDType, "LD_Type_A"));
                int typeB = records.Count(r => IsType(r.LDType, "LD_Type_B"));
                List<OverviewRecord> ldRecords = records.Where(r => IsLdType(r.LDType)).ToList();
                int pass = ldRecords.Count(r => IsValue(r.VerifiedResult, "PASS"));
                int fail = ldRecords.Count(r => IsValue(r.VerifiedResult, "FAIL"));

                totalValueLabel.Text = records.Count.ToString("N0");
                typeAValueLabel.Text = typeA.ToString("N0");
                typeBValueLabel.Text = typeB.ToString("N0");
                failValueLabel.Text = fail.ToString("N0");

                BuildMetrics(records, ldRecords, pass, fail, data);
                BuildDefectMetrics(ldRecords, fail);

                statusLabel.Text = "Loaded " + records.Count.ToString("N0") +
                    " unique ImagePath records | PASS: " + pass.ToString("N0") +
                    " | FAIL: " + fail.ToString("N0") +
                    " | Rows without ImagePath: " + data.RowsWithoutImagePath.ToString("N0") +
                    " | Refreshed: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") +
                    " | READ-ONLY";
            }
            catch (Exception ex)
            {
                totalValueLabel.Text = "—";
                typeAValueLabel.Text = "—";
                typeBValueLabel.Text = "—";
                failValueLabel.Text = "—";
                metricsGrid.Rows.Clear();
                defectsGrid.Rows.Clear();
                statusLabel.Text = "Unable to read the master CSV. Close programs using it and refresh. Details: " + ex.Message;
            }
        }

        private void BuildMetrics(List<OverviewRecord> records, List<OverviewRecord> ldRecords, int pass, int fail, OverviewData data)
        {
            metricsGrid.Rows.Clear();

            int nonTarget = records.Count(r => IsValue(r.LDType, "NonTarget"));
            int unknownType = records.Count(r => string.IsNullOrWhiteSpace(r.LDType) ||
                (!IsLdType(r.LDType) && !IsValue(r.LDType, "NonTarget")));

            AddMetric("Dataset", "All classification records", records.Count);
            AddMetric("Dataset", "Rows without ImagePath (ignored)", data.RowsWithoutImagePath);
            AddMetric("Dataset", "Duplicate ImagePath rows (latest row used)", data.DuplicatePathRows);
            AddMetric("LD Type", "LD_Type_A", records.Count(r => IsType(r.LDType, "LD_Type_A")));
            AddMetric("LD Type", "LD_Type_B", records.Count(r => IsType(r.LDType, "LD_Type_B")));
            AddMetric("LD Type", "NonTarget", nonTarget);
            AddMetric("LD Type", "Unknown / unassigned", unknownType);

            AddMetric("Verified Result (LD A/B)", "PASS", pass);
            AddMetric("Verified Result (LD A/B)", "FAIL", fail);
            AddMetric("Verified Result (LD A/B)", "Pending", ldRecords.Count(r => IsValue(r.VerifiedResult, "Pending")));
            AddMetric("Verified Result (LD A/B)", "Unknown / other", ldRecords.Count(r =>
                !IsValue(r.VerifiedResult, "PASS") && !IsValue(r.VerifiedResult, "FAIL") &&
                !IsValue(r.VerifiedResult, "Pending")));

            AddMetric("Review Status", "Completed", records.Count(r => IsValue(r.ReviewStatus, "Completed")));
            AddMetric("Review Status", "Pending", records.Count(r => IsValue(r.ReviewStatus, "Pending")));
            AddMetric("Review Status", "NeedsReview", records.Count(r => IsValue(r.ReviewStatus, "NeedsReview")));

            AddMetric("Image Quality", "Usable", records.Count(r => IsValue(r.ImageQuality, "Usable")));
            AddMetric("Image Quality", "Blurry", records.Count(r => IsValue(r.ImageQuality, "Blurry")));
            AddMetric("Image Quality", "OtherIssue", records.Count(r => IsValue(r.ImageQuality, "OtherIssue")));
            AddMetric("Image Quality", "NeedsReview", records.Count(r => IsValue(r.ImageQuality, "NeedsReview")));
            AddMetric("Image Quality", "Unclassified / other", records.Count(r =>
                !IsValue(r.ImageQuality, "Usable") && !IsValue(r.ImageQuality, "Blurry") &&
                !IsValue(r.ImageQuality, "OtherIssue") && !IsValue(r.ImageQuality, "NeedsReview")));
        }

        private void BuildDefectMetrics(List<OverviewRecord> ldRecords, int failCount)
        {
            defectsGrid.Rows.Clear();
            List<OverviewRecord> failedRecords = ldRecords.Where(r => IsValue(r.VerifiedResult, "FAIL")).ToList();

            AddDefect("Broken Wire", failedRecords.Count(r => r.BrokenWire), failCount);
            AddDefect("Chipping Crack", failedRecords.Count(r => r.ChippingCrack), failCount);
            AddDefect("Contamination", failedRecords.Count(r => r.Contamination), failCount);
        }

        private void AddMetric(string category, string metric, int count)
        {
            metricsGrid.Rows.Add(category, metric, count.ToString("N0"));
        }

        private void AddDefect(string defect, int count, int failCount)
        {
            string percentage = failCount <= 0 ? "0.0%" : (count * 100.0 / failCount).ToString("0.0") + "%";
            defectsGrid.Rows.Add(defect, count.ToString("N0"), percentage);
        }

        private static OverviewData ReadOverviewData(string path)
        {
            var byPath = new Dictionary<string, OverviewRecord>(StringComparer.OrdinalIgnoreCase);
            int rowsWithoutPath = 0;
            int duplicateRows = 0;

            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream, Encoding.UTF8, true))
            {
                string headerLine = reader.ReadLine();
                if (headerLine == null)
                    throw new InvalidDataException("The master CSV is empty.");

                string[] headers = ParseCsvLine(headerLine);
                if (headers.Length > 0)
                    headers[0] = headers[0].TrimStart('\uFEFF');

                var index = headers.Select((name, i) => new { Name = (name ?? string.Empty).Trim(), Index = i })
                    .Where(x => x.Name.Length > 0)
                    .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().Index, StringComparer.OrdinalIgnoreCase);

                if (!index.ContainsKey("ImagePath"))
                    throw new InvalidDataException("Required column 'ImagePath' was not found.");

                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] fields = ParseCsvLine(line);
                    string Get(string column)
                    {
                        return index.TryGetValue(column, out int i) && i < fields.Length
                            ? (fields[i] ?? string.Empty).Trim()
                            : string.Empty;
                    }

                    string imagePath = Get("ImagePath");
                    if (imagePath.Length == 0)
                    {
                        rowsWithoutPath++;
                        continue;
                    }

                    string ldType = Get("LDType");
                    string verifiedResult = Get("VerifiedResult");
                    if (verifiedResult.Length == 0) verifiedResult = "Pending";
                    if (IsValue(ldType, "NonTarget")) verifiedResult = "N/A";

                    var record = new OverviewRecord
                    {
                        ImagePath = imagePath,
                        LDType = ldType,
                        ImageQuality = Get("ImageQuality"),
                        VerifiedResult = verifiedResult,
                        BrokenWire = IsYes(Get("BrokenWire")),
                        ChippingCrack = IsYes(Get("ChippingCrack")),
                        Contamination = IsYes(Get("Contamination"))
                    };
                    record.ReviewStatus = DetermineReviewStatus(record);

                    string key;
                    try { key = Path.GetFullPath(imagePath); }
                    catch { key = imagePath.Trim(); }

                    if (byPath.ContainsKey(key)) duplicateRows++;
                    byPath[key] = record;
                }
            }

            return new OverviewData
            {
                Records = byPath.Values.ToList(),
                RowsWithoutImagePath = rowsWithoutPath,
                DuplicatePathRows = duplicateRows
            };
        }

        private static string DetermineReviewStatus(OverviewRecord record)
        {
            bool isNonTarget = IsValue(record.LDType, "NonTarget");

            if (string.IsNullOrWhiteSpace(record.LDType) ||
                string.IsNullOrWhiteSpace(record.ImageQuality) ||
                (!isNonTarget && (IsValue(record.VerifiedResult, "Pending") || string.IsNullOrWhiteSpace(record.VerifiedResult))))
                return "Pending";

            if (IsValue(record.LDType, "Unknown") ||
                IsValue(record.ImageQuality, "NeedsReview") ||
                IsValue(record.VerifiedResult, "Unknown"))
                return "NeedsReview";

            if (!isNonTarget && IsValue(record.VerifiedResult, "FAIL") &&
                !record.BrokenWire && !record.ChippingCrack && !record.Contamination)
                return "NeedsReview";

            if (!isNonTarget && !IsValue(record.VerifiedResult, "PASS") && !IsValue(record.VerifiedResult, "FAIL"))
                return "NeedsReview";

            return "Completed";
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

        private static bool IsLdType(string value)
        {
            return IsType(value, "LD_Type_A") || IsType(value, "LD_Type_B");
        }

        private static bool IsType(string value, string expected)
        {
            return string.Equals(value?.Trim(), expected, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsValue(string value, string expected)
        {
            return string.Equals(value?.Trim(), expected, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsYes(string value)
        {
            return string.Equals(value?.Trim(), "Yes", StringComparison.OrdinalIgnoreCase);
        }

        private sealed class OverviewData
        {
            public List<OverviewRecord> Records { get; set; } = new List<OverviewRecord>();
            public int RowsWithoutImagePath { get; set; }
            public int DuplicatePathRows { get; set; }
        }

        private sealed class OverviewRecord
        {
            public string ImagePath { get; set; } = string.Empty;
            public string LDType { get; set; } = string.Empty;
            public string ImageQuality { get; set; } = string.Empty;
            public string VerifiedResult { get; set; } = "Pending";
            public string ReviewStatus { get; set; } = "Pending";
            public bool BrokenWire { get; set; }
            public bool ChippingCrack { get; set; }
            public bool Contamination { get; set; }
        }
    }
}
