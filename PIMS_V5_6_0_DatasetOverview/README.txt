PIMS V5.6.0 - Dataset Overview
================================

Base
----
This project carries forward the PIMS V5.5.6 source package and adds the
V5.6.0 read-only Dataset Overview dashboard.

V5.6.0 changes
--------------
- Adds a "Dataset Overview" button to the main toolbar.
- Adds four summary cards: total classification records, LD Type A, LD Type B,
  and LD FAIL records.
- Adds dataset, LD type, verified-result, review-status, and image-quality
  breakdowns.
- Adds Broken Wire, Chipping Crack, and Contamination counts for FAIL records
  belonging to LD_Type_A or LD_Type_B.
- Shows percentages against total LD FAIL records. Defect categories are
  non-exclusive; one FAIL image can be counted in more than one category.
- Provides a Refresh button to read the latest saved CSV values.

Read-only and safety behaviour
------------------------------
- The dashboard opens C:\PIMS\Classification\LD_Image_Classification.csv for
  reading only. It does not call the PIMS CSV save or export routines.
- It does not modify, move, rename, delete, or copy Dataset or CuratedDataset
  image files.
- It does not change ImagePath values or create/modify classification rows.
- Statistics are calculated in memory from unique ImagePath records. If a
  duplicate ImagePath occurs, the latest CSV row is used, matching the main
  PIMS in-memory dictionary behaviour. Duplicate rows are reported separately.
- Rows without ImagePath are ignored and counted separately.
- ReviewStatus is recalculated using the same rules as the main PIMS loader.
- Image-file existence/readability verification is not part of V5.6.0; that is
  reserved for the later Dataset Quality Check stage.

CSV fields used
---------------
ImagePath, LDType, ImageQuality, VerifiedResult, BrokenWire,
ChippingCrack, Contamination

The project retains the existing V5.5.6 CSV schema and existing folders:
C:\PIMS\Classification\LD_Image_Classification.csv
C:\PIMS\Dataset\LD_Ridge
C:\PIMS\CuratedDataset

Build and run
-------------
1. Open PIMS_V5_6_0_DatasetOverview.csproj in Visual Studio.
2. Confirm the project targets net8.0-windows and Windows Forms.
3. Build the project.
4. Run with F5.
5. Click "Dataset Overview" in the main toolbar.
6. Confirm the summary cards and breakdowns load from the existing master CSV.
7. Click Refresh after making approved classification changes in PIMS.

Post-build test checklist
-------------------------
- Main PIMS window opens.
- Existing Manual Image Review remains available.
- Existing Batch History remains available.
- Existing Folder Organization remains available.
- Existing Teaching Dataset - Filter & Export remains available.
- Dataset Overview opens and displays counts.
- Refresh updates the counts after a saved classification change.
- Master CSV timestamp/content is not changed merely by opening or refreshing
  Dataset Overview.

Compatibility
-------------
The project uses .NET 8 Windows Forms. Build and runtime verification must be
performed in the user's Windows Visual Studio environment. This package was
checked for source integration and structural consistency, but it was not
compiled in this environment because the .NET SDK / Windows Forms toolchain is
not available here.

No production images, production classification CSV, company logs, or network
share paths are included in this source package.
