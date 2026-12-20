namespace NothingX.Models;

/// <summary>
/// Hardware component IDs for 0xC018 / 0xF003 gesture packets.
/// Verified from Nothing X 3.10.7 ControlConfigurationEntity (REA JADX).
/// </summary>
public enum GestureDevice : byte
{
    Left = 2,
    Right = 3,
    Case = 4,
    Headphone = 6,
    Speaker = 7
}

/// <summary>
/// Physical button/sensor IDs for 0xC018 / 0xF003 gesture packets.
/// </summary>
public enum GestureButton : byte
{
    Default = 1,
    Slide = 5,
    Dial = 9,
    HeadphoneActionButton = 10
}

/// <summary>
/// Gesture trigger types — verified from Nothing X 3.10.7 ControlConfigurationEntity (0xC018 / 0xF003).
/// </summary>
public enum GestureType : byte
{
    SingleTap = 1,
    DoubleTap = 2,
    TripleTap = 3,
    LongPress = 7,
    DoubleTapAndHold = 9,
    SinglePressHold = 10
}

/// <summary>
/// Gesture operation IDs — verified from Nothing X 3.10.7 ControlConfigurationEntity (0xC018 / 0xF003).
/// </summary>
public enum GestureAction : byte
{
    NoAction = 1,
    PlayPause = 2,
    VolumeUp = 6,
    VolumeDown = 7,
    PreviousTrack = 8,
    NextTrack = 9,
    NoiseControl = 10,
    VoiceAssistant = 11,
    LowLagMode = 17,
    KeepVolumeUp = 18,
    KeepVolumeDown = 19,
    AncOff = 20,
    TransparencyOff = 21,
    AncTransparency = 22,
    CameraShutter = 24,
    SpatialAudio = 27,
    BassEnhancement = 28,
    MicMute = 29,
    NewsWidget = 31,
    NothingRadio = 32,
    EssentialSpace = 33,
    EqPresetSwitch = 34
}

/// <summary>Display item for binding GestureAction in UI pickers.</summary>
public sealed record GestureActionOption(GestureAction Action, string Label)
{
    public override string ToString() => Label;
}

public class GestureConfig
{
    public byte Device { get; set; } = (byte)GestureDevice.Left;
    public byte Button { get; set; } = (byte)GestureButton.Default;
    public GestureType Gesture { get; set; }
    public GestureAction Action { get; set; } = GestureAction.NoAction;

    public byte[] ToPayload()
    {
        // [count=1, device, button, gesture, operation]
        return
        [
            1,
            Device,
            Button,
            (byte)Gesture,
            (byte)Action
        ];
    }

    public static byte[] ToMultiPayload(IEnumerable<GestureConfig> configs)
    {
        var list = configs.ToList();
        var bytes = new byte[1 + list.Count * 4];
        bytes[0] = (byte)list.Count;
        int offset = 1;
        foreach (var cfg in list)
        {
            bytes[offset++] = cfg.Device;
            bytes[offset++] = cfg.Button;
            bytes[offset++] = (byte)cfg.Gesture;
            bytes[offset++] = (byte)cfg.Action;
        }
        return bytes;
    }

    /// <summary>
    /// Parse 0xC018 GET_KEY_CONFIGURATION response payload: [count, dev, btn, gest, op, ...].
    /// </summary>
    public static List<GestureConfig> FromPayload(byte[] payload)
    {
        var results = new List<GestureConfig>();
        if (payload == null || payload.Length < 5)
            return results;

        int count = payload[0];
        int offset = 1;
        for (int i = 0; i < count && offset + 4 <= payload.Length; i++)
        {
            results.Add(new GestureConfig
            {
                Device = payload[offset],
                Button = payload[offset + 1],
                Gesture = (GestureType)payload[offset + 2],
                Action = (GestureAction)payload[offset + 3]
            });
            offset += 4;
        }
        return results;
    }

    /// <summary>Parse factory defaultControl hex string from ear_white_list.json.</summary>
    public static List<GestureConfig> FromHex(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return [];
        try
        {
            return FromPayload(Convert.FromHexString(hex.Trim()));
        }
        catch
        {
            return [];
        }
    }

    public static string GetActionLabel(GestureAction action) => action switch
    {
        GestureAction.NoAction => "No Action",
        GestureAction.PlayPause => "Play / Pause",
        GestureAction.VolumeUp => "Volume Up",
        GestureAction.VolumeDown => "Volume Down",
        GestureAction.PreviousTrack => "Skip Back",
        GestureAction.NextTrack => "Skip Forward",
        GestureAction.NoiseControl => "Noise Control",
        GestureAction.VoiceAssistant => "Voice Assistant",
        GestureAction.LowLagMode => "Low Lag Mode",
        GestureAction.KeepVolumeUp => "Hold Volume Up",
        GestureAction.KeepVolumeDown => "Hold Volume Down",
        GestureAction.AncOff => "ANC / Off",
        GestureAction.TransparencyOff => "Transparency / Off",
        GestureAction.AncTransparency => "ANC / Transparency",
        GestureAction.CameraShutter => "Camera Shutter",
        GestureAction.SpatialAudio => "Spatial Audio",
        GestureAction.BassEnhancement => "Bass Enhancement",
        GestureAction.MicMute => "Mute Microphone",
        GestureAction.NewsWidget => "News Reporter",
        GestureAction.NothingRadio => "Channel Hop",
        GestureAction.EssentialSpace => "Essential Space",
        GestureAction.EqPresetSwitch => "Switch EQ",
        _ => $"Action ({(byte)action})"
    };

    public static IReadOnlyList<GestureActionOption> EarbudTapOptions { get; } =
    [
        new(GestureAction.PlayPause, "Play / Pause"),
        new(GestureAction.NextTrack, "Skip Forward"),
        new(GestureAction.PreviousTrack, "Skip Back"),
        new(GestureAction.VoiceAssistant, "Voice Assistant"),
        new(GestureAction.VolumeUp, "Volume Up"),
        new(GestureAction.VolumeDown, "Volume Down"),
        new(GestureAction.NoiseControl, "Noise Control"),
        new(GestureAction.NoAction, "No Action")
    ];

    public static IReadOnlyList<GestureActionOption> EarbudHoldOptions { get; } =
    [
        new(GestureAction.AncTransparency, "Noise Control (ANC / Transparency)"),
        new(GestureAction.NoiseControl, "Noise Control (All Modes)"),
        new(GestureAction.AncOff, "Noise Control (ANC / Off)"),
        new(GestureAction.TransparencyOff, "Noise Control (Transparency / Off)"),
        new(GestureAction.VolumeUp, "Volume Up"),
        new(GestureAction.VolumeDown, "Volume Down"),
        new(GestureAction.KeepVolumeUp, "Continuous Volume Up"),
        new(GestureAction.KeepVolumeDown, "Continuous Volume Down"),
        new(GestureAction.VoiceAssistant, "Voice Assistant"),
        new(GestureAction.NoAction, "No Action")
    ];

    public static IReadOnlyList<GestureActionOption> HeadphoneButtonOptions { get; } =
    [
        new(GestureAction.VoiceAssistant, "Voice Assistant"),
        new(GestureAction.SpatialAudio, "Spatial Audio"),
        new(GestureAction.EqPresetSwitch, "Switch EQ"),
        new(GestureAction.BassEnhancement, "Bass Enhancement"),
        new(GestureAction.MicMute, "Mute Microphone"),
        new(GestureAction.CameraShutter, "Camera Shutter"),
        new(GestureAction.NothingRadio, "Channel Hop"),
        new(GestureAction.EssentialSpace, "Essential Space"),
        new(GestureAction.NoAction, "No Action")
    ];

    public static IReadOnlyList<GestureActionOption> HeadphoneRollerHoldOptions { get; } =
    [
        new(GestureAction.AncTransparency, "Noise Control (ANC / Transparency)"),
        new(GestureAction.NoiseControl, "Noise Control (All Modes)"),
        new(GestureAction.AncOff, "Noise Control (ANC / Off)"),
        new(GestureAction.TransparencyOff, "Noise Control (Transparency / Off)"),
        new(GestureAction.NoAction, "No Action")
    ];
}
