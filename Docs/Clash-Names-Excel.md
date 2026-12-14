# Clash test names — Excel round trips

## Renamer: rename existing tests

1. Open **Clash Review > Renamer**, check the tests to edit, and optionally stage pattern/prefix/manual edits first.
2. Click **Export Excel** beside the Case sensitive option. The workbook contains checked tests with their IDs, current names and proposed names.
3. In Excel, edit only the yellow **New clash test name** cells. Keep IDs, current names, format and headers intact. Use 1–255 printable characters. Save as `.xlsx` and close the workbook. You may reorder or remove rows; removed tests will not be selected by import.
4. Click **Import Excel**. The tool verifies current native test names/IDs, validates all proposed names and checks conflicts against unimported tests before staging anything. Invalid files leave your existing staged rows intact.
5. Imported tests are checked. Other tests are unchecked and their local drafts are retained if their native names have not changed. Review the editable names and highlighted before/after differences, then **Apply selected names** and confirm.
6. Save your Navisworks document to retain the rename. Import alone never renames tests or saves the model.

## Clash Matrix: edit proposed test names

1. Choose sources/profile and click **Preview matrix**. **Export Excel** and **Import Excel** appear immediately after Preview matrix, before Create previewed tests.
2. Export the eligible **Ready** and **Warning** pairs. Invalid, duplicate and already-existing rows are excluded. Edit only yellow **New clash test name** cells. Other columns describe fixed A/B sources, type, tolerance in meters, geometry profile and baseline. This workflow edits names; source/profile changes are made in NavPro and require a fresh preview/export.
3. Save and close the workbook, then import against the same preview sources/profile. If you reopen the tool, rebuild the same preview first. Keep sets and geometry settings consistent. Remove rows in Excel to create a subset; reorder rows as needed.
4. Import validates pair identities, unchanged source/profile metadata, unique printable names and existing Clash Detective names. It replaces the preview with the imported subset while retaining the actual native source objects and settings. No tests are created or run.
   Version 1.0.47 scrolls to proposed names, highlights custom/updated cells and reports how many names changed. If it reports **No different names found**, verify that the yellow name cells were edited and the workbook was saved. Import errors are shown explicitly and leave the previous preview intact.
5. Review the preview and click **Create previewed tests**, then confirm. Existing tests/results are preserved. Use **Run Clashes** explicitly and save your document afterward.

Rerunning **Preview matrix** retains staged Excel/manual names for matching source pairs. It rebuilds pairs from the currently checked sources, so it may restore rows removed from an imported subset. Changing source selections or clash/geometry settings invalidates the preview; rebuild and import again with the matching settings. Explicitly editing the Prefix or Separator regenerates names from those naming controls.

Both workflows accept literal cells in NavPro `.xlsx` exports (up to 10,000 data rows; file smaller than 10 MB). Formulas, unknown/duplicate IDs, changed baselines, blank/overlong/control-character names and conflicting names are rejected. Files are separate contracts: a Renamer workbook cannot be used in Clash Matrix or Tolerance Updater. Build/adapter/UI checks are distinct from native Navisworks and live Excel acceptance.
