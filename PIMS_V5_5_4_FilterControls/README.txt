PIMS V5.5.4 - FILTER CONTROLS
================================

BASE
----
Based on PIMS V5.5.3 - Unified Teaching Dataset Filter & Export.
Target framework: .NET 8.0 Windows Forms.

CHANGES IN V5.5.4
-----------------
1. Added a dedicated Reset Filters button in Teaching Dataset - Filter & Export.
2. Reset Filters restores preview filters to their defaults:
   - View = All images
   - Review Status = All
   - Verified Result = All
   - Filename Result = All
   - LD Type = All
   - Image Quality = All
   - Batch (inside this workspace) = All batches in the current scope
   - Defect selections = cleared
   - Search = empty
3. Reset Filters does NOT change the main Batch Scope selected before opening
   the export workspace, and does not modify classification CSV records.
4. Refresh Preview remains separate. It recalculates the current preview using
   the existing in-memory export plan and preserves all selected filters.
   It does not reload the master CSV from disk.
5. Added Active Filter Counter in the footer next to the filter action buttons. It counts active filter dimensions; multiple
   selected defect values count as one active filter dimension, with the number
   of selected defect labels displayed as supplementary information.
6. Filter changes continue to refresh the preview automatically.
7. Added a single queued refresh request for checkbox changes to avoid repeated
   rendering while multiple controls are reset together.

SAFETY NOTES
------------
- Reset Filters only changes the filter controls in this preview dialog.
- It does not delete, edit, or reset image classifications.
- It does not reset the batch scope selected in the main dashboard.
- Refresh Preview does not reload external CSV changes. Close and reopen the
  workspace (or restart PIMS after an external CSV change) to load fresh data.
- Export rules, multi-defect copy behavior, SHA-256 destination validation,
  CSV safety checks, export log behavior, and raw image protection are retained
  from V5.5.3.

DATA LOCATIONS
--------------
Master CSV: C:\PIMS\Classification\LD_Image_Classification.csv
Curated root: C:\PIMS\CuratedDataset
Export log: C:\PIMS\Reports

IMPORTANT
---------
This project was prepared in a non-Windows environment and could not be built
here because the .NET SDK / Windows Forms build environment is unavailable.
Build and test in Visual Studio on the Coherent laptop before committing or
using production data. Keep the previous V5.5.3 project and master CSV backup.
