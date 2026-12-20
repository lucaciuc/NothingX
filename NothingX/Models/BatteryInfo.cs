using CommunityToolkit.Mvvm.ComponentModel;

namespace NothingX.Models;

/// <summary>
/// Battery levels for earbuds, charging case, and single-battery stereo devices (headphones/speakers).
/// Wire format verified from Nothing X 3.10.7 DeviceBattery: [count, id0, val0, id1, val1, ...]
/// where level = val &amp; 0x7F, charging = (val &amp; 0x80) != 0, and IDs are:
/// 2 = Left, 3 = Right, 4 = Case, 5 = TWS, 6/7 = Stereo (Headphone/Speaker).
/// </summary>
public partial class BatteryInfo : ObservableObject
{
    private const byte ComponentLeft = 2;
    private const byte ComponentRight = 3;
    private const byte ComponentCase = 4;
    private const byte ComponentTws = 5;
    private const byte ComponentStereo = 6;
    private const byte ComponentSpeaker = 7;

    [ObservableProperty] private int _left;
    [ObservableProperty] private int _right;
    [ObservableProperty] private int _case;
    [ObservableProperty] private int _stereo;
    [ObservableProperty] private bool _leftCharging;
    [ObservableProperty] private bool _rightCharging;
    [ObservableProperty] private bool _caseCharging;
    [ObservableProperty] private bool _stereoCharging;
    [ObservableProperty] private bool _hasLeft;
    [ObservableProperty] private bool _hasRight;
    [ObservableProperty] private bool _hasCase;
    [ObservableProperty] private bool _hasStereo;

    public static BatteryInfo FromPayload(byte[] payload)
    {
#if DEBUG
        Console.WriteLine($"[DEBUG] Battery Payload: {BitConverter.ToString(payload)}");
#endif
        var info = new BatteryInfo();
        if (payload.Length == 0) return info;

        int count = payload[0];
        if (count > 0 && payload.Length >= 1 + count * 2)
        {
            for (int i = 0; i < count; i++)
            {
                byte componentId = payload[1 + i * 2];
                byte rawValue = payload[2 + i * 2];
                int level = rawValue & 0x7F;
                bool charging = (rawValue & 0x80) != 0;

                switch (componentId)
                {
                    case ComponentLeft:
                        info.Left = level;
                        info.LeftCharging = charging;
                        info.HasLeft = true;
                        break;
                    case ComponentRight:
                        info.Right = level;
                        info.RightCharging = charging;
                        info.HasRight = true;
                        break;
                    case ComponentCase:
                        info.Case = level;
                        info.CaseCharging = charging;
                        info.HasCase = true;
                        break;
                    case ComponentStereo:
                    case ComponentSpeaker:
                    case ComponentTws:
                        info.Stereo = level;
                        info.StereoCharging = charging;
                        info.HasStereo = true;
                        break;
                }
            }

            // Preserve compatibility with existing headphone UI bindings that read Device.Battery.Case
            if (info.HasStereo && !info.HasCase)
            {
                info.Case = info.Stereo;
                info.CaseCharging = info.StereoCharging;
            }

            return info;
        }

        // Legacy fallback if payload is raw 1-3 bytes without [count, id, val...] framing
        if (payload.Length >= 1)
        {
            info.Left = payload[0] & 0x7F;
            info.LeftCharging = (payload[0] & 0x80) != 0;
            info.HasLeft = true;
        }
        if (payload.Length >= 2)
        {
            info.Right = payload[1] & 0x7F;
            info.RightCharging = (payload[1] & 0x80) != 0;
            info.HasRight = true;
        }
        if (payload.Length >= 3)
        {
            info.Case = payload[2] & 0x7F;
            info.CaseCharging = (payload[2] & 0x80) != 0;
            info.HasCase = info.Case > 0;
        }
        return info;
    }
}
