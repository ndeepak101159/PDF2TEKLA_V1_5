# PDF2TEKLA V1.5

## Purpose
V1.5 advances the tested V1.0 intake utility with **embedded PDF text extraction**, basic page classification, candidate extraction of grid/level/dimension/profile strings, and CSV/TXT reporting.

## Requirements
- Windows 10/11
- .NET Framework 4.8
- Visual Studio Build Tools/MSBuild (GitHub Actions workflow builds it)
- NuGet restore access for UglyToad.PdfPig 0.1.9

## Build with GitHub Actions
1. Create a new repository named `PDF2TEKLA_V1_5` (recommended, so V1.0 remains untouched).
2. Extract this ZIP. Upload the **contents** of the `PDF2TEKLA_V1_5` folder to the repository root.
3. Confirm `.github/workflows/build.yml` exists in the repository (not nested inside another folder).
4. Open **Actions** and run **Build PDF2TEKLA V1.5**.
5. When completed, open the workflow run, scroll to **Artifacts**, and download `PDF2TEKLA-V1.5-Windows`.
6. Extract the artifact ZIP and run `PDF2TEKLA.exe`. Keep the accompanying DLL files in the same folder.

## Use
1. Add one or more structural PDF files.
2. Choose an output folder.
3. Click **Analyze PDFs**.
4. Review `PDF2TEKLA_Extraction_Report.csv` and `.txt` in the output folder.

## What this version does
- Reads searchable/embedded text from PDF pages.
- Flags pages with little or no embedded text as OCR candidates.
- Applies keyword-based page classification: Plan, Elevation, Section/Detail, Schedule, or Unclassified.
- Extracts candidate text strings for grids, levels/elevations, dimensions and common steel profile designations.
- Produces a CSV report and a summary TXT report.

## OCR status and limitations
This source package **does not bundle OCR executables or language data**. It detects likely scanned pages and documents the optional Poppler + Tesseract configuration location at `%APPDATA%\\PDF2TEKLA\\ocr-tools.txt`. The current build does not automatically render pages or run OCR. OCR execution is a follow-on integration after the external tools and licensing/distribution choices are confirmed.

Text extraction is not drawing understanding. Numeric dimensions may include unrelated numbers; profile patterns and grid/level strings are only candidates. This release does not determine reliable member coordinates, connectivity, member orientation, connection geometry, or fabricate a Tekla model. Every result must be checked against the original drawing.

## Tekla integration
No Tekla model is created in V1.5. The later model-generation stage will require Tekla Structures 2024 and its supported Open API environment on the target workstation.

## Dependency
UglyToad.PdfPig 0.1.9 is referenced through NuGet. Review its license and package dependencies before commercial redistribution.
