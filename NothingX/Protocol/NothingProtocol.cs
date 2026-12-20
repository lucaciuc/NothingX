using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using NothingX.Bluetooth;
using NothingX.Models;

namespace NothingX.Protocol;

/// <summary>
/// High-level RFCOMM/SPP protocol service for Nothing &amp; CMF audio devices.
/// Protocol framing, opcodes, and payload encodings verified against Nothing X 3.10.7.
/// </summary>
public class NothingProtocol : IDisposable
{
    private readonly BluetoothService _bluetooth;
    private readonly PacketBuilder _builder = new();
    private readonly PacketParser _parser = new();
    private readonly ConcurrentDictionary<int, TaskCompletionSource<NothingPacket>> _pendingRequests = new();
    private readonly TimeSpan _responseTimeout = TimeSpan.FromSeconds(4);

    public DeviceInfo Device { get; } = new();

    public event Action<NothingPacket>? NotificationReceived;
    public event Action? SettingsChanged;
    public event Action<string>? Log;

    private DateTime _lastBatteryQuery = DateTime.MinValue;
    private DateTime _lastSettingsChange = DateTime.MinValue;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    public NothingProtocol()
    {
#if DEBUG
        Log += msg => Console.WriteLine($"[Protocol] {msg}");
#endif
        _bluetooth = new BluetoothService();
        _bluetooth.DataReceived += OnDataReceived;
        _bluetooth.Disconnected += OnDisconnected;
        _bluetooth.LogMessage += msg => Log?.Invoke(msg);
    }

    /// <summary>Discover paired Nothing / CMF audio devices</summary>
    public Task<List<(string Name, string Address, ulong BluetoothAddress)>> DiscoverDevicesAsync()
        => _bluetooth.DiscoverDevicesAsync();

    /// <summary>Discover paired Nothing / CMF audio devices with live Windows connection status</summary>
    public Task<List<(string Name, string Address, ulong BluetoothAddress, bool IsConnected)>> DiscoverDevicesWithStatusAsync()
        => _bluetooth.DiscoverDevicesWithStatusAsync();

    /// <summary>
    /// Connect to the device and perform the Nothing X 3.10.7 initialization handshake.
    /// </summary>
    public async Task ConnectAsync(ulong bluetoothAddress)
    {
        await _bluetooth.ConnectAsync(bluetoothAddress);
        _parser.Reset();
        _builder.ResetFsn();

        // Pre-configure framing from Bluetooth name so over-ear headphones (B170/B175/B186) get the right header on packet #1
        var initialCaps = DeviceCapabilities.Resolve(null, Device.Name);
        ApplyCapabilities(initialCaps);

        Device.IsConnected = true;
        Log?.Invoke($"Activating protocol (DeviceType={_builder.DeviceType}, Endpoint={(_builder.PayloadEndpointType.HasValue ? $"0x{_builder.PayloadEndpointType.Value:X2}" : "none")})...");

        // Step 1: Protocol activation / handshake (0xC001 GET_PROTOCOL_VERSION)
        string? protocolVersion = null;
        var protoResponse = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_PROTOCOL_VERSION));

        // Fail-safe fallback if preliminary endpoint framing didn't match firmware expectations
        if (protoResponse == null && (_builder.PayloadEndpointType.HasValue || _builder.DeviceType != NothingPacket.DEVICE_TYPE_TWS))
        {
            Log?.Invoke("Retrying handshake with default TWS framing (0x0160, no endpoint)...");
            _builder.DeviceType = NothingPacket.DEVICE_TYPE_TWS;
            _builder.PayloadEndpointType = null;
            protoResponse = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_PROTOCOL_VERSION));
        }

        if (protoResponse?.IsOk == true && protoResponse.Payload.Length > 0)
        {
            protocolVersion = protoResponse.PayloadAsString();
            Log?.Invoke($"Protocol version: {protocolVersion}");
        }

        // Step 2: Query firmware version (0xC042 GET_HOST_VERSION_DEVICE)
        Log?.Invoke("Querying device identity...");
        var fwResponse = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_HOST_VERSION_DEVICE));
        if (fwResponse?.IsOk == true && fwResponse.Payload.Length > 0)
        {
            Device.FirmwareVersion = fwResponse.PayloadAsString();
            Log?.Invoke($"Firmware: {Device.FirmwareVersion}");
        }
        else if (!string.IsNullOrEmpty(protocolVersion))
        {
            Device.FirmwareVersion = protocolVersion;
        }

        // Step 3: Query hardware Model ID (0xC01C -> 2-byte LE, e.g. 84 B1 -> "B184")
        var modelResponse = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_DEVICE_MODEL));
        if (modelResponse?.IsOk == true && modelResponse.Payload.Length >= 2)
        {
            ushort modelCode = (ushort)(modelResponse.Payload[0] | (modelResponse.Payload[1] << 8));
            Device.ModelId = modelCode.ToString("X4");
            Log?.Invoke($"Model ID: {Device.ModelId}");
        }

        // Step 4: Resolve exact Nothing X 3.10.7 capability profile & framing
        var resolvedCaps = DeviceCapabilities.Resolve(Device.ModelId, Device.Name);
        ApplyCapabilities(resolvedCaps);
        Log?.Invoke($"Profile: {resolvedCaps.ProductName} ({resolvedCaps.ModelId}, Brand={resolvedCaps.Brand}, OverEar={resolvedCaps.FormFactor == DeviceFormFactor.Headphones})");

        // Step 5: Query Color ID (0xC00C), Serial / Configuration (0xC006), Feature Bitmask (0xC00D), Upgrade Capability (0xC008), & UTC/Timezone sync (0xF00A + 0xF070)
        UpdateDetectedRfcommServices();
        await GetColorIdAsync();
        await GetSerialNumberAsync();
        await GetSupportedFeaturesAsync();
        await GetUpgradeCapabilityAsync();
        await SyncUtcTimeAsync();

        // Step 6: Refresh live state (push notifications arrive automatically; never send 0xF012 calibration)
        await RefreshStateAsync();

        Log?.Invoke("Ready!");
    }

    private void UpdateDetectedRfcommServices()
    {
        var uuids = _bluetooth.DiscoveredServiceUuids;
        Device.HasBesOtaService = uuids.Contains(BluetoothService.BesOtaSppUuid);
        Device.HasAudiodoService = uuids.Contains(BluetoothService.AudiodoAspenSppUuid);

        var labels = new List<string> { "Nothing SPP" };
        if (Device.HasBesOtaService) labels.Add("BES OTA");
        if (Device.HasAudiodoService) labels.Add("Audiodo ASPEN");
        Device.DetectedRfcommServicesSummary = string.Join(" · ", labels);
    }

    private void ApplyCapabilities(DeviceCapabilities caps)
    {
        Device.Capabilities = caps;
        Device.DeviceFamily = caps.Family;
        Device.HasLegacyBassCommand = true;
        Device.HasDiracEq = caps.HasDiracEq;
        Device.BassLevelScaleFactor = caps.BassLevelScaleFactor;
        Device.AdaptiveAncValue = 4;
        Device.ProductImageUrl = caps.GetRenderImageUrl(Device.ColorId);
        Device.LeftImageUrl = caps.GetLeftImageUrl(Device.ColorId);
        Device.RightImageUrl = caps.GetRightImageUrl(Device.ColorId);

        _builder.DeviceType = caps.ControlFrameDeviceType;
        _builder.PayloadEndpointType = caps.PayloadEndpointType;
    }

    /// <summary>Disconnect from the device</summary>
    public void Disconnect()
    {
        Device.IsConnected = false;
        _bluetooth.Disconnect();
    }

    /// <summary>Refresh all supported device state cleanly (read-only queries)</summary>
    public async Task RefreshStateAsync()
    {
        if (!await _refreshLock.WaitAsync(0)) return;
        try
        {
            var caps = Device.Capabilities;

            await GetBatteryAsync();
            await GetEarphoneStatusAsync();

            if (caps.SupportsAnc)
                await GetAncModeAsync();

            if (caps.SupportsSpatialAudio)
                await GetSpatialAudioAsync();

            if (caps.SupportsUltraBass)
                await GetBassEnhancerAsync();

            if (caps.SupportsAudiodo)
                await GetPersonalSoundStatusAsync();

            await GetLowLatencyAsync();

            if (caps.SupportsDualConnection)
            {
                bool? dualOn = await GetDualConnectionAsync();
                if (dualOn == true)
                    await GetDualDeviceListAsync();
                else
                    ClearDualDevicesOnUi();
            }

            if (caps.HasDiracEq)
            {
                await GetCmfEqModeAsync();
                await GetSimpleEqAsync();
            }
            else
            {
                await GetEqModeAsync();
                if (caps.SupportsAdvancedEq)
                    await GetAdvancedEqModeAsync();
                await GetSimpleEqAsync();
                if (caps.SupportsAdvancedEq)
                    await GetCustomEqAsync();
            }

            if (caps.SupportsInEarDetection)
                await GetInEarDetectionAsync();

            if (caps.SupportsHighQualityAudio)
                await GetSystemAudioAsync();

            if (caps.SupportsAutoPowerOff)
                await GetAutoPowerOffAsync();

            if (caps.SupportsFindDevice)
                await GetFindEarStateAsync();

            await GetGesturesAsync();
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    /// <summary>Query hardware colorway ID (0xC00C) for exact studio render selection</summary>
    public async Task<string?> GetColorIdAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_REMOTE_COLOR_ID));
        if (response?.IsOk == true && response.Payload.Length > 0)
        {
            string colorId = response.Payload.Length == 1
                ? response.Payload[0].ToString("X2")
                : response.PayloadAsString().Trim();

            if (!string.IsNullOrWhiteSpace(colorId))
            {
                Device.ColorId = colorId;
                Device.ProductImageUrl = Device.Capabilities.GetRenderImageUrl(colorId);
                Device.LeftImageUrl = Device.Capabilities.GetLeftImageUrl(colorId);
                Device.RightImageUrl = Device.Capabilities.GetRightImageUrl(colorId);
                AppSettings.SaveDeviceColor(Device.Address, colorId);
                Log?.Invoke($"Color ID: {colorId}");
                return colorId;
            }
        }
        return null;
    }

    /// <summary>
    /// Query device serial / hardware configuration (0xC006 GET_REMOTE_CONFIGURATION).
    /// Wire format verified via REA JADX on com.nothing.base.protocol.entity.DeviceConfiguration:
    /// payload[0] = entry count, payload[1..] = UTF-8 lines "type,sub,value"
    /// where type 1=HW version, 2=SW version, 4=Serial Number, 5=Manufacture Date.
    /// </summary>
    public async Task<string?> GetSerialNumberAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_REMOTE_CONFIGURATION));
        if (response?.IsOk == true && response.Payload.Length > 1)
        {
            string raw = Encoding.UTF8.GetString(response.Payload, 1, response.Payload.Length - 1).Trim('\0', ' ', '\r', '\n');
            bool parsedCsv = false;
            foreach (var line in raw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = line.Split(',');
                if (parts.Length >= 3 && int.TryParse(parts[0].Trim(), out int cfgType))
                {
                    string val = parts[2].Trim();
                    if (string.IsNullOrEmpty(val)) continue;
                    parsedCsv = true;
                    switch (cfgType)
                    {
                        case 1: Device.HardwareVersion = val; break;
                        case 4: Device.SerialNumber = val; break;
                        case 5: Device.ManufactureDate = val; break;
                    }
                }
            }

            if (!parsedCsv && !string.IsNullOrWhiteSpace(raw))
            {
                Device.SerialNumber = raw;
            }

            if (!string.IsNullOrWhiteSpace(Device.SerialNumber))
            {
                Log?.Invoke($"Serial Number: {Device.SerialNumber}");
                return Device.SerialNumber;
            }
        }
        return null;
    }

    /// <summary>Query hardware supported feature bitmask (0xC00D GET_SUPPORTED_FEATURE)</summary>
    public async Task<int?> GetSupportedFeaturesAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_SUPPORTED_FEATURE));
        if (response?.IsOk == true && response.Payload.Length >= 3)
        {
            int mask = 0;
            for (int i = 0; i < Math.Min(4, response.Payload.Length); i++)
                mask |= response.Payload[i] << (i * 8);
            Device.SupportedFeaturesMask = mask;
            Log?.Invoke($"Supported features mask: 0x{mask:X6}");
            return mask;
        }
        return null;
    }

    /// <summary>Query hardware OTA upgrade capability (0xC008 GET_UPGRADE_CAPABILITY)</summary>
    public async Task<string?> GetUpgradeCapabilityAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_UPGRADE_CAPABILITY));
        if (response?.IsOk == true && response.Payload.Length > 0)
        {
            string hex = BitConverter.ToString(response.Payload).Replace("-", " ");
            Device.UpgradeCapabilityHex = hex;
            Log?.Invoke($"Upgrade capability (0xC008): {hex}");
            return hex;
        }
        return null;
    }

    /// <summary>Sync UTC Unix timestamp (0xF00A) and timezone offset (0xF070), matching live Nothing X 3.10.7 connect</summary>
    public async Task SyncUtcTimeAsync()
    {
        var now = DateTimeOffset.Now;
        uint unixSec = (uint)now.ToUnixTimeSeconds();
        sbyte tzHours = (sbyte)Math.Clamp((int)Math.Round(now.Offset.TotalHours), -12, 14);
        await SendAndWaitAsync(_builder.BuildSetUtcTime(unixSec));
        await SendAndWaitAsync(_builder.BuildSetTimezone(unixSec, tzHours));
    }

    /// <summary>
    /// Query live earphone wear / in-case / connection status (0xC00A GET_EARPHONE_STATUS).
    /// Wire format verified live on B184 (03 02 82 03 82 00 00) &amp; via REA JADX EarphoneStatus.
    /// </summary>
    public async Task<bool> GetEarphoneStatusAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_EARPHONE_STATUS));
        if (response?.IsOk == true && response.Payload.Length >= 3)
        {
            ParseEarphoneStatusPayload(response.Payload);
            return true;
        }
        return false;
    }

    private void ParseEarphoneStatusPayload(byte[] payload)
    {
        if (payload.Length < 3) return;
        int count = payload[0];
        bool parsedAny = false;
        for (int i = 0; i < count && (1 + i * 2 + 1) < payload.Length; i++)
        {
            byte devId = payload[1 + i * 2];
            byte flags = payload[1 + i * 2 + 1];
            bool inCaseOrOpen = (flags & 0x01) != 0;
            bool inEar = (flags & 0x04) != 0;
            bool isConnect = (flags & 0x80) != 0;

            if (devId == 0x02) // Left earbud
            {
                Device.InCaseLeft = inCaseOrOpen;
                Device.InEarLeft = inEar;
                Device.LeftConnected = isConnect;
                parsedAny = true;
            }
            else if (devId == 0x03) // Right earbud
            {
                Device.InCaseRight = inCaseOrOpen;
                Device.InEarRight = inEar;
                Device.RightConnected = isConnect;
                parsedAny = true;
            }
            else if (devId == 0x04) // Charging case
            {
                Device.CaseIsOpen = inCaseOrOpen;
                parsedAny = true;
            }
            else if (devId == 0x06) // Single-battery headphone
            {
                Device.InEarLeft = inEar;
                Device.InEarRight = inEar;
                Device.LeftConnected = isConnect;
                Device.RightConnected = isConnect;
                parsedAny = true;
            }
        }

        if (parsedAny)
        {
            Device.HasWearStatus = true;
            Log?.Invoke($"Wear status: {Device.WearStatusSummary}");
        }
    }

    /// <summary>
    /// Query Personal Sound Profile state on main Nothing SPP channel:
    /// 0xC05A = getAudiodoProfileOn (profileOn), 0xC05B = getAudiodoConnectStatus (ASPEN connected).
    /// Verified in Nothing X 3.10.7 libapp.so @ 0x028a2b3c &amp; 0x028a2c3c + live CMF Buds 2 Plus (B184) capture.
    /// </summary>
    public async Task GetPersonalSoundStatusAsync()
    {
        var enableResp = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_PERSONAL_SOUND_ENABLE));
        if (enableResp?.IsOk == true && enableResp.Payload.Length >= 1)
        {
            Device.PersonalSoundEnabled = enableResp.Payload[0] == 1;
        }

        var connResp = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_AUDIODO_CONNECT_STATUS));
        if (connResp?.IsOk == true && connResp.Payload.Length >= 1)
        {
            Device.AudiodoAspenConnected = connResp.Payload[0] == 1;
        }
    }

    /// <summary>
    /// Toggle Personal Sound Profile on main Nothing SPP channel (0xF05C [enabled]).
    /// Verified in Nothing X 3.10.7 libapp.so @ 0x01c2d4b8 — triggers 0xE019 [profileOn, audiodoConnected] and 0x705C [profileOn].
    /// </summary>
    public async Task<bool> SetPersonalSoundAsync(bool enabled)
    {
        var response = await SendAndWaitAsync(_builder.BuildSetPersonalSound(enabled));
        if (response?.IsOk == true)
        {
            Device.PersonalSoundEnabled = enabled;
            return true;
        }
        return false;
    }

    /// <summary>Query Find My Earbuds ringing state (0xC002 GET_FIND_EAR_STATE)</summary>
    public async Task GetFindEarStateAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_FIND_EAR_STATE));
        if (response?.IsOk == true)
        {
            if (response.Payload.Length == 0)
            {
                Device.IsFindingLeft = false;
                Device.IsFindingRight = false;
                Device.IsFindingStereo = false;
            }
            else if (response.Payload.Length >= 2)
            {
                byte side = response.Payload[0];
                bool active = response.Payload[1] == 1;
                if (side == 0x02) Device.IsFindingLeft = active;
                else if (side == 0x03) Device.IsFindingRight = active;
                else if (side == 0x06) Device.IsFindingStereo = active;
            }
        }
    }

    /// <summary>Start or stop the Ear Tip Fit Test (0xF014 SET_LEAK_DETECT: 0x01=start, 0x00=stop)</summary>
    public async Task<bool> SetEarTipFitTestAsync(bool start)
    {
        if (start)
        {
            Device.FitTestLeftResult = -1;
            Device.FitTestRightResult = -1;
        }
        var response = await SendAndWaitAsync(_builder.BuildSetLeakDetect(start));
        return response?.IsOk == true;
    }

    /// <summary>Get battery levels (0xC007)</summary>
    public async Task<BatteryInfo?> GetBatteryAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_REMOTE_BATTERY_LEVEL));
        if (response?.IsOk == true && response.Payload.Length > 0)
        {
            var battery = BatteryInfo.FromPayload(response.Payload);
            Device.Battery = battery;
            return battery;
        }
        return null;
    }

    /// <summary>Get current ANC mode and remembered ANC level (0xC01E with [0x03] triplet payload)</summary>
    public async Task<AncMode?> GetAncModeAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQueryAnc());
        if (response?.IsOk == true && response.Payload.Length >= 1)
        {
            ParseAncPayload(response.Payload);
            return Device.AncMode;
        }
        return null;
    }

    private void ParseAncPayload(byte[] payload)
    {
        if (payload.Length >= 3)
        {
            int tripletCount = payload.Length / 3;
            for (int i = 0; i < tripletCount; i++)
            {
                byte key = payload[i * 3];
                byte mode = payload[i * 3 + 1];

                if (key == 1)
                {
                    Log?.Invoke($"ANC Mode (key=1): {mode}");
                    UpdateAncStateFromRawMode(mode);
                }
                else if (key == 2)
                {
                    Log?.Invoke($"ANC Level (key=2): {mode}");
                    Device.AncLevel = mode;
                }
            }
            return;
        }

        byte rawMode = payload.Length >= 2 ? payload[1] : payload[0];
        UpdateAncStateFromRawMode(rawMode);
    }

    private void UpdateAncStateFromRawMode(byte rawMode)
    {
        if (rawMode == 5)
        {
            Device.AncMode = AncMode.Off;
        }
        else if (rawMode == 7)
        {
            Device.AncMode = AncMode.Transparency;
        }
        else if (rawMode is (>= 1 and <= 4) or 6 or 8)
        {
            Device.AncMode = AncMode.NoiseCancellation;
            Device.AncLevel = rawMode;
        }
        else
        {
            Device.AncMode = (AncMode)rawMode;
        }
    }

    /// <summary>Set ANC mode (0xF00F)</summary>
    public async Task<bool> SetAncModeAsync(AncMode mode)
    {
        var response = await SendAndWaitAsync(_builder.BuildSetAnc((byte)mode));
        if (response?.IsOk == true)
        {
            Device.AncMode = mode;
            return true;
        }
        return false;
    }

    /// <summary>Get current ANC level</summary>
    public async Task<int?> GetAncLevelAsync()
    {
        await GetAncModeAsync();
        return Device.AncLevel;
    }

    /// <summary>Set ANC level (1=High, 2=Mid, 3=Low, 4=Adaptive)</summary>
    public async Task<bool> SetAncLevelAsync(int level)
    {
        if (level < 0 || level > 255) throw new ArgumentOutOfRangeException(nameof(level));
        var response = await SendAndWaitAsync(_builder.BuildSetAnc((byte)level));
        if (response?.IsOk == true)
        {
            Device.AncMode = AncMode.NoiseCancellation;
            Device.AncLevel = level;
            return true;
        }
        return false;
    }

    /// <summary>Get current EQ mode (0xC01F)</summary>
    public async Task<EqPreset?> GetEqModeAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_EQ_MODE));
        if (response?.IsOk == true && response.Payload.Length >= 1)
        {
            var preset = (EqPreset)response.Payload[0];
            Device.EqPreset = preset;
            return preset;
        }
        return null;
    }

    /// <summary>Set EQ mode (0xF010)</summary>
    public async Task<bool> SetEqModeAsync(EqPreset preset)
    {
        if (Device.Capabilities.SupportsAdvancedEq)
            await SetAdvancedEqModeAsync(false);

        var response = await SendAndWaitAsync(_builder.BuildSetEqMode((byte)preset));
        if (response?.IsOk == true)
        {
            Device.EqPreset = preset;
            return true;
        }
        return false;
    }

    /// <summary>Get low latency mode status (0xC041)</summary>
    public async Task<bool?> GetLowLatencyAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_HOST_LAG_MODE));
        if (response?.IsOk == true && response.Payload.Length >= 1)
        {
            bool enabled = response.Payload[0] == 1;
            Device.LowLatencyMode = enabled;
            return enabled;
        }
        return null;
    }

    /// <summary>Set low latency mode (0xF040)</summary>
    public async Task<bool> SetLowLatencyAsync(bool enabled)
    {
        var response = await SendAndWaitAsync(_builder.BuildSetLowLatency(enabled));
        if (response?.IsOk == true)
        {
            Device.LowLatencyMode = enabled;
            return true;
        }
        return false;
    }

    /// <summary>Parse 0xC04F spatial audio payload matching libapp.so @ 0x01c334b0</summary>
    private static SpatialAudioMode ParseSpatialAudioPayload(byte[] payload)
    {
        if (payload.Length == 0) return SpatialAudioMode.Off;
        byte b0 = payload[0];
        byte b1 = payload.Length >= 2 ? payload[1] : (byte)0;
        return b0 switch
        {
            0 => SpatialAudioMode.Off,
            1 => b1 == 1 ? SpatialAudioMode.HeadTracking : SpatialAudioMode.Fixed,
            2 => SpatialAudioMode.Concert,
            3 => SpatialAudioMode.Cinema,
            _ => SpatialAudioMode.Off
        };
    }

    /// <summary>Get spatial audio status (0xC04F)</summary>
    public async Task<SpatialAudioMode?> GetSpatialAudioAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_SPATIAL_AUDIO));
        if (response?.IsOk == true && response.Payload.Length >= 1)
        {
            var mode = ParseSpatialAudioPayload(response.Payload);
            Device.SpatialAudioMode = mode;
            return mode;
        }
        return null;
    }

    /// <summary>Set spatial audio mode (0xF052)</summary>
    public async Task<bool> SetSpatialAudioAsync(SpatialAudioMode mode)
    {
        var response = await SendAndWaitAsync(_builder.BuildSetSpatialAudio(mode));
        if (response?.IsOk == true)
        {
            Device.SpatialAudioMode = mode;
            return true;
        }
        return false;
    }

    /// <summary>Get bass enhancer mode and level (0xC04E — verified for all 3.10.7 devices)</summary>
    public async Task<bool?> GetBassEnhancerAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_BASS_BOOST));
        if (response?.IsOk == true && response.Payload.Length >= 2)
        {
            bool enabled = response.Payload[0] == 1;
            int rawLevel = response.Payload[1];
            int scale = Math.Max(1, Device.BassLevelScaleFactor);
            int level = Math.Clamp(rawLevel / scale, 0, 5);

            Device.UltraBassEnabled = enabled;
            Device.UltraBassLevel = Math.Max(1, level == 0 && enabled ? 1 : level);
            return enabled;
        }
        return null;
    }

    /// <summary>Set bass enhancer mode and level (0xF051 [enabled, level * 2])</summary>
    public async Task<bool> SetBassEnhancerAsync(bool enabled, int level)
    {
        level = Math.Clamp(level, 1, 5);
        var response = await SendAndWaitAsync(
            _builder.BuildSetBassEnhancer(enabled, level, Device.BassLevelScaleFactor));
        if (response?.IsOk == true)
        {
            Device.UltraBassEnabled = enabled;
            Device.UltraBassLevel = level;
            return true;
        }
        return false;
    }

    /// <summary>Find my device (play sound on stereo headphones side=0x06)</summary>
    public async Task<bool> FindEarbudsAsync(bool start = true)
    {
        var response = await SendAndWaitAsync(_builder.BuildFindEarbuds(start));
        return response?.IsOk == true;
    }

    /// <summary>Find individual earbud or headphone (side: 0x02=Left, 0x03=Right, 0x06=Headphone, verified 0x7002 reply)</summary>
    public async Task<bool> FindEarbudAsync(byte side, bool start)
    {
        var response = await SendAndWaitAsync(_builder.BuildFindEarbud(side, start));
        return response?.IsOk == true;
    }

    /// <summary>Get CMF Dirac Opteo EQ mode (0xC050)</summary>
    public async Task<CmfEqPreset?> GetCmfEqModeAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_DIRAC_OPTEO_EQ));
        if (response?.IsOk == true && response.Payload.Length >= 1)
        {
            if (response.Payload[0] >= 1 && response.Payload[0] <= 6)
            {
                var preset = (CmfEqPreset)response.Payload[0];
                Device.CmfEqPreset = preset;
                return preset;
            }
        }
        return null;
    }

    /// <summary>Set CMF Dirac Opteo EQ preset (0xF01D)</summary>
    public async Task<bool> SetCmfEqModeAsync(CmfEqPreset preset)
    {
        var response = await SendAndWaitAsync(_builder.BuildSetDiracOpteoEq((byte)preset));
        if (response?.IsOk == true)
        {
            Device.CmfEqPreset = preset;
            return true;
        }
        return false;
    }

    /// <summary>Get in-ear detection status (0xC00E)</summary>
    public async Task<bool?> GetInEarDetectionAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_EXTRA_FEATURE_STATUS));
        if (response?.IsOk == true && response.Payload.Length >= 3)
        {
            bool enabled = response.Payload[2] == 1;
            Device.InEarDetectionEnabled = enabled;
            return enabled;
        }
        return null;
    }

    /// <summary>Set in-ear detection status (0xF004, verified live 0x7004 [01, 01, enabled] reply)</summary>
    public async Task<bool> SetInEarDetectionAsync(bool enabled)
    {
        var response = await SendAndWaitAsync(_builder.BuildSetInEarDetection(enabled));
        if (response?.IsOk == true)
        {
            Device.InEarDetectionEnabled = enabled;
            return true;
        }
        return false;
    }

    /// <summary>Get High-Quality Audio (LDAC/LHDC) status (0xC029: 0x00=AAC, 0x01=LHDC, 0x02=LDAC)</summary>
    public async Task<bool?> GetSystemAudioAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_LHDC_COMMANDS));
        if (response?.IsOk == true && response.Payload.Length >= 1)
        {
            bool enabled = response.Payload[0] != 0;
            Device.HighQualityAudioEnabled = enabled;
            return enabled;
        }
        return null;
    }

    /// <summary>
    /// Set High-Quality Audio (0xF01C [codecByte, 0x00]: 0x00=AAC, 0x01=LHDC, 0x02=LDAC).
    /// Live-verified on B184: device responds with 0x701C [codecByte] and reboots Bluetooth (~5s).
    /// </summary>
    public async Task<bool> SetSystemAudioAsync(bool enabled)
    {
        byte codecByte = !enabled
            ? (byte)0x00
            : (Device.Capabilities.HighQualityAudioMask == 2 ? (byte)0x01 : (byte)0x02);

        var response = await SendAndWaitAsync(_builder.BuildSetHighQualityAudio(codecByte));
        if (response?.IsOk == true)
        {
            Device.HighQualityAudioEnabled = enabled;
            return true;
        }
        return false;
    }

    /// <summary>Get Auto Power-Off Time (0xC011)</summary>
    public async Task<int?> GetAutoPowerOffAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_AUTO_POWER_OFF_TIME));
        if (response?.IsOk == true && response.Payload.Length >= 2)
        {
            int time = response.Payload[1];
            Device.AutoPowerOffTime = time;
            return time;
        }
        return null;
    }

    /// <summary>Set Auto Power-Off Time (0xF00B)</summary>
    public async Task<bool> SetAutoPowerOffAsync(int minutes)
    {
        if (minutes < 0 || minutes > 255) throw new ArgumentOutOfRangeException(nameof(minutes));
        var response = await SendAndWaitAsync(_builder.BuildSetAutoPowerOff((byte)minutes));
        if (response?.IsOk == true)
        {
            Device.AutoPowerOffTime = minutes;
            return true;
        }
        return false;
    }

    /// <summary>Get Dual Connection status (0xC027)</summary>
    public async Task<bool?> GetDualConnectionAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_DUAL_ENABLE));
        if (response?.IsOk == true && response.Payload.Length >= 1)
        {
            bool enabled = response.Payload[0] == 1;
            Device.DualConnectionEnabled = enabled;
            return enabled;
        }
        return null;
    }

    /// <summary>Set Dual Connection enable/disable (0xF01A, verified live 0x701A reply + multi-packet 0xC028 refresh)</summary>
    public async Task<bool> SetDualConnectionAsync(bool enabled)
    {
        var response = await SendAndWaitAsync(_builder.BuildSetDualConnection(enabled));
        if (response?.IsOk == true)
        {
            Device.DualConnectionEnabled = enabled;
            if (enabled)
                await GetDualDeviceListAsync();
            else
                ClearDualDevicesOnUi();
            return true;
        }
        return false;
    }

    private void ClearDualDevicesOnUi()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null)
            dispatcher.Invoke(() => Device.DualDevices.Clear());
        else
            Device.DualDevices.Clear();
    }

    /// <summary>
    /// Get complete list of paired Dual Connection devices (0xC028).
    /// Live-verified on CMF Buds 2 Plus (B184) &amp; REA JADX EarDualList:
    /// payload[0]=totalPackages, payload[1]=currentPackage (0..N-1), payload[2]=deviceCountInPacket.
    /// Queries all pages 0..totalPackages-1 so every paired device is displayed.
    /// </summary>
    public async Task<List<DualDevice>?> GetDualDeviceListAsync()
    {
        var firstResponse = await SendAndWaitAsync(_builder.BuildQueryDualDeviceList(0));
        if (firstResponse?.IsOk != true || firstResponse.Payload.Length < 3)
            return null;

        int totalPackages = Math.Clamp((int)firstResponse.Payload[0], 1, 16);
        var list = new List<DualDevice>();
        var seenMacs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        ParseDualDevicePage(firstResponse.Payload, list, seenMacs);

        for (byte pkg = 1; pkg < totalPackages; pkg++)
        {
            var pageResp = await SendAndWaitAsync(_builder.BuildQueryDualDeviceList(pkg));
            if (pageResp?.IsOk == true && pageResp.Payload.Length >= 3)
            {
                ParseDualDevicePage(pageResp.Payload, list, seenMacs);
            }
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null)
        {
            dispatcher.Invoke(() =>
            {
                Device.DualDevices.Clear();
                foreach (var d in list) Device.DualDevices.Add(d);
            });
        }
        else
        {
            Device.DualDevices.Clear();
            foreach (var d in list) Device.DualDevices.Add(d);
        }

        return list;
    }

    private static void ParseDualDevicePage(byte[] payload, List<DualDevice> output, HashSet<string> seenMacs)
    {
        int count = payload[2];
        int offset = 3;

        for (int i = 0; i < count; i++)
        {
            if (offset + 8 > payload.Length) break;

            byte status = payload[offset];
            byte[] macBytes = new byte[6];
            Array.Copy(payload, offset + 1, macBytes, 0, 6);

            // Wire MAC bytes on BES devices are LSB-first (e.g. 66 55 44 33 22 11 -> 11:22:33:44:55:66).
            // Display MSB-first while preserving exact wire MacBytes for 0xF01B SET_DUAL_DEVICE.
            string displayMac = string.Join(":", macBytes.Reverse().Select(b => b.ToString("X2")));

            int nameHeader = payload[offset + 7];
            int nameLen = (nameHeader & 0x80) != 0 ? 31 : (nameHeader & 0x7F);
            offset += 8;

            if (offset + nameLen > payload.Length) break;

            string name = Encoding.UTF8.GetString(payload, offset, nameLen);
            if ((nameHeader & 0x80) != 0)
            {
                name = name.Replace("\uFFFD", "") + "...";
            }
            offset += nameLen;

            if (seenMacs.Add(displayMac))
            {
                output.Add(new DualDevice
                {
                    Name = name,
                    MacAddress = displayMac,
                    MacBytes = macBytes,
                    IsConnected = (status & 0x0F) == 1,
                    IsCurrentDevice = ((status & 0xF0) >> 4) == 1
                });
            }
        }
    }

    /// <summary>Set dual connection device state (0xF01B)</summary>
    public async Task<bool> SetDualDeviceAsync(byte[] macAddress, bool connect)
    {
        var response = await SendAndWaitAsync(_builder.BuildSetDualDevice(connect, macAddress));
        return response?.IsOk == true;
    }

    /// <summary>Get 8-band Advanced Custom EQ values (0xC04D)</summary>
    public async Task<CustomEq?> GetCustomEqAsync(ushort profileIndex = 0)
    {
        var response = await SendAndWaitAsync(_builder.BuildQueryCustomEq(profileIndex));
        if (response?.IsOk == true && response.Payload.Length > 0)
        {
            var eq = CustomEq.FromPayload(response.Payload);
            if (eq != null)
            {
                Device.AdvancedEq = eq;
                return eq;
            }
        }
        return null;
    }

    /// <summary>Get 3-band Simple Custom EQ values (0xC044)</summary>
    public async Task<SimpleEq?> GetSimpleEqAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_SIMPLE_CUSTOM_EQ));
        if (response?.IsOk == true && response.Payload.Length > 0)
        {
            var eq = SimpleEq.FromPayload(response.Payload, Device.Capabilities);
            Device.SimpleEq = eq;
            return eq;
        }
        return null;
    }

    /// <summary>Get whether advanced custom EQ mode is enabled (0xC04C)</summary>
    public async Task<bool?> GetAdvancedEqModeAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_ADVANCE_CUSTOM_EQ_MODE));
        if (response?.IsOk == true && response.Payload.Length >= 1)
        {
            bool enabled = response.Payload[0] == 1;
            Device.IsAdvancedEqMode = enabled;
            return enabled;
        }
        return null;
    }

    /// <summary>Set 8-band Advanced Custom EQ values (0xF04F + 0xF010 + 0xF050)</summary>
    public async Task<bool> SetCustomEqAsync(CustomEq eq)
    {
        await SetAdvancedEqModeAsync(true);
        await SendAndWaitAsync(_builder.BuildSetEqMode((byte)EqPreset.Custom));
        Device.EqPreset = EqPreset.Custom;

        var response = await SendAndWaitAsync(_builder.BuildSetCustomEq(eq.ToPayload()));
        if (response?.IsOk == true)
        {
            Device.AdvancedEq = eq;
            return true;
        }
        return false;
    }

    /// <summary>Set 3-band Simple Custom EQ values (0xF041)</summary>
    public async Task<bool> SetSimpleEqAsync(SimpleEq eq)
    {
        if (Device.HasDiracEq)
        {
            await SendAndWaitAsync(_builder.BuildSetDiracOpteoEq((byte)CmfEqPreset.Custom));
            Device.CmfEqPreset = CmfEqPreset.Custom;
        }
        else
        {
            if (Device.Capabilities.SupportsAdvancedEq)
                await SetAdvancedEqModeAsync(false);
            await SendAndWaitAsync(_builder.BuildSetEqMode((byte)EqPreset.Custom));
            Device.EqPreset = EqPreset.Custom;
        }

        var response = await SendAndWaitAsync(_builder.BuildSetSimpleCustomEq(eq.ToPayload()));
        if (response?.IsOk == true)
        {
            Device.SimpleEq = eq;
            return true;
        }
        return false;
    }

    /// <summary>Enable or disable advanced EQ mode (0xF04F)</summary>
    public async Task SetAdvancedEqModeAsync(bool enabled)
    {
        var response = await SendAndWaitAsync(_builder.BuildSetAdvancedEqMode(enabled));
        if (response?.IsOk == true)
        {
            Device.IsAdvancedEqMode = enabled;
        }
    }

    /// <summary>Get live gesture bindings (0xC018) and parse into Device.Gestures</summary>
    public async Task<List<GestureConfig>?> GetGesturesAsync()
    {
        var response = await SendAndWaitAsync(_builder.BuildQuery(Commands.Query.GET_KEY_CONFIGURATION));
        if (response?.IsOk == true && response.Payload.Length >= 5)
        {
            var gestures = GestureConfig.FromPayload(response.Payload);
            Device.Gestures = gestures;
            Log?.Invoke($"Gestures loaded: {gestures.Count} bindings");
            return gestures;
        }
        return null;
    }

    /// <summary>Set a single gesture binding (0xF003)</summary>
    public async Task<bool> SetGestureAsync(GestureConfig config)
    {
        var response = await SendAndWaitAsync(_builder.BuildSetGesture(config.ToPayload()));
        if (response?.IsOk == true)
        {
            await GetGesturesAsync();
            return true;
        }
        return false;
    }

    /// <summary>Set multiple gesture bindings in one atomic 0xF003 packet</summary>
    public async Task<bool> SetGesturesAsync(IEnumerable<GestureConfig> configs)
    {
        var payload = GestureConfig.ToMultiPayload(configs);
        var response = await SendAndWaitAsync(_builder.BuildSetGesture(payload));
        if (response?.IsOk == true)
        {
            await GetGesturesAsync();
            return true;
        }
        return false;
    }

    /// <summary>Reset gestures to official factory defaults from ear_white_list.json</summary>
    public async Task<bool> ResetGesturesAsync()
    {
        var defaults = GestureConfig.FromHex(Device.Capabilities.DefaultControlHex);
        if (defaults.Count == 0) return false;
        return await SetGesturesAsync(defaults);
    }

    /// <summary>Send a packet and wait for the response</summary>
    private async Task<NothingPacket?> SendAndWaitAsync(NothingPacket packet)
    {
        int responseCmd = packet.ResponseCommand;
        var tcs = new TaskCompletionSource<NothingPacket>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingRequests[responseCmd] = tcs;

        try
        {
            await SendPacketAsync(packet);

            using var cts = new CancellationTokenSource(_responseTimeout);
            cts.Token.Register(() => tcs.TrySetCanceled());

            return await tcs.Task;
        }
        catch (TaskCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SendAndWait error: {ex.Message}");
            return null;
        }
        finally
        {
            _pendingRequests.TryRemove(responseCmd, out _);
        }
    }

    private async Task SendPacketAsync(NothingPacket packet)
    {
        byte[] data = packet.ToBytes();
        Log?.Invoke($"→ {packet}");
        await _bluetooth.SendAsync(data);
    }

    private void OnDataReceived(byte[] data)
    {
        var packets = _parser.Feed(data);
        foreach (var packet in packets)
        {
            Log?.Invoke($"← {packet}");
            HandleReceivedPacket(packet);
        }
    }

    private void HandleReceivedPacket(NothingPacket packet)
    {
        int responseCmd = packet.ResponseCommand;

        // Unsolicited push responses arrive with Fsn==0 and Control bit 0x40 cleared (0x0120, live-verified on B184 for 0x4041, 0x404F, 0x4027).
        // Never let an unsolicited push hijack an in-flight query/set waiting for its direct 0x0160 reply.
        bool isUnsolicitedPush = packet.Fsn == 0 && (packet.Control & 0x40) == 0;
        if (!isUnsolicitedPush && _pendingRequests.TryRemove(responseCmd, out var tcs))
        {
            tcs.TrySetResult(packet);
            return;
        }

        switch (packet.RequestCommand)
        {
            case Commands.Notification.EVENT_BATTERY_CHANGED:
                if (packet.Payload.Length >= 3)
                {
                    Device.Battery = BatteryInfo.FromPayload(packet.Payload);
                }
                else if ((DateTime.UtcNow - _lastBatteryQuery).TotalSeconds > 1)
                {
                    _lastBatteryQuery = DateTime.UtcNow;
                    _ = GetBatteryAsync();
                }
                break;

            case Commands.Notification.EVENT_NOISE_REDUCTION_LEVEL_CHANGED:
                if (packet.Payload.Length >= 1)
                    ParseAncPayload(packet.Payload);
                break;

            case Commands.Notification.EVENT_GAME_MODE_CHANGED:
            case Commands.Query.GET_HOST_LAG_MODE:
                if (packet.Payload.Length >= 1)
                    Device.LowLatencyMode = packet.Payload[0] == 1;
                break;

            case Commands.Query.GET_SPATIAL_AUDIO:
                if (packet.Payload.Length >= 1)
                    Device.SpatialAudioMode = ParseSpatialAudioPayload(packet.Payload);
                break;

            case Commands.Query.GET_BASS_BOOST:
                if (packet.Payload.Length >= 2)
                {
                    bool enabled = packet.Payload[0] == 1;
                    int scale = Math.Max(1, Device.BassLevelScaleFactor);
                    int level = Math.Clamp(packet.Payload[1] / scale, 0, 5);
                    Device.UltraBassEnabled = enabled;
                    Device.UltraBassLevel = Math.Max(1, level == 0 && enabled ? 1 : level);
                }
                break;

            case Commands.Query.GET_DIRAC_OPTEO_EQ:
                if (packet.Payload.Length >= 1 && packet.Payload[0] is >= 1 and <= 6)
                    Device.CmfEqPreset = (CmfEqPreset)packet.Payload[0];
                break;

            case Commands.Query.GET_SIMPLE_CUSTOM_EQ:
                if (packet.Payload.Length >= 5)
                    Device.SimpleEq = SimpleEq.FromPayload(packet.Payload, Device.Capabilities);
                break;

            case Commands.Query.GET_EXTRA_FEATURE_STATUS:
                if (packet.Payload.Length >= 3)
                    Device.InEarDetectionEnabled = packet.Payload[2] == 1;
                break;

            case Commands.Query.GET_LHDC_COMMANDS:
                if (packet.Payload.Length >= 1)
                    Device.HighQualityAudioEnabled = packet.Payload[0] != 0;
                break;

            case Commands.Query.GET_EARPHONE_STATUS:
                if (packet.Payload.Length >= 3)
                    ParseEarphoneStatusPayload(packet.Payload);
                break;

            case Commands.Query.GET_PERSONAL_SOUND_ENABLE:
                if (packet.Payload.Length >= 1)
                    Device.PersonalSoundEnabled = packet.Payload[0] == 1;
                break;

            case Commands.Query.GET_AUDIODO_CONNECT_STATUS:
                if (packet.Payload.Length >= 1)
                    Device.AudiodoAspenConnected = packet.Payload[0] == 1;
                break;

            case Commands.Notification.EVENT_PERSONAL_SOUND_CHANGED:
                // Verified in libapp.so @ 0x02b73930: payload[0]=profileOn (Device+0x5F), payload[1]=audiodoConnected (Device+0x63)
                if (packet.Payload.Length >= 1)
                    Device.PersonalSoundEnabled = packet.Payload[0] == 1;
                if (packet.Payload.Length >= 2)
                    Device.AudiodoAspenConnected = packet.Payload[1] == 1;
                break;

            case Commands.Query.GET_DUAL_ENABLE:
                if (packet.Payload.Length >= 1)
                    Device.DualConnectionEnabled = packet.Payload[0] == 1;
                break;

            case Commands.Notification.EVENT_TIP_FIT_RESULT:
                // Verified via REA JADX com.nothing.base.protocol.entity.DeviceFit: payload[0]=left, payload[1]=right
                if (packet.Payload.Length >= 2)
                {
                    Device.FitTestLeftResult = packet.Payload[0];
                    Device.FitTestRightResult = packet.Payload[1];
                    Log?.Invoke($"Ear Tip Fit Result: Left={Device.FitTestLeftResult} ({Device.FitTestLeftLabel}), Right={Device.FitTestRightResult} ({Device.FitTestRightLabel})");
                }
                break;

            case Commands.Notification.EVENT_DUAL_DEVICE_CONNECT_STATE:
            case Commands.Notification.EVENT_DUAL_DEVICE_SWITCH_STATE:
                _ = GetDualConnectionAsync();
                _ = GetDualDeviceListAsync();
                break;

            case Commands.Notification.EVENT_DEVICE_STATUS_CHANGED:
                if (packet.Payload.Length >= 3)
                    ParseEarphoneStatusPayload(packet.Payload);
                else if ((DateTime.UtcNow - _lastSettingsChange).TotalSeconds > 1)
                {
                    _lastSettingsChange = DateTime.UtcNow;
                    SettingsChanged?.Invoke();
                }
                break;

            case Commands.Notification.EVENT_WORKING_STATUS_CHANGE:
                if ((DateTime.UtcNow - _lastSettingsChange).TotalSeconds > 1)
                {
                    _lastSettingsChange = DateTime.UtcNow;
                    SettingsChanged?.Invoke();
                }
                break;
        }

        NotificationReceived?.Invoke(packet);
    }

    private void OnDisconnected()
    {
        Device.IsConnected = false;
        foreach (var kvp in _pendingRequests)
        {
            kvp.Value.TrySetCanceled();
        }
        _pendingRequests.Clear();
    }

    public void Dispose()
    {
        Disconnect();
        _bluetooth.Dispose();
        GC.SuppressFinalize(this);
    }
}
