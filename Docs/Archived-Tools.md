# Archived NavPro tools

These tools are removed from the ribbon but retained in the project and installed bundle for future use. Their source, command IDs, registrations and icons remain available. Restoring them requires adding their ribbon buttons and updating package and registration checks.

- **Utility Separation Checker** (`UtilitySeparationChecker`): `Frontend/Dialogs/SpatialCheckDialog.cs` and `Backend/Services/SpatialCheckService.cs`.
- **Access and Maintenance Clearance Review** (`MaintenanceClearanceReview`): shares the spatial-check dialog and service.

Preserve command IDs and verify restored behavior in the target Navisworks release.
