PIMS V5.3 - REVIEW WORKFLOW & DATA MANAGEMENT
============================================

Project: PIMS_V5_3_ReviewWorkflow.csproj
Target framework: .NET 8.0 Windows Forms (net8.0-windows)
Base: PIMS V5.2 Image Viewer + V5.1 CSV safety protection

WHAT CHANGED IN V5.3
--------------------
1. Adds ResultReviewStatus to the master classification CSV and dashboard grid:
   - Confirmed: VerifiedResult matches FilenameResult (PASS/FAIL).
   - Corrected: reviewer changed the filename-derived PASS/FAIL result.
   - ManuallySet: verified PASS/FAIL exists but the filename result is unknown.
   - Pending: no verified result selected yet.
   - NeedsReview: result is explicitly unknown or unresolved.
   - NotApplicable: NonTarget image.

2. Standardizes inspection time to HH:mm:ss.
   - Example: 000955 -> 00:09:55
   - Example: 102424 -> 10:24:24
   - Legacy numeric-looking times such as 955 are normalized to 00:09:55.

3. Stores BatchDate in ISO format yyyy-MM-dd when it can be safely derived
   from the production filename or an unambiguous existing date value.
   Ambiguous locale-formatted legacy dates are preserved rather than guessed.

4. Recalculates ReviewStatus consistently when loading old CSV records:
   - Pending: required classification fields are missing.
   - NeedsReview: an explicit unknown/uncertain value is present, image quality
     is NeedsReview, or a FAIL record has no defect selected yet.
   - Completed: required values are present and the review rules are satisfied.

5. Preserves legacy CSV compatibility. Existing V5.0-V5.2 rows are loaded even
   if the ResultReviewStatus column is not present.

6. Before the first successful schema upgrade, V5.3 creates a one-time backup
   in C:\PIMS\Classification named:
   LD_Image_Classification_PreV53_Backup_yyyyMMdd_HHmmss.csv

7. If saving fails, the dashboard restores the previous saved in-memory record
   so an unsaved edit is not displayed as though it had been saved.

8. Keeps the V5.1 CSV lock protection and V5.2 Image Viewer functions:
   - Zoom In / Zoom Out
   - Mouse-wheel zoom
   - 100% actual size
   - Fit to Window
   - Drag to pan

DATA LOCATIONS
--------------
Raw dataset:
C:\PIMS\Dataset\LD_Ridge

Master classification CSV:
C:\PIMS\Classification\LD_Image_Classification.csv

Schema migration backup folder:
C:\PIMS\Classification

IMPORTANT CSV WORKFLOW
---------------------
- Close Excel or other applications using the master CSV before starting PIMS.
- If PIMS shows CSV Load Blocked, close PIMS, close Excel/other programs, then
  restart PIMS. Dataset loading and saving remain blocked on CSV load failure.
- The first successful save using V5.3 upgrades the CSV schema and creates a
  backup of the pre-V5.3 file. Check that backup exists before doing extensive
  new manual classification.
- Do not edit the master CSV in Excel while PIMS is running.

SAFETY
------
- V5.3 reads raw PNG images only; it does not modify, move, rename, or delete
  the original production images.
- Teaching-folder export and daily network batch import are not included yet.
- Keep production images, classification CSVs, reports, network paths, and
  other company data out of GitHub unless company policy explicitly authorizes
  sharing them.

HOW TO OPEN
-----------
1. Keep V5.0, V5.1, and V5.2 project folders unchanged as checkpoints.
2. Copy this PIMS_V5_3_ReviewWorkflow folder into the PIMS Git repository.
3. In Visual Studio, open PIMS_V5_3_ReviewWorkflow.csproj from this folder.
   Or add it to the existing solution using Add > Existing Project.
4. Set the V5.3 project as Startup Project.
5. Build, then run with F5.
6. Close Excel if it has the master CSV open before starting PIMS.

NOT INCLUDED
------------
- Daily batch import from the production network share.
- Automatic folder watching or scheduled network scans.
- Teaching dataset export/copy.
- AI image classification.
