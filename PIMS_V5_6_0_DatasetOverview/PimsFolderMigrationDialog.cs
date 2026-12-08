using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace PIMS_V5_ImageCuration
{
    /// <summary>
    /// Non-destructive PIMS folder organization wizard.
    /// It preserves the master classification CSV and all image datasets, while
    /// reorganizing known history/log/report files into dedicated folders.
    /// </summary>
    internal sealed class PimsFolderMigrationDialog : Form
    {
        private const string Root = @"C:\PIMS";
        private const string DatasetRoot = @"C:\PIMS\Dataset\LD_Ridge";
        private const string CuratedRoot = @"C:\PIMS\CuratedDataset";
        private const string ClassificationRoot = @"C:\PIMS\Classification";
        private const string ClassificationBackupRoot = @"C:\PIMS\Classification\Backups";
        private const string MasterCsv = @"C:\PIMS\Classification\LD_Image_Classification.csv";
        private const string ReportsRoot = @"C:\PIMS\Reports";
        private const string BatchHistoryRoot = @"C:\PIMS\BatchHistory";
        private const string BatchHistoryFileName = "LD_Batch_Import_History.csv";
        private const string BatchHistoryPath = @"C:\PIMS\BatchHistory\LD_Batch_Import_History.csv";
        private const string LegacyBatchHistoryPath = @"C:\PIMS\Reports\LD_Batch_Import_History.csv";
        private const string LogsImportRoot = @"C:\PIMS\Logs\Import";
        private const string LogsExportRoot = @"C:\PIMS\Logs\Export";
        private const string LogsMigrationRoot = @"C:\PIMS\Logs\Migration";
        private const string BackupsRoot = @"C:\PIMS\Backups";
        private const string CognexStagingRoot = @"C:\PIMS\CognexStaging";

        private readonly DataGridView planGrid;
        private readonly Label summaryLabel;
        private readonly Button refreshButton;
        private readonly Button migrateButton;
        private readonly Button openRootButton;
        private readonly Button closeButton;
        private MigrationPlan currentPlan;
        public bool MigrationCompleted { get; private set; }

        public PimsFolderMigrationDialog()
        {
            Text = "PIMS V5.5.6 - Folder Organization & Migration";
            Width = 1320;
            Height = 790;
            MinimumSize = new Size(1050, 650);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9F);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(12)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            Controls.Add(root);

            var intro = new Label
            {
                Dock = DockStyle.Fill,
                Text = "PIMS Folder Organization\r\nThis wizard organizes known CSV logs and reports into dedicated folders. It does NOT move or rename raw images, curated images, or the master classification CSV. A migration snapshot is created before legacy files are archived.",
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(55, 65, 81)
            };
            root.Controls.Add(intro, 0, 0);

            var topActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(0, 7, 0, 0)
            };
            refreshButton = MakeButton("Refresh Preview", 135);
            refreshButton.Click += (_, __) => RefreshPlan();
            topActions.Controls.Add(refreshButton);

            migrateButton = MakeButton("Run Safe Migration", 165);
            migrateButton.Click += (_, __) => ExecuteMigration();
            topActions.Controls.Add(migrateButton);

            openRootButton = MakeButton("Open C:\\PIMS", 105);
            openRootButton.Click += (_, __) => OpenRoot();
            topActions.Controls.Add(openRootButton);
            root.Controls.Add(topActions, 0, 1);

            planGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AutoGenerateColumns = false,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersVisible = false,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.Fixed3D
            };
            planGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Item", DataPropertyName = "ItemType", FillWeight = 12 });
            planGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Category", DataPropertyName = "Category", FillWeight = 17 });
            planGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Current Location", DataPropertyName = "Source", FillWeight = 36 });
            planGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "New Location", DataPropertyName = "Destination", FillWeight = 36 });
            planGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Preview Status", DataPropertyName = "Status", FillWeight = 20 });
            root.Controls.Add(planGrid, 0, 2);

            var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            summaryLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray };
            bottom.Controls.Add(summaryLabel, 0, 0);
            closeButton = MakeButton("Close", 95);
            closeButton.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            closeButton.Click += (_, __) => Close();
            bottom.Controls.Add(closeButton, 1, 0);
            root.Controls.Add(bottom, 0, 3);

            RefreshPlan();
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

        private void RefreshPlan()
        {
            try
            {
                currentPlan = BuildPlan();
                planGrid.Rows.Clear();

                foreach (string folder in currentPlan.FoldersToCreate)
                    planGrid.Rows.Add("Folder", "Create structure", "—", folder, "Will be created");
                foreach (MigrationFileItem item in currentPlan.Files)
                    planGrid.Rows.Add("File", item.Category, item.SourcePath, item.DestinationPath, item.Status);
                foreach (string unknownFile in currentPlan.UnclassifiedFiles)
                    planGrid.Rows.Add("File", "Unclassified - not moved", unknownFile, "—", "Left untouched; review manually");

                int conflictCount = currentPlan.Files.Count(f => f.HasConflict);
                int readyFiles = currentPlan.Files.Count(f => !f.HasConflict);
                int unknownFiles = currentPlan.UnclassifiedFiles.Count;
                summaryLabel.Text = "Folders to create: " + currentPlan.FoldersToCreate.Count.ToString("N0") +
                    "   |   Files to organize: " + currentPlan.Files.Count.ToString("N0") +
                    "   |   Conflicts: " + conflictCount.ToString("N0") +
                    "   |   Unclassified files left untouched: " + unknownFiles.ToString("N0");

                migrateButton.Enabled = conflictCount == 0 &&
                    (currentPlan.FoldersToCreate.Count > 0 || currentPlan.Files.Count > 0);
                if (conflictCount > 0)
                    migrateButton.Text = "Resolve Conflicts First";
                else
                    migrateButton.Text = "Run Safe Migration";

                if (unknownFiles > 0)
                    summaryLabel.Text += "   |   Unknown files are not moved automatically.";
            }
            catch (Exception ex)
            {
                currentPlan = new MigrationPlan();
                planGrid.Rows.Clear();
                summaryLabel.Text = "Unable to build migration preview: " + ex.Message;
                migrateButton.Enabled = false;
            }
        }

        private MigrationPlan BuildPlan()
        {
            var plan = new MigrationPlan();
            foreach (string folder in GetDesiredFolders())
            {
                if (!Directory.Exists(folder))
                    plan.FoldersToCreate.Add(folder);
            }

            if (Directory.Exists(ReportsRoot))
            {
                foreach (string file in Directory.GetFiles(ReportsRoot, "*", SearchOption.TopDirectoryOnly))
                {
                    string name = Path.GetFileName(file);
                    string destination = GetReportDestination(name);
                    if (destination == null)
                    {
                        plan.UnclassifiedFiles.Add(file);
                        continue;
                    }
                    AddFilePlan(plan, file, destination, GetFileCategory(name),
                        string.Equals(name, BatchHistoryFileName, StringComparison.OrdinalIgnoreCase));
                }
            }

            if (Directory.Exists(ClassificationRoot))
            {
                foreach (string file in Directory.GetFiles(ClassificationRoot, "*.csv", SearchOption.TopDirectoryOnly))
                {
                    string name = Path.GetFileName(file);
                    if (name.StartsWith("LD_Image_Classification_", StringComparison.OrdinalIgnoreCase) &&
                        name.IndexOf("Backup", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        AddFilePlan(plan, file, Path.Combine(ClassificationBackupRoot, name),
                            "Classification backup", false);
                    }
                }
            }

            Dictionary<string, string> pathMap = BuildPathMap(plan.Files);
            foreach (MigrationFileItem item in plan.Files.Where(f => f.IsBatchHistory && File.Exists(f.DestinationPath) && File.Exists(f.SourcePath)))
            {
                if (FilesHaveSameSha256(item.SourcePath, item.DestinationPath))
                {
                    item.Status = "Same content already exists; history paths will be verified";
                }
                else if (HistoryMatchesMigratedVersion(item.SourcePath, item.DestinationPath, pathMap))
                {
                    item.Status = "Destination history matches migrated legacy records; legacy copy can be archived";
                }
                else
                {
                    item.HasConflict = true;
                    item.Status = "CONFLICT: destination history differs from legacy history";
                }
            }

            foreach (MigrationFileItem item in plan.Files.Where(f => !f.IsBatchHistory))
            {
                if (!File.Exists(item.SourcePath))
                {
                    item.Status = "Source not found; no action";
                    continue;
                }
                if (File.Exists(item.DestinationPath))
                {
                    if (FilesHaveSameSha256(item.SourcePath, item.DestinationPath))
                        item.Status = "Identical destination exists; archive legacy copy";
                    else
                    {
                        item.HasConflict = true;
                        item.Status = "CONFLICT: destination has different content";
                    }
                }
                else
                {
                    item.Status = "Ready to organize";
                }
            }

            return plan;
        }

        private static List<string> GetDesiredFolders()
        {
            var folders = new List<string>
            {
                DatasetRoot,
                CuratedRoot,
                ClassificationRoot,
                ClassificationBackupRoot,
                BatchHistoryRoot,
                Path.Combine(Root, "Logs"),
                LogsImportRoot,
                LogsExportRoot,
                LogsMigrationRoot,
                ReportsRoot,
                Path.Combine(ReportsRoot, "Inventory"),
                Path.Combine(ReportsRoot, "Verification"),
                Path.Combine(ReportsRoot, "Export"),
                Path.Combine(ReportsRoot, "Other"),
                BackupsRoot,
                Path.Combine(BackupsRoot, "FolderMigration"),
                CognexStagingRoot
            };

            foreach (string type in new[] { "LD_Type_A", "LD_Type_B" })
            {
                folders.Add(Path.Combine(CognexStagingRoot, type, "PASS"));
                folders.Add(Path.Combine(CognexStagingRoot, type, "FAIL", "BrokenWire"));
                folders.Add(Path.Combine(CognexStagingRoot, type, "FAIL", "ChippingCrack"));
                folders.Add(Path.Combine(CognexStagingRoot, type, "FAIL", "Contamination"));
            }
            return folders.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static string GetReportDestination(string fileName)
        {
            if (fileName.Equals(BatchHistoryFileName, StringComparison.OrdinalIgnoreCase))
                return Path.Combine(BatchHistoryRoot, fileName);
            if (fileName.StartsWith("LD_Image_Inventory_", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(ReportsRoot, "Inventory", fileName);
            if (fileName.StartsWith("LD_Dataset_Verification_", StringComparison.OrdinalIgnoreCase) ||
                fileName.StartsWith("LD_Dataset_ScanErrors_", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(ReportsRoot, "Verification", fileName);
            if (fileName.StartsWith("LD_Extraction_Log_", StringComparison.OrdinalIgnoreCase) ||
                fileName.StartsWith("LD_Batch_Import_FileLog_", StringComparison.OrdinalIgnoreCase) ||
                fileName.StartsWith("LD_Batch_Import_ScanErrors_", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(LogsImportRoot, fileName);
            if (fileName.StartsWith("LD_Teaching_Export_Log_", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(LogsExportRoot, fileName);
            return null;
        }

        private static string GetFileCategory(string fileName)
        {
            if (fileName.Equals(BatchHistoryFileName, StringComparison.OrdinalIgnoreCase)) return "Batch History";
            if (fileName.StartsWith("LD_Image_Inventory_", StringComparison.OrdinalIgnoreCase)) return "Inventory report";
            if (fileName.StartsWith("LD_Dataset_Verification_", StringComparison.OrdinalIgnoreCase) ||
                fileName.StartsWith("LD_Dataset_ScanErrors_", StringComparison.OrdinalIgnoreCase)) return "Verification report";
            if (fileName.StartsWith("LD_Teaching_Export_Log_", StringComparison.OrdinalIgnoreCase)) return "Export log";
            if (fileName.StartsWith("LD_Extraction_Log_", StringComparison.OrdinalIgnoreCase) ||
                fileName.StartsWith("LD_Batch_Import_FileLog_", StringComparison.OrdinalIgnoreCase) ||
                fileName.StartsWith("LD_Batch_Import_ScanErrors_", StringComparison.OrdinalIgnoreCase)) return "Import log";
            return "Report";
        }

        private static void AddFilePlan(MigrationPlan plan, string source, string destination, string category, bool isHistory)
        {
            if (plan.Files.Any(f => string.Equals(f.SourcePath, source, StringComparison.OrdinalIgnoreCase))) return;
            plan.Files.Add(new MigrationFileItem
            {
                SourcePath = source,
                DestinationPath = destination,
                Category = category,
                IsBatchHistory = isHistory,
                Status = "Ready to organize"
            });
        }

        private static Dictionary<string, string> BuildPathMap(IEnumerable<MigrationFileItem> files)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (MigrationFileItem item in files.Where(f => !f.IsBatchHistory))
                map[NormalizePath(item.SourcePath)] = item.DestinationPath;
            return map;
        }

        private static bool TryMapLegacyFileLogPath(string oldPath, Dictionary<string, string> pathMap, out string newPath)
        {
            string key = NormalizePath(oldPath);
            if (pathMap.TryGetValue(key, out newPath)) return true;

            // Supports recovery after an interrupted migration: a log may already have
            // moved to its new folder while another legacy log remains in Reports.
            string reportsPrefix = NormalizePath(ReportsRoot) + Path.DirectorySeparatorChar;
            if (key.StartsWith(reportsPrefix, StringComparison.OrdinalIgnoreCase))
            {
                string candidate = GetReportDestination(Path.GetFileName(key));
                if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                {
                    newPath = candidate;
                    return true;
                }
            }

            newPath = oldPath;
            return false;
        }

        private static bool HistoryMatchesMigratedVersion(string legacyPath, string destinationPath, Dictionary<string, string> pathMap)
        {
            if (!File.Exists(legacyPath) || !File.Exists(destinationPath)) return false;
            try
            {
                List<string[]> legacyRows = ReadCsv(legacyPath);
                List<string[]> destinationRows = ReadCsv(destinationPath);
                if (legacyRows.Count != destinationRows.Count || legacyRows.Count == 0) return false;
                if (legacyRows[0].Length != destinationRows[0].Length) return false;

                int fileLogIndex = Array.FindIndex(legacyRows[0], h => h.Equals("FileLogPath", StringComparison.OrdinalIgnoreCase));
                for (int rowIndex = 0; rowIndex < legacyRows.Count; rowIndex++)
                {
                    string[] expected = (string[])legacyRows[rowIndex].Clone();
                    if (rowIndex > 0 && fileLogIndex >= 0 && fileLogIndex < expected.Length &&
                        !string.IsNullOrWhiteSpace(expected[fileLogIndex]))
                    {
                        if (TryMapLegacyFileLogPath(expected[fileLogIndex], pathMap, out string newPath))
                            expected[fileLogIndex] = newPath;
                    }

                    string[] actual = destinationRows[rowIndex];
                    if (expected.Length != actual.Length) return false;
                    for (int column = 0; column < expected.Length; column++)
                    {
                        if (!string.Equals(expected[column], actual[column], StringComparison.Ordinal))
                            return false;
                    }
                }
                return true;
            }
            catch { return false; }
        }

        private void ExecuteMigration()
        {
            RefreshPlan();
            if (currentPlan.Files.Any(f => f.HasConflict))
            {
                MessageBox.Show(this,
                    "The migration preview contains destination conflicts. No files have been changed. Resolve the conflicting destination files before running migration.",
                    "Migration Conflicts", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!MasterCsvIsUnlocked())
            {
                MessageBox.Show(this,
                    "The master classification CSV is locked or unavailable. Close Excel or any other program using it, then restart PIMS before migration.",
                    "Master CSV Locked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string confirmText =
                "PIMS will create the new folder structure, copy and verify known logs/reports, update FileLogPath references in Batch History, and archive old copies in a timestamped backup folder.\r\n\r\n" +
                "The following will NOT be moved or renamed:\r\n" +
                "• Dataset images (including the 2 Dec legacy images)\r\n" +
                "• CuratedDataset images\r\n" +
                "• Master classification CSV and its ImagePath values\r\n\r\n" +
                "Unknown files in Reports will remain untouched. Continue?";
            if (MessageBox.Show(this, confirmText, "Confirm PIMS Folder Migration",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string backupRoot = Path.Combine(BackupsRoot, "FolderMigration_" + timestamp);
            string criticalBackup = Path.Combine(backupRoot, "CriticalFiles", "Classification");
            var operations = new List<MigrationLogRow>();
            var warnings = new List<string>();

            try
            {
                foreach (string folder in GetDesiredFolders())
                    Directory.CreateDirectory(folder);

                Directory.CreateDirectory(criticalBackup);
                Directory.CreateDirectory(Path.Combine(backupRoot, "OriginalLocations"));

                if (File.Exists(MasterCsv))
                {
                    string masterBackup = Path.Combine(criticalBackup, "LD_Image_Classification.csv");
                    CopyAndVerify(MasterCsv, masterBackup, false);
                }

                var pathMap = BuildPathMap(currentPlan.Files);

                // First copy and verify all non-history report/log files. Source files remain in place
                // until every destination copy and the updated Batch History file have been verified.
                foreach (MigrationFileItem item in currentPlan.Files.Where(f => !f.IsBatchHistory))
                {
                    string action = CopyAndVerify(item.SourcePath, item.DestinationPath, true)
                        ? "Copied and SHA-256 verified"
                        : "Identical destination already present";
                    operations.Add(new MigrationLogRow(item.Category, item.SourcePath, item.DestinationPath, action, ""));
                }

                MigrationFileItem historyItem = currentPlan.Files.FirstOrDefault(f => f.IsBatchHistory);
                string historySource = ResolveHistorySource(pathMap);
                if (!string.IsNullOrWhiteSpace(historySource) && File.Exists(historySource))
                {
                    string historyBackup = Path.Combine(backupRoot, "CriticalFiles", "BatchHistory", BatchHistoryFileName);
                    Directory.CreateDirectory(Path.GetDirectoryName(historyBackup));
                    CopyAndVerify(historySource, historyBackup, false);

                    string updatedCount = RewriteBatchHistory(historySource, BatchHistoryPath, pathMap);
                    if (!File.Exists(BatchHistoryPath))
                        throw new IOException("The organized Batch History file was not created.");
                    operations.Add(new MigrationLogRow("Batch History", historySource, BatchHistoryPath,
                        "Created/updated organized history; FileLogPath values checked: " + updatedCount, ""));
                }

                // Verify the destination files again before archiving originals.
                foreach (MigrationFileItem item in currentPlan.Files.Where(f => !f.IsBatchHistory))
                {
                    if (!File.Exists(item.DestinationPath) || !FilesHaveSameSha256(item.SourcePath, item.DestinationPath))
                        throw new IOException("Destination verification failed. Original files were not archived: " + item.DestinationPath);
                }

                // Archive legacy source files only after successful copies and history rewrite.
                foreach (MigrationFileItem item in currentPlan.Files)
                {
                    if (!File.Exists(item.SourcePath)) continue;
                    if (string.Equals(NormalizePath(item.SourcePath), NormalizePath(item.DestinationPath), StringComparison.OrdinalIgnoreCase)) continue;

                    string relative = Path.GetRelativePath(Root, item.SourcePath);
                    string archivePath = Path.Combine(backupRoot, "OriginalLocations", relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(archivePath));
                    try
                    {
                        if (File.Exists(archivePath))
                        {
                            if (!FilesHaveSameSha256(item.SourcePath, archivePath))
                                throw new IOException("A different original already exists in the migration backup.");
                            File.Delete(item.SourcePath);
                        }
                        else
                        {
                            File.Move(item.SourcePath, archivePath);
                        }
                        operations.Add(new MigrationLogRow(item.Category, item.SourcePath, archivePath, "Original archived after destination verification", ""));
                    }
                    catch (Exception archiveEx)
                    {
                        warnings.Add("Original file could not be archived and remains at its old path: " + item.SourcePath + " | " + archiveEx.Message);
                        operations.Add(new MigrationLogRow(item.Category, item.SourcePath, archivePath, "Destination verified; original remains at old path", archiveEx.Message));
                    }
                }

                // Write a readable migration manifest and a log in the new folder structure.
                string manifestPath = Path.Combine(backupRoot, "MigrationManifest.csv");
                WriteMigrationLog(manifestPath, operations);
                string migrationLogPath = Path.Combine(LogsMigrationRoot, "LD_Folder_Migration_" + timestamp + ".csv");
                WriteMigrationLog(migrationLogPath, operations);

                MigrationCompleted = true;
                string summary =
                    "PIMS folder organization finished.\r\n\r\n" +
                    "Organized file operations: " + operations.Count.ToString("N0") + "\r\n" +
                    "Backup snapshot: " + backupRoot + "\r\n" +
                    "Migration log: " + migrationLogPath + "\r\n" +
                    "Unclassified files left untouched: " + currentPlan.UnclassifiedFiles.Count.ToString("N0") + "\r\n" +
                    "Archive warnings: " + warnings.Count.ToString("N0") + "\r\n\r\n" +
                    "Dataset images, CuratedDataset images, master CSV and ImagePath values were not moved or rewritten.";
                if (warnings.Count > 0)
                    summary += "\r\n\r\nWarnings:\r\n" + string.Join("\r\n", warnings.Take(8));

                MessageBox.Show(this, summary, warnings.Count == 0 ? "Migration Complete" : "Migration Completed with Warnings",
                    MessageBoxButtons.OK, warnings.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                RefreshPlan();
            }
            catch (Exception ex)
            {
                try
                {
                    string emergencyLog = Path.Combine(LogsMigrationRoot, "LD_Folder_Migration_Error_" + timestamp + ".txt");
                    Directory.CreateDirectory(LogsMigrationRoot);
                    File.WriteAllText(emergencyLog,
                        "Migration encountered an error. Original files are retained unless already archived after verified copies.\r\n\r\n" + ex,
                        new UTF8Encoding(true));
                }
                catch { }

                MessageBox.Show(this,
                    "Folder migration stopped. The master classification CSV and raw/curated image paths were not intentionally changed. Some destination copies may already have been created; refresh the preview before retrying.\r\n\r\nDetails: " + ex.Message,
                    "Migration Stopped", MessageBoxButtons.OK, MessageBoxIcon.Error);
                RefreshPlan();
            }
        }

        private static string ResolveHistorySource(Dictionary<string, string> pathMap)
        {
            bool legacyExists = File.Exists(LegacyBatchHistoryPath);
            bool organizedExists = File.Exists(BatchHistoryPath);

            if (legacyExists && organizedExists)
            {
                if (FilesHaveSameSha256(LegacyBatchHistoryPath, BatchHistoryPath))
                    return LegacyBatchHistoryPath;
                if (HistoryMatchesMigratedVersion(LegacyBatchHistoryPath, BatchHistoryPath, pathMap))
                    return BatchHistoryPath;
                throw new IOException("Both legacy and organized Batch History files exist with different records. The migration will not choose or merge them automatically.");
            }

            if (legacyExists) return LegacyBatchHistoryPath;
            if (organizedExists) return BatchHistoryPath;
            return null;
        }

        private static string RewriteBatchHistory(string sourcePath, string destinationPath, Dictionary<string, string> pathMap)
        {
            List<string[]> rows = ReadCsv(sourcePath);
            if (rows.Count == 0)
                throw new InvalidDataException("Batch History CSV is empty and cannot be migrated safely.");

            string[] headers = rows[0];
            int fileLogIndex = Array.FindIndex(headers, h => h.Equals("FileLogPath", StringComparison.OrdinalIgnoreCase));
            int updated = 0;
            if (fileLogIndex >= 0)
            {
                for (int i = 1; i < rows.Count; i++)
                {
                    string[] row = rows[i];
                    if (fileLogIndex >= row.Length || string.IsNullOrWhiteSpace(row[fileLogIndex])) continue;
                    if (TryMapLegacyFileLogPath(row[fileLogIndex], pathMap, out string newPath))
                    {
                        if (!string.Equals(row[fileLogIndex], newPath, StringComparison.OrdinalIgnoreCase))
                        {
                            row[fileLogIndex] = newPath;
                            updated++;
                        }
                    }
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath));
            string tempPath = destinationPath + ".migration_tmp_" + Guid.NewGuid().ToString("N");
            try
            {
                using (var writer = new StreamWriter(tempPath, false, new UTF8Encoding(true)))
                {
                    foreach (string[] row in rows)
                        writer.WriteLine(string.Join(",", row.Select(CsvEscape)));
                }

                if (File.Exists(destinationPath))
                    File.Replace(tempPath, destinationPath, null);
                else
                    File.Move(tempPath, destinationPath);

                List<string[]> verify = ReadCsv(destinationPath);
                if (verify.Count != rows.Count)
                    throw new InvalidDataException("Batch History row count changed during migration.");
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); }
                    catch { }
                }
            }
            return updated.ToString();
        }

        private static List<string[]> ReadCsv(string path)
        {
            var rows = new List<string[]>();
            using (var reader = new StreamReader(path, Encoding.UTF8, true))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                    rows.Add(ParseCsvLine(line));
            }
            return rows;
        }

        private static string[] ParseCsvLine(string line)
        {
            var fields = new List<string>();
            var current = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else quoted = !quoted;
                }
                else if (c == ',' && !quoted)
                {
                    fields.Add(current.ToString());
                    current.Clear();
                }
                else current.Append(c);
            }
            fields.Add(current.ToString());
            return fields.ToArray();
        }

        private static string CsvEscape(string value)
        {
            value = (value ?? "").Replace("\r", " ").Replace("\n", " ");
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static void WriteMigrationLog(string path, List<MigrationLogRow> rows)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var lines = new List<string> { "Category,SourcePath,DestinationPath,Action,Details" };
            lines.AddRange(rows.Select(r => string.Join(",", new[]
            {
                CsvEscape(r.Category), CsvEscape(r.Source), CsvEscape(r.Destination),
                CsvEscape(r.Action), CsvEscape(r.Details)
            })));
            File.WriteAllLines(path, lines, new UTF8Encoding(true));
        }

        private static bool CopyAndVerify(string source, string destination, bool allowIdenticalExisting)
        {
            if (!File.Exists(source))
                throw new FileNotFoundException("Migration source file was not found.", source);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));

            if (File.Exists(destination))
            {
                if (FilesHaveSameSha256(source, destination) && allowIdenticalExisting)
                    return false;
                if (!FilesHaveSameSha256(source, destination))
                    throw new IOException("Destination already exists with different content: " + destination);
                return false;
            }

            string temp = destination + ".migration_tmp_" + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(source, temp, false);
                if (!FilesHaveSameSha256(source, temp))
                    throw new IOException("SHA-256 verification failed while copying: " + source);
                File.Move(temp, destination, false);
                if (!FilesHaveSameSha256(source, destination))
                    throw new IOException("Destination verification failed: " + destination);
                return true;
            }
            finally
            {
                if (File.Exists(temp))
                {
                    try { File.Delete(temp); }
                    catch { }
                }
            }
        }

        private static bool FilesHaveSameSha256(string first, string second)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream a = new FileStream(first, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (FileStream b = new FileStream(second, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] hashA = sha.ComputeHash(a);
                sha.Initialize();
                byte[] hashB = sha.ComputeHash(b);
                return hashA.SequenceEqual(hashB);
            }
        }

        private static string NormalizePath(string path)
        {
            try { return Path.GetFullPath((path ?? "").Trim().Trim('"')); }
            catch { return (path ?? "").Trim().Trim('"'); }
        }

        private static bool MasterCsvIsUnlocked()
        {
            if (!File.Exists(MasterCsv)) return true;
            try
            {
                using (var stream = new FileStream(MasterCsv, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    return true;
            }
            catch { return false; }
        }

        private static void ArchiveSourceFile(MigrationFileItem item, string backupRoot, List<string> warnings, List<MigrationLogRow> operations)
        {
            if (!File.Exists(item.SourcePath)) return;
            string relative = Path.GetRelativePath(Root, item.SourcePath);
            string archivePath = Path.Combine(backupRoot, "OriginalLocations", relative);
            Directory.CreateDirectory(Path.GetDirectoryName(archivePath));
            if (File.Exists(archivePath))
            {
                if (!FilesHaveSameSha256(item.SourcePath, archivePath))
                    throw new IOException("Migration backup already contains different content: " + archivePath);
                File.Delete(item.SourcePath);
            }
            else
            {
                File.Move(item.SourcePath, archivePath);
            }
            operations.Add(new MigrationLogRow(item.Category, item.SourcePath, archivePath, "Original archived", ""));
        }

        private static void OpenRoot()
        {
            try
            {
                Directory.CreateDirectory(Root);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = Root,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to open C:\\PIMS.\r\n\r\n" + ex.Message,
                    "Open Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private sealed class MigrationPlan
        {
            public List<string> FoldersToCreate { get; } = new List<string>();
            public List<MigrationFileItem> Files { get; } = new List<MigrationFileItem>();
            public List<string> UnclassifiedFiles { get; } = new List<string>();
        }

        private sealed class MigrationFileItem
        {
            public string SourcePath { get; set; } = "";
            public string DestinationPath { get; set; } = "";
            public string Category { get; set; } = "";
            public bool IsBatchHistory { get; set; }
            public bool HasConflict { get; set; }
            public string Status { get; set; } = "";
        }

        private sealed class MigrationLogRow
        {
            public string Category { get; }
            public string Source { get; }
            public string Destination { get; }
            public string Action { get; }
            public string Details { get; }
            public MigrationLogRow(string category, string source, string destination, string action, string details)
            {
                Category = category; Source = source; Destination = destination; Action = action; Details = details;
            }
        }
    }
}
