# Mousecope

**Mousecope** is a minimalist, open-source Windows background utility that adds a smooth, click-through magnifying lens around your mouse cursor. Built with C# and .NET WinForms, it runs silently in the system tray with no menus or clutter and uses real-time **Contrast Adaptive Sharpening (CAS)** to keep zoomed-in text and UI details crisp.

---

## Features

- **Minimalist & Zero-Menu:** No settings windows or popup menus—launch it once and control everything with `Numpad +`, `Numpad -`, `Esc`, and your mouse wheel.
- **Floating Magnifier Lens:** Follows your cursor at ~60 FPS in a circular `320×320` lens with a live zoom indicator.
- **Click-Through & Focus-Safe:** Mouse clicks pass directly through the lens to the underlying window without stealing focus.
- **No Hall-of-Mirrors Effect:** Uses Windows `WDA_EXCLUDEFROMCAPTURE` (`SetWindowDisplayAffinity`) so the lens cleanly captures everything underneath itself.
- **Real-Time CAS Sharpening:** Combines `HighQualityBicubic` upscaling with a fast Contrast Adaptive Sharpening filter to keep small text and fine edges sharp without harsh halos.
- **Per-Monitor DPI Aware:** Works accurately across multi-monitor and high-DPI (125%, 150%, 200%) setups.
- **Single-Instance Background Process:** Runs silently in the system tray with a single-instance mutex.

---

## Controls & Shortcuts

| Input | Action |
| --- | --- |
| **`Numpad +`** | Opens the lens; press again while open to increase zoom (`2.0x` → `8.0x`). |
| **`Mouse Wheel Up`** *(while lens is open)* | Zooms in (`+0.5x`, up to `8.0x`) without scrolling the page underneath. |
| **`Mouse Wheel Down`** *(while lens is open)* | Zooms out (`-0.5x`); automatically closes the lens below `1.5x`. |
| **`Numpad -`** *(while lens is open)* | Zooms out (`-0.5x`); automatically closes the lens below `1.5x`. |
| **`Esc`** *(while lens is open)* | Immediately closes the lens. |
| **Tray Icon Left-Click** | Toggles the lens on/off. |

> When the lens is closed, `Mouse Wheel`, `Numpad -`, and `Esc` behave normally in all applications.

---

## Requirements

- **OS:** Windows 10 (version 2004 / build 19041 or newer) or Windows 11 *(required for `WDA_EXCLUDEFROMCAPTURE`)*.
- **Runtime:** [.NET 6.0 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/6.0) (or publish as self-contained).
- **Build SDK:** .NET 6.0 SDK or newer.

---

## Building from Source

Clone the repository and build with the .NET CLI:

```powershell
git clone https://github.com/<your-username>/mousecope.git
cd mousecope
dotnet build -c Release
```

### Publish as a Single-File `.exe`

Framework-dependent (small `.exe`, requires .NET 6 Desktop Runtime):

```powershell
dotnet publish .\Mousecope.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o .\publish
```

Self-contained (no .NET runtime required on target PC):

```powershell
dotnet publish .\Mousecope.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o .\publish
```

The executable will be generated at `.\publish\Mousecope.exe`.

---

## Project Structure

```text
├── Mousecope.csproj    # .NET 6 WinForms project configuration
├── Program.cs          # Entry point & single-instance mutex
├── TrayAppContext.cs   # System tray icon & global shortcut orchestration
├── LensForm.cs         # Click-through 60 FPS lens overlay & real-time CAS sharpening
├── KeyboardHook.cs     # Low-level global keyboard hook (WH_KEYBOARD_LL)
├── MouseHook.cs        # Low-level global mouse wheel hook (WH_MOUSE_LL)
├── NativeMethods.cs    # Win32 P/Invoke declarations
├── LICENSE             # MIT License
└── README.md           # Project documentation
```

---

## Note on Competitive Online Games

Mousecope does **not** read game memory, inject DLLs, or simulate input. However, because it is an unsigned executable that uses global input hooks, screen capture (`BitBlt`), and a topmost overlay, **it is strongly recommended to close Mousecope (via Task Manager) before launching competitive online games** protected by strict kernel-level anti-cheat systems (such as Riot Vanguard, FACEIT AC, Easy Anti-Cheat, or BattlEye).

---

## License

This project is open source and available under the [MIT License](LICENSE).
