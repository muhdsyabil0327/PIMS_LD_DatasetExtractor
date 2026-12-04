
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using static System.Net.Mime.MediaTypeNames;

class Program
{
    private const string DATASET_ROOT =
        @"C:\PIMS\Dataset\LD_Ridge";

    private const string REPORT_ROOT =
        @"C:\PIMS\Reports";

    private const int EXPECTED_PNG_COUNT = 6859;

    // true = calculate SHA-256 to detect identical file contents.
    // Set false to skip content-based duplicate checking.
    private const bool CALCULATE_SHA256 = true;

    static void Main()
    {
        Console.Title = "PIMS V4 - Dataset Verification";

        Console.WriteLine("========================================");
        Console.WriteLine(" PIMS V4 - DATASET VERIFICATION");
        Console.WriteLine("========================================");

        if (!Directory.Exists(DATASET_ROOT))
        {
            Console.WriteLine("ERROR: Dataset folder not found:");
            Console.WriteLine(DATASET_ROOT);
            Console.ReadLine();
            return;
        }

        Directory.CreateDirectory(REPORT_ROOT);

        List<string> files = new List<string>();
        List<string> scanErrors = new List<string>();

        Console.WriteLine("\nScanning dataset folder...");

        CollectPngFiles(DATASET_ROOT, files, scanErrors);

        files.Sort(StringComparer.OrdinalIgnoreCase);

        Console.WriteLine("PNG files found: " + files.Count);
        Console.WriteLine("\nVerifying images...");

        List<VerificationRecord> records =
            new List<VerificationRecord>();

        int processed = 0;

        foreach (string filePath in files)
        {
            VerificationRecord record = new VerificationRecord();

            record.FileName = Path.GetFileName(filePath);
            record.FullPath = filePath;
            record.RelativePath = GetRelativePath(
                DATASET_ROOT, filePath);

            // Check file size.
            try
            {
                FileInfo info = new FileInfo(filePath);
                record.FileSizeBytes = info.Length;
                record.FileSizeKB = info.Length / 1024.0;
            }
            catch (Exception ex)
            {
                AddError(record, "File information: " + ex.Message);
            }

            // Check whether the image can be opened and decoded.
            try
            {
                if (record.FileSizeBytes <= 0)
                {
                    throw new InvalidDataException(
                        "File is empty or has zero size.");
                }

                using (System.Drawing.Image image =
                    System.Drawing.Image.FromFile(filePath))
                {
                    if (image.RawFormat.Guid !=
                        System.Drawing.Imaging.ImageFormat.Png.Guid)
                    {
                        throw new InvalidDataException(
                            "File extension is PNG, but actual format is not PNG.");
                    }

                    record.Width = image.Width;
                    record.Height = image.Height;

                    using (System.Drawing.Bitmap decoded =
                           new System.Drawing.Bitmap(image))
                    {
                        decoded.GetPixel(0, 0);
                    }
                }

                record.ImageStatus = "Readable";
            }
            catch (Exception ex)
            {
                record.ImageStatus = "Unreadable";
                AddError(record, "Image check: " + ex.Message);
            }

            // Calculate SHA-256 for content-based duplicate checking.
            if (CALCULATE_SHA256)
            {
                try
                {
                    using (SHA256 sha = SHA256.Create())
                    using (FileStream stream = new FileStream(
                        filePath,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.Read))
                    {
                        byte[] hash = sha.ComputeHash(stream);

                        record.SHA256 =
                            BitConverter.ToString(hash).Replace("-", "");
                    }

                    record.HashStatus = "Completed";
                }
                catch (Exception ex)
                {
                    record.HashStatus = "Failed";
                    AddError(record, "SHA-256 check: " + ex.Message);
                }
            }
            else
            {
                record.HashStatus = "NotChecked";
            }

            record.DuplicateFileName = "No";
            record.DuplicateContent = "No";

            record.VerificationStatus =
                record.ImageStatus == "Readable"
                ? "Verified"
                : "Review";

            records.Add(record);

            processed++;

            if (processed % 100 == 0 || processed == files.Count)
            {
                Console.WriteLine(
                    "Processed: " + processed + " / " + files.Count);
            }
        }

        // Detect duplicate filenames.
        var duplicateNameGroups = records
            .GroupBy(r => r.FileName, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1);

        int duplicateNameGroupCount = 0;

        foreach (var group in duplicateNameGroups)
        {
            duplicateNameGroupCount++;

            foreach (VerificationRecord record in group)
            {
                record.DuplicateFileName = "Yes";
            }
        }

        // Detect identical file contents using SHA-256.
        int duplicateContentGroupCount = 0;

        if (CALCULATE_SHA256)
        {
            var duplicateContentGroups = records
                .Where(r => !string.IsNullOrEmpty(r.SHA256))
                .GroupBy(r => r.SHA256, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1);

            foreach (var group in duplicateContentGroups)
            {
                duplicateContentGroupCount++;

                foreach (VerificationRecord record in group)
                {
                    record.DuplicateContent = "Yes";
                }
            }
        }

        // Create verification report.
        string timestamp =
            DateTime.Now.ToString("yyyyMMdd_HHmmss");

        string reportPath = Path.Combine(
            REPORT_ROOT,
            "LD_Dataset_Verification_" + timestamp + ".csv");

        WriteVerificationReport(reportPath, records);

        // Write folder scan errors separately, if any.
        string scanErrorPath = "";

        if (scanErrors.Count > 0)
        {
            scanErrorPath = Path.Combine(
                REPORT_ROOT,
                "LD_Dataset_ScanErrors_" + timestamp + ".csv");

            List<string> errorLines = new List<string>();
            errorLines.Add("ScanError");

            foreach (string error in scanErrors)
            {
                errorLines.Add(Csv(error));
            }

            File.WriteAllLines(
                scanErrorPath,
                errorLines,
                new UTF8Encoding(true));
        }

        // Summary.
        int readableCount =
            records.Count(r => r.ImageStatus == "Readable");

        int unreadableCount =
            records.Count(r => r.ImageStatus == "Unreadable");

        int hashFailedCount =
            records.Count(r => r.HashStatus == "Failed");

        int duplicateNameRows =
            records.Count(r => r.DuplicateFileName == "Yes");

        int duplicateContentRows =
            records.Count(r => r.DuplicateContent == "Yes");

        Console.WriteLine("\n========================================");
        Console.WriteLine(" DATASET VERIFICATION SUMMARY");
        Console.WriteLine("========================================");

        Console.WriteLine("PNG files found: " + files.Count);
        Console.WriteLine("Expected PNG count: " + EXPECTED_PNG_COUNT);

        Console.WriteLine(
            "Count check: " +
            (files.Count == EXPECTED_PNG_COUNT ? "MATCH" : "MISMATCH"));

        Console.WriteLine("Readable images: " + readableCount);
        Console.WriteLine("Unreadable images: " + unreadableCount);

        Console.WriteLine(
            "Duplicate filename groups: " + duplicateNameGroupCount);

        Console.WriteLine(
            "Rows with duplicate filenames: " + duplicateNameRows);

        Console.WriteLine(
            "Duplicate content groups: " + duplicateContentGroupCount);

        Console.WriteLine(
            "Rows with duplicate content: " + duplicateContentRows);

        Console.WriteLine("SHA-256 failures: " + hashFailedCount);
        Console.WriteLine("Folder scan errors: " + scanErrors.Count);

        Console.WriteLine("\nVerification report:");
        Console.WriteLine(reportPath);

        if (scanErrorPath != "")
        {
            Console.WriteLine("\nScan error report:");
            Console.WriteLine(scanErrorPath);
        }

        Console.WriteLine("\nVerification completed.");
        Console.WriteLine("Press ENTER to exit.");
        Console.ReadLine();
    }

    private static void CollectPngFiles(
        string directory,
        List<string> files,
        List<string> errors)
    {
        try
        {
            foreach (string file in Directory.GetFiles(directory))
            {
                if (string.Equals(
                    Path.GetExtension(file),
                    ".png",
                    StringComparison.OrdinalIgnoreCase))
                {
                    files.Add(file);
                }
            }
        }
        catch (Exception ex)
        {
            errors.Add(directory + " | " + ex.Message);
        }

        try
        {
            foreach (string subDirectory in
                Directory.GetDirectories(directory))
            {
                CollectPngFiles(subDirectory, files, errors);
            }
        }
        catch (Exception ex)
        {
            errors.Add(directory + " | " + ex.Message);
        }
    }

    private static string GetRelativePath(
        string root,
        string fullPath)
    {
        string normalizedRoot =
            root.TrimEnd(Path.DirectorySeparatorChar,
                         Path.AltDirectorySeparatorChar);

        return fullPath.Substring(normalizedRoot.Length)
            .TrimStart(Path.DirectorySeparatorChar,
                       Path.AltDirectorySeparatorChar);
    }

    private static void WriteVerificationReport(
        string reportPath,
        List<VerificationRecord> records)
    {
        List<string> lines = new List<string>();

        lines.Add(
            "FileName,RelativePath,FullPath,FileSizeBytes," +
            "FileSizeKB,Width,Height,ImageStatus,SHA256," +
            "HashStatus,DuplicateFileName,DuplicateContent," +
            "VerificationStatus,ErrorMessage");

        foreach (VerificationRecord r in records)
        {
            string line = string.Join(",",
                Csv(r.FileName),
                Csv(r.RelativePath),
                Csv(r.FullPath),
                Csv(r.FileSizeBytes.ToString()),
                Csv(r.FileSizeKB.ToString(
                    "0.00", CultureInfo.InvariantCulture)),
                Csv(r.Width.ToString()),
                Csv(r.Height.ToString()),
                Csv(r.ImageStatus),
                Csv(r.SHA256),
                Csv(r.HashStatus),
                Csv(r.DuplicateFileName),
                Csv(r.DuplicateContent),
                Csv(r.VerificationStatus),
                Csv(r.ErrorMessage));

            lines.Add(line);
        }

        File.WriteAllLines(
            reportPath,
            lines,
            new UTF8Encoding(true));
    }

    private static string Csv(string value)
    {
        if (value == null)
            value = "";

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static void AddError(
        VerificationRecord record,
        string message)
    {
        if (!string.IsNullOrEmpty(record.ErrorMessage))
        {
            record.ErrorMessage += " | ";
        }

        record.ErrorMessage += message;
    }
}

class VerificationRecord
{
    public string FileName = "";
    public string RelativePath = "";
    public string FullPath = "";

    public long FileSizeBytes = 0;
    public double FileSizeKB = 0;

    public int Width = 0;
    public int Height = 0;

    public string ImageStatus = "NotChecked";
    public string SHA256 = "";
    public string HashStatus = "NotChecked";

    public string DuplicateFileName = "No";
    public string DuplicateContent = "No";

    public string VerificationStatus = "Review";
    public string ErrorMessage = "";
}
