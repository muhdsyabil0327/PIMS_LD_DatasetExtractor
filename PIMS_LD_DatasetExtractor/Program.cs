
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Globalization;

class Program
{
    static void Main()
    {
        Console.Title = "PIMS - LD Dataset Extraction Tool V3";

        Console.WriteLine("======================================");
        Console.WriteLine(" PIMS - LD DATASET EXTRACTION TOOL V3");
        Console.WriteLine("======================================");
        Console.WriteLine();

        // STEP 1: SOURCE FOLDER

        Console.Write("Enter source image folder path: ");
        string inputPath = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(inputPath) ||
            !Directory.Exists(inputPath))
        {
            Console.WriteLine("ERROR: Invalid source folder path.");
            Console.ReadLine();
            return;
        }

        string sourceRoot = Path.GetFullPath(inputPath);

        // STEP 2: DESTINATION FOLDER

        string destinationRoot =
            @"C:\PIMS\Dataset\LD_Ridge";

        string reportFolder =
            @"C:\PIMS\Reports";

        string sourcePrefix =
            sourceRoot.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar
            ) + Path.DirectorySeparatorChar;

        string destinationFullPath =
            Path.GetFullPath(destinationRoot);

        // Prevent scanning the destination recursively.

        if (destinationFullPath.Equals(
                sourceRoot,
                StringComparison.OrdinalIgnoreCase) ||
            destinationFullPath.StartsWith(
                sourcePrefix,
                StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine();
            Console.WriteLine(
                "ERROR: Destination folder is inside source folder."
            );
            Console.WriteLine(
                "Please use a separate source folder."
            );
            Console.ReadLine();
            return;
        }

        try
        {
            Directory.CreateDirectory(destinationRoot);
            Directory.CreateDirectory(reportFolder);
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERROR creating output folders:");
            Console.WriteLine(ex.Message);
            Console.ReadLine();
            return;
        }

        // STEP 3: SCAN ALL SOURCE SUBFOLDERS

        List<string> imageFiles = new List<string>();
        List<string> folders = new List<string>();

        Stack<string> pendingFolders = new Stack<string>();
        pendingFolders.Push(sourceRoot);

        int scanErrors = 0;

        Console.WriteLine();
        Console.WriteLine("Scanning source folders...");

        while (pendingFolders.Count > 0)
        {
            string currentFolder = pendingFolders.Pop();

            folders.Add(currentFolder);

            try
            {
                string[] files =
                    Directory.GetFiles(currentFolder);

                foreach (string file in files)
                {
                    if (Path.GetExtension(file).Equals(
                        ".png",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        imageFiles.Add(file);
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                scanErrors++;
            }
            catch (IOException)
            {
                scanErrors++;
            }

            try
            {
                string[] subfolders =
                    Directory.GetDirectories(currentFolder);

                foreach (string folder in subfolders)
                {
                    pendingFolders.Push(folder);
                }
            }
            catch (UnauthorizedAccessException)
            {
                scanErrors++;
            }
            catch (IOException)
            {
                scanErrors++;
            }
        }

        Console.WriteLine("Scanning completed.");
        Console.WriteLine();

        // STEP 4: PREPARE CSV REPORTS

        List<string> inventoryRows =
            new List<string>();

        inventoryRows.Add(
            "FileName,ImagePath,FileSizeKB,ModuleID," +
            "InspectionDate,InspectionTime," +
            "InspectionType,Channel,ProductionResult," +
            "Defect,ParseStatus"
        );

        List<string> extractionRows =
            new List<string>();

        extractionRows.Add(
            "FileName,SourcePath,DestinationPath," +
            "FileSizeKB,CopyStatus,ErrorMessage"
        );

        // STEP 5: COUNTERS

        int totalImages = imageFiles.Count;
        int ldImages = 0;
        int passCount = 0;
        int failCount = 0;
        int unmatchedCount = 0;
        int nonLdCount = 0;

        int copiedCount = 0;
        int existingCount = 0;
        int copyFailedCount = 0;

        // STEP 6: FILENAME PATTERNS

        Regex ldPattern = new Regex(
            @"^(?<id>.+?)_(?<date>\d{8})_" +
            @"(?<time>\d{6})_LD_Ridge_" +
            @"(?<channel>CH\d+)_" +
            @"(?<result>PASS|FAIL)" +
            @"(?:-(?<defect>.*?))?_Raw$",
            RegexOptions.IgnoreCase
        );

        Regex ldMarker = new Regex(
            @"_LD_Ridge_",
            RegexOptions.IgnoreCase
        );

        // STEP 7: PROCESS IMAGES

        Console.WriteLine("Processing images...");

        foreach (string imagePath in imageFiles)
        {
            string fileName =
                Path.GetFileName(imagePath);

            string nameWithoutExtension =
                Path.GetFileNameWithoutExtension(imagePath);

            string moduleID = "";
            string inspectionDate = "";
            string inspectionTime = "";
            string inspectionType = "";
            string channel = "";
            string productionResult = "";
            string defect = "";

            string parseStatus = "Non-LD";

            long fileSizeKB = 0;

            try
            {
                FileInfo info = new FileInfo(imagePath);
                fileSizeKB = info.Length / 1024;
            }
            catch
            {
                // File size unavailable.
                // Parsing and copy will still be attempted.
            }

            Match match =
                ldPattern.Match(nameWithoutExtension);

            if (match.Success)
            {
                moduleID = match.Groups["id"].Value;
                inspectionType = "LD_Ridge";

                string rawDate =
                    match.Groups["date"].Value;

                string rawTime =
                    match.Groups["time"].Value;

                DateTime parsedDate;

                if (DateTime.TryParseExact(
                    rawDate + rawTime,
                    "yyyyMMddHHmmss",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out parsedDate))
                {
                    inspectionDate =
                        parsedDate.ToString("yyyy-MM-dd");

                    inspectionTime =
                        parsedDate.ToString("HH:mm:ss");

                    channel =
                        match.Groups["channel"].Value.ToUpper();

                    productionResult =
                        match.Groups["result"].Value.ToUpper();

                    defect =
                        match.Groups["defect"].Value;

                    if (productionResult == "PASS")
                        passCount++;

                    else if (productionResult == "FAIL")
                        failCount++;

                    ldImages++;
                    parseStatus = "Matched";

                    // STEP 8: COPY MATCHED LD IMAGE

                    string relativePath =
                        imagePath.Substring(sourcePrefix.Length);

                    string destinationPath =
                        Path.Combine(
                            destinationRoot,
                            relativePath
                        );

                    string copyStatus = "";
                    string errorMessage = "";

                    try
                    {
                        string destinationDirectory =
                            Path.GetDirectoryName(destinationPath);

                        Directory.CreateDirectory(
                            destinationDirectory
                        );

                        if (File.Exists(destinationPath))
                        {
                            // Never overwrite existing files.

                            copyStatus = "Skipped_AlreadyExists";
                            existingCount++;

                            errorMessage =
                                "Destination file already exists. " +
                                "Original destination was not overwritten.";
                        }
                        else
                        {
                            File.Copy(
                                imagePath,
                                destinationPath,
                                false
                            );

                            copyStatus = "Copied";
                            copiedCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        copyStatus = "CopyFailed";
                        errorMessage = ex.Message;

                        copyFailedCount++;
                    }

                    // STEP 9: EXTRACTION LOG

                    string[] extractionFields = {
                        fileName,
                        imagePath,
                        destinationPath,
                        fileSizeKB.ToString(),
                        copyStatus,
                        errorMessage
                    };

                    extractionRows.Add(
                        CreateCsvRow(extractionFields)
                    );
                }
                else
                {
                    parseStatus = "InvalidDateTime";
                    unmatchedCount++;

                    AddSkippedExtraction(
                        extractionRows,
                        fileName,
                        imagePath,
                        fileSizeKB,
                        "Skipped_Unparsed",
                        "Invalid date or time in filename."
                    );
                }
            }
            else if (ldMarker.IsMatch(nameWithoutExtension))
            {
                inspectionType = "LD_Ridge";
                parseStatus = "LD_Ridge_Unparsed";
                unmatchedCount++;

                AddSkippedExtraction(
                    extractionRows,
                    fileName,
                    imagePath,
                    fileSizeKB,
                    "Skipped_Unparsed",
                    "LD_Ridge filename did not match expected pattern."
                );
            }
            else
            {
                nonLdCount++;
            }

            // STEP 10: INVENTORY CSV ROW

            string[] inventoryFields = {
                fileName,
                imagePath,
                fileSizeKB.ToString(),
                moduleID,
                inspectionDate,
                inspectionTime,
                inspectionType,
                channel,
                productionResult,
                defect,
                parseStatus
            };

            inventoryRows.Add(
                CreateCsvRow(inventoryFields)
            );
        }

        // STEP 11: EXPORT REPORTS

        string timestamp =
            DateTime.Now.ToString("yyyyMMdd_HHmmss");

        string inventoryPath = Path.Combine(
            reportFolder,
            "LD_Image_Inventory_" + timestamp + ".csv"
        );

        string extractionPath = Path.Combine(
            reportFolder,
            "LD_Extraction_Log_" + timestamp + ".csv"
        );

        try
        {
            File.WriteAllLines(
                inventoryPath,
                inventoryRows,
                new UTF8Encoding(true)
            );

            File.WriteAllLines(
                extractionPath,
                extractionRows,
                new UTF8Encoding(true)
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine();
            Console.WriteLine("ERROR exporting reports:");
            Console.WriteLine(ex.Message);
            Console.ReadLine();
            return;
        }

        // STEP 12: DISPLAY SUMMARY

        Console.WriteLine();
        Console.WriteLine("========== SCAN SUMMARY ==========");
        Console.WriteLine("Folders scanned: " + folders.Count);
        Console.WriteLine("Total PNG images: " + totalImages);
        Console.WriteLine("LD_Ridge matched: " + ldImages);
        Console.WriteLine("LD PASS: " + passCount);
        Console.WriteLine("LD FAIL: " + failCount);
        Console.WriteLine("LD unmatched: " + unmatchedCount);
        Console.WriteLine("Non-LD images: " + nonLdCount);
        Console.WriteLine("Scan errors: " + scanErrors);

        Console.WriteLine();
        Console.WriteLine("========== EXTRACTION SUMMARY ==========");
        Console.WriteLine("Images copied: " + copiedCount);
        Console.WriteLine("Existing files skipped: " + existingCount);
        Console.WriteLine("Copy failed: " + copyFailedCount);
        Console.WriteLine("========================================");

        Console.WriteLine();
        Console.WriteLine("Dataset destination:");
        Console.WriteLine(destinationRoot);

        Console.WriteLine();
        Console.WriteLine("Inventory report:");
        Console.WriteLine(inventoryPath);

        Console.WriteLine();
        Console.WriteLine("Extraction log:");
        Console.WriteLine(extractionPath);

        Console.WriteLine();
        Console.WriteLine("Press ENTER to exit.");
        Console.ReadLine();
    }

    // ADD UNPARSED LD IMAGE TO EXTRACTION LOG

    static void AddSkippedExtraction(
        List<string> rows,
        string fileName,
        string sourcePath,
        long fileSizeKB,
        string status,
        string errorMessage)
    {
        string[] fields = {
            fileName,
            sourcePath,
            "",
            fileSizeKB.ToString(),
            status,
            errorMessage
        };

        rows.Add(CreateCsvRow(fields));
    }

    // CSV ESCAPING

    static string CreateCsvRow(string[] fields)
    {
        List<string> escaped =
            new List<string>();

        foreach (string field in fields)
        {
            string value = field ?? "";

            value = value.Replace("\"", "\"\"");

            escaped.Add("\"" + value + "\"");
        }

        return string.Join(",", escaped);
    }
}
