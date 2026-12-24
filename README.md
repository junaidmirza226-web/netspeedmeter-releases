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

This repository hosts downloads and a compatibility test. The app reads Windows network counters locally. It does not run a bandwidth test or send telemetry.
