PIMS V5.5.3 - TEACHING DATASET FILTER & EXPORT
================================================

BASE
----
Based on the supplied PIMS V5.5.2 Unified Teaching Dataset Export source.
Target framework: .NET 8.0 Windows Forms.

CHANGES IN V5.5.3
-----------------
1. The top-level Show (All images / Pending / Completed / NeedsReview) control
   has been removed from the main Manual Image Review toolbar. The internal
   selector remains set to All images so the existing review navigation code
   continues to work.
2. The Teaching Dataset workspace is renamed
   "Teaching Dataset - Filter & Export".
3. Review Status filtering is now inside this workspace: All, Pending,
   Completed, NeedsReview.
4. Added Image Quality filtering: All, Usable, Blurry, OtherIssue, NeedsReview,
   Unassigned.
5. Added multi-select defect filtering. Selecting one or more defects returns
   records containing ANY selected defect (OR behavior).
6. Retained View (All images / Eligible only / Excluded only), Verified Result,
   Filename Result (comparison), LD Type, Batch and Search filters.
7. Removed the Exclusion Reason filter, Exclusion Reasons grid column,
   Export Visible Exclusions CSV action, and the separate Export All Eligible
   action. Internal exclusion rules remain in place for eligibility calculations.
8. There is one export action: Export Eligible. It copies only eligible records
   visible after all active filters are applied. To include all eligible records
   in the selected scope, set filters to All and View to All images (or Eligible
   only), then use Export Eligible.

FILTER BEHAVIOR
---------------
- Review Status and Manual Image Review are separate: filters in this export
  workspace do not change the main review workspace.
- Verified Result is the authoritative PASS/FAIL filter for teaching folders.
- Filename Result is retained as a comparison filter only.
- Defect multi-select uses OR logic: if BrokenWire and Contamination are both
  checked, a row is shown when either or both flags are true.
- Eligible / Excluded counts are recalculated for the current visible rows.
- Exclusion reasons are still computed internally to decide eligibility, but
  are not displayed or exported by this workspace.

EXPORT ELIGIBILITY
------------------
A source image remains eligible only when the existing V5.5.2 rules pass: source
file exists; LD Type is A/B; quality is Usable; ReviewStatus is Completed;
VerifiedResult is PASS/FAIL; ResultReviewStatus is Confirmed/Corrected/ManuallySet;
a valid BatchDate exists; and FAIL has at least one selected defect.

Export Eligible copies only visible eligible source records. For FAIL records,
one source image can be copied to more than one defect destination. Source images
are never moved, deleted, renamed, or overwritten. Existing destination content
is SHA-256 checked; identical content is skipped and different content is not
overwritten. The master CSV ExportStatus update and detailed export log remain.

DATA LOCATIONS
--------------
Master CSV: C:\PIMS\Classification\LD_Image_Classification.csv
Curated root: C:\PIMS\CuratedDataset
Export log: C:\PIMS\Reports

IMPORTANT
---------
This project was edited in a non-Windows environment and could not be compiled
here because the .NET SDK / Windows Forms build environment is unavailable.
Build and test in Visual Studio on the Coherent laptop before committing or using
production data. Keep the previous V5.5.2 project and master CSV backup.
