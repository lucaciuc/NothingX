using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NothingX.Models;
using NothingX.Protocol;

namespace NothingX.ViewModels;

public enum DeviceView { Connect, Device, Equaliser, Controls, Settings, Protocol }

public partial class EqBandViewModel : ObservableObject
{
    private readonly Action? _onChanged;

    [ObservableProperty] private string _label = "";

    private float _gain;
    public float Gain
    {
        get => _gain;
        set
        {
            if (SetProperty(ref _gain, value))
            {
                OnPropertyChanged(nameof(FormattedGain));
                _onChanged?.Invoke();
            }
        }
    }

    public string FormattedGain => Gain > 0 ? $"+{Gain:0.#}" : $"{Gain:0.#}";

    public EqBandViewModel(string label, Action? onChanged = null)
    {
        Label = label;
        _onChanged = onChanged;
    }
}

public class AutoPowerOffOption
{
    public string Display { get; set; } = "";
    public int Value { get; set; }
    public override string ToString() => Display;
}

public record DeviceListItem(
    string Name,
    string Address,
    ulong BluetoothAddress,
    bool IsSystemConnected,
    string BrandLabel,
    string PreviewImageUrl,
    bool IsHeadphone,
    bool IsActiveConnection = false);

public partial class MainViewModel : ObservableObject, IDisposable
{
    private static readonly SolidColorBrush NothingRedBrush = new(Color.FromRgb(0xEC, 0x23, 0x2B));
    private static readonly SolidColorBrush CmfOrangeBrush = new(Color.FromRgb(0xFB, 0x47, 0x1F));
    private static readonly SolidColorBrush NothingRedSoftBrush = new(Color.FromArgb(0x28, 0xEC, 0x23, 0x2B));
    private static readonly SolidColorBrush CmfOrangeSoftBrush = new(Color.FromArgb(0x28, 0xFB, 0x47, 0x1F));

    static MainViewModel()
    {
        NothingRedBrush.Freeze();
        CmfOrangeBrush.Freeze();
        NothingRedSoftBrush.Freeze();
        CmfOrangeSoftBrush.Freeze();
    }

    public List<AutoPowerOffOption> AutoPowerOffOptions { get; } =
    [
        new AutoPowerOffOption { Display = "Never", Value = 0 },
        new AutoPowerOffOption { Display = "30 mins", Value = 30 },
        new AutoPowerOffOption { Display = "1 hour", Value = 60 },
        new AutoPowerOffOption { Display = "2 hours", Value = 120 },
        new AutoPowerOffOption { Display = "3 hours", Value = 180 },
        new AutoPowerOffOption { Display = "4 hours", Value = 240 }
    ];

    private readonly NothingProtocol _protocol = new();
    private bool _syncingFromDevice;
    private ulong _lastConnectedBtAddress;
    private CancellationTokenSource? _simpleEqDebounceCts;
    private CancellationTokenSource? _advancedEqDebounceCts;
    private CancellationTokenSource? _gestureDebounceCts;
    private CancellationTokenSource? _ultraBassDebounceCts;

    public DeviceInfo Device => _protocol.Device;
    public DeviceCapabilities Caps => _protocol.Device.Capabilities;

    [ObservableProperty] private bool _isScanning;
    [ObservableProperty] private bool _isConnecting;
    [ObservableProperty] private string _statusText = "Ready to scan";
    [ObservableProperty] private string _toastMessage = "";
    [ObservableProperty] private bool _isFinding;
    [ObservableProperty] private bool _isHeadphone;
    [ObservableProperty] private bool _isRunningFitTest;
    [ObservableProperty] private DeviceView _selectedDeviceView = DeviceView.Connect;
    [ObservableProperty] private DeviceListItem? _selectedDevice;

    private bool _minimizeToTray;
    public bool MinimizeToTray
    {
        get => _minimizeToTray;
        set
        {
            if (SetProperty(ref _minimizeToTray, value))
            {
                var s = AppSettings.Load();
                s.MinimizeToTray = value;
                s.Save();
            }
        }
    }

    public ObservableCollection<DeviceListItem> DiscoveredDevices { get; } = [];
    public ObservableCollection<string> LogEntries { get; } = [];
    public ObservableCollection<EqBandViewModel> CustomEqBands { get; } = [];
    public ObservableCollection<DualDevice> DualDevices => _protocol.Device.DualDevices;

    public SimpleEq _simpleEqModel = new();
    public CustomEq _customEqModel = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SimpleEqBassText))]
    [NotifyPropertyChangedFor(nameof(SimpleEqPreampText))]
    private float _simpleEqBass;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SimpleEqMidText))]
    [NotifyPropertyChangedFor(nameof(SimpleEqPreampText))]
    private float _simpleEqMid;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SimpleEqTrebleText))]
    [NotifyPropertyChangedFor(nameof(SimpleEqPreampText))]
    private float _simpleEqTreble;

    partial void OnSimpleEqBassChanged(float value) => ScheduleSimpleEqLiveApply();
    partial void OnSimpleEqMidChanged(float value) => ScheduleSimpleEqLiveApply();
    partial void OnSimpleEqTrebleChanged(float value) => ScheduleSimpleEqLiveApply();

    public string SimpleEqBassText => FormatDb(SimpleEqBass);
    public string SimpleEqMidText => FormatDb(SimpleEqMid);
    public string SimpleEqTrebleText => FormatDb(SimpleEqTreble);

    public string SimpleEqPreampText
    {
        get
        {
            float maxPos = Math.Max(0f, Math.Max(SimpleEqBass, Math.Max(SimpleEqMid, SimpleEqTreble)));
            float preamp = maxPos > 0f ? -maxPos : 0f;
            return $"Preamp {FormatDb(preamp)}";
        }
    }

    public string SimpleEqTrebleFreqLabel => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.#} kHz", Caps.SimpleEqFreqHigh / 1000f);
    public string SimpleEqMidQLabel => string.Format(System.Globalization.CultureInfo.InvariantCulture, "980 Hz · Peak (Q {0:0.##})", Caps.SimpleEqQMid);

    // Dynamic brand identity
    public bool IsCmfDevice => Device.IsCmfDevice;
    public bool IsOverEar => Device.IsOverEar;
    public bool IsSingleBattery => Device.IsSingleBattery;
    public Brush BrandAccentBrush => Device.IsCmfDevice ? CmfOrangeBrush : NothingRedBrush;
    public Brush BrandSoftBrush => Device.IsCmfDevice ? CmfOrangeSoftBrush : NothingRedSoftBrush;
    public bool HasProductImage => !string.IsNullOrWhiteSpace(Device.ProductImageUrl);

    // Live human-readable summaries (1:1 Android Nothing X home tiles)
    public string AncSummaryText => Device.AncMode switch
    {
        AncMode.NoiseCancellation => Device.AncLevel switch
        {
            1 => "Noise Cancellation · High",
            2 => "Noise Cancellation · Mid",
            3 => "Noise Cancellation · Low",
            4 or 8 => "Noise Cancellation · Adaptive",
            _ => "Noise Cancellation"
        },
        AncMode.Transparency => "Transparency",
        AncMode.Adaptive => "Adaptive ANC",
        _ => "Off"
    };

    public string SpatialSummaryText => Device.SpatialAudioMode switch
    {
        SpatialAudioMode.Fixed => "Fixed",
        SpatialAudioMode.HeadTracking => "Head-tracking",
        SpatialAudioMode.Concert => "Concert",
        SpatialAudioMode.Cinema => "Cinema",
        _ => "Off"
    };

    public string BassEnhancerStateText => Device.UltraBassEnabled ? $"Level {Device.UltraBassLevel}" : "Off";

    public string EqSummaryText
    {
        get
        {
            if (Device.HasDiracEq)
            {
                return Device.CmfEqPreset switch
                {
                    CmfEqPreset.Rock => "Dirac Opteo · Rock",
                    CmfEqPreset.Electronic => "Dirac Opteo · Electronic",
                    CmfEqPreset.Pop => "Dirac Opteo · Pop",
                    CmfEqPreset.EnhanceVocals => "Dirac Opteo · Vocals",
                    CmfEqPreset.Classical => "Dirac Opteo · Classical",
                    CmfEqPreset.Custom => "Dirac Opteo · Custom",
                    _ => "Dirac Opteo"
                };
            }
            if (Device.IsAdvancedEqMode) return "Advanced · 8-Band";
            return Device.EqPreset switch
            {
                EqPreset.Balanced => "Balanced",
                EqPreset.Voice => "Voice",
                EqPreset.MoreTreble => "More Treble",
                EqPreset.MoreBass => "More Bass",
                EqPreset.DiracOpteo => "Dirac Opteo",
                EqPreset.Custom => "Custom",
                _ => "Balanced"
            };
        }
    }

    public string ControlsSummaryText => Caps.UsesHeadphoneControls
        ? "Button, Roller & Paddle"
        : "Left & Right Touch Gestures";

    public string FramingDescription =>
        $"Control 0x{(Caps.ControlFrameDeviceType << 8 | 0x60):X4} · Endpoint {(Caps.PayloadEndpointType.HasValue ? $"0x{Caps.PayloadEndpointType.Value:X2}" : "None")}";

    public string DisplayModelId => string.IsNullOrWhiteSpace(Device.ModelId) ? Caps.ModelId : Device.ModelId;
    public string DisplaySerialNumber => string.IsNullOrWhiteSpace(Device.SerialNumber) ? "—" : Device.SerialNumber;
    public string DisplayColorId => string.IsNullOrWhiteSpace(Device.ColorId) ? "—" : Device.ColorId;
    public string DisplayFirmwareVersion => string.IsNullOrWhiteSpace(Device.FirmwareVersion) ? "—" : Device.FirmwareVersion;
    public string DisplayHardwareVersion => string.IsNullOrWhiteSpace(Device.HardwareVersion) ? "—" : Device.HardwareVersion;
    public string DisplayManufactureDate => string.IsNullOrWhiteSpace(Device.ManufactureDate) ? "—" : Device.ManufactureDate;
    public string DisplayFeaturesMask => Device.SupportedFeaturesMask > 0 ? $"0x{Device.SupportedFeaturesMask:X6}" : "—";
    public string HighQualityAudioSummary => Device.HighQualityAudioEnabled ? Caps.HighQualityCodecLabel : "AAC";
    public string DualConnectionSummary => Device.DualConnectionEnabled ? "On" : "Off";
    public string LowLagSummary => Device.LowLatencyMode ? "On" : "Off";
    public string FirmwareStatusBanner => string.IsNullOrWhiteSpace(Device.FirmwareVersion)
        ? "Connect device to read firmware"
        : $"Installed v{Device.FirmwareVersion} · {(Device.HasBesOtaService ? "BES OTA SPP Detected" : "SPP Ready")}";

    // Earbud Controls Visual L/R Switcher (1:1 Android 3.10.7 Controls screen)
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLeftControlSelected))]
    [NotifyPropertyChangedFor(nameof(IsRightControlSelected))]
    [NotifyPropertyChangedFor(nameof(ActiveEarDoubleTap))]
    [NotifyPropertyChangedFor(nameof(ActiveEarTripleTap))]
    [NotifyPropertyChangedFor(nameof(ActiveEarLongPress))]
    [NotifyPropertyChangedFor(nameof(ActiveEarDoubleTapAndHold))]
    [NotifyPropertyChangedFor(nameof(IsActiveLongPressNoiseControl))]
    [NotifyPropertyChangedFor(nameof(ActiveNoiseAncChecked))]
    [NotifyPropertyChangedFor(nameof(ActiveNoiseTransparencyChecked))]
    [NotifyPropertyChangedFor(nameof(ActiveNoiseOffChecked))]
    private bool _isRightEarControlSelected;

    public bool IsLeftControlSelected => !IsRightEarControlSelected;
    public bool IsRightControlSelected => IsRightEarControlSelected;

    public GestureAction ActiveEarDoubleTap
    {
        get => IsRightEarControlSelected ? RightDoubleTap : LeftDoubleTap;
        set
        {
            if (IsRightEarControlSelected) RightDoubleTap = value;
            else LeftDoubleTap = value;
            OnPropertyChanged();
            ScheduleGestureAutoSync();
        }
    }

    public GestureAction ActiveEarTripleTap
    {
        get => IsRightEarControlSelected ? RightTripleTap : LeftTripleTap;
        set
        {
            if (IsRightEarControlSelected) RightTripleTap = value;
            else LeftTripleTap = value;
            OnPropertyChanged();
            ScheduleGestureAutoSync();
        }
    }

    public GestureAction ActiveEarLongPress
    {
        get => IsRightEarControlSelected ? RightLongPress : LeftLongPress;
        set
        {
            if (IsRightEarControlSelected) RightLongPress = value;
            else LeftLongPress = value;
            NotifyActiveLongPressChanged();
            ScheduleGestureAutoSync();
        }
    }

    public GestureAction ActiveEarDoubleTapAndHold
    {
        get => IsRightEarControlSelected ? RightDoubleTapAndHold : LeftDoubleTapAndHold;
        set
        {
            if (IsRightEarControlSelected) RightDoubleTapAndHold = value;
            else LeftDoubleTapAndHold = value;
            OnPropertyChanged();
            ScheduleGestureAutoSync();
        }
    }

    public bool IsActiveLongPressNoiseControl => ActiveEarLongPress is
        GestureAction.NoiseControl or GestureAction.AncTransparency or GestureAction.AncOff or GestureAction.TransparencyOff;

    public bool ActiveNoiseAncChecked
    {
        get => ActiveEarLongPress is GestureAction.NoiseControl or GestureAction.AncTransparency or GestureAction.AncOff;
        set => UpdateActiveNoiseControlSubset(anc: value, trans: ActiveNoiseTransparencyChecked, off: ActiveNoiseOffChecked);
    }

    public bool ActiveNoiseTransparencyChecked
    {
        get => ActiveEarLongPress is GestureAction.NoiseControl or GestureAction.AncTransparency or GestureAction.TransparencyOff;
        set => UpdateActiveNoiseControlSubset(anc: ActiveNoiseAncChecked, trans: value, off: ActiveNoiseOffChecked);
    }

    public bool ActiveNoiseOffChecked
    {
        get => ActiveEarLongPress is GestureAction.NoiseControl or GestureAction.AncOff or GestureAction.TransparencyOff;
        set => UpdateActiveNoiseControlSubset(anc: ActiveNoiseAncChecked, trans: ActiveNoiseTransparencyChecked, off: value);
    }

    private void UpdateActiveNoiseControlSubset(bool anc, bool trans, bool off)
    {
        // Android 3.10.7 requires at least 2 noise control modes selected when cycling via Tap & Hold
        int count = (anc ? 1 : 0) + (trans ? 1 : 0) + (off ? 1 : 0);
        if (count < 2)
        {
            ShowToast("Select at least 2 noise control modes");
            NotifyActiveLongPressChanged();
            return;
        }

        GestureAction mapped = (anc, trans, off) switch
        {
            (true, true, true) => GestureAction.NoiseControl,
            (true, true, false) => GestureAction.AncTransparency,
            (true, false, true) => GestureAction.AncOff,
            (false, true, true) => GestureAction.TransparencyOff,
            _ => GestureAction.NoiseControl
        };

        static bool IsNoiseAction(GestureAction a) =>
            a is GestureAction.NoiseControl or GestureAction.AncTransparency or GestureAction.AncOff or GestureAction.TransparencyOff;

        // Match Android 3.10.7 live behavior (06c_controls_anc_cycle.txt):
        // when both L and R Tap & Hold are assigned to Noise Control, updating the cycle subset updates both sides together.
        bool bothNoise = IsNoiseAction(LeftLongPress) && IsNoiseAction(RightLongPress);
        if (bothNoise)
        {
            LeftLongPress = mapped;
            RightLongPress = mapped;
        }
        else if (IsRightEarControlSelected)
        {
            RightLongPress = mapped;
        }
        else
        {
            LeftLongPress = mapped;
        }

        NotifyActiveLongPressChanged();
        ScheduleGestureAutoSync();
    }

    private void NotifyActiveLongPressChanged()
    {
        OnPropertyChanged(nameof(ActiveEarLongPress));
        OnPropertyChanged(nameof(IsActiveLongPressNoiseControl));
        OnPropertyChanged(nameof(ActiveNoiseAncChecked));
        OnPropertyChanged(nameof(ActiveNoiseTransparencyChecked));
        OnPropertyChanged(nameof(ActiveNoiseOffChecked));
    }

    // Gesture bindings — Earbuds (Device 2 = Left, Device 3 = Right)
    [ObservableProperty] private GestureAction _leftDoubleTap = GestureAction.NextTrack;
    [ObservableProperty] private GestureAction _leftTripleTap = GestureAction.PreviousTrack;
    [ObservableProperty] private GestureAction _leftLongPress = GestureAction.AncTransparency;
    [ObservableProperty] private GestureAction _leftDoubleTapAndHold = GestureAction.NoAction;

    [ObservableProperty] private GestureAction _rightDoubleTap = GestureAction.NextTrack;
    [ObservableProperty] private GestureAction _rightTripleTap = GestureAction.PreviousTrack;
    [ObservableProperty] private GestureAction _rightLongPress = GestureAction.AncTransparency;
    [ObservableProperty] private GestureAction _rightDoubleTapAndHold = GestureAction.NoAction;

    // Gesture bindings — Over-ear Headphones (Device 6: Button=10, Roller=1)
    [ObservableProperty] private GestureAction _headphoneButtonSinglePress = GestureAction.VoiceAssistant;
    [ObservableProperty] private GestureAction _headphoneButtonHoldPress = GestureAction.NoAction;
    [ObservableProperty] private GestureAction _headphoneRollerHoldPress = GestureAction.AncTransparency;

    partial void OnHeadphoneButtonSinglePressChanged(GestureAction value) => ScheduleGestureAutoSync();
    partial void OnHeadphoneButtonHoldPressChanged(GestureAction value) => ScheduleGestureAutoSync();
    partial void OnHeadphoneRollerHoldPressChanged(GestureAction value) => ScheduleGestureAutoSync();

    public IReadOnlyList<GestureActionOption> EarbudTapOptions => GestureConfig.EarbudTapOptions;
    public IReadOnlyList<GestureActionOption> EarbudHoldOptions => GestureConfig.EarbudHoldOptions;
    public IReadOnlyList<GestureActionOption> HeadphoneButtonOptions => GestureConfig.HeadphoneButtonOptions;
    public IReadOnlyList<GestureActionOption> HeadphoneRollerHoldOptions => GestureConfig.HeadphoneRollerHoldOptions;

    public MainViewModel()
    {
        _minimizeToTray = AppSettings.Load().MinimizeToTray;

        _protocol.Log += msg =>
        {
            Application.Current?.Dispatcher?.Invoke(() =>
            {
                LogEntries.Insert(0, $"[{DateTime.Now:HH:mm:ss.fff}] {msg}");
                if (LogEntries.Count > 300) LogEntries.RemoveAt(LogEntries.Count - 1);
            });
        };

        string[] freqs = ["55", "110", "220", "440", "1.3k", "3.3k", "6.6k", "13.2k"];
        for (int i = 0; i < 8; i++)
        {
            CustomEqBands.Add(new EqBandViewModel(freqs[i], ScheduleAdvancedEqLiveApply));
        }

        _protocol.SettingsChanged += OnSettingsChanged;
        _protocol.Device.PropertyChanged += OnDevicePropertyChanged;
        _protocol.Device.Battery.PropertyChanged += OnBatteryPropertyChanged;
        _protocol.Device.DualDevices.CollectionChanged += (_, _) =>
        {
            Application.Current?.Dispatcher?.Invoke(() =>
                OnPropertyChanged(nameof(DualDevicesHeader)));
        };

        // Read-only discovery of paired devices on startup (does not initiate Bluetooth connection)
        _ = ScanDevicesAsync();
    }

    public string DualDevicesHeader => Device.DualDevicesHeader;

    private void ScheduleSimpleEqLiveApply()
    {
        if (_syncingFromDevice || !Device.IsConnected) return;
        _simpleEqDebounceCts?.Cancel();
        _simpleEqDebounceCts?.Dispose();
        var cts = new CancellationTokenSource();
        _simpleEqDebounceCts = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(280, cts.Token);
                Application.Current?.Dispatcher?.InvokeAsync(async () =>
                {
                    if (!cts.IsCancellationRequested && Device.IsConnected)
                        await ApplySimpleEqInternalAsync(showToast: false);
                });
            }
            catch (TaskCanceledException) { }
        });
    }

    private void ScheduleAdvancedEqLiveApply()
    {
        if (_syncingFromDevice || !Device.IsConnected || !Device.IsAdvancedEqMode) return;
        _advancedEqDebounceCts?.Cancel();
        _advancedEqDebounceCts?.Dispose();
        var cts = new CancellationTokenSource();
        _advancedEqDebounceCts = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(320, cts.Token);
                Application.Current?.Dispatcher?.InvokeAsync(async () =>
                {
                    if (!cts.IsCancellationRequested && Device.IsConnected && Device.IsAdvancedEqMode)
                        await ApplyCustomEqInternalAsync(showToast: false);
                });
            }
            catch (TaskCanceledException) { }
        });
    }

    private void ScheduleGestureAutoSync()
    {
        if (_syncingFromDevice || !Device.IsConnected) return;
        _gestureDebounceCts?.Cancel();
        _gestureDebounceCts?.Dispose();
        _ultraBassDebounceCts?.Cancel();
        _ultraBassDebounceCts?.Dispose();
        var cts = new CancellationTokenSource();
        _gestureDebounceCts = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(150, cts.Token);
                Application.Current?.Dispatcher?.InvokeAsync(async () =>
                {
                    if (!cts.IsCancellationRequested && Device.IsConnected)
                        await SyncGesturesAsync();
                });
            }
            catch (TaskCanceledException) { }
        });
    }

    private static string FormatDb(float value)
    {
        int v = (int)Math.Round(value);
        return v > 0 ? $"+{v} dB" : $"{v} dB";
    }

    private void OnDevicePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        Application.Current?.Dispatcher?.Invoke(() =>
        {
            SyncFromDevice(e.PropertyName);
        });
    }

    private void OnBatteryPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        Application.Current?.Dispatcher?.Invoke(() => SyncFromDevice(nameof(DeviceInfo.Battery)));
    }

    private void SyncFromDevice(string? changedProperty = null)
    {
        if (_syncingFromDevice) return;
        _syncingFromDevice = true;
        try
        {
            var dev = _protocol.Device;
            IsHeadphone = dev.IsOverEar || dev.IsSingleBattery;

            OnPropertyChanged(nameof(Caps));
            OnPropertyChanged(nameof(IsCmfDevice));
            OnPropertyChanged(nameof(IsOverEar));
            OnPropertyChanged(nameof(IsSingleBattery));
            OnPropertyChanged(nameof(BrandAccentBrush));
            OnPropertyChanged(nameof(BrandSoftBrush));
            OnPropertyChanged(nameof(HasProductImage));
            OnPropertyChanged(nameof(AncSummaryText));
            OnPropertyChanged(nameof(SpatialSummaryText));
            OnPropertyChanged(nameof(BassEnhancerStateText));
            OnPropertyChanged(nameof(EqSummaryText));
            OnPropertyChanged(nameof(ControlsSummaryText));
            OnPropertyChanged(nameof(FramingDescription));
            OnPropertyChanged(nameof(SimpleEqTrebleFreqLabel));
            OnPropertyChanged(nameof(SimpleEqMidQLabel));
            OnPropertyChanged(nameof(SimpleEqPreampText));
            OnPropertyChanged(nameof(DisplayModelId));
            OnPropertyChanged(nameof(DisplaySerialNumber));
            OnPropertyChanged(nameof(DisplayColorId));
            OnPropertyChanged(nameof(DisplayFirmwareVersion));
            OnPropertyChanged(nameof(DisplayHardwareVersion));
            OnPropertyChanged(nameof(DisplayManufactureDate));
            OnPropertyChanged(nameof(DisplayFeaturesMask));
            OnPropertyChanged(nameof(FirmwareStatusBanner));
            OnPropertyChanged(nameof(HighQualityAudioSummary));
            OnPropertyChanged(nameof(DualConnectionSummary));
            OnPropertyChanged(nameof(DualDevicesHeader));
            OnPropertyChanged(nameof(LowLagSummary));

            if (changedProperty is nameof(DeviceInfo.FitTestLeftResult) or nameof(DeviceInfo.FitTestRightResult))
            {
                if (IsRunningFitTest && dev.HasFitTestResult)
                {
                    IsRunningFitTest = false;
                    ShowToast($"Fit test complete · L: {dev.FitTestLeftLabel}, R: {dev.FitTestRightLabel}");
                }
            }

            if (changedProperty == nameof(DeviceInfo.ColorId))
            {
                RefreshDiscoveredActiveStates();
            }

            if (dev.SimpleEq != null && (changedProperty == null || changedProperty == nameof(DeviceInfo.SimpleEq)))
            {
                _simpleEqModel = dev.SimpleEq;
                SimpleEqBass = (int)Math.Round(dev.SimpleEq.Bands[2].Gain);
                SimpleEqMid = (int)Math.Round(dev.SimpleEq.Bands[0].Gain);
                SimpleEqTreble = (int)Math.Round(dev.SimpleEq.Bands[1].Gain);
            }

            if (dev.AdvancedEq != null && (changedProperty == null || changedProperty == nameof(DeviceInfo.AdvancedEq)))
            {
                _customEqModel = dev.AdvancedEq;
                for (int i = 0; i < 8 && i < CustomEqBands.Count; i++)
                {
                    CustomEqBands[i].Gain = dev.AdvancedEq.Bands[i].Gain;
                }
            }

            if (dev.Gestures != null && dev.Gestures.Count > 0 && (changedProperty == null || changedProperty == nameof(DeviceInfo.Gestures)))
            {
                PopulateGesturesFromList(dev.Gestures);
                OnPropertyChanged(nameof(ActiveEarDoubleTap));
                OnPropertyChanged(nameof(ActiveEarTripleTap));
                OnPropertyChanged(nameof(ActiveEarDoubleTapAndHold));
                NotifyActiveLongPressChanged();
            }

            if (!dev.IsConnected)
            {
                StatusText = "Disconnected";
                if (SelectedDeviceView != DeviceView.Connect)
                    SelectedDeviceView = DeviceView.Connect;
            }
        }
        finally
        {
            _syncingFromDevice = false;
        }
    }

    private void PopulateGesturesFromList(List<GestureConfig> list)
    {
        foreach (var g in list)
        {
            if (g.Device == (byte)GestureDevice.Left && g.Button == (byte)GestureButton.Default)
            {
                switch (g.Gesture)
                {
                    case GestureType.DoubleTap: LeftDoubleTap = g.Action; break;
                    case GestureType.TripleTap: LeftTripleTap = g.Action; break;
                    case GestureType.LongPress: LeftLongPress = g.Action; break;
                    case GestureType.DoubleTapAndHold: LeftDoubleTapAndHold = g.Action; break;
                }
            }
            else if (g.Device == (byte)GestureDevice.Right && g.Button == (byte)GestureButton.Default)
            {
                switch (g.Gesture)
                {
                    case GestureType.DoubleTap: RightDoubleTap = g.Action; break;
                    case GestureType.TripleTap: RightTripleTap = g.Action; break;
                    case GestureType.LongPress: RightLongPress = g.Action; break;
                    case GestureType.DoubleTapAndHold: RightDoubleTapAndHold = g.Action; break;
                }
            }
            else if (g.Device == (byte)GestureDevice.Headphone)
            {
                if (g.Button == (byte)GestureButton.HeadphoneActionButton && g.Gesture == GestureType.SingleTap)
                    HeadphoneButtonSinglePress = g.Action;
                else if (g.Button == (byte)GestureButton.HeadphoneActionButton && g.Gesture == GestureType.LongPress)
                    HeadphoneButtonHoldPress = g.Action;
                else if (g.Button == (byte)GestureButton.Default && g.Gesture == GestureType.LongPress)
                    HeadphoneRollerHoldPress = g.Action;
            }
        }
    }

    private void ShowToast(string message)
    {
        ToastMessage = message;
        _ = Task.Run(async () =>
        {
            await Task.Delay(2600);
            Application.Current?.Dispatcher?.Invoke(() =>
            {
                if (ToastMessage == message) ToastMessage = "";
            });
        });
    }

    [RelayCommand]
    private async Task ScanDevicesAsync()
    {
        if (IsScanning) return;
        IsScanning = true;
        StatusText = "Scanning paired Bluetooth devices...";
        DiscoveredDevices.Clear();

        try
        {
            var devices = await _protocol.DiscoverDevicesWithStatusAsync();
            foreach (var (name, address, btAddr, isConnected) in devices)
            {
                var caps = DeviceCapabilities.Resolve(null, name);
                string brand = caps.Brand == DeviceBrand.Cmf ? "CMF" : "NOTHING";
                string? cachedColor = AppSettings.GetCachedDeviceColor(address);
                string img = caps.GetRenderImageUrl(cachedColor);
                bool isActive = Device.IsConnected && string.Equals(Device.Address, address, StringComparison.OrdinalIgnoreCase);
                DiscoveredDevices.Add(new DeviceListItem(
                    name, address, btAddr, isConnected, brand, img, caps.FormFactor == DeviceFormFactor.Headphones, isActive));
            }

            StatusText = devices.Count > 0
                ? $"Found {devices.Count} paired Nothing / CMF device{(devices.Count == 1 ? "" : "s")}"
                : "No paired Nothing or CMF devices found. Turn on Windows Bluetooth and pair in Settings first.";
        }
        catch (Exception ex)
        {
            StatusText = $"Scan error: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
        }
    }

    [RelayCommand]
    private async Task ConnectToDeviceAsync(DeviceListItem? device)
    {
        if (device == null || IsConnecting) return;

        IsConnecting = true;
        StatusText = $"Connecting to {device.Name}...";

        try
        {
            _lastConnectedBtAddress = device.BluetoothAddress;
            _protocol.Device.Name = device.Name;
            _protocol.Device.Address = device.Address;
            await _protocol.ConnectAsync(device.BluetoothAddress);
            StatusText = "Connected";
            SelectedDeviceView = DeviceView.Device;
            RefreshDiscoveredActiveStates();
            SyncFromDevice();
        }
        catch (Exception ex)
        {
            StatusText = $"Connection failed: {ex.Message}";
        }
        finally
        {
            IsConnecting = false;
        }
    }

    private void RefreshDiscoveredActiveStates()
    {
        for (int i = 0; i < DiscoveredDevices.Count; i++)
        {
            var d = DiscoveredDevices[i];
            bool isActive = Device.IsConnected && string.Equals(Device.Address, d.Address, StringComparison.OrdinalIgnoreCase);
            var caps = DeviceCapabilities.Resolve(isActive ? Device.ModelId : null, d.Name);
            string? color = isActive && !string.IsNullOrWhiteSpace(Device.ColorId)
                ? Device.ColorId
                : AppSettings.GetCachedDeviceColor(d.Address);
            string img = caps.GetRenderImageUrl(color);
            if (d.IsActiveConnection != isActive || d.PreviewImageUrl != img)
            {
                DiscoveredDevices[i] = d with { IsActiveConnection = isActive, PreviewImageUrl = img };
            }
        }
    }

    [RelayCommand]
    private async Task SwitchToDeviceAsync(DeviceListItem? device)
    {
        if (device == null || IsConnecting) return;
        if (Device.IsConnected && string.Equals(Device.Address, device.Address, StringComparison.OrdinalIgnoreCase))
            return;

        if (Device.IsConnected)
            _protocol.Disconnect();

        await ConnectToDeviceAsync(device);
    }

    [RelayCommand]
    private void SelectControlEar(string ear)
    {
        IsRightEarControlSelected = string.Equals(ear, "Right", StringComparison.OrdinalIgnoreCase);
    }

    [RelayCommand]
    private async Task SetHighQualityAudioAsync(string enabledStr)
    {
        if (!Device.IsConnected) return;
        if (!bool.TryParse(enabledStr, out bool enabled)) return;
        if (enabled == Device.HighQualityAudioEnabled) return;

        string targetLabel = enabled ? Caps.HighQualityCodecLabel : "AAC";
        var confirm = MessageBox.Show(
            $"Switching to {targetLabel} requires an earbud reboot (~5 seconds).\n\n" +
            (enabled
                ? "This codec may reduce battery life and can occasionally cause interference."
                : "Your earbuds will briefly disconnect and reconnect using AAC."),
            "Earbuds reboot required",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Information);

        if (confirm != MessageBoxResult.OK)
        {
            OnPropertyChanged(nameof(HighQualityAudioSummary));
            return;
        }

        ulong reconnectAddr = _lastConnectedBtAddress;
        string reconnectName = Device.Name;
        string reconnectMac = Device.Address;

        if (await _protocol.SetSystemAudioAsync(enabled))
        {
            OnPropertyChanged(nameof(HighQualityAudioSummary));
            ShowToast($"Switched to {targetLabel} · Earbuds rebooting (~5s)...");

            if (reconnectAddr != 0)
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay(6500);
                    Application.Current?.Dispatcher?.InvokeAsync(async () =>
                    {
                        if (!Device.IsConnected && !IsConnecting && _lastConnectedBtAddress == reconnectAddr)
                        {
                            StatusText = $"Reconnecting {reconnectName}...";
                            try
                            {
                                IsConnecting = true;
                                _protocol.Device.Name = reconnectName;
                                _protocol.Device.Address = reconnectMac;
                                await _protocol.ConnectAsync(reconnectAddr);
                                StatusText = "Connected";
                                SelectedDeviceView = DeviceView.Settings;
                                RefreshDiscoveredActiveStates();
                                SyncFromDevice();
                                ShowToast($"Reconnected · {HighQualityAudioSummary} active");
                            }
                            catch
                            {
                                StatusText = "Earbuds rebooted — click Connect once Bluetooth reconnects";
                            }
                            finally
                            {
                                IsConnecting = false;
                            }
                        }
                    });
                });
            }
        }
    }

    [RelayCommand]
    private async Task TogglePersonalSoundAsync()
    {
        if (!Device.IsConnected) return;

        bool target = Device.PersonalSoundEnabled;
        if (await _protocol.SetPersonalSoundAsync(target))
        {
            ShowToast(target ? "Personal Sound Profile enabled" : "Personal Sound Profile disabled");
        }
        else
        {
            Device.PersonalSoundEnabled = !target;
            ShowToast("Could not update Personal Sound Profile");
        }
    }

    [RelayCommand]
    private async Task ToggleEarTipFitTestAsync()
    {
        if (!Device.IsConnected) return;
        bool start = !IsRunningFitTest;

        if (start)
        {
            // Match Android 3.10.7: query 0xC00A wear status before starting fit test
            await _protocol.GetEarphoneStatusAsync();
            if (Device.HasWearStatus && !Device.IsSingleBattery && (!Device.InEarLeft || !Device.InEarRight))
            {
                ShowToast("Please put in both earbuds and try again");
                return;
            }
        }

        IsRunningFitTest = start;
        bool ok = await _protocol.SetEarTipFitTestAsync(start);
        if (start)
        {
            ShowToast(ok ? "Testing ear tip fit — keep both earbuds in..." : "Fit test command sent");
        }
        else
        {
            ShowToast("Ear tip fit test stopped");
        }
    }

    [RelayCommand]
    private void DisconnectDevice()
    {
        if (IsRunningFitTest && Device.IsConnected)
            _ = _protocol.SetEarTipFitTestAsync(false);

        _protocol.Disconnect();
        IsRunningFitTest = false;
        StatusText = "Disconnected";
        SelectedDeviceView = DeviceView.Connect;
        RefreshDiscoveredActiveStates();
    }

    [RelayCommand]
    private void Navigate(string viewName)
    {
        if (Enum.TryParse<DeviceView>(viewName, out var view))
        {
            if (IsRunningFitTest && SelectedDeviceView == DeviceView.Settings && view != DeviceView.Settings && Device.IsConnected)
            {
                IsRunningFitTest = false;
                _ = _protocol.SetEarTipFitTestAsync(false);
            }
            SelectedDeviceView = view;
        }
    }

    [RelayCommand]
    private async Task SetAncModeAsync(string modeStr)
    {
        if (!Device.IsConnected) return;
        if (Enum.TryParse<AncMode>(modeStr, out var mode))
        {
            if (mode == AncMode.NoiseCancellation)
            {
                int targetLevel = Device.AncLevel is >= 1 and <= 4 ? Device.AncLevel : 1;
                await _protocol.SetAncLevelAsync(targetLevel);
            }
            else
            {
                await _protocol.SetAncModeAsync(mode);
            }
            OnPropertyChanged(nameof(AncSummaryText));
        }
    }

    [RelayCommand]
    private async Task ApplyAncLevelAsync(string levelStr)
    {
        if (!Device.IsConnected) return;
        if (int.TryParse(levelStr, out int level))
        {
            await _protocol.SetAncLevelAsync(level);
            OnPropertyChanged(nameof(AncSummaryText));
        }
    }

    [RelayCommand]
    private async Task SetSpatialAudioModeAsync(string modeStr)
    {
        if (!Device.IsConnected) return;
        if (Enum.TryParse<SpatialAudioMode>(modeStr, out var mode))
        {
            await _protocol.SetSpatialAudioAsync(mode);
            OnPropertyChanged(nameof(SpatialSummaryText));
        }
    }

    [RelayCommand]
    private async Task ToggleUltraBassAsync()
    {
        if (!Device.IsConnected) return;
        int lvl = Math.Clamp(Device.UltraBassLevel, 1, 5);
        await _protocol.SetBassEnhancerAsync(Device.UltraBassEnabled, lvl);
        OnPropertyChanged(nameof(BassEnhancerStateText));
    }

    [RelayCommand]
    private async Task SetUltraBassLevelAsync(string levelStr)
    {
        if (!Device.IsConnected) return;
        if (int.TryParse(levelStr, out int level))
        {
            level = Math.Clamp(level, 1, 5);
            Device.UltraBassEnabled = true;
            Device.UltraBassLevel = level;
            await _protocol.SetBassEnhancerAsync(true, level);
            OnPropertyChanged(nameof(BassEnhancerStateText));
        }
    }

    /// <summary>
    /// Interactive click/drag setter for the 5-level stepped Ultra Bass capsule slider.
    /// Updates visual level immediately (0ms latency) and coalesces Bluetooth 0xF051 sends
    /// so rapid drags from Level 1 to Level 5 never get dropped by command busy guards.
    /// </summary>
    public void SetUltraBassLevelInteractive(int level, bool immediate = false)
    {
        if (!Device.IsConnected) return;

        level = Math.Clamp(level, 1, 5);
        Device.UltraBassEnabled = true;
        Device.UltraBassLevel = level;
        OnPropertyChanged(nameof(BassEnhancerStateText));

        _ultraBassDebounceCts?.Cancel();
        _ultraBassDebounceCts?.Dispose();
        var cts = new CancellationTokenSource();
        _ultraBassDebounceCts = cts;

        if (immediate)
        {
            _ = SendUltraBassLevelGuardedAsync(level, cts.Token);
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(85, cts.Token);
                if (!cts.IsCancellationRequested && Device.IsConnected)
                {
                    await SendUltraBassLevelGuardedAsync(level, cts.Token);
                }
            }
            catch (TaskCanceledException) { }
        });
    }

    private async Task SendUltraBassLevelGuardedAsync(int level, CancellationToken ct)
    {
        if (ct.IsCancellationRequested || !Device.IsConnected) return;
        try
        {
            await _protocol.SetBassEnhancerAsync(true, level);
        }
        catch { }
    }

    [RelayCommand]
    private async Task SetEqPresetAsync(string presetStr)
    {
        if (!Device.IsConnected) return;
        if (Enum.TryParse<EqPreset>(presetStr, out var preset))
        {
            await _protocol.SetEqModeAsync(preset);
            OnPropertyChanged(nameof(EqSummaryText));
        }
    }

    [RelayCommand]
    private async Task SetCmfEqPresetAsync(string presetStr)
    {
        if (!Device.IsConnected) return;
        if (Enum.TryParse<CmfEqPreset>(presetStr, out var preset))
        {
            await _protocol.SetCmfEqModeAsync(preset);
            OnPropertyChanged(nameof(EqSummaryText));
        }
    }

    [RelayCommand]
    private async Task ToggleAdvancedEqAsync(string isAdvancedStr)
    {
        if (!Device.IsConnected) return;
        if (bool.TryParse(isAdvancedStr, out bool isAdvanced))
        {
            Device.IsAdvancedEqMode = isAdvanced;
            await _protocol.SetAdvancedEqModeAsync(isAdvanced);
            OnPropertyChanged(nameof(EqSummaryText));
        }
    }

    [RelayCommand]
    private async Task ApplySimpleEqAsync()
    {
        _simpleEqDebounceCts?.Cancel();
        await ApplySimpleEqInternalAsync(showToast: true);
    }

    private async Task ApplySimpleEqInternalAsync(bool showToast)
    {
        if (!Device.IsConnected) return;
        _simpleEqModel.Bands[2].Gain = SimpleEqBass;
        _simpleEqModel.Bands[0].Gain = SimpleEqMid;
        _simpleEqModel.Bands[1].Gain = SimpleEqTreble;
        _simpleEqModel.RecalculateTotalGain();

        if (await _protocol.SetSimpleEqAsync(_simpleEqModel) && showToast)
            ShowToast($"Custom 3-band EQ applied ({SimpleEqPreampText})");
    }

    [RelayCommand]
    private async Task ResetSimpleEqAsync()
    {
        _simpleEqDebounceCts?.Cancel();
        _syncingFromDevice = true;
        SimpleEqBass = 0;
        SimpleEqMid = 0;
        SimpleEqTreble = 0;
        _syncingFromDevice = false;
        if (Device.IsConnected)
            await ApplySimpleEqInternalAsync(showToast: true);
    }

    [RelayCommand]
    private async Task ApplyCustomEqAsync()
    {
        _advancedEqDebounceCts?.Cancel();
        await ApplyCustomEqInternalAsync(showToast: true);
    }

    private async Task ApplyCustomEqInternalAsync(bool showToast)
    {
        if (!Device.IsConnected) return;
        for (int i = 0; i < 8 && i < CustomEqBands.Count; i++)
        {
            _customEqModel.Bands[i].Gain = CustomEqBands[i].Gain;
        }
        _customEqModel.RecalculateTotalGain();
        if (await _protocol.SetCustomEqAsync(_customEqModel) && showToast)
            ShowToast("Advanced 8-band EQ applied");
    }

    [RelayCommand]
    private async Task ResetAdvancedEqAsync()
    {
        _advancedEqDebounceCts?.Cancel();
        _syncingFromDevice = true;
        foreach (var b in CustomEqBands) b.Gain = 0;
        _syncingFromDevice = false;
        if (Device.IsConnected)
            await ApplyCustomEqInternalAsync(showToast: true);
    }

    [RelayCommand]
    private void ExportEqProfile()
    {
        try
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Export Nothing X EQ Profile",
                Filter = "Nothing X EQ Profile (*.json)|*.json",
                FileName = $"{Caps.ProductName.Replace(' ', '_')}_{(Device.IsAdvancedEqMode ? "8Band" : "3Band")}_EQ.json"
            };
            if (dlg.ShowDialog() != true) return;

            EqProfileExport export;
            if (Device.IsAdvancedEqMode)
            {
                for (int i = 0; i < 8 && i < CustomEqBands.Count; i++)
                    _customEqModel.Bands[i].Gain = CustomEqBands[i].Gain;
                export = EqProfileExport.FromCustomEq(_customEqModel, $"{Caps.ProductName} 8-Band", DisplayModelId);
            }
            else
            {
                _simpleEqModel.Bands[2].Gain = SimpleEqBass;
                _simpleEqModel.Bands[0].Gain = SimpleEqMid;
                _simpleEqModel.Bands[1].Gain = SimpleEqTreble;
                export = EqProfileExport.FromSimpleEq(_simpleEqModel, $"{Caps.ProductName} 3-Band", DisplayModelId);
            }

            System.IO.File.WriteAllText(dlg.FileName, export.ToJson());
            ShowToast("EQ profile exported");
        }
        catch (Exception ex)
        {
            ShowToast($"Export failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ImportEqProfileAsync()
    {
        try
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Import Nothing X EQ Profile",
                Filter = "Nothing X EQ Profile (*.json)|*.json|All files (*.*)|*.*"
            };
            if (dlg.ShowDialog() != true) return;

            string json = System.IO.File.ReadAllText(dlg.FileName);
            var profile = EqProfileExport.FromJson(json);
            if (profile == null || profile.Bands.Count == 0)
            {
                ShowToast("Invalid EQ profile file");
                return;
            }

            if (string.Equals(profile.Mode, "Advanced", StringComparison.OrdinalIgnoreCase) && profile.Bands.Count >= 8)
            {
                if (!Caps.SupportsAdvancedEq)
                {
                    ShowToast("This device only supports 3-band Simple EQ");
                    return;
                }
                _syncingFromDevice = true;
                for (int i = 0; i < 8; i++)
                {
                    float g = Math.Clamp(profile.Bands[i].Gain, -6f, 6f);
                    CustomEqBands[i].Gain = g;
                    _customEqModel.Bands[i].Gain = g;
                    if (profile.Bands[i].Frequency > 0) _customEqModel.Bands[i].Frequency = profile.Bands[i].Frequency;
                    if (profile.Bands[i].Quality > 0) _customEqModel.Bands[i].Quality = profile.Bands[i].Quality;
                }
                _syncingFromDevice = false;
                if (Device.IsConnected)
                    await ApplyCustomEqInternalAsync(showToast: true);
            }
            else if (profile.Bands.Count >= 3)
            {
                _syncingFromDevice = true;
                SimpleEqMid = (int)Math.Round(Math.Clamp(profile.Bands[0].Gain, -6f, 6f));
                SimpleEqTreble = (int)Math.Round(Math.Clamp(profile.Bands[1].Gain, -6f, 6f));
                SimpleEqBass = (int)Math.Round(Math.Clamp(profile.Bands[2].Gain, -6f, 6f));
                _syncingFromDevice = false;
                if (Device.IsConnected)
                    await ApplySimpleEqInternalAsync(showToast: true);
            }
        }
        catch (Exception ex)
        {
            ShowToast($"Import failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task SyncGesturesAsync()
    {
        if (!Device.IsConnected) return;

        List<GestureConfig> payload;
        if (Caps.UsesHeadphoneControls)
        {
            payload =
            [
                new GestureConfig { Device = (byte)GestureDevice.Headphone, Button = (byte)GestureButton.HeadphoneActionButton, Gesture = GestureType.SingleTap, Action = HeadphoneButtonSinglePress },
                new GestureConfig { Device = (byte)GestureDevice.Headphone, Button = (byte)GestureButton.HeadphoneActionButton, Gesture = GestureType.LongPress, Action = HeadphoneButtonHoldPress },
                new GestureConfig { Device = (byte)GestureDevice.Headphone, Button = (byte)GestureButton.Default, Gesture = GestureType.LongPress, Action = HeadphoneRollerHoldPress }
            ];
        }
        else
        {
            payload =
            [
                new GestureConfig { Device = (byte)GestureDevice.Left, Button = (byte)GestureButton.Default, Gesture = GestureType.DoubleTap, Action = LeftDoubleTap },
                new GestureConfig { Device = (byte)GestureDevice.Left, Button = (byte)GestureButton.Default, Gesture = GestureType.TripleTap, Action = LeftTripleTap },
                new GestureConfig { Device = (byte)GestureDevice.Left, Button = (byte)GestureButton.Default, Gesture = GestureType.LongPress, Action = LeftLongPress },
                new GestureConfig { Device = (byte)GestureDevice.Left, Button = (byte)GestureButton.Default, Gesture = GestureType.DoubleTapAndHold, Action = LeftDoubleTapAndHold },
                new GestureConfig { Device = (byte)GestureDevice.Right, Button = (byte)GestureButton.Default, Gesture = GestureType.DoubleTap, Action = RightDoubleTap },
                new GestureConfig { Device = (byte)GestureDevice.Right, Button = (byte)GestureButton.Default, Gesture = GestureType.TripleTap, Action = RightTripleTap },
                new GestureConfig { Device = (byte)GestureDevice.Right, Button = (byte)GestureButton.Default, Gesture = GestureType.LongPress, Action = RightLongPress },
                new GestureConfig { Device = (byte)GestureDevice.Right, Button = (byte)GestureButton.Default, Gesture = GestureType.DoubleTapAndHold, Action = RightDoubleTapAndHold }
            ];
        }

        if (await _protocol.SetGesturesAsync(payload))
            ShowToast("Controls saved to device");
    }

    [RelayCommand]
    private async Task ResetGesturesAsync()
    {
        if (!Device.IsConnected) return;
        if (await _protocol.ResetGesturesAsync())
            ShowToast("Controls reset to factory defaults");
    }

    [RelayCommand]
    private async Task ToggleLowLatencyAsync()
    {
        if (Device.IsConnected)
            await _protocol.SetLowLatencyAsync(Device.LowLatencyMode);
    }

    [RelayCommand]
    private async Task ToggleHighQualityAudioAsync()
    {
        if (Device.IsConnected)
            await _protocol.SetSystemAudioAsync(Device.HighQualityAudioEnabled);
    }

    [RelayCommand]
    private async Task ToggleInEarDetectionAsync()
    {
        if (Device.IsConnected)
            await _protocol.SetInEarDetectionAsync(Device.InEarDetectionEnabled);
    }

    [RelayCommand]
    private async Task ApplyAutoPowerOffAsync()
    {
        if (Device.IsConnected)
            await _protocol.SetAutoPowerOffAsync(Device.AutoPowerOffTime);
    }

    [RelayCommand]
    private async Task ToggleDualConnectionAsync()
    {
        if (!Device.IsConnected) return;
        await _protocol.SetDualConnectionAsync(Device.DualConnectionEnabled);
        OnPropertyChanged(nameof(DualConnectionSummary));
        OnPropertyChanged(nameof(DualDevicesHeader));
    }

    [RelayCommand]
    private async Task ToggleDualDeviceAsync(DualDevice device)
    {
        if (device == null || device.IsCurrentDevice || !Device.IsConnected) return;
        if (await _protocol.SetDualDeviceAsync(device.MacBytes, device.IsConnected))
        {
            await _protocol.GetDualDeviceListAsync();
            OnPropertyChanged(nameof(DualDevicesHeader));
        }
    }

    private async Task<bool> ConfirmFindVolumeWarningAsync(string targetName)
    {
        await _protocol.GetEarphoneStatusAsync();
        bool wornOrUnknown = !Device.HasWearStatus || !Device.InEarDetectionEnabled || Device.InEarLeft || Device.InEarRight;
        if (!wornOrUnknown) return true;

        var res = MessageBox.Show(
            $"Your {targetName} may be in use. Be sure to remove them from your ears before continuing.\n\n" +
            "A loud locating sound will be played which could be uncomfortable for anyone wearing them.",
            "Volume Warning",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning);
        return res == MessageBoxResult.OK;
    }

    [RelayCommand]
    private async Task FindEarbudsAsync()
    {
        if (!Device.IsConnected) return;
        bool start = !IsFinding;
        if (start && !await ConfirmFindVolumeWarningAsync("headphones")) return;

        IsFinding = start;
        await _protocol.FindEarbudsAsync(start);
    }

    [RelayCommand]
    private async Task FindLeftEarbudAsync()
    {
        if (!Device.IsConnected) return;
        bool start = !Device.IsFindingLeft;
        if (start && !await ConfirmFindVolumeWarningAsync("earbuds")) return;

        Device.IsFindingLeft = start;
        await _protocol.FindEarbudAsync((byte)GestureDevice.Left, start);
    }

    [RelayCommand]
    private async Task FindRightEarbudAsync()
    {
        if (!Device.IsConnected) return;
        bool start = !Device.IsFindingRight;
        if (start && !await ConfirmFindVolumeWarningAsync("earbuds")) return;

        Device.IsFindingRight = start;
        await _protocol.FindEarbudAsync((byte)GestureDevice.Right, start);
    }

    [RelayCommand]
    private void CopyDeviceInfo()
    {
        try
        {
            string info = string.Join(Environment.NewLine,
                $"Model: {Caps.ProductName} ({DisplayModelId})",
                $"Bluetooth Name: {Device.Name}",
                $"Bluetooth Address: {Device.Address}",
                $"Firmware: {DisplayFirmwareVersion}",
                $"Hardware: {DisplayHardwareVersion}",
                $"Serial Number: {DisplaySerialNumber}",
                $"Color ID: {DisplayColorId}",
                $"Supported Features (0xC00D): {DisplayFeaturesMask}",
                $"Upgrade Capability (0xC008): {Device.UpgradeCapabilityHex}",
                $"RFCOMM Services: {Device.DetectedRfcommServicesSummary}",
                $"SPP Framing: {FramingDescription}");
            Clipboard.SetText(info);
            ShowToast("Device information copied");
        }
        catch { }
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (Device.IsConnected)
        {
            await _protocol.RefreshStateAsync();
            ShowToast("Synced with device");
        }
    }

    [RelayCommand]
    private void ClearLog() => LogEntries.Clear();

    [RelayCommand]
    private void CopyLog()
    {
        try
        {
            if (LogEntries.Count > 0)
            {
                Clipboard.SetText(string.Join(Environment.NewLine, LogEntries.Reverse()));
                ShowToast("Protocol log copied");
            }
        }
        catch { }
    }

    private void OnSettingsChanged()
    {
        Application.Current?.Dispatcher?.InvokeAsync(async () => await RefreshAsync());
    }

    public void Dispose()
    {
        _simpleEqDebounceCts?.Cancel();
        _simpleEqDebounceCts?.Dispose();
        _advancedEqDebounceCts?.Cancel();
        _advancedEqDebounceCts?.Dispose();
        _gestureDebounceCts?.Cancel();
        _gestureDebounceCts?.Dispose();
        _ultraBassDebounceCts?.Cancel();
        _ultraBassDebounceCts?.Dispose();
        _protocol.SettingsChanged -= OnSettingsChanged;
        _protocol.Device.PropertyChanged -= OnDevicePropertyChanged;
        _protocol.Device.Battery.PropertyChanged -= OnBatteryPropertyChanged;
        _protocol.Dispose();
        GC.SuppressFinalize(this);
    }
}
