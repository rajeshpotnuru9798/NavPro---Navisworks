# Jacobs desktop theme — 2026-10-21

## Current CivilPro override from 06 November 2026

The user requested CivilPro match the purple theme currently implemented in
NavPro/Frontend/Ui/DialogTheme.cs. CivilPro 2.5.6 uses those exact current tokens:
Brand #A500A4; BrandDeep #7C007B; Canvas #FAF7FA; Ink #332B37; Highlight #D370CF;
Neutral #EBE7EB; Selection #F4DDF3. This supersedes the blue implementation tokens
below for CivilPro-owned dialogs. Headers, buttons, tabs, grid headers, neutral
fields and selections share the palette through Frontend/Ui/DialogTheme.cs.
Existing fonts/fallbacks, pin behavior, accessibility, input validation and
status colours remain. Native Autodesk/OS windows and ribbon chrome remain
host-controlled. This is a requested application theme, not corporate certification.

Applies to CivilPro and NavPro owned dialogs, not Autodesk/Windows dialogs, ribbon chrome, exported project data or logos. This replaces the earlier EPD Gas adaptation. It is a desktop interpretation, not corporate certification.

## Source and scope

- [User-supplied primary-theme module](https://comms.foleon.com/document-template-system-training-v4-phase-2/jacobs-color-themes-v4-copy-1/jacobs-primary-color-themes): consistent main headline/table/keyline colour, with white, black, N1 and N4. Extended palettes/tints are for supporting graphics.
- [Linked styles module](https://comms.foleon.com/document-template-system-training-v4-phase-2/jacobs-custom-tables-v4-copy-1-copy-1/styles-panel-and-other-tools): Jacobs Chronos default; Arial and Arial Narrow alternatives.
- Exact RGB values and contrast context: Jacobs-authored Brand Guide v8.1, March 2020, pp.48–50,95, available from a [third-party mirror](https://diguru-uk.com/diguruwp/wp-content/uploads/2025/07/Jacobs-Brand-Guide-v8-1-min.pdf). This is older supporting evidence, not proof of current corporate approval. The live training page does not publish numeric swatches. Recheck against current internal Brand Assets when available.

## Implementation tokens

| Role | Value |
| --- | --- |
| Header, primary action, selected tab, table heading | Blue P1 `#231EDC`, white text |
| Body text | Neutral N1 `#333333` |
| Neutral surfaces/read-only fields | White / N4 `#E6E6E6` |
| Canvas | `#F9F9F9`, UI-derived N4 25% tint |
| Selection | `#C8C7F6`, UI-derived Blue P1 25% tint, N1 text |
| Decorative/progress accent | Blue P3 `#5AE6FF`; not small text on white |
| Supporting warning accent | Yellow P1 `#FFA014`; pair with dark text and a written warning |

Use locally installed Jacobs Chronos, falling back to Arial, then the system UI font. Keep existing point sizes and bold hierarchy; do not force Arial Narrow into dense forms. No proprietary font is copied, installed or bundled. Chronos was detected on this workstation, but recipients can use fallback fonts.

Preserve keyboard focus, Accept/Cancel, read-only state, disabled actions, progress/ETA and semantic status labels. Never communicate safety by colour alone. Keep white space and primary-action hierarchy; do not imitate document-cover layouts inside forms. Check contrast (normal text at least 4.5:1), minimum-size clipping, long names and font fallback. Built-in OS progress bars remain native. Do not create/recolour a Jacobs logo or add claims of brand approval.

Both projects keep independent shared theme classes with matching tokens. New dialogs must use their project's theme. Offscreen fixtures check visual controls only, not native Civil 3D/Navisworks integration. Installation is a separate step.
