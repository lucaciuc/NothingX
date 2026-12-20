# Nothing X for Windows

An unofficial, native Windows desktop companion for **Nothing** and **CMF by Nothing** audio devices — redesigned to match the official **Nothing X `3.10.7`** Android app with full live Bluetooth SPP protocol parity.

Built in **C# / .NET 8 WPF** by reverse-engineering the official Nothing X `3.10.7` Android package and validating commands directly against live Bluetooth Classic RFCOMM / SPP captures.

---

## Screenshots (Live on Windows)

### Device Overview
![Device Overview](docs/screenshots/02_overview.png)

### Equaliser (Dirac Opteo & 3-Band / 8-Band Custom EQ)
![Equaliser](docs/screenshots/03_equaliser.png)

### Touch & Button Controls
![Controls](docs/screenshots/04_controls.png)

### Device Settings & Hardware Diagnostics
![Device Settings](docs/screenshots/05_settings.png)

<details>
<summary>More screenshots — Device Discovery & Live Protocol Monitor</summary>

#### Paired Device Discovery
![Connect Device](docs/screenshots/01_connect.png)

#### Live CRC-16/MODBUS Protocol Monitor
![Protocol Monitor](docs/screenshots/06_protocol.png)

</details>

---

## Highlights & Features

- **1:1 Nothing X `3.10.7` Desktop UI:**
  - Authentic matte OLED dark palette (`#000000` / `#101010` / `#1C1C1C`), official embedded Nothing typography (`Ndot 55/57`, `NType 82`, `Lettera Mono LL`, `Space Grotesk`), 34 custom vector icons, brand accent theming (Nothing Red / CMF Orange), and per-colorway studio renders.
  - Circular **My Devices** switcher strip, live **Left / Right / Case** minimal battery bars (hiding Case automatically when buds are out of the case), and live **Wear Status** badge (`Both in ear`, `Left in ear`, `In charging case`, etc.).
- **Dynamic Multi-Device Adaptation:**
  - Automatically identifies connected hardware via `0xC01C` (Model ID) and `0xC00C` (Colorway ID) and adapts framing headers (`0x0160` vs `0x0660`, `[0x06]`/`[0x07]` query endpoints), EQ engine, ANC modes, Spatial Audio options, and Controls layout per device.
- **Noise Control & Spatial Audio:**
  - Switch between **Noise Cancellation** (`Low`, `Mid`, `High`, `Adaptive`), **Transparency**, and **Off** with real-time hardware sync (`0xC01E` / `0xF00F` / `0xE003`).
  - Full **Spatial Audio** control (`Off`, `Fixed`, `Head-tracking`, `Concert`, `Cinema` per device via `0xC04F` / `0xF052`).
- **Interactive Ultra Bass Slider:**
  - Toggle **Ultra Bass** and click, drag, or use arrow keys across all 5 stepped levels (`0xC04E` / `0xF051`) with preserved remembered level.
- **Equaliser with Live DSP Headroom Preamp & JSON Import/Export:**
  - Supports **CMF Dirac Opteo** presets (`0xC050` / `0xF01D`), **Nothing Standard** presets (`0xC01F` / `0xF010`), **3-Band Simple Custom EQ** (`0xC044` / `0xF041`) with automatic Nothing X `3.10.7` headroom preamp (`TotalGain = -max(0, max(gains))`), and **8-Band Advanced Parametric EQ** (`0xC04C`/`0xF04F` + `0xC04D`/`0xF050`).
  - Live-debounced application as you drag + **Import / Export** custom EQ profiles as JSON.
- **Personal Sound Profile (`0xC05A` / `0xC05B` / `0xF05C` / `0xE019`):**
  - Read live status and toggle stored Audiodo Personal Sound Profiles directly from the Overview card or Windows System Tray *(initial audiogram calibration remains in the Nothing X mobile app)*.
- **Controls & Noise Control Cycle Modes (`0xC018` / `0xF003`):**
  - Remap **Double Tap**, **Triple Tap**, **Tap & Hold**, and **Double Tap & Hold** independently per Left/Right earbud (or Headphone Roller/Paddle/Action Button), customize **Noise Control cycle checkboxes** (minimum 2 of 3 modes, auto-synced across both earbuds), and restore official factory defaults.
- **Dual Connection (Multipoint `0xC027` / `0xC028` / `0xF01A` / `0xF01B`):**
  - Full multi-packet paired device list (`0..N-1` pages), active `CURRENT` device badge, live `(X/2)` connected counter, and one-click connect/disconnect switching.
- **Device Settings, Safety Checks & System Tray:**
  - **High-Quality Audio** (`AAC`, `LDAC`, `LHDC` via `0xC029` / `0xF01C`) with reboot confirmation and automatic reconnect.
  - **Low Lag Mode** (`0xC041` / `0xF040`), **In-Ear Detection** (`0xC00E` / `0xF004`), **Auto Power-Off** (`0xC011` / `0xF00B`), **Ear Tip Fit Test** (`0xF014` / `0xE00D` with wear pre-check), and **Find My Device** (`0xC002` / `0xF002` with in-ear volume warning).
  - **Native Windows System Tray** with live battery tooltip, quick ANC / Ultra Bass / Low Lag / Personal Sound controls, and optional **Minimize to Tray on Close**.
  - **Firmware & Hardware Diagnostics (`0xC006`, `0xC008`, `0xC00D`, `0xC042`)** + live **CRC-16/MODBUS Protocol Monitor**.

---

## Supported Devices

Capabilities, renders, EQ engines, and SPP framing automatically adapt across **14+ Nothing & CMF models**:

| Brand | Models |
|---|---|
| **CMF by Nothing** | CMF Buds 2 Plus (`B184`) *(live-verified)*, CMF Buds 2 (`B185`), CMF Buds 2a (`B179`), CMF Buds Pro 2 (`B172`/`B187`), CMF Buds (`B168`), CMF Neckband Pro (`B164`), CMF Headphone Pro (`B175`) |
| **Nothing** | Nothing Ear (`B171`), Nothing Ear (a) (`B162`/`B183`), Nothing Ear (2) (`B155`), Nothing Ear (3) (`B173`/`B201`), Nothing Ear (3a) (`B190`), Nothing Ear (open) (`B174`), Nothing Headphone (1) (`B170`/`B192`), Nothing Headphone (a) (`B186`/`B198`) |

---

## Installation & Usage

1. **Pair your device:** Pair and connect your Nothing or CMF earbuds/headphones in **Windows Bluetooth Settings**.
2. **Download:** Grab the latest self-contained `Nothing X.exe` from the [Releases](../../releases) page (no .NET runtime install required).
3. **Connect:** Launch `Nothing X.exe`, pick your paired device, and click **Connect**.

### Building from Source
Requires Windows 10/11 and the [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0):

```powershell
dotnet build NothingX/NothingX.csproj -c Release
```

---

## Protocol Documentation

See [PROTOCOL.md](PROTOCOL.md) for the complete reverse-engineered **Nothing X `3.10.7`** Bluetooth Classic RFCOMM / SPP specification, including framing variants, CRC-16/MODBUS checksums, unsolicited `fsn=0` push handling, and verified opcodes.

---

*Disclaimer: This is an unofficial, community-made project. It is not affiliated with, endorsed by, or associated with Nothing Technology Limited. All product names, logos, and brands are property of their respective owners.*
