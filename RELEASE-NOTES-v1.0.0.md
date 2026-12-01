# Monitor Preset Switcher v1.0.0

First public release of Monitor Preset Switcher.

## Highlights

- Save and restore named Windows display layouts.
- Switch NVIDIA Surround/Panoramic grids with NVAPI.
- Restore the extra monitor placement after Surround is rebuilt.
- Rebind fresh display paths by monitor identity, reducing stale-ID failures.
- Revert automatically if a changed layout is not confirmed within 20 seconds.
- Dark black, orange, and green preset-card interface with topology-aware diagrams.

## Install

Download and extract `MonitorPresetSwitcher-v1.0.0-portable.zip`, then run
`MonitorPresetSwitcher.exe`. Keep it next to `NvApiSurroundBridge.exe`.

## Notes

Windows 10+ and an NVIDIA driver that supports NVAPI Mosaic/Panoramic grids are
required. This is an independent project and is not affiliated with NVIDIA.
