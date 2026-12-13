# SnapKey

[简体中文](README.md) · **[Download the Windows executable · 76 KiB](https://github.com/Sapphire-Ruby/SnapKey/releases/download/v0.2.0/SnapKey-v0.2.0.exe)** · [Full bundle](https://github.com/Sapphire-Ruby/SnapKey/releases/download/v0.2.0/SnapKey-v0.2.0-windows.zip) · [Releases](https://github.com/Sapphire-Ruby/SnapKey/releases) · [MIT](LICENSE)

SnapKey lets you arrange Windows apps with your left hand while keeping your right hand on the mouse. Hold **CapsLock**, tap a position key, check the blue preview and release CapsLock to move the active window. Tap **Esc** to cancel. Tapping CapsLock on its own still toggles letter case.

![Hold CapsLock and press D, D, Q to move a window to the top left of the display on the right](docs/snapkey.svg)

## Get started

Download and run `SnapKey-v0.2.0.exe`. The application has a **Chinese interface** and targets Windows 10 and 11 with .NET Framework 4.8 or later. The executable is portable and unsigned. See the [release notes](https://github.com/Sapphire-Ruby/SnapKey/releases/tag/v0.2.0) for SHA-256 checksums.

Choose **隐藏到托盘** to hide the panel, then switch to any resizable window. Double-click the tray icon to open SnapKey again. Use the tray menu to pause shortcuts or quit before upgrading.

## Default controls

Hold **CapsLock** throughout each sequence. Release each letter before pressing it again. There is no double-tap timer.

| Keys | Result |
| --- | --- |
| Q / E | Top left / top right |
| A / D | Left / right half |
| Z / C | Bottom left / bottom right |
| S | Maximize |
| 1 / 2 / 3 | Left / center / right column. Turn on **启用三竖栏** first. |
| A A / D D | Move one display left / right |
| W W / S S | Move one display up / down |
| D D Q | Move to the display on the right and snap to its top left |
| D D S | Maximize on the display to the right |

![Examples of a 2-to-1 split, four equal quarters, and three columns with a wide middle column](docs/layouts.svg)

Only the foreground window moves. To arrange several apps, switch to each one and choose its position. By default the screen is split evenly and three-column mode is off.

![SnapKey main panel](docs/panel.png)

## Settings

Choose **自定义设置** to customize SnapKey. Shortcuts pause while editing. Click **保存并应用** to save changes. **恢复推荐配置** immediately restores all recommended settings. You can undo the reset before leaving the editor.

- **[快捷键 · Shortcuts](docs/keys.png)** — Choose a trigger from the dropdown. Click a key to reassign it, right-click to clear, or press Esc to cancel recording. Single and double taps can share a key. SnapKey checks duplicate assignments and checks for registered system hotkeys where Windows supports it. App-local shortcuts and other keyboard hooks may still conflict.
- **[分屏比例 · Ratios](docs/ratios.png)** — Enter integer weights from 1 to 999. Try 2 and 1 for a wider left pane, or 1, 2 and 1 to give the middle column half the screen. The layout uses each display's work area.
- **[跨屏操作 · Displays](docs/cross.png)** — Set a key and tap count for each direction, choose where the window lands and optionally wrap around at the edge. Displays must be in extended mode. SnapKey follows the layout in Windows display settings.

## Local behavior and limitations

Preferences are saved in `%LOCALAPPDATA%\SnapKey\preferences.txt`. SnapKey uses a low-level Windows keyboard hook to recognize shortcuts. It does not log keystrokes, connect to the network or add itself to startup. Use `--tray` to start hidden and `--paused` to start with shortcuts disabled.

Fixed-size, elevated or exclusive fullscreen windows may not respond. Individual apps can impose minimum dimensions. Moving windows does not create Windows Snap Groups.

## Build and test

Run Windows PowerShell from the repository root. The build uses the C# compiler included with .NET Framework 4.8. No NuGet packages are required.

```powershell
.\build.ps1
.\build.ps1 -Test
.\build.ps1 -DesktopTest
```

The output is `bin\SnapKey-v0.2.0.exe`. Add `-Stage` to build into `obj` while the app is running. Desktop tests move only their own sample window.

The desktop tests ran on a single Windows 10 display. Multi-monitor routing was tested with simulated coordinates. Reports from physical mixed-DPI and hot-plug setups are welcome. Please include your Windows version, display arrangement, scaling, target app and key sequence in [an issue](https://github.com/Sapphire-Ruby/SnapKey/issues).

[MIT License](LICENSE) · Copyright © 2026 SnapKey contributors
