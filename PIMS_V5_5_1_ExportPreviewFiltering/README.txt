PIMS V5.5.1 - EXPORT PREVIEW & FILTERING
========================================

PROJECT
-------
Project file: PIMS_V5_5_TeachingDatasetExport.csproj
Target: .NET 8.0 Windows Forms
Base: PIMS V5.5 Teaching Dataset Export

PURPOSE
-------
V5.5.1 extends Export Preview so a reviewer can inspect eligible and excluded
images before copying. The preview supports filtering by reviewer-confirmed
PASS/FAIL, original filename PASS/FAIL, LD type, batch, exclusion reason, and
search text (filename, module ID, or path).

PREVIEW FILTERS
---------------
- View: All records, Eligible only, Excluded only.
- Verified Result: All, PASS, FAIL, Unknown / Pending.
- Filename Result: All, PASS, FAIL, Unknown.
- LD Type: All, LD_Type_A, LD_Type_B, NonTarget, Unknown, Unassigned.
- Batch: All batches in the selected scope or one batch.
- Exclusion reason: All reasons or one specific reason.
- Search: filename, module ID, channel, or image path.

PASS/FAIL FILTERING
-------------------
The Verified Result filter uses the reviewer-confirmed result and is the result
used for teaching folder destinations. Filename Result is a separate filter
that allows comparison with the original PASS/FAIL label parsed from the file
name. A record may have FilenameResult=PASS but VerifiedResult=FAIL.

EXPORT ACTIONS
--------------
- Export Filtered Eligible: exports only eligible records visible after the
  current filters. Example: select Verified Result=FAIL and Eligible only to
  export only eligible FAIL images in the selected batch/scope.
- Export All Eligible: exports every eligible record in the selected scope,
  ignoring the current filters.
- Export Visible Exclusions CSV: writes the currently visible excluded records
  and all detected exclusion reasons to a separate CSV report. This does not
  modify the master classification CSV or copy images.

EXCLUSION REASONS
-----------------
All applicable exclusion reasons are collected for each record, rather than
only the first reason. A record can therefore match more than one reason filter.
Reason counts may overlap and can sum to more than the number of excluded
records. This is intentional.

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
multiple selected defects is copied to multiple defect folders.
Each source image retains one classification record in the master CSV.

DESTINATION STRUCTURE
---------------------
C:\PIMS\CuratedDataset\
  LD_Type_A\
    PASS\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>
    FAIL\BrokenWire\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>
    FAIL\ChippingCrack\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>
    FAIL\Contamination\<MachineType>\YYYY\MM\DD\<BatchFolder>\<FileName>
  LD_Type_B\
    Same folder layout as LD_Type_A.

SAFETY
------
- Export Filtered Eligible exports only the eligible source records currently
  visible in the preview grid.
- Export All Eligible ignores filters and exports all eligible records in the
  selected batch/scope.
- Exclusion CSV export writes a separate report only; it does not copy images.
- Raw images are never moved, deleted, renamed, or overwritten.
- Existing destination files are SHA-256 checked. Identical files are skipped;
  different-content conflicts are not overwritten.
- One export log row is written per destination copy operation. Multi-defect
  images therefore have multiple destination log rows.
- ExportStatus is updated in the master classification CSV after copying.

FILES
-----
Master classification CSV:
  C:\PIMS\Classification\LD_Image_Classification.csv

Export logs and exclusion reports:
  C:\PIMS\Reports\

BUILD / TEST
------------
1. Add the project to the existing Visual Studio solution and set it as the
   Startup Project.
2. Close Excel or any other program using the master CSV.
3. Build and run on the Windows laptop.
4. Open Export Preview and verify the totals and visible records.
5. Filter Verified Result=PASS. Confirm that Verified=PASS rows are shown.
6. Filter Verified Result=FAIL. Confirm that Verified=FAIL rows are shown,
   including rows whose FilenameResult may differ.
7. Change View to Excluded only and filter by an exclusion reason.
8. Export Visible Exclusions CSV and inspect its records and reasons.
9. Open the Export Teaching Dataset preview, select Eligible only and one
   result filter, then use Export Filtered Eligible on a small approved test
   batch. Confirm only the filtered eligible records are copied.
10. Use Export All Eligible and confirm it ignores filters but respects the
    selected batch/scope.
11. Test a FAIL image with two or three defects. It should create one copy
    operation per selected defect.
12. Repeat export and confirm identical destination files are skipped and
    different-content collisions are not overwritten.
13. Confirm raw images and existing classification data remain unchanged
    except for ExportStatus updates on exported source records.

BUILD NOTE
----------
This Windows Forms project was prepared in a non-Windows environment and could
not be compiled here. Build and test it in Visual Studio on the Windows laptop
before committing or using it with production data.
