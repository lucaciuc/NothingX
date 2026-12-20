using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NothingX.Models;

/// <summary>
/// Comprehensive runtime state &amp; hardware metadata for a connected Nothing / CMF audio device.
/// </summary>
public partial class DeviceInfo : ObservableObject
{
    [ObservableProperty] private string _name = "Nothing Audio";
    [ObservableProperty] private string _address = "";
    [ObservableProperty] private string _firmwareVersion = "";
    [ObservableProperty] private string _hardwareVersion = "";
    [ObservableProperty] private string _manufactureDate = "";
    [ObservableProperty] private string _serialNumber = "";
    [ObservableProperty] private string _modelId = "";
    [ObservableProperty] private string _colorId = "";
    [ObservableProperty] private string _productImageUrl = "";
    [ObservableProperty] private string _leftImageUrl = "";
    [ObservableProperty] private string _rightImageUrl = "";
    [ObservableProperty] private int _supportedFeaturesMask;
    [ObservableProperty] private bool _isConnected;

    [ObservableProperty] private AncMode _ancMode = AncMode.Off;
    [ObservableProperty] private EqPreset _eqPreset = EqPreset.Balanced;
    [ObservableProperty] private bool _lowLatencyMode;

    // Live Earphone Wear / Case Status (0xC00A / 0x400A / 0xE002 — verified via EarphoneStatus)
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WearStatusSummary))]
    private bool _inEarLeft;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WearStatusSummary))]
    private bool _inEarRight;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WearStatusSummary))]
    private bool _inCaseLeft;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WearStatusSummary))]
    private bool _inCaseRight;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WearStatusSummary))]
    private bool _leftConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WearStatusSummary))]
    private bool _rightConnected;

    [ObservableProperty] private bool _caseIsOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WearStatusSummary))]
    private bool _hasWearStatus;

    public string WearStatusSummary
    {
        get
        {
            if (!HasWearStatus) return "Unknown";
            if (IsSingleBattery) return InEarLeft ? "Worn" : "Not worn";
            if (InEarLeft && InEarRight) return "Both in ear";
            if (InEarLeft) return "Left in ear · Right out";
            if (InEarRight) return "Right in ear · Left out";
            if (InCaseLeft && InCaseRight) return "In charging case";
            return "Out of case · Not in ear";
        }
    }

    [ObservableProperty] private BatteryInfo _battery = new();

    // Personal Sound Profile (Nothing SPP 0xC05A=profileOn, 0xC05B=audiodoConnected, 0xF05C=setProfileOn, 0xE019=[profileOn, audiodoConnected])
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PersonalSoundSummary))]
    private bool _personalSoundEnabled;

    [ObservableProperty]
    private bool _audiodoAspenConnected;

    public string PersonalSoundSummary => PersonalSoundEnabled ? "On" : "Off";

    // Firmware & OTA capability metadata (0xC008 + SDP service discovery)
    [ObservableProperty] private string _upgradeCapabilityHex = "—";
    [ObservableProperty] private bool _hasBesOtaService;
    [ObservableProperty] private bool _hasAudiodoService;
    [ObservableProperty] private string _detectedRfcommServicesSummary = "Nothing Control SPP";

    // Custom EQ states
    [ObservableProperty] private bool _isAdvancedEqMode;

    // Audio Features
    [ObservableProperty] private SpatialAudioMode _spatialAudioMode = SpatialAudioMode.Off;
    [ObservableProperty] private bool _ultraBassEnabled;
    [ObservableProperty] private int _ultraBassLevel = 1;
    [ObservableProperty] private int _ancLevel = 1;
    [ObservableProperty] private bool _highQualityAudioEnabled;
    [ObservableProperty] private int _autoPowerOffTime;
    [ObservableProperty] private bool _dualConnectionEnabled;
    [ObservableProperty] private ObservableCollection<DualDevice> _dualDevices = new();

    public string DualDevicesHeader => $"MY DEVICES ({DualDevices.Count(d => d.IsConnected)}/2)";

    [ObservableProperty] private SimpleEq? _simpleEq;
    [ObservableProperty] private CustomEq? _advancedEq;
    [ObservableProperty] private List<GestureConfig> _gestures = new();

    // Device family & capability profile
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCmfDevice))]
    [NotifyPropertyChangedFor(nameof(IsOverEar))]
    [NotifyPropertyChangedFor(nameof(IsSingleBattery))]
    [NotifyPropertyChangedFor(nameof(BrandLabel))]
    private DeviceCapabilities _capabilities = DeviceCapabilities.Resolve(null, null);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCmfDevice))]
    [NotifyPropertyChangedFor(nameof(BrandLabel))]
    private DeviceFamily _deviceFamily = DeviceFamily.NothingEar;

    // CMF / Dirac Opteo EQ specific state
    [ObservableProperty] private CmfEqPreset _cmfEqPreset = CmfEqPreset.Pop;
    [ObservableProperty] private bool _inEarDetectionEnabled;
    [ObservableProperty] private bool _isFindingLeft;
    [ObservableProperty] private bool _isFindingRight;
    [ObservableProperty] private bool _isFindingStereo;

    // Ear Tip Fit Test (0xF014 SET_LEAK_DETECT + 0xE00D EVENT_TIP_FIT_RESULT)
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FitTestLeftLabel))]
    [NotifyPropertyChangedFor(nameof(HasFitTestResult))]
    private int _fitTestLeftResult = -1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FitTestRightLabel))]
    [NotifyPropertyChangedFor(nameof(HasFitTestResult))]
    private int _fitTestRightResult = -1;

    public bool HasFitTestResult => FitTestLeftResult >= 0 || FitTestRightResult >= 0;
    public string FitTestLeftLabel => FormatFitResult(FitTestLeftResult);
    public string FitTestRightLabel => FormatFitResult(FitTestRightResult);

    private static string FormatFitResult(int code) => code switch
    {
        < 0 => "Not tested",
        1 => "Good fit",
        2 => "Adjust or try a different ear tip",
        0 => "Not detected in ear",
        _ => $"Status ({code})"
    };

    /// <summary>Always true for 3.10.7 devices (verified 0xC04E / 0xF051 in libapp.so)</summary>
    public bool HasLegacyBassCommand { get; set; } = true;

    /// <summary>Whether the device uses the Dirac Opteo EQ system (0xC050 / 0xF01D)</summary>
    [ObservableProperty] private bool _hasDiracEq;

    /// <summary>Bass level scale factor (2 verified in Nothing X 3.10.7 libapp.so @ 0x02cf84b4)</summary>
    public int BassLevelScaleFactor { get; set; } = 2;

    /// <summary>Adaptive ANC raw byte (4)</summary>
    public int AdaptiveAncValue { get; set; } = 4;

    public bool IsCmfDevice => Capabilities.Brand == DeviceBrand.Cmf || DeviceFamily is DeviceFamily.CmfBuds2Plus or DeviceFamily.CmfHeadphone;
    public bool IsOverEar => Capabilities.FormFactor == DeviceFormFactor.Headphones;
    public bool IsSingleBattery => Capabilities.IsSingleBattery;
    public string BrandLabel => IsCmfDevice ? "CMF BY NOTHING" : "NOTHING";
}
