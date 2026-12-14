# Button performance check — NavPro 1.0.46

Measured on this Windows workstation on 26 November 2026, x64 .NET Framework 4.8. These are **detached Windows Forms UI measurements**, not native Navisworks or Excel processing timings.

| Measurement | Original theme | Updated theme |
|---|---:|---:|
| Theme setup, 64 buttons | 1.1332 ms | 0.5699 ms |
| One stationary button repaint | 0.5053 ms | 0.5513 ms |
| One programmatic click dispatch | 1.0602 ms | 1.1474 ms |

Nine measured samples followed two warmups. Each sample used 64 buttons, 128 repaints and 500 click dispatches. Every one of the 5,500 clicks per run reached its handler once. Measurements include normal Windows Forms validation and rendering overhead. The final run observed an additional **0.0461 ms per repaint** and **0.0872 ms per click**, and lower theme-setup time. Earlier runs varied in both directions. These measurements do not prove identical timing or a guaranteed speedup; small differences need to be interpreted in the context of workstation/run variability. There is measurable UI work, so zero overhead must not be promised.

The original implementation was retained in the pre-change compiled fixture assembly; the same benchmark invokes its original theme on standard Windows Forms Buttons for the baseline, and the current theme on ActionButtons for the updated run. Raw results are in `Tests/Artifacts/ButtonPerformance/baseline-final.json` and `enhanced-final.json`. The initial overlay implementation added duplicate painting and was discarded. Production uses a single drawing pass and a disposable stationary-face cache; animation frames draw directly without allocating bitmaps. Visual inspection caught a GDI bitmap text artifact; opaque 24-bit cache surfaces and explicit text backgrounds produced clean final preview text.

Click handlers start without an animation wait. Animation is limited to a 140 ms visual transition, with a timer that stops when settled/hidden/disabled/disposed. No timers run for idle button presentation. Existing native operation code stays on the host UI thread; no production message pumping or background Autodesk calls were added. A busy synchronous host can pause the visual transition.

## Limits and acceptance

This benchmark does not measure model opening, native clash runs, image extraction, geometry checks, model writes, Excel save/reopen, whole-window cold startup or every DPI/GPU/Remote Desktop configuration. It cannot guarantee identical end-to-end processing time for every model. The observed UI differences were each below 0.1 ms per repaint/click, and the button changes add no work to the clash algorithms. Native Manage acceptance and end-to-end performance testing on a model copy remain required.

For review, compare the installed dialogs at the normal project DPI, try mouse/keyboard actions and resizing, and confirm actual progress/status messages during a representative operation. Native processing must remain synchronous where the API requires it; do not add artificial progress or pretend a cosmetic animation proves completion.
