PIMS V5.5.2 - UNIFIED TEACHING DATASET EXPORT
============================================

PROJECT
-------
Project file: PIMS_V5_5_2_UnifiedTeachingExport.csproj
Target: .NET 8.0 Windows Forms
Base: PIMS V5.5.1 - Export Preview & Filtering

PURPOSE
-------
V5.5.2 combines the separate top-level "Export Preview" and "Export Teaching
Dataset" buttons into one "Teaching Dataset Export" workspace.

The workspace opens one dialog containing:
- Live preview of eligible and excluded image records.
- Filters for view, verified result, filename result, LD type, batch,
  exclusion reason, and search.
- Export Filtered Eligible.
- Export All Eligible.
- Export Visible Exclusions CSV.

There is no longer a separate preview-only toolbar button or a second export
entry point. Users filter and inspect the records in the same window, then
choose the appropriate action without reopening another dialog.

WORKSPACE ACTIONS
-----------------
1. Export Filtered Eligible
   Copies only eligible records currently visible after all active filters.
   Example: choose View=Eligible only and Verified Result=FAIL, then click
   Export Filtered Eligible to copy the eligible reviewer-confirmed FAIL
   records in the selected batch/scope.

2. Export All Eligible
   Copies every eligible record in the selected batch/scope, ignoring the
   active filters. The workspace hint explicitly explains this behavior.

3. Export Visible Exclusions CSV
   Writes the currently visible excluded records and all applicable exclusion
   reasons to a CSV report. This writes a report only; it does not copy images.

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
for comparison with the original PASS/FAIL label parsed from the filename.
A record may have FilenameResult=PASS but VerifiedResult=FAIL.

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
- Preview/filtering does not copy or modify any images.
- Export Filtered Eligible uses only eligible records visible in the current
  filtered grid.
- Export All Eligible ignores filters but respects the selected batch/scope.
- Exclusion CSV export writes a report only; it does not copy images.
- Raw images are never moved, deleted, renamed, or overwritten.
- Existing destination files are SHA-256 checked. Identical files are skipped;
  different-content conflicts are not overwritten.
- One export log row is written per destination copy operation. Multi-defect
  images therefore have multiple destination log rows.
- ExportStatus is updated in the master classification CSV after copying.
- The export dialog refuses to open if the master classification CSV is
  unavailable or the current classification editor has unsaved changes.

FILES
-----
Master classification CSV:
  C:\PIMS\Classification\LD_Image_Classification.csv

Export logs and exclusion reports:
  C:\PIMS\Reports\

BUILD / TEST
------------
1. Add this project to the existing Visual Studio solution and set it as the
   Startup Project.
2. Close Excel or any other program using the master classification CSV.
3. Build and run on the Windows laptop.
4. Confirm the toolbar has one "Teaching Dataset Export" button and no separate
   "Export Preview" button.
5. Open the workspace and confirm preview, filters, the grid, and export actions
   are all visible in the same dialog.
6. Filter Verified Result=PASS and View=Eligible only. Confirm only eligible
   reviewer-confirmed PASS rows appear; test Export Filtered Eligible on a
   small approved batch.
7. Filter Verified Result=FAIL and View=Eligible only. Confirm only eligible
   reviewer-confirmed FAIL rows appear, including corrected filename labels.
8. Change View to Excluded only; test Exclusion Reason and Export Visible
   Exclusions CSV. Confirm no image copies occur from this action.
9. Use Export All Eligible and confirm it ignores filters but respects the
   selected batch/scope.
10. Test a FAIL image with multiple defects. It should create one copy per
    selected defect.
11. Repeat export and confirm identical destination files are skipped and
    different-content collisions are not overwritten.
12. Confirm raw images and existing classification records remain unchanged
    except for ExportStatus updates on successful export operations.

BUILD NOTE
----------
This Windows Forms project was prepared in a non-Windows environment and could
not be compiled here. Build and test it in Visual Studio on the Windows laptop
before committing or using it with production data.
