# Review Excel workflows — 1.0.46

These workbooks stage changes for review. Import never runs clashes, saves the model or applies changes automatically. Keep an untouched export for reference and export again after model/test changes.

## SetCreator

1. Build a current property-value preview (Option A) or File Name preview (Option B).
2. Choose **Export Excel** and edit only **New set name**. Rows can be reordered or removed to create a subset.
3. Choose **Import Excel** in the same preview mode. Review names, matching counts and existing-set warnings before Create.

Native property types, value keys, scope and match mode remain bound to the original preview. Existing sets are skipped, never replaced or deleted. Changed criteria or match counts require a fresh export.

## AI Clash Description Assistant

Load clashes, check rows and prepare drafts, then **Export Excel**. Edit **New description** and **Import Excel** into the loaded review. The complete workbook is validated before staging. Changed original descriptions or source metadata require a new export. Empty descriptions, unresolved missing-data markers, formulas and text over 2,000 characters are rejected.

Replacing a manually edited draft requires explicit confirmation. Imported drafts are protected from regeneration. Unmatched drafts remain visible and unchecked. Review and choose **Apply checked descriptions** to write to Navisworks.

## Status Updater and Import Clash Status

Status Updater exports results from checked tests. Its **Import Excel** opens the shared Import Clash Status review with the current approver name. Import Clash Status can also export all current result statuses directly. Edit only **New status**: New, Active, Reviewed, Approved or Resolved.

Native test/result GUIDs distinguish identically named clashes. Original names/statuses and baseline hashes are checked before preview and apply. Stale sources require re-export. Import uses the existing status preview and explicit confirmation; approval metadata is handled by the existing approval workflow. Existing XML/CSV report support remains available.

## Workbook rules

Use `.xlsx` with literal values and original column headers. Formulas, duplicate/unknown IDs, modified baseline fields and invalid names/statuses are rejected. Row reordering and removing unwanted rows are supported. Description and SetCreator exports allow up to 10,000 rows; status workbooks allow up to 100,000, subject to the 10 MB compressed-file limit and bounded XML expansion. Workbooks contain coordination data; share according to project requirements.

Tolerance Updater's separate contract still uses **Meters for every Excel import/export**, regardless of its display-unit selector. Renamer and Clash Matrix keep their existing name-only Excel workflows.

## Verification boundary

Detached contract, adapter and dialog checks are separate from live Navisworks testing. Verify writes on a model copy in each intended host release before production use.
