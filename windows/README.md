# SnapCraft for Windows

Native Windows 11 port of the macOS SnapCraft screenshot + annotation app.
Built with C# / WPF on .NET 8, using `Windows.Media.Ocr` for OCR and Win32
`RegisterHotKey` for global shortcuts.

## Requirements

- Windows 10 21H1 (build 19041) or newer — **targeted at Windows 11**
- .NET 8 SDK (only for building)

## Build

```powershell
cd windows
dotnet build SnapCraft/SnapCraft.csproj
```

## Run (from source)

```powershell
dotnet run --project SnapCraft/SnapCraft.csproj
```

SnapCraft lives in the system tray — no window opens on launch. Click the tray
icon (viewfinder camera) for the capture menu, or use the global hot keys.

## Publish a single .exe

```powershell
dotnet publish SnapCraft/SnapCraft.csproj -c Release -r win-x64 --self-contained false
```

The single-file executable lands in
`SnapCraft/bin/Release/net8.0-windows10.0.19041.0/win-x64/publish/SnapCraft.exe`.
Set `--self-contained true` if the target machine may not have the .NET 8
Desktop Runtime installed.

## Default hot keys

| Action        | Default Shortcut  |
| ------------- | ----------------- |
| Fullscreen    | `Ctrl+Alt+3`      |
| Selected Area | `Ctrl+Alt+4`      |
| Window        | `Ctrl+Alt+5`      |
| Pin Last      | `Ctrl+Alt+P`      |

All rebindable in Settings → Shortcuts.

## Editor keys

`V/C/R/A/D/L/U/P/H/T/N/B/O` pick a tool (Select / Crop / Rectangle / Arrow /
Double Arrow / Line / Tooltip / Pen / Highlighter / Text / Numbered Step /
Blur / OCR). `Ctrl+Z` undo, `Ctrl+Y` redo, `Ctrl+C` copy, `Ctrl+S` save,
`Ctrl+Shift+S` save as, `Ctrl+Alt+P` pin, `Delete` remove selection, `G`
toggle dot grid, `Ctrl+=` / `Ctrl+-` zoom.

## Feature parity with macOS SnapCraft

- 3 capture modes: fullscreen (monitor under cursor), selected area, window pick
- 13 annotation tools with image-space coordinates + zoom
- Undo/redo, selection with move/resize handles, crop
- Windows.Media.Ocr text extraction to clipboard
- Copy to clipboard, save (PNG/JPEG/TIFF), save as, pin-to-screen (always-on-top)
- Settings for save folder, format, accent color, hot keys, capture sound

## Settings storage

`%AppData%\SnapCraft\settings.json`

## Known limitations

- OCR language follows the user's Windows display languages.
- "Launch at login" checkbox in Settings is stored but does not currently wire
  the Startup registry key.
- "Show icon in menu bar" takes effect on next launch.
