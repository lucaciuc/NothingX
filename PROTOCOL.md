# Nothing X Bluetooth SPP Protocol Specification (`3.10.7`)

This document captures the verified Bluetooth Classic RFCOMM / SPP protocol, framing variants, command opcodes, and architectural discoveries obtained by reverse-engineering the official **Nothing X `3.10.7`** Android package (`com.nothing.smartcenter`, `base.apk` DEX + `libapp.so` ARM64 Flutter AOT via IDA Pro 9.5 & REA JADX) and correlating directly against live USB-ADB RFCOMM traces on **CMF Buds 2 Plus (`B184`, firmware `1.0.1.54`)**.

---

## 1. Frame Structure, Checksum & RFCOMM Service Inventory

Every Nothing X control SPP packet follows an 8-byte header + variable payload + 2-byte CRC trailer:

```text
Offset  Size  Field      Description
------  ----  ---------  -----------------------------------------------------------------
0x00    1B    Magic      Always 0x55
0x01    2B    Control    Little-endian 16-bit flags:
                           bit 5  (0x0020): CRC present
                           bit 6  (0x0040): MultiFrame / direct request-response flag
                           bits 8..11:      DeviceType nibble (1 = TWS/UnknownProtocol, 6 = Elekid/Crobat)
0x03    2B    Command    Little-endian 16-bit opcode (Query 0xC0xx, Set 0xF0xx, Notify 0xE0xx)
0x05    2B    Length     Little-endian payload byte count
0x07    1B    FSN        Frame Sequence Number (1..255 wrapping for host requests; 0 for unsolicited pushes)
0x08    NB    Payload    Command payload (0..N bytes)
0x08+N  2B    CRC-16     Little-endian CRC-16/MODBUS over bytes [0 .. 0x08+N-1]
```

### Complete RFCOMM Service UUID Inventory (Live-Observed via `dumpsys bluetooth_manager` on `B184`)
| RFCOMM Service UUID | Role / Protocol | Verified Source |
|---|---|---|
| `aeac4a03-dff5-498f-843a-34487cf133eb` | **Nothing X Main Control SPP** (`0x55` framed protocol, RFCOMM port 16 on B184) | Live ADB + JADX |
| `0000fdb3-d86c-4e01-8b59-3b050b7afc9c` | **Audiodo ASPEN BR/EDR RFCOMM** (Personal Sound Profile calibration & audiogram sync, `libAspen.so` v`2.10.0`, port 30) | Live ADB + `BluetoothConnectionBREDR` |
| `66666666-6666-6666-6666-666666666666` | **BES SPP OTA Transport** (`UnknownCommonOTAProcess.getSppUUID()`) | REA JADX (`ev_64fb529d`) + Live SDP |
| `99999999-9999-9999-9999-999999999999` | BES Secondary / Debug SPP | Live SDP |
| `df21fe2c-2515-4fdb-8886-f12c4d67927c` | Google Fast Pair RFCOMM | Live SDP |

### Checksum & Device-Specific Headers
- **CRC-16 Algorithm:** `com.nothing.base.util.Utils.obtainCrc16()` uses **CRC-16/MODBUS** (polynomial `0xA001` reflected, initial value `0xFFFF`, no final XOR, appended **little-endian**).
- **FSN Wrapping (Live-Verified):** Host requests increment `0x01 .. 0xFE -> 0xFF -> 0x01`, skipping `0x00` (which is reserved for unsolicited pushes).
- **Control Header & Endpoint Matrix (Verified via `HeadsetSppConnector`):**
  | Device Family | Model IDs | Control Header | Empty-Query Endpoint Byte |
  |---|---|---|---|
  | Nothing / CMF TWS Earbuds | `B184`, `B171`, `B172`, `B173`, `B162`, `B155`, `B179`, `B185`, `B190`, `B174` | `0x0160` (`DeviceType=1`) | *None* (`0`-byte payload) |
  | Nothing Headphone (1) / CMF Headphone Pro | `B170`, `B175` | `0x0660` (`DeviceType=6`) | *None* |
  | Nothing Headphone (a) / Headphone (1) Pro | `B186`, `B198`, `B192` | `0x0160` (`DeviceType=1`) | `[0x06]` appended on empty queries |
  | Nothing Speakers | `E494`, `E495` | `0x0160` (`DeviceType=1`) | `[0x07]` appended on empty queries |

---

## 2. Direction Bit (`0x8000`) & Unsolicited Pushes (`fsn=0, control=0x0120`)

1. **MSB Request/Response Bit (`0x8000`):**
   - Host → Device sends opcodes with bit 15 set (`0xC0xx` queries, `0xF0xx` sets).
   - Device → Host replies clear bit 15 (`0xC007` → `0x4007`, `0xF052` → `0x7052`).
   - Re-applying `Command | 0x8000` normalizes any incoming query/set response back to its canonical constant.
2. **Unsolicited State-Sync Pushes (Live-Verified on `B184` `1.0.1.54`):**
   - Earbuds proactively emit `0x40xx` or `0xE0xx` frames with **`fsn = 0` and `control = 0x0120`** (bit `0x40` cleared) before/alongside direct `0x0160` replies:
     - ANC changed → `0xE003` (`01 [mode] 00 02 [level] 00`)
     - Low Lag Mode → `0x4041` (`01` / `02`)
     - Spatial Audio → `0x404F` (`00` / `01`)
     - Ultra Bass → `0x404E` (`[enabled, level*2]`)
     - Dirac EQ preset → `0x4050` (`[01..06]`)
     - Simple Custom EQ → `0x4044` (53 bytes: standard 44-byte EQ payload + 9 zero padding bytes)
     - In-Ear Detection → `0x400E` (`01 01 00/01`)
     - Dual Connection → `0x4027` (`00` / `01`)
     - Personal Sound Profile → `0xE019` (`[profileOn, audiodoConnected]`, e.g. `00 01` / `01 01` with ASPEN attached, `00 00` / `01 00` without ASPEN)
   - **Parser rule:** Never let an unsolicited `fsn == 0 && (control & 0x40) == 0` frame resolve an in-flight `SendAndWait` request; route it directly to the live state handler.

---

## 3. Verified Handshake, Identity & Telemetry Opcodes

| Query / Set | Opcode | Wire Payload & Parsing | Verification Source |
|---|---|---|---|
| Protocol Handshake | `0xC001` | Empty (or `[0x06]`) → ASCII protocol version. **Do NOT send `0xF012` on connect** (`0xF012` is `SET_CALIBRATION`). | `3.10.7` JADX + live `B184` |
| Firmware Version | `0xC042` | Empty → UTF-8 version string (e.g. `"1.0.1.54"`). | `3.10.7` `GET_HOST_VERSION_DEVICE` + live `B184` |
| Hardware Model ID | `0xC01C` | Empty → 2-byte LE hex model code (`84 B1` → `"B184"`, `86 B1` → `"B186"`). | `3.10.7` JADX + live `B184` |
| Colorway ID | `0xC00C` | Empty → 1-byte or ASCII hex colorway (`"01"` Black, `"02"` White/Light Grey, `"03"` Blue, `"07"` Orange, `"08"` Yellow, `"09"` Silver, `"10"` Pink). | `3.10.7` `GET_REMOTE_COLOR_ID` + live `B184` |
| Configuration / Serial | `0xC006` | Empty → `[count]` + UTF-8 newline-separated `type,sub,value` CSV rows (`1`=HW ver, `2`=SW ver, `4`=**Serial Number**, `5`=Mfg date). | REA JADX `DeviceConfiguration` (`ev_08aa7094`) |
| Upgrade Capability | `0xC008` | Empty → hardware OTA readiness / capability bytes (`GET_UPGRADE_CAPABILITY`). | REA JADX `TWSDeviceExtKt.upgradeCapability` (`ev_509944f6`) |
| Earphone Wear / Case Status | `0xC00A` / `0xE002` | `[count, devId, flags, ...]` (`devId`: `2`=Left, `3`=Right, `4`=Case, `6`=Stereo). Bit flags: `0x01` = `inCase` / `caseIsOpen`, `0x04` = `inEar`, `0x80` = `isConnect`. Live on `B184` out-of-case: `03 02 82 03 82 00 00`. Queried before Ear Tip Fit Test and Find My Earbuds. | REA JADX `EarphoneStatus` (`ev_a8fa41ec`, `ev_b7af6f27`) + live `B184` |
| Supported Features | `0xC00D` | Empty → 3-byte LE bitmask (live `B184`: `43 60 92`). | REA JADX `DeviceSupportFeature` (`ev_0e1e5040`) + live `B184` |
| Battery Levels | `0xC007` / `0xE001` | `[count, id0, val0, ...]` where `level = val & 0x7F`, `charging = (val & 0x80) != 0`; IDs: `2`=Left, `3`=Right, `4`=Case, `5`=TWS, `6`=Stereo Headphone, `7`=Speaker. When buds are out of case, `count=2` omits Case. | `3.10.7` `DeviceBattery` + live `B184` |
| Sync UTC / Timezone | `0xF00A` / `0xF070` | `0xF00A`: 4-byte LE Unix seconds; `0xF070`: 4-byte LE Unix seconds + 1-byte timezone code (`utcOffsetHours + 15`). | Live `3.10.7` `logcat` (`700a`, `7070`) |

---

## 4. Verified Feature Control Opcodes

### Noise Control (`0xC01E` / `0xF00F` / `0xE003`) — All 6 Modes Live-Verified on `B184`
- **Query (`0xC01E`):** Send `[0x03]` → returns 3-byte triplets `[key, mode, value]`:
  - `key = 1`: Active mode (`1`=High, `2`=Mid, `3`=Low, `4`=Adaptive, `5`=Off, `6`=Comfortable, `7`=Transparency, `8`=Smart Adaptive).
  - `key = 2`: Remembered ANC intensity level (`1..4`).
- **Set (`0xF00F`):** `[0x01, mode_or_level, 0x00]`. Triggers unsolicited `0xE003` (`01 [mode] 00 02 [level] 00`) followed by `0x700F` ack (`00`).

### Spatial Audio (`0xC04F` / `0xF052`) — Verified via IDA 9.5 `libapp.so @ 0x01c334b0` + Live `B184`
2-byte payload `[mode, headTrackFlag]`:
- `Off` = `[0x00, 0x00]`
- `Fixed` = `[0x01, 0x00]` (`B184`, `B173`, `B172`, `B170`)
- `Head-tracking` = `[0x01, 0x01]` (`B170`, `B192`)
- `Concert` = `[0x02, 0x00]` (`B186`/`B198`, `B175`)
- `Cinema` = `[0x03, 0x00]` (`B186`/`B198`, `B175`)

### Ultra Bass (`0xC04E` / `0xF051`) — Live-Verified on `B184`
- Payload: `[enabled (0x00/0x01), level * 2]` (`LSL #1` in ARM64 AOT): Level `1..5` encodes as `0x02, 0x04, 0x06, 0x08, 0x0A`.
- Disabling preserves the remembered level in byte 1 (live confirmed: `00 04` = Off preserving Level 2, `01 04` = On Level 2).

### Low Lag Mode (`0xC041` / `0xF040`) — Live-Verified on `B184`
- **Set (`0xF040`):** **1-byte payload**: `[0x01]` = On, `[0x02]` = Off.
- **Query (`0xC041`):** Returns `[0x01]` (On) or `[0x02]` (Off).

### Equalizer Systems — Live-Verified Byte-for-Byte on `B184`
- **CMF Dirac Opteo Presets (`0xC050` / `0xF01D`):** `[preset, 0x00]` where `1`=Rock, `2`=Electronic, `3`=Pop, `4`=Enhance Vocals, `5`=Classical, `6`=Custom.
- **Nothing Standard Presets (`0xC01F` / `0xF010`):** `[preset]` where `0`=Balanced, `1`=Voice, `2`=More Treble, `3`=More Bass, `5`=Custom, `6`=Dirac Opteo.
- **3-Band Simple Custom EQ (`0xC044` / `0xF041`):**
  - 44-byte query/set payload = `1B bandCount(3)` + `4B totalGain(float32 LE)` + `3 × 13B` bands (`1B type, 4B gain, 4B freqHz, 4B Q`).
  - **DSP Headroom Preamp Formula (Verified via REA JADX `BaseEqualizerViewModel.setCustomEQ` `ev_e379f989` + live `B184`):**
    `totalGain = -max(0.0f, max(Bass, Mid, Treble))`
    (e.g. `Bass +4 / Mid -1 / Treble +2` → `totalGain = -4.0f`; `Bass 0 / Mid -1 / Treble +2` → `totalGain = -2.0f`).
  - **Exact `B184` Filter Parameters (Verified live + `com.nothing.gligar.equalizer.EqualizerViewModel` `ev_9182674d`, `ev_cff533f1`):**
    - Band 0: Mid (`type=1` Peak, `980.0 Hz`, **`Q = 0.66`**)
    - Band 1: Treble (`type=2` High Shelf, **`3500.0 Hz`**, `Q = 1.0`)
    - Band 2: Bass (`type=0` Low Shelf, `140.0 Hz`, `Q = 0.8`)
  - Note: Unsolicited `0x4044` pushes after `0xF041` arrive as 53 bytes (44-byte payload + 9 zero trailing bytes); parsers must read the first 44 bytes cleanly.
- **8-Band Advanced Parametric EQ (`0xC04C`/`0xF04F` mode + `0xC04D`/`0xF050` values):** Supported on Nothing Ear (`B171`), Ear (2) (`B155`), Ear (3) (`B173`), Ear (3a) (`B190`), Headphone (1) (`B170`), Headphone (a) (`B186`/`B198`). Query `0xC04D` sends 2-byte LE profile index `[0x00, 0x00]`.

### Controls / Gestures (`0xC018` / `0xF003`) — Live-Verified on `B184`
- Payload: `[count, (device, button, gesture, operation) × count]`.
  - `device`: `2`=Left, `3`=Right, `4`=Case, `6`=Headphone.
  - `button`: `1`=Default/Touch/Roller, `5`=Slide, `9`=Dial, `10`=Headphone Action Button.
  - `gesture`: `1`=SingleTap, `2`=DoubleTap, `3`=TripleTap, `7`=Tap&Hold, `9`=DoubleTap&Hold.
  - **Noise Control Cycle Checkboxes (Verified via REA JADX `ControlOperationViewModel` `ev_c73a6a79` + live `B184`):**
    - `10` (`0x0A`): Noise Cancellation + Transparency + Off (all 3)
    - `20` (`0x14`): Noise Cancellation + Off
    - `21` (`0x15`): Transparency + Off
    - `22` (`0x16`): Noise Cancellation + Transparency
    - Minimum 2 of 3 modes required. Changing checkboxes updates both L & R in one `0xF003` write when both sides are mapped to Noise Control.

### Dual Connection (`0xC027`/`0xF01A`, `0xC028`/`0xF01B`, `0xE006`/`0xE00E`) — Live-Verified on `B184`
- **Enable Toggle:** `0xC027` query / `0xF01A [0x00/0x01]` set → `0x701A` ack + `0x4027` push.
- **Multi-Packet Paired Device List (`0xC028`):** Verified via REA JADX `EarDualList` (`ev_c9b87367`) + live 5-page capture on `B184`:
  - Request page `p`: `0xC028 [p]` (`p = 0, 1, ..., totalPackages - 1`).
  - Response: `[totalPackages, currentPackage, entryCount, entries...]`.
  - Each entry:
    - `flags` (1B): `connected = (flags & 0x0F) == 1`, `isCurrentDevice = ((flags & 0xF0) >> 4) == 1` (e.g. `0x11` = current connected device).
    - `macBytes` (6B): **LSB-first** wire order (e.g. `66 55 44 33 22 11` displays as `11:22:33:44:55:66`; send verbatim `macBytes` back in `0xF01B`).
    - `nameHeader` (1B): bit 7 (`0x80`) indicates truncated (>31B) name (`len = 31` + `"..."`), else `len = nameHeader & 0x7F`.
    - `name` (`len` bytes UTF-8).
- **Connect / Disconnect Paired Device (`0xF01B`):** `[connect (0x01/0x00), macBytes[0..5]]`.
- **Notifications:** `0xE006` (`EVENT_DUAL_DEVICE_SWITCH_STATE`) and `0xE00E` (`EVENT_DUAL_DEVICE_CONNECT_STATE`, `DualDeviceEvent` `ev_92b0aedb`).

### Device Settings, Fit Test & Locate — All Live-Verified on `B184`
- **In-Ear Detection (`0xC00E` / `0xF004`):** Set `[0x01, 0x01, 0x00/0x01]` → `0x7004 [01, 01, enabled]` + `0x400E` push; query byte `[2]` = `0x01` (On) / `0x00` (Off).
- **High-Quality Audio (`0xC029` / `0xF01C`):**
  - Codec values live-verified on `B184`: **`0x00` = AAC**, **`0x01` = LHDC**, **`0x02` = LDAC**.
  - Set `0xF01C [codecByte, 0x00]` → `0x701C [codecByte]` ack, followed by an automatic **~5-second Bluetooth reboot** of the earbuds before reconnecting with the new codec.
- **Auto Power-Off (`0xC011` / `0xF00B`):** `[0x00, minutes, 0x00]` (Headphones).
- **Ear Tip Fit Test (`0xF014` / `0xE00D`):**
  - Pre-check: queries `0xC00A` wear status first; blocks if either earbud is not worn (`"Please put in both earbuds and try again"`).
  - Start: `0xF014 [0x01]`; Stop (also sent automatically on screen exit): `0xF014 [0x00]`.
  - Result event: `0xE00D` (`DeviceFit`, REA JADX `ev_29440345`) delivers `[leftFitResult, rightFitResult]` (`1`=Good fit, `2`=Adjust/change tip, `0`=Not detected).
- **Find My Device (`0xC002` / `0xF002`):**
  - Query active ringing state: `0xC002` (empty payload when idle) + `0xC00A` wear check (shows Volume Warning if earbuds may be in-ear or wear detect is off).
  - Set: `0xF002 [side, 0x01/0x00]` → `0x7002 [side, 0x01/0x00]` where `side` = `0x02` Left, `0x03` Right, `0x06` Stereo Headphone (single-byte `[0x01/0x00]` for `side == 5` TWS).

---

## 5. Personal Sound Profile (Main SPP Control + Audiodo ASPEN Calibration)

Live interception on `B184` (`07c_full_connect.txt`, `13c_psp_toggle.txt`) + ARM64 disassembly of `libapp.so` (`nt_ear_audiodo.dart`) revealed a **dual-channel architecture** for Personal Sound Profile:
1. **Main Nothing X SPP Channel (`aeac4a03-...`) — Verified in `libapp.so` + Live `B184`:**
   - `0xC05A` (`GET_PERSONAL_SOUND_ENABLE` / `getAudiodoProfileOn`, RX @ `0x028a2b3c` → `Device+0x5F`) → `[0x01]` Personal Sound On, `[0x00]` Personal Sound Off.
   - `0xC05B` (`GET_AUDIODO_CONNECT_STATUS` / `getAudiodoConnectStatus`, RX @ `0x028a2c3c` → `Device+0x63`) → `[0x01]` Audiodo ASPEN RFCOMM attached, `[0x00]` ASPEN detached.
   - `0xF05C` (`SET_PERSONAL_SOUND_ENABLE` / `setAudiodoProfileOn`, TX @ `0x01c2d4b8`) → `[0x01]` On / `[0x00]` Off → replies with `0x705C [00/01]` and unsolicited `0xE019 [profileOn, audiodoConnected]` (parser @ `0x02b73930`: `byte[0] → Device+0x5F`, `byte[1] → Device+0x63`).
   - `0xF05D` (`SET_AUDIODO_CONNECT` / `setAudiodoConnect`, TX @ `0x01ba6ab8`) → `[0x01]` ASPEN connected / `[0x00]` ASPEN disconnected (`0x705D [00/01]`).
   - Windows `NothingX` reads `0xC05A` (`profileOn`) / `0xC05B` (`audiodoConnected`) and writes `0xF05C` (`setAudiodoProfileOn`).
2. **Audiodo ASPEN BR/EDR RFCOMM (`0000fdb3-d86c-4e01-8b59-3b050b7afc9c`):**
   - Initial hearing calibration test, audiogram curve upload, and Android-side `ProfileCapabilityOld` activate/deactivate calls are driven by Audiodo's proprietary 10.5 MB native C++ SDK **`libAspen.so`** (`protocol v2.10.0`, session controller + heartbeat). On Android, toggling Personal Sound calls both `0xF05C` on Nothing SPP and `ProfileCapabilityOld.activatePersonalSound()` / `deactivatePersonalSound()` over ASPEN.

---

## 6. Firmware Update & BES SPP OTA Architecture

Reverse-engineering `com.nothing.ota.*` and `com.nothing.earbase.unknown.device.UnknownCommonOTAProcess` (`ev_4436b51a`, `ev_ba9aebe3`, `ev_713eed0a`, `ev_ce3d14df`) documented both layers of the firmware update flow:
1. **Cloud Metadata Check (`EarDeviceApiService.checkDeviceServer`):**
   - Sends `device_model`, `version`, `mobile_id`, `language`, and `mac_address = md5(mac).lowercase()`.
   - Authenticated via `OTANetHelper.getSignString()` using SHA-256 over sorted parameters concatenated with native JNI client credentials (`AppKeyUtils` / `libsecurityJni.so`).
   - Returns `ServerFirmware { need_update, version, release_note, link, file_size, sha_256 }`.
   - Because official firmware downloads require Nothing's private client credentials, `NothingX` for Windows intentionally does **not** embed or spoof proprietary API keys; instead it displays live firmware version (`0xC042`), hardware/manufacturing info (`0xC006`), upgrade capability (`0xC008`), and BES OTA SPP endpoint presence (`66666666-...`).
2. **BES SPP OTA Engine (`UnknownCommonOTAProcess` over UUID `66666666-6666-6666-6666-666666666666`):**
   - State machine: `getCurrentVersion` (`0x8E` + 4B marker + dual-file CRC32 → `0x8F` reply) → `checkBreakPoint` (`RESUME_OTA`) → `sendFileInfo` (size + CRC32) → `sendOtaConfig` (92-byte config block + CRC32) → chunked `startOta` transfer → `overwritingConfirm` → `applyImg`.
