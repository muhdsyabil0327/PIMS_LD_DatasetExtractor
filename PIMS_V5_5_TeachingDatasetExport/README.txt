PIMS V5.5 - TEACHING DATASET EXPORT
==================================

PROJECT
-------
Project file: PIMS_V5_5_TeachingDatasetExport.csproj
Target: .NET 8.0 Windows Forms
Base: PIMS V5.4.1 Batch-Based Image Review

PURPOSE
-------
V5.5 adds a preview-first export workflow to copy manually reviewed LD images
into separate Cognex teaching dataset folders. The raw dataset is never moved,
renamed, deleted, or overwritten.

EXPORT ELIGIBILITY
------------------
A source image is exportable only when all conditions below are met:
1. Source image file exists.
2. LDType is LD_Type_A or LD_Type_B.
3. ImageQuality is Usable.
4. ReviewStatus is Completed.
5. VerifiedResult is PASS or FAIL.
6. ResultReviewStatus is Confirmed, Corrected, or ManuallySet.
7. A valid BatchDate is available.
8. For FAIL, at least one defect must be selected.

PASS images are copied into the PASS folder.
FAIL images are copied once per selected defect. A single source image with
multiple selected defects is therefore copied to multiple defect folders.
Each source image retains one classification record in the master CSV.

DESTINATION STRUCTURE
---------------------
C:\PIMS\CuratedDataset\
  LD_Type_A\
    PASS\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>
    FAIL\
      BrokenWire\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>
      ChippingCrack\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>
      Contamination\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>
  LD_Type_B\
    PASS\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>
    FAIL\
      BrokenWire\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>
      ChippingCrack\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>
      Contamination\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>

BATCH SCOPE
-----------
- When a specific batch is selected, Preview/Export applies only to that batch.
- When "All batches (view only)" is selected, Preview/Export explicitly applies
to all images currently loaded in the local dataset root.
- The preview and confirmation dialog display the chosen scope before copying.

BUTTONS
-------
Export Preview:
- Shows the eligible image count, planned copy operations, destination breakdown,
  and exclusion reasons. It does not copy files or update ExportStatus.

Export Teaching Dataset:
- Builds the same preview, asks for confirmation, then copies eligible images.
- It does not move or delete raw source images.

DUPLICATE / OVERWRITE PROTECTION
--------------------------------
- If a destination already exists and SHA-256 matches the source, the operation
  is recorded as Skipped_AlreadyExists_Validated.
- If the destination exists but the content differs, it is recorded as
  Conflict_ExistingDifferentContent. The destination is not overwritten.
- New files are first copied to a unique temporary file in the destination
  folder. File length, source write time, and SHA-256 are checked before the
  temporary file is moved into its final destination.

EXPORT LOG
----------
A new per-run CSV is created under:
  C:\PIMS\Reports\LD_Teaching_Export_Log_YYYYMMDD_HHMMSS_fff.csv

There is one log row per destination copy operation. This is intentional:
a source image with two defects has two separate destination operations/log rows.

MASTER CLASSIFICATION CSV
-------------------------
The existing master CSV remains:
  C:\PIMS\Classification\LD_Image_Classification.csv

No new schema column is required. Existing ExportStatus is updated per source
image to one of:
- Exported
- PartiallyExported
- ExportConflict
- CopyFailed

A source record is marked Exported when every destination operation was either
Copied or Skipped_AlreadyExists_Validated. The per-run export log is the detailed
record for each defect destination.

If export copies finish but ExportStatus cannot be saved to the master CSV,
the user is warned. The export log remains available, and a retry is safe:
identical destination files will be skipped and different-content collisions
will not be overwritten.

SAFETY
------
- Close Excel or any other program using the master CSV before running export.
- PIMS checks master CSV writability before starting copy operations.
- Raw images are read-only inputs from the export workflow.
- No files are deleted or moved.
- Never upload production images, the master classification CSV, export logs,
  reports, or internal server paths to GitHub unless company policy explicitly
  authorizes it.

RECOMMENDED TEST PLAN
--------------------
1. Add this project to the existing Visual Studio solution and set it as the
   Startup Project.
2. Close Excel if it has the master classification CSV open.
3. Build and run on the Windows laptop.
4. Confirm the new Export Preview and Export Teaching Dataset buttons appear.
5. Select one test batch and run Export Preview. Confirm only that batch is in
   scope and the eligible/excluded counts make sense.
6. Select All batches (view only) and run Export Preview. Confirm it explicitly
   reports All loaded batches.
7. Use a small approved test batch containing representative examples:
   Type A PASS, Type B PASS, Type A FAIL with one defect, Type B FAIL with two or
   three defects, and examples that must be excluded (Blurry, NonTarget,
   Unknown, Pending, NeedsReview).
8. Confirm only eligible images are copied and each FAIL defect gets a copy in
   its matching defect folder.
9. Confirm a multi-defect source image is logged once per defect destination.
10. Run the same export again. Identical destination files should be skipped;
    no existing destination should be overwritten.
11. Inspect the per-run export log and confirm copy statuses and destination
    paths.
12. Reopen PIMS and confirm ExportStatus values are still present in the master
    CSV. Confirm raw images and existing classification fields remain unchanged.

BUILD NOTE
----------
This Windows Forms project was prepared from the V5.4.1 source. It could not be
built in the current non-Windows environment. Build and test it in Visual Studio
on the Windows laptop before committing or using it with production data.
