# CivilPro — Revizto Clash Locator

Civil 3D 2024 / .NET Framework 4.8. Open **CivilPro → Clash Locator → Revizto Clash Locator**, or run `CIVILPRO_REVIZTOCLASHLOCATOR`.

## Account setup

Your Revizto account owner/admin must enable API access and register an approved OAuth integration through the Revizto Developer Portal. CivilPro cannot grant account permissions. Choose the region containing your project, not necessarily your physical location.

Register the loopback redirect **http://127.0.0.1/civilpro/revizto/callback** without a port. CivilPro uses an ephemeral local port and OAuth authorization-code flow with PKCE S256, a random state, and the system browser. Use the client ID from your approved registration. If that registration requires a client secret, enter it only in the masked setup field; never distribute a shared secret in the plug-in or send it through chat. Prefer an approved public-client registration for desktop distribution.

Click Connect, select region/client ID, sign in and approve access in your browser. Account/project/clash-test choices load using read-only API calls. Tokens and any entered secret remain in memory; reconnect after restarting. Disconnect clears the current session. No account authorization has been granted by installing this tool.

## Locate clashes

Select an account, project and clash test; refresh when needed. Filter by ID/name, status or assignee. Discipline comes from your local mapping, because the clash export does not provide a discipline field. The palette shows both A and B sides. The API may provide only the first recorded object on each side; it is not a complete clash-group geometry browser.

Revizto object IDs are signed 64-bit decimal strings, **not AutoCAD handles**. Use Map side A/B to pick the corresponding model-space drawing entity, or Load mapping from an explicitly prepared CivilPro mapping JSON. Save mapping writes a separate JSON file, not the DWG. Mappings are scoped to project, drawing fingerprint, source model, object ID and drawing version. A mismatch is rejected; review/remap after a save or model update. A matching version does not prove publishing synchronization or detect every unsaved edit. Always verify the selected entity.

Choose A, B or both and Locate object (or click the clash ID). CivilPro selects matching entities, switches to model space if necessary, zooms and briefly highlights them. Deleted entities and objects outside model space cannot be located by this version. Native drawing calls run in AutoCAD command context on the host UI thread.

For an unmatched clash, explicitly confirm the coordinate alignment and use Zoom XYZ. The API coordinates are in **world-space feet**. Check scale, XY rotation and XYZ offsets against known survey points first. Metres commonly require scale 0.3048; unitless drawings require a user-supplied scale. This is a rigid coordinate conversion, not a CRS reprojection. Coordinate zoom locates an area and does not establish an entity match.

## Progress and limitations

Network processing is asynchronous and cancellable. Counts and approximate remaining time become available during paged loading. Native selection/view calls have no reliable internal percentage or safe mid-call cancellation. No drawing geometry is changed or saved. HTTP and OAuth errors are reported without displaying tokens. Large exports exceeding the stated safety limit are rejected rather than silently truncated.

## Team verification checklist

1. Install the 2024 bundle with Civil 3D closed, then start Civil 3D and check the new ribbon panel and palette icon.
2. Verify Cancel and a rejected/no-access login leave existing drawings and sets untouched.
3. With an approved integration, authenticate and load a known account/project/test; compare clash IDs and A/B sides with Revizto.
4. Map a known entity, save/reload the sidecar and verify selection/highlighting. Check wrong-drawing and stale-version rejection.
5. Confirm a known survey coordinate before testing XYZ fallback; verify feet conversion, rotation and offsets.
6. Test refresh/cancel, an empty test, missing coordinates, deleted handles and closing/switching drawings.

Build verification and managed tests do not establish live integration. Revizto sign-in and native Civil 3D navigation require the above tests on the intended account and workstation.

API contracts: [Revizto API](https://developer.revizto.com/), [authentication](https://developer.revizto.com/docs/v5/kesbp2mz5c0yl-user-authentication), [Developer Portal guide](https://help.revizto.com/hc/en-us/articles/16924350271119-Revizto-developer-portal). The implementation uses `/v5/user/accounts`, `/v5/accounts/{accountUuid}/projects`, and project clash-test/clash-items export endpoints. Projects use zero-based pages; clash exports use one-based pages.
