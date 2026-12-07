PIMS V5.4.1 - BATCH-BASED IMAGE REVIEW
======================================

Project: PIMS_V5_4_1_BatchBasedReview.csproj
Target: .NET 8.0 Windows Forms
Base: PIMS V5.4 Daily Batch Management + V5.3.2 Save Next + Zoom/Pan + CSV safety

PURPOSE
-------
V5.4.1 separates image review by production batch so a reviewer can work on one
production date/machine/batch folder at a time instead of reviewing all imported
images (for example, 2 Dec and 3 Dec together).

BATCH SELECTOR
--------------
A new Batch selector appears in the top toolbar.

- PIMS creates batch groups from the images currently loaded from the local dataset.
- The batch identity uses the destination folder hierarchy when available:
  MachineType\YYYY\MM\DD\[BatchFolder]\Image.png
- For the original legacy images stored directly under
  C:\PIMS\Dataset\LD_Ridge, the date is read from the filename and the group
  is labelled as a legacy root batch.
- If images are stored directly under the day folder without a batch subfolder,
  the group is labelled "Daily images".
- If the day folder contains multiple batch subfolders, each first-level folder
  below that day is shown as its own selectable batch.
- Batch options are sorted with the newest production date first.
- On first load PIMS selects the newest available batch automatically.
- After an import, PIMS attempts to select the imported batch automatically.
- The previous selected batch is retained when the dataset is reloaded and that
  batch still exists.

REVIEW SEPARATION
-----------------
The image grid, review counters, and selected-image position are scoped to the
selected batch. When changing the batch, the status filter resets to "All images"
so the new batch is visible from the start. Selecting the 3 Dec batch displays only that batch; selecting
2 Dec displays only the 2 Dec batch.

Save & Next searches only within the selected batch. It skips Completed records,
can move to Pending or NeedsReview records, does not wrap to the first row, and
will not jump to another date, machine, or batch folder. Previous/Next navigation
is also scoped to that batch.

Previous and Next navigation are also restricted to the selected batch.

ALL BATCHES MODE
----------------
"All batches (view only)" is available for an overall overview. It can show the
combined record list and totals, but classification/edit/save actions are
intentionally disabled in this mode. Select one specific batch before editing
or classifying images. This avoids accidentally running a manual review across
multiple production dates.

CLASSIFICATION AND CSV
----------------------
The same master classification CSV is retained:

  C:\PIMS\Classification\LD_Image_Classification.csv

No new CSV column is required for the selector. Existing metadata is used:
- BatchDate
- MachineType
- ImagePath

For nested V5.4 imports, ImagePath encodes the machine/date/batch-folder path.
For legacy flat records, BatchDate from the filename distinguishes the day.

Existing classifications are not reset when switching batches. Batch selection
is a view/navigation filter; it does not create a separate CSV or copy images.

IMPORT BEHAVIOUR
----------------
V5.4 import is retained. It still selects one production day folder or one batch
folder beneath it, recursively scans PNG files, and copies only filenames
containing "_LD_Ridge_". Source images are never moved or deleted.

After a successful import, the dataset reloads and the newly imported batch is
selected when the destination path can be identified. Existing classifications
remain in the shared master CSV.

RECOMMENDED TEST PLAN
--------------------
1. Keep the master CSV closed in Excel before starting PIMS.
2. Build and run this project in Visual Studio on the Windows laptop.
3. Confirm the Batch selector appears in the top toolbar.
4. Confirm the original 2 Dec legacy group appears separately.
5. Confirm the 3 Dec imported group appears separately with the expected
   MachineType and batch-folder label.
6. Select 2 Dec and confirm only 2 Dec images appear; note its count and review
   summary.
7. Select 3 Dec and confirm only 3 Dec images appear; note its count and review
   summary.
8. Select a specific batch, start from a middle Pending image, and use Save &
   Next. Confirm it skips Completed rows but never moves outside that batch.
9. Reach the last Pending/NeedsReview image in a batch. Save & Next should stay
   in that batch and display the no-more-reviewable-images message.
10. Select All batches. Confirm the list and totals show the combined dataset,
    but editing and Save buttons are disabled.
11. Switch between batches, close/reopen PIMS, and confirm classifications
    remain intact and the newest batch is selected on first load.
12. Import a small approved new batch. Confirm the newly imported batch is
    selected after reload and older classifications remain unchanged.

IMPORTANT NOTES
---------------
- V5.4.1 groups by machine, destination production date, and the first batch
  folder below the day folder when one exists. This is more specific than date
  alone and prevents different machines or named batch folders from merging.
- The original 2 Dec images may be stored flat in the legacy dataset. Those are
  grouped by their filename date under a "Legacy root" group.
- If the destination hierarchy is manually changed after import, the derived
  batch grouping may change because the selector uses ImagePath folder structure.
- Do not rename/move raw images while classification is ongoing; ImagePath is the
  stable record identity used to match saved classifications.
- Do not upload production images, classification CSVs, import logs, reports, or
  internal server paths to GitHub unless company policy explicitly authorizes it.

BUILD NOTE
----------
This Windows Forms project was prepared from the supplied V5.4 source. It could
not be built in the current non-Windows environment. Build and test it in Visual
Studio on the Windows laptop before committing or using it for production data.
