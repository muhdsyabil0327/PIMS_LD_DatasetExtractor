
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
        Console.Title = "PIMS - LD Dataset Extraction Tool V2";

        Console.WriteLine("======================================");
        Console.WriteLine(" PIMS - LD DATASET EXTRACTION TOOL V2");
        Console.WriteLine("======================================");
        Console.WriteLine();

        Console.Write("Enter local image folder path: ");
        string rootPath = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(rootPath) ||
            !Directory.Exists(rootPath))
        {
            Console.WriteLine("ERROR: Invalid folder path.");
            Console.ReadLine();
            return;
        }

        List<string> imageFiles = new List<string>();
        List<string> folders = new List<string>();

        Stack<string> pendingFolders = new Stack<string>();
        pendingFolders.Push(rootPath);

        int scanErrors = 0;

        Console.WriteLine();
        Console.WriteLine("Scanning folders...");

        // STEP 1: SCAN ALL SUBFOLDERS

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

        // STEP 2: PREPARE CSV INVENTORY

        List<string> csvRows = new List<string>();

        csvRows.Add(
            "FileName,ImagePath,FileSizeKB,ModuleID," +
            "InspectionDate,InspectionTime," +
            "InspectionType,Channel,ProductionResult," +
            "Defect,ParseStatus"
        );

        int totalImages = imageFiles.Count;
        int ldImages = 0;
        int passCount = 0;
        int failCount = 0;
        int unmatchedCount = 0;
        int nonLdCount = 0;

        // STEP 3: FILENAME PATTERN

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

        // STEP 4: PROCESS EACH PNG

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
                parseStatus = "FileAccessError";
            }

            Match match =
                ldPattern.Match(nameWithoutExtension);

            if (match.Success)
            {
                moduleID = match.Groups["id"].Value;
                inspectionType = "LD_Ridge";

                string rawDate = match.Groups["date"].Value;
                string rawTime = match.Groups["time"].Value;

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
                }
                else
                {
                    parseStatus = "InvalidDateTime";
                    unmatchedCount++;
                }
            }
            else if (ldMarker.IsMatch(nameWithoutExtension))
            {
                inspectionType = "LD_Ridge";
                parseStatus = "LD_Ridge_Unparsed";
                unmatchedCount++;
            }
            else
            {
                nonLdCount++;
            }

            // STEP 5: CREATE CSV ROW
            // LDVariant removed

            string[] fields = {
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

            csvRows.Add(CreateCsvRow(fields));
        }

        // STEP 6: EXPORT CSV

        string reportFolder =
            @"C:\PIMS\Reports";

        Directory.CreateDirectory(reportFolder);

        string reportPath = Path.Combine(
            reportFolder,
            "LD_Image_Inventory_" +
            DateTime.Now.ToString("yyyyMMdd_HHmmss") +
            ".csv"
        );

        File.WriteAllLines(
            reportPath,
            csvRows,
            new UTF8Encoding(true)
        );

        // STEP 7: DISPLAY SUMMARY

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
        Console.WriteLine("==================================");

        Console.WriteLine();
        Console.WriteLine("CSV report saved:");
        Console.WriteLine(reportPath);

        Console.WriteLine();
        Console.WriteLine("Press ENTER to exit.");
        Console.ReadLine();
    }

    // CSV ESCAPING

    static string CreateCsvRow(string[] fields)
    {
        List<string> escaped = new List<string>();

        foreach (string field in fields)
        {
            string value = field ?? "";

            value = value.Replace("\"", "\"\"");

            escaped.Add("\"" + value + "\"");
        }

        return string.Join(",", escaped);
    }
}
