PIMS V5.4 - DAILY BATCH MANAGEMENT
==================================

Project: PIMS_V5_4_DailyBatchManagement.csproj
Target: .NET 8.0 Windows Forms
Base: PIMS V5.3.2 Save & Next Navigation + CSV safety + review editing/schema migration + Zoom/Pan

PURPOSE
-------
Import one completed production day folder (or one batch folder inside that day)
from the production network share. PIMS scans recursively, previews the batch,
then copies only PNG files whose filenames contain "_LD_Ridge_" into the local
PIMS dataset. Original server files are never moved or deleted.

SOURCE FOLDER SELECTION
-----------------------
Use the "Import New Batch" button.
Select exactly ONE day folder in the machine/year/month/day hierarchy, e.g.:

  <network share>\<MachineType>\2026\12\03

or select one batch folder below that day, e.g.:

  <network share>\<MachineType>\2026\12\03\20261203_BBLC-G1

Do NOT select a machine, year, or month folder. The selected day folder can
contain one or multiple batch subfolders; recursive scan will include them.

PIMS extracts MachineType from the directory immediately above the year folder,
and the production date from the YYYY\MM\DD directory levels. If that hierarchy
is unavailable, it can fall back to a single date found in the LD filenames.

IMPORT PREVIEW
--------------
Before copying, PIMS displays:
- Machine Type and production date
- Total PNG files
- LD_Ridge candidates
- Non-LD PNG files
- LD filename parse warnings
- Filename date mismatches
- Possible filename matches already in the local dataset
- Destination folder

Only filenames containing "_LD_Ridge_" are copied. Other PNG files are excluded.
If any source subfolder cannot be scanned, import is stopped to avoid silently
importing an incomplete batch.

LOCAL DESTINATION STRUCTURE
---------------------------
New imports use:

  C:\PIMS\Dataset\LD_Ridge\<MachineType>\YYYY\MM\DD\<batch folders>\...

If the user selects the day folder, subfolders beneath it are preserved. If the
user selects a batch folder, that batch folder name is retained in the destination.

The original images currently stored directly under C:\PIMS\Dataset\LD_Ridge
are not moved or reorganized. Dataset loading remains recursive, so existing
images and new dated folders appear together.

DUPLICATE / SAFE COPY BEHAVIOUR
-------------------------------
- An existing target path is skipped only when the source and destination can be
  validated as identical (matching size and either matching last-write time or
  matching SHA-256). PIMS never overwrites an existing target file.
- If a file with the same filename exists elsewhere in the local dataset, PIMS
  checks size and SHA-256. An identical existing image is reused rather than
  copied again. This protects the original flat 2 December dataset from being
  duplicated if that same batch is selected again.
- Same filename but different content is not treated as a duplicate; it can be
  copied into its dated/machine-specific destination path.
- New files are first copied to a temporary .pims_tmp file. PIMS checks source
  size and last-write time before and after copying, and compares the copied size.
  If the source changes during copy or sizes differ, the temporary copy is removed
  when possible and the file is recorded as CopyFailed.
- A repeat import of the same day/batch resumes: files already present are skipped
  and files that previously failed are attempted again.
- SHA-256 is calculated only for filename collisions or same-path files that need
  additional validation; it is not calculated for every image in every import.

MASTER CLASSIFICATION CSV
-------------------------
Master CSV:
  C:\PIMS\Classification\LD_Image_Classification.csv

V5.4 adds a MachineType column. Existing records without this column load with
MachineType = Unknown unless that information can be inferred from the new local
folder hierarchy. New imported records receive the MachineType detected from the
network folder. The CSV schema upgrade button can migrate the master file;
V5.4 creates a PreV54 backup before the first schema rewrite.

Before importing, close Excel or any program that may be using the master CSV.
PIMS checks that the master CSV can be accessed for writing before copying files.

After a successful import, PIMS adds new Pending records to the master CSV, reloads
the local dataset recursively, and selects the first imported Pending/NeedsReview
image when available. Existing classifications are retained.

LOGS
----
Batch history:
  C:\PIMS\Reports\LD_Batch_Import_History.csv

Per-file import log:
  C:\PIMS\Reports\LD_Batch_Import_FileLog_YYYYMMDD_HHMMSS_fff.csv

Scan error log (only if a source scan is incomplete):
  C:\PIMS\Reports\LD_Batch_Import_ScanErrors_YYYYMMDD_HHMMSS_fff.csv

The Batch History button opens the history CSV. Close it in Excel before a future
import if Excel holds the file open.

IMPORTANT SAFETY NOTES
---------------------
- Test with a small completed day folder first, not a live folder that production
  is actively writing to.
- Do not re-import the original 2 December batch just to test V5.4; it is already
  present in the legacy flat dataset. The filename + SHA-256 duplicate check should
  protect it, but use a new batch or a small approved test folder for the first run.
- Check the preview date, MachineType, candidate count, filename date mismatches,
  and existing filename matches before confirming import.
- A non-zero filename date mismatch count should be investigated before proceeding.
- Source files are only read and copied. They are never moved or deleted.
- Do not upload production images, classification CSVs, import logs, reports, or
  internal server paths to GitHub unless company policy explicitly authorizes it.
- Keep the existing V5.0-V5.3.2 projects as historical checkpoints. Add this project
  as a new project in the existing Visual Studio solution.

TEST PLAN
---------
1. Build and run the V5.4 project in Visual Studio on the Windows laptop.
2. Confirm the master CSV is not open in Excel.
3. Click Upgrade CSV Schema / Time if V5.4 reports that the MachineType column
   is missing. Confirm a PreV54 backup is created before the schema rewrite.
4. Select a small completed test day folder from the network share.
5. Confirm the preview shows the expected MachineType and date.
6. Confirm only LD_Ridge candidates are copied; non-LD PNG files are not copied.
7. Confirm the destination has MachineType\YYYY\MM\DD\batch structure.
8. Confirm new records appear in the dashboard as Pending and the master CSV has
   MachineType populated for the imported records.
9. Import the same folder again. Expected: existing files are skipped, not overwritten.
10. Check that previous classifications remain unchanged.
11. Check Batch History and the per-file import log.
12. Simulate/retry after a network interruption only with an approved test batch;
    rerun should skip completed files and retry missing ones.

BUILD NOTE
----------
The Windows Forms application cannot be built in this non-Windows environment.
Build and test it in Visual Studio on the Windows laptop before committing.
