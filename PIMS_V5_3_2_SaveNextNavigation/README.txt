PIMS V5.3.2 - SAVE & NEXT NAVIGATION FIX
========================================

Project: PIMS_V5_3_2_SaveNextNavigation.csproj
Target: .NET 8.0 Windows Forms
Base: PIMS V5.3.1 Review Editing & CSV Migration + V5.2 Zoom/Pan + V5.1 CSV lock protection

FIX IN V5.3.2
-------------
1. Save & Next anchors navigation to the image that was saved, using its
   normalized ImagePath rather than relying on currentIndex after grid refresh.
2. After saving, it searches FORWARD from the current image in the loaded
   dataset order. It does not restart from the first row.
3. Completed records are skipped. The next actionable record is the first
   Pending or NeedsReview image after the current position.
4. If the current filter hides the next actionable image, the filter changes
   to All images so the highlighted row and preview stay synchronized.
5. When there are no more Pending/NeedsReview images after the current position,
   the dashboard stays on the saved image and reports that it did not wrap to
   the beginning of the list.
6. Grid refresh and programmatic row selection events are guarded so temporary
   SelectionChanged events cannot reset the saved starting position.

SAVE & NEXT EXAMPLE
-------------------
If the reviewer is on item 12, presses Save & Next, and items 13 and 14 are
Completed while item 15 is Pending, the dashboard saves item 12, skips items
13-14, and opens item 15. It will never jump back to item 2 as part of this
forward-navigation operation.

CSV / DATA PROTECTION
---------------------
- Uses the same master CSV path as earlier PIMS versions:
  C:\PIMS\Classification\LD_Image_Classification.csv
- Preserves V5.3.1 schema migration, ResultReviewStatus, edit workflow, and
  CSV load-lock protection.
- Keeps V5.2 image zoom, zoom-out, wheel zoom, pan, Fit and 100% controls.
- Does not change, move, or delete any raw PNG images.
- Does not introduce teaching dataset export or daily server batch import.

HOW TO ADD TO THE EXISTING SOLUTION
-----------------------------------
1. Keep V5.0, V5.1, V5.2, V5.3 and V5.3.1 folders unchanged as checkpoints.
2. Copy this folder into the PIMS_LD_DatasetExtractor repository.
3. In Visual Studio, right-click the Solution > Add > Existing Project.
4. Select PIMS_V5_3_2_SaveNextNavigation.csproj.
5. Right-click the V5.3.2 project > Set as Startup Project.
6. Close Excel or any other application using the master CSV before running.
7. Press F5 and verify the test cases below.

TEST CASES
----------
A. Select image 12. Ensure images 13-14 are Completed and image 15 is Pending.
   Click Save & Next. Expected: image 15 is selected.
B. Ensure image 13 is NeedsReview. Click Save & Next from image 12.
   Expected: image 13 is selected.
C. Set filter to Pending while the next actionable image is NeedsReview.
   Expected: filter changes to All images, then the NeedsReview image is selected.
D. Select a late image with no Pending/NeedsReview items after it. Click Save
   & Next. Expected: stays on the saved image and reports no forward item;
   it does not wrap to the top.
E. Open the master CSV in Excel and run V5.3.2. Expected: CSV lock protection
   blocks dataset loading/saving, as in V5.1. Close Excel and restart V5.3.2.
   Expected: saved classifications load normally.

IMPORTANT
---------
The project source has been prepared, but a Windows Forms build cannot be run
in this environment. Build and test it in Visual Studio on the Windows laptop
before committing to GitHub. Keep production images, CSV files, reports, and
company paths out of GitHub unless company policy authorizes sharing them.
