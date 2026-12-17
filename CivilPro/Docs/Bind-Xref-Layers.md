# Bind XREF layer visibility — CivilPro 2.5.6

The dropdown between the type filter and progress status has two choices.

- **Keep Layers Intact** is the default. Read global on/off and frozen/thawed
  flags from the loaded XREF source databases and apply them to the corresponding
  local layers after true Bind. Host XREF visibility overrides are not substituted
  for these source flags. Reload the XREF first if its source changed on disk.
- **Reset all layers** turns on and thaws only the layers imported by the selected
  XREF bind. This scope was explicitly confirmed by the user. Existing host layers,
  including the host layer containing the inserted XREF block, stay unchanged.

Neither choice resets colours, linetypes, locks, plotting or viewport overrides.
Viewport freezes, entity invisibility, clipped references or an off/frozen host
insertion layer can still hide geometry. This is not a universal visibility reset.

No original XREF file is written and VISRETAIN is not changed. The service captures
source flags before mutation, binds with BindXrefs(ids, false), resolves newly
local layers using exact original IDs where available and verified $n$ names
otherwise, then applies/verifies flags within the same outer transaction. The
name matcher supports nested separators and arbitrary integer counters; it never
assumes $0$. Existing host-local IDs are excluded from source-name matching and
their visibility retained. Ambiguous or unreadable mappings abort the operation
instead of changing a similarly named host layer. No DWG save is requested.

Status identifies source inspection, binding and layer processing. The final
command-line summary includes layer mode, processed layers and visibility changes.
The mode selector is disabled while the native operation is busy.

Verification: direct compilation against the installed Autodesk 2024 assemblies;
23 pure source-state/name-policy checks; offscreen mode/default/caption/busy/size
checks. These do not prove native Bind mapping, nested conversion, rollback, Undo
or final viewport appearance. Those require Civil 3D testing on drawing copies.

Native acceptance checklist:
1. Use source layers on, off and globally frozen, with contrasting host XREF
   overrides. Keep must match the loaded source states after binding.
2. Reset must turn on/thaw bound XREF layers while host layers remain unchanged.
3. Test Attach and Overlay, multiple selections, nested XREFs with their required
   parents, repeat binds with existing $0$ names and literal special characters.
4. Inspect layer colours/linetypes/locks/plot properties and original XREF files.
5. Test a deliberate failure before commit, Undo, save/reopen and viewport freezes.
   Do not treat global thaw as clearing per-viewport or host insertion-layer hiding.

API references:
https://help.autodesk.com/cloudhelp/2024/ENU/OARX-ManagedRefGuide/files/OARX-ManagedRefGuide-Autodesk_AutoCAD_DatabaseServices_Database_BindXrefs_ObjectIdCollection__MarshalAsUnmanagedType_U1__bool.html
https://help.autodesk.com/cloudhelp/2022/ENU/AutoCAD-Core/files/GUID-E3039A04-4524-462B-AA27-E5F7DE8C4E9E.htm
