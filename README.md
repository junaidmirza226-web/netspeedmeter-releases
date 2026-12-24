# NetSpeed Meter

See current download and upload rates at a glance. The cyan arrow points down, the pink arrow points up. Pick the full view for a roughly 12-second history or the two-row compact view for a crowded taskbar.

![Full view with graph](sample.png) &nbsp; ![Compact view](compact.png)

**[Download NetSpeedMeter.exe](https://github.com/junaidmirza226-web/netspeedmeter-releases/releases/latest/download/NetSpeedMeter.exe)** · [Release notes and SHA-256 checksums](https://github.com/junaidmirza226-web/netspeedmeter-releases/releases)

Designed for Windows 10 and 11 with .NET Framework 4.8. Save the file in a writable folder and double-click it. No installer, ads or telemetry. The executable is unsigned. Windows may display a warning. Check the download with `Get-FileHash .\NetSpeedMeter.exe` in PowerShell and compare it with SHA256SUMS.txt on the same release.

## Make it fit

- Drag anywhere to move the meter. Right-click it or its notification area icon for controls. **Snap to Taskbar** uses the primary display and tries to leave room for the notification area. This is a floating window. It cannot reserve space among taskbar buttons. Drag it to a clear spot if they overlap.
- Choose **Compact mode** for two stacked readings. Toggle **Show in bits/s (auto units)** for decimal Kbps, Mbps and Gbps. The default shows bytes per second using 1024-based KB, MB and GB.
- **Lock Position** stops dragging. With **Click through when locked** enabled, clicks reach the window underneath. **Right-click the tray icon to unlock** or show a hidden meter. Look under the hidden icons arrow if necessary.
- **Network adapter** defaults to Automatic. Select a specific interface to measure just Wi-Fi, Ethernet or a VPN. A disconnected selection reads zero until it returns. Switch back to Automatic to follow other connections.
- **Start with Windows** is optional. Turn it off before moving or deleting the executable. Choose **Exit** in the tray before upgrading. Replace the executable in place to keep preferences. To reset, exit and remove settings.ini beside the app or under %APPDATA%\NetSpeedMeter.

## What the numbers mean

The app samples local Windows counters every half second. Traffic includes local transfers. It does not run a speed test. Automatic mode skips loopback and tunnel interfaces and uses adapter descriptions to prefer physical links. Virtual adapters can still cause double counting. Selecting one interface avoids summing multiple links.

New connections need two samples. Decreasing counters contribute zero for that direction. A resume notification or a pause over five seconds clears the graph and resets the baseline.

## Build and test

Free and open source under the [MIT license](LICENSE). On Windows with .NET Framework 4.8, use Command Prompt.

- `build.bat` creates `bin\NetSpeedMeter.exe`.
- `build.bat test` runs a copy in a fresh folder under bin. It briefly displays a meter and tray icon, tests simulated counters, adapter selection, units, snapping, window styles and saved settings, and renders both previews.
- `build.bat test measure` adds a one-minute sample of CPU, working set and handles including the test harness.

GitHub Actions runs the tests on Windows Server 2022 and 2025 on manual dispatch. Desktop checks still worth doing include Windows 10 and 11 at different scaling levels, Explorer restarts, real sleep and resume, VPN reconnects and changing displays during a transfer.
