# SnapCraft

A lightweight menu-bar / tray app for capturing, annotating, and OCR-ing
screenshots. Available for **macOS** and **Windows**.

- **macOS**: menu-bar app. Requires macOS 14 (Sonoma) or later.
- **Windows**: tray app. Requires Windows 11 (or Windows 10 build 19041+).

No Dock icon on macOS, no taskbar entry on Windows — just a small icon at the
top of your screen (menu bar) or the notification area (tray), global hot
keys, and an instant editor.

---

## macOS

### Install

1. Download **`SnapCraft-<version>.dmg`** from the
   [latest release](https://github.com/mei-somei/snapcraft/releases/latest).
2. Open the DMG and drag **SnapCraft** into **Applications**.
3. **First launch:** right-click `SnapCraft.app` → **Open** → **Open** (this is
   needed once because the app isn't notarized by Apple). After that it opens
   normally.

   If you still see *"SnapCraft is damaged"*, clear the quarantine flag:

   ```sh
   xattr -dr com.apple.quarantine /Applications/SnapCraft.app
   ```

### Grant Screen Recording permission

On first capture, macOS asks for **Screen Recording** access:
**System Settings → Privacy & Security → Screen Recording → enable SnapCraft**,
then relaunch the app.

### Updating

SnapCraft updates itself. Click the menu-bar icon → **Check for Updates…**, or
let it check automatically in the background. Updates install cleanly without
the Gatekeeper prompt you saw on first install.

### Uninstall

Delete `/Applications/SnapCraft.app`.

---

## Windows

The Windows version is a native C# / WPF port that matches the macOS feature
set (13 annotation tools, three capture modes, on-device OCR, pin-to-screen,
customisable hot keys). It uses Segoe Fluent Icons and follows Windows 11
conventions where it makes sense.

### Install

1. Download the Windows build from the
   [latest Windows release](https://github.com/mei-somei/snapcraft/releases/tag/win-v1.0.0).
   Two variants ship — pick whichever suits you:
   - **`SnapCraft-<version>.exe`** — self-contained (~180 MB). No runtime
     needed on the target machine. Recommended for most users.
   - **`SnapCraft-<version>-fx.exe`** — framework-dependent (~25 MB). Smaller,
     but requires the
     [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)
     installed.
2. Run the .exe. SnapCraft appears in the system tray (viewfinder camera icon).
   Left-click it for the capture menu.
3. **First launch:** Windows SmartScreen may show *"Windows protected your
   PC"* — click **More info → Run anyway**. The app isn't code-signed yet;
   this warning goes away once we sign the binary in a future release.

### Default hot keys

| Action        | Shortcut          |
| ------------- | ----------------- |
| Fullscreen    | `Ctrl+Alt+3`      |
| Selected Area | `Ctrl+Alt+4`      |
| Window        | `Ctrl+Alt+5`      |
| Pin Last      | `Ctrl+Alt+P`      |

All rebindable in **Settings → Shortcuts**.

### Features

- **Three capture modes**: fullscreen (monitor under the cursor), region
  drag-select, window picker (click a window to capture it with its frame).
- **13 annotation tools**: Select, Crop, Rectangle, Arrow, Double Arrow,
  Line, Tooltip, Pen, Highlighter, Text, Numbered Step, Blur / Redact, OCR.
  Every annotation is editable — select, move, resize, recolor, delete.
- **Picture-in-picture preview** after each capture (bottom-right of the
  screen, 5-second lifetime). Click it to open the editor; ignore it and
  your capture is already on the clipboard.
- **On-device OCR** via `Windows.Media.Ocr` — drag a region with the OCR
  tool and the extracted text is copied to your clipboard.
- **Export**: copy to clipboard, save PNG/JPEG/TIFF (auto-named to a
  configurable folder), save-as, pin-to-screen (always-on-top floating
  thumbnail).
- **Full undo/redo**, including crop.
- **Multi-monitor + PerMonitorV2 DPI-aware** — region coordinates stay
  correct on scaled displays.
- **Settings** for save folder, file format, accent color, capture sound,
  and every shortcut.

### Editor keys

Single-letter shortcuts pick a tool:
`V` Select · `C` Crop · `R` Rectangle · `A` Arrow · `D` Double Arrow · `L`
Line · `U` Tooltip · `P` Pen · `H` Highlighter · `T` Text · `N` Numbered
Step · `B` Blur · `O` OCR.

Editor commands: `Ctrl+Z` / `Ctrl+Y` undo/redo, `Ctrl+C` copy, `Ctrl+S`
save, `Ctrl+Shift+S` save as, `Ctrl+Alt+P` pin, `Delete` / `Backspace`
remove selection, `G` toggle dot grid, `Ctrl+=` / `Ctrl+-` zoom,
`Shift+MouseWheel` horizontal scroll.

### Requirements

- Windows 11, or Windows 10 build 19041 (20H1) or newer.
- For the framework-dependent build: [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).

### Updating

The Windows build currently updates **manually** — download a newer release
from the [Releases page](https://github.com/mei-somei/snapcraft/releases)
and replace the .exe. In-app auto-update (Sparkle-equivalent) is planned
but not yet shipped.

### Uninstall

Delete the `SnapCraft.exe` file. That's it — no installer, no registry keys,
no leftovers. Your settings live in `%AppData%\SnapCraft\settings.json` if
you want to remove those too.

### Known limitations vs. macOS

- No code signing yet — expect a SmartScreen prompt on first run.
- No auto-update yet — updates are manual.
- "Launch at login" toggle in Settings is stored but not yet wired to the
  Windows Startup registry key.
- OCR language follows your Windows display languages, not a separate
  in-app language picker.

---

*macOS builds are notarization-free — the first launch requires a one-time
Gatekeeper bypass; subsequent in-app updates are signed and verified with
Sparkle's EdDSA signatures. Windows builds are unsigned in this initial
release; SmartScreen will prompt once.*
