PIMS V5.5.5.1 - Pending-Only Save Next Navigation Fix

Purpose
-------
Save & Next now selects only the next Pending image after the current image,
within the currently selected production batch.

Navigation rules
----------------
- Pending: selected automatically by Save & Next.
- NeedsReview: skipped by Save & Next; remains available for manual selection
  and review using the existing list/filter controls.
- Completed: skipped by Save & Next.
- Search starts after the currently saved image.
- Search stays within the selected batch and does not wrap to the beginning.
- If no later Pending image exists, the current image remains selected and a
  status message explains that there are no more Pending images in this batch.

Preserved behavior
------------------
- Batch History dashboard from V5.5.5.
- Existing image classification and CSV layout.
- CSV safety and save rollback behavior.
- Edit Selected workflow for Completed records.
- Previous/Next manual navigation and batch selection.

Install / test
--------------
1. Add this project to the existing Visual Studio solution as an Existing Project.
2. Set PIMS_V5_5_5_1_PendingOnlySaveNext as Startup Project.
3. Close Excel if it has the master classification CSV open.
4. Build and run with F5.
5. Test Save & Next with a sequence containing NeedsReview, Completed, and
   Pending records. Save & Next should skip NeedsReview and Completed and land
   on the next Pending record in the selected batch.
6. Test that it does not move to another batch or wrap when no later Pending
   image remains.

This project uses the same local PIMS dataset and master CSV paths as V5.5.5.
It does not migrate, move, rename, or delete any dataset images or CSV records.
