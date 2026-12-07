PIMS V5.5.5 - BATCH HISTORY DASHBOARD
====================================

BASE
----
Based on PIMS V5.5.4 - Filter Controls.
Target framework: .NET 8.0 Windows Forms.

CHANGES IN V5.5.5
-----------------
1. Replaced the Batch History button behavior that previously opened the
   history CSV in the default spreadsheet application.
2. Added an in-app Batch History dashboard using a Windows Forms DataGridView.
3. Added summary cards for total runs, successful, partial/warnings, and
   failed/action-required import runs.
4. Added search across import timestamp, batch date, machine type, source and
   destination folders, status, and source batch-folder name.
5. Added status filters: All statuses, Successful, Partial / warnings, Failed,
   and Action required.
6. Added selected-run details including source/destination paths, counts,
   warnings, copy results and file-log path.
7. Added Open Source Folder, Open Dataset Folder, Open File Log and Refresh.
8. The dashboard reads the existing batch-history CSV without changing its
   schema or writing to it. It supports read access using FileShare.ReadWrite
   and does not launch Excel for the main history view.
9. Every CSV row remains a separate import run. Repeated imports of the same
   source folder are intentionally visible as separate attempts for auditability.
10. Existing import behavior, classification CSV, batch selector, image review,
    Save & Next, teaching export and raw images are retained from V5.5.4.

DATA LOCATIONS (UNCHANGED)
-------------------------
Batch history CSV: C:\PIMS\Reports\LD_Batch_Import_History.csv
Master classification CSV: C:\PIMS\Classification\LD_Image_Classification.csv
Raw dataset: C:\PIMS\Dataset\LD_Ridge
Curated dataset: C:\PIMS\CuratedDataset
Import logs and reports: C:\PIMS\Reports

USAGE
-----
1. Add this project to the existing Visual Studio solution using Add > Existing Project.
2. Set PIMS_V5_5_5_BatchHistoryDashboard as Startup Project.
3. Close any program editing the master classification CSV.
4. Build and run in Visual Studio on the Coherent laptop.
5. Click Batch History on the main toolbar to view import history in-app.
6. Use Refresh to reload records after another import operation has completed.
7. Select a row to view its details. Use the folder buttons to open recorded paths.

SAFETY / VALIDATION
-------------------
- This version does not migrate or move any files or folders.
- It does not modify the batch-history CSV.
- It does not change the master classification CSV or image paths.
- Missing/unavailable network paths are reported; they are not treated as data loss.
- The File Log button may open a CSV using the Windows default application; the
  Batch History itself is displayed inside PIMS.
- This project was prepared in a non-Windows environment and could not be built
  here because the .NET SDK / Windows Forms build environment is unavailable.
  Build and test in Visual Studio on the Coherent laptop before committing or
  using it with production data. Keep the previous V5.5.4 project as a checkpoint.
