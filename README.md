# [MagnetPC](https://github.com/blueratdota/magnet-pc)

[![GitHub license](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)](https://github.com/blueratdota/magnet-pc)
[![Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)](https://github.com/blueratdota/magnet-pc)
[![PRs Welcome](https://img.shields.io/badge/PRs-welcome-brightgreen.svg)](CONTRIBUTING.md)
[![GitHub issues](https://img.shields.io/github/issues/blueratdota/magnet-pc)](https://github.com/blueratdota/magnet-pc/issues)
[![GitHub stars](https://img.shields.io/github/stars/blueratdota/magnet-pc?style=social)](https://github.com/blueratdota/magnet-pc/stargazers)

### MagnetPC is a free and open-source, lightweight Windows window-snapping utility inspired by Magnet for macOS. Keep your desktop organized effortlessly with fast `Win + Alt` keyboard shortcuts, multi-monitor support, and customizable screen ratios.

<p align="center">
    <img src="assets/MagnetPC.png" alt="MagnetPC Logo" width="180" />
</p>

## <a name="getting-started"></a>Looking to get started?

MagnetPC compiles directly on **Windows 10** and **Windows 11** using the built-in **.NET Framework 4.8** compiler — no extra SDKs or third-party runtimes required.

Clone, build, test, and run from PowerShell:

```powershell
git clone https://github.com/blueratdota/magnet-pc.git
cd magnet-pc
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test
.\dist\MagnetPC.exe
```

Once launched, **MagnetPC** runs quietly in your system tray and starts listening for `Win + Alt` shortcuts immediately.

## Features

- **Magnet-Style `Win + Alt` Workflow**: Snap windows into halves, quarters, thirds, two-thirds, maximize, center, or restore with familiar macOS Magnet keybindings.
- **Cross-Screen Edge Pushing**: Repeatedly pressing `Win + Alt + Left` or `Win + Alt + Right` steps the window across halves and pushes it onto the next monitor, stopping cleanly at the outermost display.
- **System Tray & Auto-Start**: Toggle **Pause Shortcuts**, **Start with Windows**, **Disable Win+Arrow Snap**, or trigger any layout directly from the tray menu.
- **Suppress Default `Win + Arrow` Snap**: Automatically blocks Windows' built-in `Win + Left / Up / Right / Down` window snapping while MagnetPC is running (toggleable via the tray menu or **Settings...**; automatically restored when MagnetPC exits or shortcuts are paused).
- **Customizable Layouts & Hotkey Recorder**: Open **Settings...** to record custom shortcuts, enable/disable bindings, adjust **Window Gap** (`0–48 px`), or add custom percentage ratios with a live visual preview.
- **Per-Monitor V2 DPI & DWM Alignment**: Compensates for Windows invisible DWM drop-shadow borders and mixed-DPI displays so adjacent windows align flush.
- **Tiny Single-File Binary**: Compiles to a standalone ~320 KB native Windows executable (`dist\MagnetPC.exe`) with zero external dependencies.

## Keyboard Shortcuts

| Category | Action | Default Shortcut | Screen Area |
| --- | --- | --- | --- |
| **Halves** | Left Half | `Win + Alt + Left` | `0%, 0% (50% x 100%)` |
| | Right Half | `Win + Alt + Right` | `50%, 0% (50% x 100%)` |
| | Top Half | `Win + Alt + Up` | `0%, 0% (100% x 50%)` |
| | Bottom Half | `Win + Alt + Down` | `0%, 50% (100% x 50%)` |
| **Quarters** | Top Left | `Win + Alt + U` | `0%, 0% (50% x 50%)` |
| | Top Right | `Win + Alt + I` | `50%, 0% (50% x 50%)` |
| | Bottom Left | `Win + Alt + J` | `0%, 50% (50% x 50%)` |
| | Bottom Right | `Win + Alt + K` | `50%, 50% (50% x 50%)` |
| **Thirds** | Left Third | `Win + Alt + D` | `0%, 0% (33.3% x 100%)` |
| | Center Third | `Win + Alt + F` | `33.3%, 0% (33.3% x 100%)` |
| | Right Third | `Win + Alt + G` | `66.7%, 0% (33.3% x 100%)` |
| **Two-Thirds** | First Two-Thirds | `Win + Alt + E` | `0%, 0% (66.7% x 100%)` |
| | Last Two-Thirds | `Win + Alt + T` | `33.3%, 0% (66.7% x 100%)` |
| **Actions** | Maximize | `Win + Alt + Enter` | Maximizes window (or full padded area with gap) |
| | Center | `Win + Alt + C` | Centers window without changing size |
| | Restore | `Win + Alt + Backspace` | Restores window to pre-snap size & position |
| **Display** | Next Display | `Win + Alt + Shift + Right` | Moves window to next monitor |
| | Previous Display | `Win + Alt + Shift + Left` | Moves window to previous monitor |

> **Tip:** Already snapped to the right half of a monitor? Press `Win + Alt + Right` again to push the window into the left half of the next monitor on the right (and vice versa with `Win + Alt + Left`). When you reach the outermost monitor, it stops without wrapping around.

## Configuration & Customization

Right-click the **MagnetPC** icon in the system tray (or double-click it) and select **Settings...** to:

- Configure **Start with Windows**, **Enable Global Shortcuts**, and **Disable default Win + Arrow snap**.
- Set a uniform **Window Gap (px)** from `0` to `48`.
- Rebind any shortcut using the built-in **Record Shortcut** capture button.
- Create custom percentage-based window layouts with an interactive preview.

All settings are persisted automatically to:

```text
%AppData%\MagnetPC\config.json
```

## Project Structure & Testing

```text
magnet-pc/
├── assets/
│   ├── MagnetPC.ico            # Multi-resolution Windows icon (16px–256px)
│   └── MagnetPC.png            # Rounded-square logo artwork
├── scripts/
│   └── make-icon.ps1           # Generates PNG & multi-size ICO from source artwork
├── src/                        # Application source (C# 5 / .NET Framework 4.8)
├── tests/
│   └── LayoutCalculatorTests.cs
├── build.ps1                   # Compiles MagnetPC.exe and runs unit tests
├── CONTRIBUTING.md
└── LICENSE
```

Run the compiler and unit test suite:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

## Troubleshooting & Notes

- **Elevated (Administrator) Windows**: Due to Windows UIPI (User Interface Privilege Isolation), a standard-user background app cannot resize or reposition windows owned by elevated processes (such as an Administrator PowerShell or Task Manager). To snap elevated windows, launch `MagnetPC.exe` **As Administrator**.
- **Duplicate Shortcuts**: MagnetPC validates enabled shortcuts on save and prevents conflicting duplicate keybindings.

## Looking to contribute back to MagnetPC?

You came to the right place! This repository is open for bug reports, ideas, and pull requests:

- [Create a bug report](https://github.com/blueratdota/magnet-pc/issues/new)
- [Start a discussion or feature request](https://github.com/blueratdota/magnet-pc/issues)

If you want to contribute code or documentation, please read our [guide to contributing](CONTRIBUTING.md) first.

## License

MagnetPC is licensed under the [MIT License](LICENSE).
