# Shared button presentation — 1.0.46

All dialogs using the NavPro theme share neutral secondary actions, magenta primary actions, restrained hover transitions, a one-pixel painted press offset, keyboard focus rectangles and disabled styling. Autosized buttons gain consistent padding; fixed-width controls retain their layout. Windows Segoe MDL2 action glyphs appear only where the complete label still fits. No Autodesk ribbon icons or command identities change.

The description assistant places template controls with its settings and Apply in its footer. Review grids use neutral headers with readable dark labels. Colorizer and Dashboard setup now join the shared theme.

## Motion and performance

- A 140 ms transition repaints only the interacted button. The timer is created on first interaction and stopped when the transition ends, the control is hidden/disabled, or the dialog closes. Stationary button faces are cached and invalidated for text/font/size/DPI/palette changes; cache bitmaps are disposed with the button.
- The implementation adds no waits, asynchronous work, model reads, native operations or message pumping to production actions. The existing native Button owns clicks, validation, mnemonics and DialogResult.
- Windows menu-animation settings, High Contrast and Remote Desktop disable animated transitions. Motion does not move or resize controls.
- A synchronous host operation can pause painting. It is not interrupted or moved to a background thread for cosmetic feedback.
- Existing tools retain their actual progress/status reporting. A click alone never produces a fabricated success state or percentage. Unlike the interactive mockup, production has no simulated loading or confirmation delay.

## Verification

`Tests/ReviewTools/ButtonMotionTests.cs` verifies attachment, click/keyboard behavior, stable bounds and timer cleanup using test-owned forms. Its `--button-perf` mode measures theme setup for 64 buttons, one idle button repaint and click dispatch; nine measured samples follow two warmups. The saved pre-change test assembly supplies the original theme for the baseline. These are detached Windows Forms measurements, not end-to-end Navisworks timing. See the [performance report](Button-Performance-1.0.46.md) and verification record for actual results and outstanding native acceptance.
