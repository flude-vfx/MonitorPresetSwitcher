# Monitor Preset Switcher

<img width="754" height="515" alt="Screenshot 2026-12-01 224929" src="https://github.com/user-attachments/assets/346f9c41-df44-4ad7-9b72-10ea9157e61d" />

A portable Windows utility for saving and restoring NVIDIA Surround/Panoramic display layouts and the associated Windows desktop arrangement.

It is designed for people who regularly move between independent displays and a Surround setup with an extra monitor.

> This is an independent project. It is not affiliated with, endorsed by, or supported by NVIDIA.

## Highlights

- Save named monitor presets from the current NVIDIA and Windows display state.
- Recreate NVIDIA Surround/Panoramic grids with NVAPI.
- Restore the Windows placement of each active display after the grid is ready.
- Rebind display paths to freshly detected monitor identities, reducing failures after reconnecting displays.
- Revert automatically if a switch is not confirmed within 20 seconds.
- Preview presets with topology-aware mini monitor diagrams.

## Requirements

- Windows 10 or later
- NVIDIA GPU and driver with NVAPI Mosaic/Panoramic support
- The physical monitors and connection topology used when the preset was saved

## Quick start

1. Download and extract the latest release ZIP.
2. Keep `MonitorPresetSwitcher.exe` and `NvApiSurroundBridge.exe` together.
3. Configure a display setup in NVIDIA App and Windows Display Settings.
4. Open the switcher and select **Capture current layout**.
5. Name the preset. Select it later and choose **Apply preset**.
6. Confirm the working layout within 20 seconds, or it is restored automatically.

The app creates `monitor-presets.json` beside the executable. This is personal machine data and is deliberately ignored by Git. Use `monitor-presets.example.json` only as a clean starting point.

## Limitations

- A preset can fail safely if monitors are missing, connected through different hardware, use incompatible modes, or the NVIDIA driver rejects the saved grid.
- NVIDIA Surround/Panoramic topology is handled through NVAPI. Not every NVIDIA App display option, including all G-SYNC/VRR behavior, is currently exported as a preset.
- Always keep the rollback confirmation visible when testing a newly created preset.

## Build from source

Install Visual Studio 2022 Build Tools with the **Desktop development with C++** workload and .NET Framework 4.8 developer tools. Then run:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\Build-Release.ps1
```

The script downloads NVIDIA's public NVAPI SDK headers and import library, then creates a portable release in `dist\MonitorPresetSwitcher`. The installed NVIDIA driver provides the NVAPI runtime; no NVIDIA DLL is redistributed by this project.

## Contributing

Bug reports should include Windows version, GPU/driver version, monitor connection type, the preset's active display count, and the exact error message. Do not attach your personal `monitor-presets.json` unless you first remove hardware-identifying information.

## License

Licensed under the [MIT License](LICENSE).
