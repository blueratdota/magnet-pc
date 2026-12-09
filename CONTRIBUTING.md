# Contributing to MagnetPC

Thank you for your interest in contributing to **MagnetPC**! Contributions of bug reports, feature ideas, documentation improvements, and pull requests are all welcome.

## Prerequisites & Compiler Compatibility

MagnetPC intentionally compiles with the built-in Windows **.NET Framework 4.8** C# compiler (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) so anyone on Windows 10 or Windows 11 can build a tiny native executable with zero external SDK downloads.

Because that compiler targets **C# 5**, please keep all code under `src/` and `tests/` strictly compatible with C# 5:

- Use `string.Format(...)` instead of string interpolation (`$"..."`).
- Use explicit null checks instead of null-conditional (`?.`) operators.
- Use traditional method/property blocks instead of expression-bodied (`=>`) members.
- Initialize auto-properties in constructors rather than inline.
- Avoid `out var`, `nameof(...)`, pattern matching (`is Type x`), `using var`, and target-typed `new()`.

## Building & Running Tests

From the repository root in Windows PowerShell:

```powershell
# Compile MagnetPC.exe and run the unit test suite
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

If you update `assets/MagnetPC.png` or `assets/MagnetPC.ico` from a source image, you can regenerate them with:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\make-icon.ps1 -SourceImage <path-to-image>
```

## Project Layout

- `src/` — Win32 P/Invoke definitions, keyboard hook, window manager, layout calculator, and WinForms UI.
- `tests/` — Unit tests for layout math, cross-monitor stepping, config serialization, and struct sizing.
- `assets/` — Application icon (`MagnetPC.ico`) and rounded PNG logo (`MagnetPC.png`).
- `scripts/` — Build and asset helper scripts.
- `build.ps1` — Single-command build and test runner.

## Submitting Changes

1. Fork the repository and create a topic branch from `main`.
2. Make focused, well-tested changes and ensure `.\build.ps1 -Test` passes with zero errors or warnings.
3. Open a pull request describing what changed, why, and how you verified it on Windows.
4. For bugs or feature requests, please [open an issue](https://github.com/blueratdota/magnet-pc/issues).
