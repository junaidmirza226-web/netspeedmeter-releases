# NetSpeedMeter

![Example readings in Mbps](sample.png)

A floating Windows meter for live download and upload traffic. Cyan shows downloads and pink shows uploads. The graph covers roughly 12 seconds. Readings include local traffic and depend on active adapters.

**[Download NetSpeedMeter.exe](https://github.com/junaidmirza226-web/netspeedmeter-releases/releases/latest/download/NetSpeedMeter.exe)** · [Versions and checksums](https://github.com/junaidmirza226-web/netspeedmeter-releases/releases)

Save the executable in a writable folder and double-click it. Designed for Windows 10 and 11 with .NET Framework 4.8. No installer. The executable is unsigned and Windows may show a warning. Compare the release SHA-256 with `Get-FileHash .\NetSpeedMeter.exe` in PowerShell.

- Drag the dots to move it. Right-click the meter or tray icon to lock it, change opacity or snap to the taskbar.
- Choose **Show in Mbps** for decimal megabits per second. The default uses bytes per second with 1024-based units.
- If hidden, use **Show Floating Meter** in the tray menu. Choose **Exit** before replacing the file.
- **Start with Windows** is optional. Disable it before moving or deleting the app.
- Preferences live in settings.ini beside the app or under %APPDATA%\NetSpeedMeter. Delete the settings file while the app is closed to reset it.

## How readings work

Every half second, the meter reads Windows network counters locally. It sends no telemetry and runs no speed test. It skips loopback and tunnel interfaces and prefers adapters that appear physical. VPNs and virtual switches can still affect totals. New adapters need two samples. A decreasing counter contributes zero for that direction. After a gap over five seconds the first reading is zero.

The meter floats over the desktop. Snap uses the primary display and falls back to the desktop when a horizontal taskbar is too small. Drag it clear of other icons before locking it.

## Build and test

Free and open source under the [MIT license](LICENSE). On Windows with .NET Framework 4.8, run `build.bat` from Command Prompt to create `bin\NetSpeedMeter.exe`. Run `build.bat test` to exercise a copy in a fresh folder under bin. The test briefly displays a meter and tray icon, checks simulated counters, units, snapping and saved visibility, and writes a sample image.

The manual GitHub Actions workflow runs those tests on Windows Server 2022 and 2025. For desktop testing on Windows 10 and 11, check drag and lock at different scaling levels, disconnect a secondary display, switch between Wi-Fi and Ethernet during a download, and sleep and resume. Check for off-screen placement and short-lived spikes.
