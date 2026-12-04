PIMS V5.3.1 - REVIEW EDITING & CSV MIGRATION FIX
================================================

Project: PIMS_V5_3_1_ReviewEditAndMigration.csproj
Target: .NET 8.0 Windows Forms
Base: V5.3 Review Workflow + V5.2 Image Viewer + V5.1 CSV lock protection

FIXES IN V5.3.1
----------------
1. Adds an explicit Edit Selected button for records with ReviewStatus=Completed.
   - Completed records open read-only to prevent accidental changes.
   - Click Edit Selected to enable LD Type, Image Quality, Verified Result,
     defect checkboxes and Notes.
   - Click Save / Update to persist the corrected classification.
   - Click Cancel / Reload to discard unsaved control changes and reload the
     last saved record.
   - Pending and NeedsReview records remain editable.

2. Adds an explicit Upgrade CSV Schema / Time button when the loaded master CSV
   needs migration. The operation asks for confirmation, creates a backup,
   writes a temporary CSV, replaces the master file, and verifies that the
   ResultReviewStatus header exists. A failed upgrade leaves the old master
   file in place where the OS allows the atomic replace to fail safely.

3. Adds ResultReviewStatus to the master CSV header. This is separate from
   ReviewStatus. ResultReviewStatus values include Confirmed, Corrected,
   ManuallySet, Pending, NeedsReview and NotApplicable.

4. Normalizes InspectionTime using the timestamp in the image filename when
   available. Example: 000955 -> 00:09:55. Legacy numeric value 955 is also
   normalized to 00:09:55. BatchDate is normalized to yyyy-MM-dd when its
   filename/date data supports it without ambiguity. The explicit CSV upgrade
   button persists these normalized values to the master CSV.

5. Keeps CSV lock safety, multi-defect checkboxes, and V5.2 zoom/pan viewer.

IMPORTANT FILE DISTINCTION
--------------------------
- Master file: C:\PIMS\Classification\LD_Image_Classification.csv
- Old backup:   LD_Image_Classification_PreV53_Backup_*.csv
- New backup:   LD_Image_Classification_PreV531_Backup_*.csv

Backup files intentionally contain the pre-upgrade data/schema. They are not
the current master CSV. After migration, inspect the MASTER file for the new
ResultReviewStatus column and normalized InspectionTime values.

EDITING AN EXISTING COMPLETED RECORD
------------------------------------
1. Select the completed image in the left-hand list.
2. Click Edit Selected.
3. Change the LD Type or other classification fields.
4. Click Save / Update.
5. Verify the row and master CSV show the updated value.
6. Use Cancel / Reload to discard unsaved changes before saving.

CSV SAFETY
----------
- Close Excel or other applications using the master CSV before starting PIMS.
- If CSV Load Blocked appears, close PIMS and the application using the CSV,
  then restart PIMS.
- The application does not alter or delete raw PNG images.
- Keep production images, CSV files, reports, network paths and company data
  out of GitHub unless company policy explicitly authorizes sharing them.

HOW TO OPEN
-----------
1. Keep V5.0, V5.1, V5.2 and V5.3 folders unchanged as checkpoints.
2. Copy this project folder into the PIMS_LD_DatasetExtractor repository.
3. Add the .csproj to the solution or open it directly.
4. Set PIMS_V5_3_1_ReviewEditAndMigration as Startup Project.
5. Close Excel if it has the master CSV open, then press F5.

NOT INCLUDED YET
----------------
- Daily production network batch import.
- Teaching dataset export.
- AI-assisted classification.
