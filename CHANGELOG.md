# Changelog

All notable changes to this project will be documented in this file.

## [2.0.0] - 2026-12-20 — Nothing X 3.10.7 UI Redesign & Full Protocol Parity

### Added
- **1:1 Nothing X `3.10.7` Desktop UI Redesign:** Complete matte OLED redesign with embedded official Nothing fonts (`Ndot 55/57`, `NType 82`, `Lettera Mono LL`, `Space Grotesk`), 34 custom vector icons (`NothingIcons.xaml`), brand accent theming (Nothing Red / CMF Orange), per-colorway studio renders, circular **My Devices** switcher, minimal battery bars, and a dark elevated toast notification pill.
- **Dynamic Multi-Device Capability Registry (`DeviceCapabilities.cs`):** Automatic model & colorway detection (`0xC01C`, `0xC00C`) supporting 14+ Nothing and CMF earbuds/headphones with per-model SPP headers (`0x0160`/`0x0660`, `[0x06]`/`[0x07]` empty-query endpoints), EQ engines, Spatial Audio options, and Controls layouts.
- **Live Personal Sound Profile Control (`0xC05A`, `0xC05B`, `0xF05C`, `0xF05D`, `0xE019`):** Reads `getAudiodoProfileOn` (`0xC05A`) and `getAudiodoConnectStatus` (`0xC05B`) and toggles stored Audiodo Personal Sound Profiles live via `0xF05C` from both Overview and the System Tray.
- **Interactive Stepped Ultra Bass Capsule Slider:** Full click-anywhere, click-and-drag, and Left/Right arrow-key stepping across Levels 1–5 with instant visual tracking and coalesced `0xF051` updates.
- **Live Wear & Case Status Detection (`0xC00A` / `0xE002`):** Decodes Left/Right/Case connection, in-case, and in-ear flags for the live sidebar status badge and pre-action safety checks.
- **EQ Profile JSON Import / Export (`EqProfileExport.cs`) & Live Debounced EQ:** Dragging the 3-band circular dial or 8-band parametric curve live-applies to earbuds with debouncing, displays live DSP headroom `Preamp` attenuation, and supports saving/loading JSON profiles.
- **Controls Auto-Sync & Noise Control Cycle Checkboxes (`0xC018` / `0xF003`):** Live customization of Noise Control cycle combinations (`10`, `20`, `21`, `22`) with minimum-2 validation, automatic both-ear synchronization, instant auto-save, and official factory default restore.
- **Android `3.10.7` Safety Confirmations & Auto-Reconnect:** In-ear Volume Warning for Find My Device (`0xF002`), Earbuds Reboot Required confirmation + automatic reconnect after AAC/LDAC/LHDC switching (`0xF01C`), and wear pre-check + auto-stop for Ear Tip Fit Test (`0xF014` / `0xE00D`).
- **Native Windows System Tray (`TrayService.cs`):** Live battery tooltip, quick ANC / Ultra Bass / Low Lag / Personal Sound toggles, `Minimize to Tray on Close` setting, and quick restore/exit.
- **Hardware & OTA Diagnostics:** Queries `0xC006` (Serial Number, HW version, Mfg date CSV), `0xC008` (Upgrade Capability), `0xC00D` (Supported Features bitmask), `0xC042` (Firmware Version), non-intrusive RFCOMM SDP service inventory (`Nothing SPP`, `BES OTA`, `Audiodo ASPEN`), and syncs UTC/Timezone (`0xF00A` / `0xF070`).

### Fixed
- **Unsolicited Push Frame Separation (`NothingProtocol.cs`):** Unsolicited `fsn=0, control=0x0120` device pushes (`0x4041`, `0x404F`, `0x404E`, `0x4050`, `0x4044`, `0x400E`, `0x4029`, `0x4027`, `0xE002`, `0xE003`, `0xE019`) no longer hijack pending `SendAndWait` replies and update UI state in real time; host FSN now wraps `1..255 -> 1` cleanly.
- **Simple 3-Band EQ DSP Preamp & `B184` Filter Parameters (`SimpleEq.cs`):** Implemented Nothing X `3.10.7` headroom preamp (`TotalGain = -max(0, max(gains))`), corrected `B184` Mid Q (`0.66`) and Treble frequency (`3500 Hz`), and added support for 53-byte unsolicited `0x4044` pushes.
- **Multi-Packet Dual Connection List (`NothingProtocol.cs`):** Iterates all `0..totalPackages-1` pages of `0xC028`, decodes LSB-first wire MACs to MSB-first display while preserving raw wire bytes for `0xF01B`, and updates live `(X/2)` and `CURRENT` badges.
- **Handshake & High-Quality Audio Opcodes:** Removed erroneous `0xF012` (`SET_CALIBRATION`) call on connect; aligned `0xC029`/`0xF01C` codec mapping (`0x00=AAC`, `0x01=LHDC`, `0x02=LDAC`); aligned `0xC05A` (`profileOn`) vs `0xC05B` (`audiodoConnected`).
- **Ultra Bass Hit-Testing & Sidebar Scrollability:** Fixed unfilled Ultra Bass segment hit-testing (`Background="Transparent"`), added scrollable sidebar rail for compact/high-DPI screens, and fixed `WearStatusSummary` change notification on `HasWearStatus`.

### Documentation
- Completely updated [PROTOCOL.md](PROTOCOL.md) with the full Nothing X `3.10.7` RFCOMM / SPP specification verified against `base.apk`, `libapp.so`, and live `B184` captures.
- Added live desktop screenshots and updated [README.md](README.md).

---

## [1.x] - Prior Releases
### Added
- **Window State Persistence:** Persisted `Top`, `Left`, `Width`, `Height`, and `WindowState` in JSON `AppSettings`.
### Fixed
- **Dual Connection List Bug:** Masked MSB (`& 0x7F`) on compressed Bluetooth device name length bytes.
### Changed
- **UI Button Unification:** Consolidated action buttons under a unified Nothing Pill style.
