PIMS V5.0 - Manual Image Curation Dashboard (Starter)

Target framework: .NET 8.0 Windows Forms (net8.0-windows)

HOW TO OPEN
1. Extract this ZIP to a local development folder.
2. Open PIMS_V5_ImageCuration.csproj in Visual Studio.
3. Confirm the project targets .NET 8.0 and Windows Forms.
4. Build, then Run (F5).

WHAT THIS FIRST BUILD DOES
- Loads PNG files recursively from a selected local folder.
- Keeps only filenames containing _LD_Ridge_.
- Previews images without changing the source files.
- Reads module/date/time/channel and PASS/FAIL from the filename when it matches the expected naming pattern.
- Lets a reviewer select LD Type, Image Quality, verified PASS/FAIL/Unknown, and multiple FAIL defects.
- Saves review state to C:\PIMS\Classification\LD_Image_Classification.csv.
- Reloads previously saved classification by full image path.

IMPORTANT LIMITATIONS OF V5.0
- This first milestone does NOT copy or move images into teaching folders.
- It does NOT import directly from the production server yet.
- It does NOT automatically validate the truth of the filename PASS/FAIL label.
- Export and daily batch import will be added after the manual review workflow is validated.
- The app never deletes or modifies raw images.

DEFAULT DATASET
If it exists, the app automatically loads:
C:\PIMS\Dataset\LD_Ridge

CSV location:
C:\PIMS\Classification\LD_Image_Classification.csv

Classification statuses:
- Pending: required fields not all completed, or FAIL has no selected defect.
- Completed: LD Type, Quality, and verified result are selected; FAIL has at least one defect.
- NeedsReview: reviewer explicitly selects Unknown LD type, NeedsReview quality, or Unknown result.


V5.0.1 CSV SAFETY FIX
---------------------
- If an existing classification CSV cannot be read (for example, because Excel is
  currently using it), V5 now blocks dataset loading and all save actions.
- This prevents the app from opening with an empty classification state and later
  overwriting the existing master CSV.
- Close Excel/other programs using the master CSV, then close and restart V5.
- Recommended workflow: use V5 for classification, close V5, then open the CSV in
  Excel for viewing. Close Excel before launching V5 again.
