PIMS V5.2 - IMAGE VIEWER ENHANCEMENTS
====================================

Project: PIMS_V5_ImageCuration.csproj
Target framework: .NET 8.0 Windows Forms (net8.0-windows)

WHAT CHANGED IN V5.2
--------------------
This project carries forward the V5.1 CSV safety protection and adds an
image viewer with these controls:

- Zoom In (+) and Zoom Out (-) buttons.
- Mouse-wheel zoom, anchored around the pointer position.
- 100% button for actual pixel size (1 image pixel per display pixel).
- Fit button to fit the complete image inside the preview area.
- Left-click and drag to pan around a zoomed image.
- The current zoom percentage is displayed in the preview toolbar.
- A new image automatically opens in Fit mode.
- Resizing the preview area recalculates the view while Fit mode is active.

IMAGE SAFETY
------------
Zoom and pan affect display only. The raw PNG images are opened read-only and
are not edited, resized, recompressed, renamed, moved, or deleted.

V5.1 CSV SAFETY PROTECTION RETAINED
-----------------------------------
- If the existing master classification CSV cannot be read (for example,
  because Excel is using it), loading and saving remain blocked.
- The application warns the reviewer to close Excel/other programs and restart
  PIMS before continuing.
- The CSV is saved through a temporary file and replacement operation.

HOW TO OPEN
-----------
1. Keep the V5.0 and V5.1 folders/checkpoints unchanged.
2. Copy this PIMS_V5_2_ImageViewer folder into your PIMS Git repository.
3. Open PIMS_V5_ImageCuration.csproj in Visual Studio.
4. Build, then run with F5.
5. The default raw dataset path remains:
   C:\PIMS\Dataset\LD_Ridge

MASTER CSV
----------
C:\PIMS\Classification\LD_Image_Classification.csv

IMPORTANT WORKFLOW
------------------
- Close Excel if it has the master CSV open before starting PIMS.
- If PIMS shows CSV Load Blocked, close the application, close Excel/other
  programs using the master CSV, then restart PIMS.
- Keep production images, classification CSVs, reports, and other company data
  out of GitHub unless company policy explicitly authorizes sharing them.

CURRENT SCOPE
-------------
V5.2 adds image viewing controls only. Daily batch import and teaching-folder
export are not included in this version and remain future development stages.
