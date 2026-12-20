using NothingX.Models;

namespace NothingX.Protocol;

/// <summary>
/// Builds outgoing protocol packets for Nothing / CMF audio devices.
/// Supports dynamic Control frame DeviceType (0x0160 vs 0x0660) and optional empty-query
/// PayloadEndpointType (0x06 for B186/B198 Headphone (a), verified from 3.10.7 HeadsetSppConnector).
/// </summary>
public class PacketBuilder
{
    private int _fsn;

    public int DeviceType { get; set; }
    public byte? PayloadEndpointType { get; set; }

    public PacketBuilder(int deviceType = NothingPacket.DEVICE_TYPE_TWS)
    {
        DeviceType = deviceType;
        _fsn = 0;
    }

    /// <summary>Create the next FSN (1-255, wrapping; 0 is reserved for unsolicited device pushes, verified live fe->ff->01)</summary>
    private byte NextFsn()
    {
        _fsn++;
        if (_fsn > 255 || _fsn <= 0) _fsn = 1;
        return (byte)_fsn;
    }

    /// <summary>Reset the frame sequence counter</summary>
    public void ResetFsn() => _fsn = 0;

    /// <summary>Build a command packet with optional payload.</summary>
    public NothingPacket Build(int command, byte[]? payload = null, bool needCrc = true)
    {
        var packet = new NothingPacket
        {
            Command = (ushort)command,
            Fsn = NextFsn(),
            Payload = payload ?? []
        };
        packet.SetControl(deviceType: DeviceType, crc: needCrc);
        packet.Length = (ushort)packet.Payload.Length;
        return packet;
    }

    /// <summary>
    /// Build a query packet. For models with PayloadEndpointType (e.g. B186/B198 Headphone (a) = 0x06),
    /// sends the 1-byte endpoint matching HeadsetSppConnector.payloadWithEndpoint.
    /// </summary>
    public NothingPacket BuildQuery(int queryCommand)
        => PayloadEndpointType.HasValue
            ? Build(queryCommand, [PayloadEndpointType.Value])
            : Build(queryCommand);

    /// <summary>Build a "find my device" packet for single-battery stereo headphones (side=0x06)</summary>
    public NothingPacket BuildFindEarbuds(bool start)
        => Build(Commands.Set.SET_WHERE_AM_I, [0x06, start ? (byte)0x01 : (byte)0x00]);

    /// <summary>Build a find individual earbud/headphone packet (side: 0x02=Left, 0x03=Right, 0x06=Headphone)</summary>
    public NothingPacket BuildFindEarbud(byte side, bool start)
        => Build(Commands.Set.SET_WHERE_AM_I, [side, start ? (byte)0x01 : (byte)0x00]);

    /// <summary>Build a query ANC mode + level packet (bitmask 0x03 = key 1 mode + key 2 level)</summary>
    public NothingPacket BuildQueryAnc()
        => Build(Commands.Query.GET_CURRENT_NOISE_REDUCTION, [0x03]);

    /// <summary>Build a query advanced custom EQ profile packet (2-byte LE profile index)</summary>
    public NothingPacket BuildQueryCustomEq(ushort profileIndex = 0)
        => Build(Commands.Query.GET_ADVANCE_CUSTOM_EQ_VALUE,
        [
            (byte)(profileIndex & 0xFF),
            (byte)((profileIndex >> 8) & 0xFF)
        ]);

    /// <summary>Build a set ANC mode packet (0xF00F [0x01, mode, 0x00])</summary>
    public NothingPacket BuildSetAnc(byte mode)
        => Build(Commands.Set.SET_CURRENT_NOISE_REDUCTION, [1, mode, 0]);

    /// <summary>Build a set EQ mode packet (0xF010)</summary>
    public NothingPacket BuildSetEqMode(byte mode)
        => Build(Commands.Set.SET_EQ_MODE, [mode]);

    /// <summary>
    /// Build a low latency / game mode packet (0xF040).
    /// Live-verified on CMF Buds 2 Plus (1.0.1.54) from Nothing X 3.10.7 logcat: 1-byte payload [0x01]=On, [0x02]=Off.
    /// </summary>
    public NothingPacket BuildSetLowLatency(bool enabled)
        => Build(Commands.Set.SET_LAG_MODE, [enabled ? (byte)0x01 : (byte)0x02]);

    /// <summary>Build a UTC timestamp sync packet (0xF00A, 4-byte LE Unix seconds, observed live in Nothing X 3.10.7)</summary>
    public NothingPacket BuildSetUtcTime(uint unixTimestamp)
        => Build(Commands.Set.SET_UTC_TIME, BitConverter.GetBytes(unixTimestamp));

    /// <summary>Build a UTC timestamp + timezone sync packet (0xF070, observed live in Nothing X 3.10.7)</summary>
    public NothingPacket BuildSetTimezone(uint unixTimestamp, sbyte utcOffsetHours)
    {
        var ts = BitConverter.GetBytes(unixTimestamp);
        byte tzCode = (byte)Math.Clamp(utcOffsetHours + 15, 0, 255);
        return Build(Commands.Set.SET_TIMEZONE, [ts[0], ts[1], ts[2], ts[3], tzCode]);
    }

    /// <summary>Build an advanced custom EQ packet (0xF050)</summary>
    public NothingPacket BuildSetCustomEq(byte[] payload)
        => Build(Commands.Set.SET_ADVANCE_CUSTOM_EQ_VALUE, payload);

    /// <summary>Build a simple custom EQ packet (0xF041)</summary>
    public NothingPacket BuildSetSimpleCustomEq(byte[] payload)
        => Build(Commands.Set.SET_SIMPLE_CUSTOM_EQ, payload);

    /// <summary>Build a set advanced EQ mode packet (0xF04F 2-byte LE)</summary>
    public NothingPacket BuildSetAdvancedEqMode(bool enabled)
        => Build(Commands.Set.SET_ADVANCE_CUSTOM_EQ_MODE, [enabled ? (byte)1 : (byte)0, 0x00]);

    /// <summary>Build a set gesture packet (0xF003)</summary>
    public NothingPacket BuildSetGesture(byte[] payload)
        => Build(Commands.Set.SET_KEY_CONFIGURATION, payload);

    /// <summary>
    /// Build a set spatial audio packet (0xF052).
    /// 2-byte encoding verified from Nothing X 3.10.7 libapp.so @ 0x01c334b0:
    /// Off=[0,0], Fixed=[1,0], HeadTracking=[1,1], Concert=[2,0], Cinema=[3,0].
    /// </summary>
    public NothingPacket BuildSetSpatialAudio(SpatialAudioMode mode)
    {
        byte[] payload = mode switch
        {
            SpatialAudioMode.Off => [0x00, 0x00],
            SpatialAudioMode.Fixed => [0x01, 0x00],
            SpatialAudioMode.HeadTracking => [0x01, 0x01],
            SpatialAudioMode.Concert => [0x02, 0x00],
            SpatialAudioMode.Cinema => [0x03, 0x00],
            _ => [0x00, 0x00]
        };
        return Build(Commands.Set.SET_SPATIAL_AUDIO, payload);
    }

    /// <summary>Build a set Bass Enhancement packet (0xF051 [enabled, level * scale])</summary>
    public NothingPacket BuildSetBassEnhancer(bool enabled, int level, int scaleFactor = 2)
    {
        byte scaledLevel = (byte)Math.Clamp(level * scaleFactor, 0, 255);
        return Build(Commands.Set.SET_BASS_ENHANCER, [enabled ? (byte)0x01 : (byte)0x00, scaledLevel]);
    }

    /// <summary>Build a set auto power off time packet (0xF00B)</summary>
    public NothingPacket BuildSetAutoPowerOff(byte minutes)
        => Build(Commands.Set.SET_AUTO_POWER_OFF_TIME, [0x00, minutes, 0x00]);

    /// <summary>Build a set dual connection enable packet (0xF01A)</summary>
    public NothingPacket BuildSetDualConnection(bool enabled)
        => Build(Commands.Set.SET_DUAL_ENABLE, [enabled ? (byte)0x01 : (byte)0x00]);

    /// <summary>Build a query for one page of paired Dual Connection devices (0xC028 [pageIndex])</summary>
    public NothingPacket BuildQueryDualDeviceList(byte pageIndex)
        => Build(Commands.Query.GET_DUAL_DEVICE_LIST, [pageIndex]);

    /// <summary>Build a set dual connection device connect/disconnect packet (0xF01B)</summary>
    public NothingPacket BuildSetDualDevice(bool connect, byte[] macAddress)
    {
        var payload = new byte[7];
        payload[0] = connect ? (byte)0x01 : (byte)0x00;
        if (macAddress != null && macAddress.Length >= 6)
        {
            Array.Copy(macAddress, 0, payload, 1, 6);
        }
        return Build(Commands.Set.SET_DUAL_DEVICE, payload);
    }

    /// <summary>Build a set High-Quality Audio codec packet (0xF01C [codecByte, 0x00]; 00=AAC, 01=LHDC, 02=LDAC)</summary>
    public NothingPacket BuildSetHighQualityAudio(byte codecByte)
        => Build(Commands.Set.SET_HIGH_QUALITY_AUDIO, [codecByte, 0x00]);

    /// <summary>Build a set Personal Sound Profile enable packet (0xF05C [enabled], verified in libapp.so setAudiodoProfileOn)</summary>
    public NothingPacket BuildSetPersonalSound(bool enabled)
        => Build(Commands.Set.SET_PERSONAL_SOUND_ENABLE, [enabled ? (byte)0x01 : (byte)0x00]);

    /// <summary>Build a set Audiodo ASPEN connection status packet (0xF05D [connected], verified in libapp.so setAudiodoConnect)</summary>
    public NothingPacket BuildSetAudiodoConnect(bool connected)
        => Build(Commands.Set.SET_AUDIODO_CONNECT, [connected ? (byte)0x01 : (byte)0x00]);

    /// <summary>Build a set Dirac Opteo EQ preset packet (0xF01D [preset, 0x00])</summary>
    public NothingPacket BuildSetDiracOpteoEq(byte preset)
        => Build(Commands.Set.SET_DIRAC_OPTEO_EQ, [preset, 0x00]);

    /// <summary>Build a set in-ear detection packet (0xF004 [0x01, 0x01, enabled])</summary>
    public NothingPacket BuildSetInEarDetection(bool enabled)
        => Build(Commands.Set.SET_EXTRA_FEATURE_STATUS, [0x01, 0x01, enabled ? (byte)0x01 : (byte)0x00]);

    /// <summary>Build an ear tip fit test packet (0xF014)</summary>
    public NothingPacket BuildSetLeakDetect(bool start)
        => Build(Commands.Set.SET_LEAK_DETECT, [start ? (byte)0x01 : (byte)0x00]);
}
