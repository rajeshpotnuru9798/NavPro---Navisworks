# Smart DWG Export — CivilPro 2.5.5

Open CivilPro → Model Export → Smart DWG Export, or run CIVILPRO_EXPORTQUEUE.

1. Browse the source DWGs or add the current drawing; check required layouts.
2. Choose the destination folder and select DWG, PDF or both.
3. Set the DWG mode and PDF device/page settings.
4. Click Export DWG / PDF. Check drawings before export is enabled by default.
   Successful checks proceed automatically; failed or cancelled checks stop export.
5. Inspect the generated DWGs/PDFs in the selected folder.

Only the selected DWG/PDF formats are written as deliverables. There is no CSV
report and no report-only action. Check results, warnings, errors and file counts
remain visible in Results / log and the Civil 3D command line. Native PDF publish
logs are kept in the temporary workspace and cleaned up with other temporary files.
Previous CSV files already in the destination folder are not deleted.

Uncheck Check drawings before export to call the export service directly.
Native input/output validation remains active. PDF setup may fail independently
while DWG jobs continue in this direct mode. Review partial failures in the dialog.
Plain DWG mode exports paper layouts; editable drawing mode retains Civil objects
and model space. Original source DWGs are not saved by this workflow.

Verification: 11 managed offscreen workflow/layout checks, including both formats,
failed/cancelled preflight, direct export and zero-output reporting. Service doubles
are used; actual native DWG/PDF creation requires testing inside Civil 3D 2024.