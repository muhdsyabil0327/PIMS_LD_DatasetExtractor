# Agent instructions

- Keep all implementation and test work within this repository directory unless the user explicitly asks otherwise. This includes source files, generated files, test data, build artifacts, and temporary files created for the task.
- Never access or write to the user's `AppData` directory. This prohibition includes `AppData\Local`, `AppData\Roaming`, and any other `AppData\*` path.
- For PIMS LD Dataset Extraction Tool V1, extraction results are written under `C:\PIMS\Reports` by default. The actual Reports path may vary based on the local image folder path the user selects; use the applicable configured path.
- After copying, store all LD pictures under `C:\PIMS\Dataset` by default. The actual Dataset path may vary based on the local image folder path the user selects; use the applicable configured path.
