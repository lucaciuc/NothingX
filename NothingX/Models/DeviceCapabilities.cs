using NothingX.Protocol;

namespace NothingX.Models;

/// <summary>
/// Hardware capability matrix &amp; official studio render catalog extracted from Nothing X 3.10.7
/// (assets/config/ear_white_list.json and assets/config/devices_info_list.json).
/// </summary>
public sealed class DeviceCapabilities
{
    public string ModelId { get; init; } = "";
    public string ProductName { get; init; } = "Nothing Audio";
    public DeviceBrand Brand { get; init; } = DeviceBrand.Nothing;
    public DeviceFormFactor FormFactor { get; init; } = DeviceFormFactor.Earbuds;
    public DeviceFamily Family { get; init; } = DeviceFamily.NothingEar;

    /// <summary>True for single-battery devices (over-ear headphones, neckbands, speakers)</summary>
    public bool IsSingleBattery { get; init; }

    /// <summary>Control frame deviceType nibble: 1 for TWS / UnknownProtocol (0x0160), 6 for Elekid/Crobat (0x0660)</summary>
    public int ControlFrameDeviceType { get; init; } = NothingPacket.DEVICE_TYPE_TWS;

    /// <summary>
    /// Optional 1-byte endpoint appended to empty query payloads (HeadsetSppConnector.payloadWithEndpoint).
    /// 0x06 for B186/B198 Headphone (a), 0x07 for E494/E495 speakers, null for TWS and B170.
    /// </summary>
    public byte? PayloadEndpointType { get; init; }

    // Audio & ANC capabilities
    public int AncLevelMask { get; init; } = 63;
    public bool SupportsAnc => AncLevelMask > 0;
    public bool HasDiracEq { get; init; }
    public bool SupportsAdvancedEq { get; init; }
    public bool SupportsUltraBass { get; init; } = true;

    /// <summary>
    /// Wire scale factor for 0xC04E / 0xF051 bass level.
    /// Verified in Nothing X 3.10.7 libapp.so @ 0x02cf84b4 (LSL #1 -> *2) and live on B184.
    /// </summary>
    public int BassLevelScaleFactor { get; init; } = 2;

    /// <summary>
    /// Spatial audio bitmask from ear_white_list.json:
    /// bit 0 (1) = Head-tracking, bit 1 (2) = Fixed, bit 2 (4) = Off, bit 3 (8) = Concert, bit 4 (16) = Cinema.
    /// 6 = Fixed+Off (B184/B172/B173), 7 = HeadTrack+Fixed+Off (B170/B192), 28 = Concert+Cinema+Off (B186/B198/B175).
    /// </summary>
    public int SpatialAudioMask { get; init; }
    public bool SupportsSpatialAudio => SpatialAudioMask > 0;
    public bool SupportsSpatialHeadTracking => (SpatialAudioMask & 1) != 0;
    public bool SupportsSpatialFixed => (SpatialAudioMask & 2) != 0;
    public bool SupportsSpatialConcert => (SpatialAudioMask & 8) != 0;
    public bool SupportsSpatialCinema => (SpatialAudioMask & 16) != 0;

    // Simple 3-band EQ filter defaults from ear_white_list.json customEQ
    public float SimpleEqFreqLow { get; init; } = 140.0f;
    public float SimpleEqQLow { get; init; } = 0.8f;
    public float SimpleEqFreqMid { get; init; } = 980.0f;
    public float SimpleEqQMid { get; init; } = 0.7f;
    public float SimpleEqFreqHigh { get; init; } = 3400.0f;
    public float SimpleEqQHigh { get; init; } = 1.0f;

    // Feature toggles
    public int HighQualityAudioMask { get; init; }
    public bool SupportsHighQualityAudio => HighQualityAudioMask > 0;
    public string HighQualityCodecLabel => HighQualityAudioMask switch
    {
        2 => "LHDC",
        4 => "LDAC",
        7 => "LDAC / LHDC",
        _ => "LDAC"
    };

    public bool SupportsInEarDetection { get; init; } = true;
    public bool SupportsDualConnection { get; init; } = true;
    public bool SupportsFindDevice { get; init; } = true;
    public bool SupportsEarTipFitTest { get; init; }
    public bool SupportsAutoPowerOff { get; init; }
    public bool SupportsAudiodo { get; init; }
    public bool UsesHeadphoneControls => FormFactor == DeviceFormFactor.Headphones;

    /// <summary>Factory defaultControl hex payload from ear_white_list.json</summary>
    public string DefaultControlHex { get; init; } = "";

    /// <summary>Official CloudFront studio renders keyed by 2-hex-digit colorId ("01", "02", "03", "07", "08", "09", "10")</summary>
    public Dictionary<string, string> ColorImageUrls { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Official CloudFront left earbud renders keyed by colorId (from devices_info_list.json)</summary>
    public Dictionary<string, string> LeftImageUrls { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Official CloudFront right earbud renders keyed by colorId (from devices_info_list.json)</summary>
    public Dictionary<string, string> RightImageUrls { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public string DefaultColorId { get; init; } = "01";

    public string GetRenderImageUrl(string? colorId) => ResolveColorUrl(ColorImageUrls, colorId);
    public string GetLeftImageUrl(string? colorId) => ResolveColorUrl(LeftImageUrls, colorId, fallback: GetRenderImageUrl(colorId));
    public string GetRightImageUrl(string? colorId) => ResolveColorUrl(RightImageUrls, colorId, fallback: GetRenderImageUrl(colorId));

    private string ResolveColorUrl(Dictionary<string, string> map, string? colorId, string fallback = "")
    {
        if (!string.IsNullOrWhiteSpace(colorId) && map.TryGetValue(colorId.Trim(), out var exact))
            return exact;
        if (map.TryGetValue(DefaultColorId, out var def))
            return def;
        return map.Values.FirstOrDefault() ?? fallback;
    }

    public static DeviceCapabilities Resolve(string? modelId, string? bluetoothName)
    {
        string id = (modelId ?? "").Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(id) && Catalog.TryGetValue(id, out var byId))
            return byId;

        string name = bluetoothName ?? "";
        if (name.Contains("Headphone (a)", StringComparison.OrdinalIgnoreCase)) return Catalog["B186"];
        if (name.Contains("Headphone (1) Pro", StringComparison.OrdinalIgnoreCase)) return Catalog["B192"];
        if (name.Contains("Headphone (1)", StringComparison.OrdinalIgnoreCase)) return Catalog["B170"];
        if (name.Contains("Headphone Pro", StringComparison.OrdinalIgnoreCase)) return Catalog["B175"];
        if (name.Contains("Buds 2 Plus", StringComparison.OrdinalIgnoreCase)) return Catalog["B184"];
        if (name.Contains("Buds Pro 2", StringComparison.OrdinalIgnoreCase)) return Catalog["B172"];
        if (name.Contains("Buds 2a", StringComparison.OrdinalIgnoreCase)) return Catalog["B185"];
        if (name.Contains("Buds 2", StringComparison.OrdinalIgnoreCase)) return Catalog["B179"];
        if (name.Contains("Buds Neo", StringComparison.OrdinalIgnoreCase)) return Catalog["B193"];
        if (name.Contains("Clip Pro", StringComparison.OrdinalIgnoreCase)) return Catalog["B189"];
        if (name.Contains("Ear (3a)", StringComparison.OrdinalIgnoreCase)) return Catalog["B190"];
        if (name.Contains("Ear (3)", StringComparison.OrdinalIgnoreCase)) return Catalog["B173"];
        if (name.Contains("Ear (a)", StringComparison.OrdinalIgnoreCase)) return Catalog["B171"];
        if (name.Contains("Ear (open)", StringComparison.OrdinalIgnoreCase)) return Catalog["B174"];
        if (name.Contains("Ear (2)", StringComparison.OrdinalIgnoreCase)) return Catalog["B155"];
        if (name.Contains("CMF", StringComparison.OrdinalIgnoreCase)) return Catalog["B184"];
        if (name.Contains("Headphone", StringComparison.OrdinalIgnoreCase)) return Catalog["B186"];

        return DefaultNothingEar;
    }

    private static readonly DeviceCapabilities DefaultNothingEar = new()
    {
        ModelId = "B171",
        ProductName = "Nothing Ear",
        Brand = DeviceBrand.Nothing,
        FormFactor = DeviceFormFactor.Earbuds,
        Family = DeviceFamily.NothingEar,
        AncLevelMask = 63,
        SupportsAdvancedEq = true,
        SupportsUltraBass = true,
        SpatialAudioMask = 0,
        HighQualityAudioMask = 4,
        SupportsInEarDetection = true,
        SupportsDualConnection = true,
        SupportsEarTipFitTest = true,
        SimpleEqFreqHigh = 3400.0f,
        DefaultControlHex = "080201020903010209020103080301030802010716030107160201090103010901",
        DefaultColorId = "01",
        ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749604146_Model=Entei_Black, Status=Group.png",
            ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749521587_Model=ear (2)_White, Status=Group.png"
        }
    };

    private static readonly Dictionary<string, DeviceCapabilities> Catalog = new(StringComparer.OrdinalIgnoreCase)
    {
        ["B184"] = new()
        {
            ModelId = "B184",
            ProductName = "CMF Buds 2 Plus",
            Brand = DeviceBrand.Cmf,
            FormFactor = DeviceFormFactor.Earbuds,
            Family = DeviceFamily.CmfBuds2Plus,
            AncLevelMask = 63,
            HasDiracEq = true,
            SupportsAdvancedEq = false,
            SupportsUltraBass = true,
            SpatialAudioMask = 6, // Fixed + Off
            HighQualityAudioMask = 4, // LDAC
            SupportsInEarDetection = true,
            SupportsDualConnection = true,
            SupportsEarTipFitTest = true,
            SupportsAudiodo = true,
            SimpleEqFreqLow = 140.0f,
            SimpleEqQLow = 0.8f,
            SimpleEqFreqMid = 980.0f,
            SimpleEqQMid = 0.66f, // Verified live (0x4044) & REA JADX com.nothing.gligar.equalizer.EqualizerViewModel.getQ
            SimpleEqFreqHigh = 3500.0f, // Verified live (0x4044) & REA JADX com.nothing.gligar.equalizer.EqualizerViewModel.getFreq
            SimpleEqQHigh = 1.0f,
            DefaultControlHex = "080301020903010308030107160301090102010209020103080201071602010901",
            DefaultColorId = "02",
            ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["03"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744788228233_Buds2plusGroup.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744787153027_20250416-150326.png"
            },
            LeftImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["03"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744788228544_Buds2plusL.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744787153263_20250416-150405.png"
            },
            RightImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["03"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744788228673_Buds2plusR.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744787153396_20250416-150411.png"
            }
        },
        ["B186"] = CreateHeadphoneA("B186"),
        ["B198"] = CreateHeadphoneA("B198"),
        ["B170"] = new()
        {
            ModelId = "B170",
            ProductName = "Nothing Headphone (1)",
            Brand = DeviceBrand.Nothing,
            FormFactor = DeviceFormFactor.Headphones,
            Family = DeviceFamily.NothingHeadphone,
            IsSingleBattery = true,
            ControlFrameDeviceType = NothingPacket.DEVICE_TYPE_HEADPHONE, // ElekidProtocol -> 0x0660
            PayloadEndpointType = null,
            AncLevelMask = 63,
            HasDiracEq = false,
            SupportsAdvancedEq = true,
            SupportsUltraBass = true,
            SpatialAudioMask = 7, // Head-tracking + Fixed + Off
            HighQualityAudioMask = 4,
            SupportsInEarDetection = true,
            SupportsDualConnection = true,
            SupportsFindDevice = true,
            SupportsAudiodo = true,
            SimpleEqFreqHigh = 3500.0f,
            DefaultControlHex = "0306010716060A010B060A0701",
            DefaultColorId = "01",
            ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1750670100575_Elekid-Black.png",
                ["09"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1750670036075_Elekid-White.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1750670036075_Elekid-White.png"
            }
        },
        ["B192"] = new()
        {
            ModelId = "B192",
            ProductName = "Nothing Headphone (1) Pro",
            Brand = DeviceBrand.Nothing,
            FormFactor = DeviceFormFactor.Headphones,
            Family = DeviceFamily.NothingHeadphone,
            IsSingleBattery = true,
            ControlFrameDeviceType = NothingPacket.DEVICE_TYPE_TWS,
            PayloadEndpointType = 0x06,
            AncLevelMask = 63,
            HasDiracEq = false,
            SupportsAdvancedEq = true,
            SupportsUltraBass = false,
            SpatialAudioMask = 7,
            HighQualityAudioMask = 4,
            SupportsInEarDetection = true,
            SupportsDualConnection = true,
            SupportsFindDevice = true,
            SupportsAudiodo = true,
            SimpleEqFreqHigh = 3500.0f,
            DefaultControlHex = "0306010716060A010B060A0701",
            DefaultColorId = "01",
            ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1789900111015_Lanturn-black@2x.png",
                ["02"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1789900099084_Lanturn-Sliver@2x.png"
            }
        },
        ["B175"] = new()
        {
            ModelId = "B175",
            ProductName = "CMF Headphone Pro",
            Brand = DeviceBrand.Cmf,
            FormFactor = DeviceFormFactor.Headphones,
            Family = DeviceFamily.CmfHeadphone,
            IsSingleBattery = true,
            ControlFrameDeviceType = NothingPacket.DEVICE_TYPE_HEADPHONE, // CrobatProtocol -> 0x0660
            PayloadEndpointType = null,
            AncLevelMask = 63,
            HasDiracEq = true,
            SupportsAdvancedEq = false,
            SupportsUltraBass = false,
            SpatialAudioMask = 28, // Concert + Cinema + Off
            HighQualityAudioMask = 4,
            SupportsInEarDetection = false,
            SupportsDualConnection = true,
            SupportsFindDevice = true,
            SupportsAutoPowerOff = true,
            SupportsAudiodo = true,
            SimpleEqFreqHigh = 3500.0f,
            DefaultControlHex = "04060A0701060A010B0605012306010716",
            DefaultColorId = "01",
            ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1755252113794_01.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1755252092399_02.png",
                ["06"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1755252068443_06.png"
            }
        },
        ["B171"] = new()
        {
            ModelId = "B171",
            ProductName = "Nothing Ear",
            Brand = DeviceBrand.Nothing,
            FormFactor = DeviceFormFactor.Earbuds,
            Family = DeviceFamily.NothingEar,
            AncLevelMask = 63,
            SupportsAdvancedEq = true,
            SupportsUltraBass = true,
            SpatialAudioMask = 0,
            HighQualityAudioMask = 7,
            SupportsInEarDetection = true,
            SupportsDualConnection = true,
            SupportsEarTipFitTest = true,
            SimpleEqFreqHigh = 3400.0f,
            DefaultControlHex = "080201020903010209020103080301030802010716030107160201090103010901",
            DefaultColorId = "01",
            ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749604146_Model=Entei_Black, Status=Group.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749521587_Model=ear (2)_White, Status=Group.png"
            },
            LeftImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749604309_Model=Entei_Black, Status=L.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749521806_Model=Entei_White, Status=L.png"
            },
            RightImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743517142012_Model=ear (2024)_Black, Status=R.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743517150962_Model=ear (2024)_White, Status=R.png"
            }
        },
        ["B162"] = CreateEarA("B162"),
        ["B183"] = CreateEarA("B183"),
        ["B173"] = CreateEar3("B173"),
        ["B201"] = CreateEar3("B201"),
        ["B190"] = new()
        {
            ModelId = "B190",
            ProductName = "Nothing Ear (3a)",
            Brand = DeviceBrand.Nothing,
            FormFactor = DeviceFormFactor.Earbuds,
            Family = DeviceFamily.NothingEar,
            AncLevelMask = 63,
            SupportsAdvancedEq = true,
            SupportsUltraBass = false,
            SpatialAudioMask = 6,
            HighQualityAudioMask = 4,
            SupportsInEarDetection = true,
            SupportsDualConnection = true,
            SupportsEarTipFitTest = true,
            SimpleEqFreqHigh = 3400.0f,
            DefaultControlHex = "0C020102090301020902010308030103080201071603010716020109250301092502010B2503010B2502010C0103010C01",
            DefaultColorId = "01",
            ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1780404737992_Jumpluff%20-%20black%402x.png",
                ["02"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1780404094640_Jumpluff%20-%20White%402x.png",
                ["08"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1780405716955_Jumpluff%20-%20Yellow%402x.png",
                ["10"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1780405080197_Jumpluff%20-%20Pink%402x.png"
            }
        },
        ["B172"] = CreateBudsPro2("B172"),
        ["B187"] = CreateBudsPro2("B187"),
        ["B179"] = new()
        {
            ModelId = "B179",
            ProductName = "CMF Buds 2",
            Brand = DeviceBrand.Cmf,
            FormFactor = DeviceFormFactor.Earbuds,
            Family = DeviceFamily.CmfBuds2Plus,
            AncLevelMask = 63,
            HasDiracEq = true,
            SupportsUltraBass = true,
            SpatialAudioMask = 6,
            SupportsInEarDetection = true,
            SupportsDualConnection = true,
            SupportsEarTipFitTest = true,
            SimpleEqFreqHigh = 6900.0f,
            DefaultControlHex = "080301020903010308030107160301090102010209020103080201071602010901",
            DefaultColorId = "01",
            ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744011121959_Buds 2_Dark grey, Status=Group.png",
                ["06"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744011152606_Buds 2_Light green, Status=Group.png",
                ["07"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744011177324_Buds 2_Orange, Status=Group.png"
            },
            LeftImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744011122235_Buds 2_Dark grey, Status=L.png",
                ["06"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744011152872_Buds 2_Light green, Status=L.png",
                ["07"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744011177616_Buds 2_Orange, Status=L.png"
            },
            RightImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744011122364_Buds 2_Dark grey, Status=R.png",
                ["06"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744011152985_Buds 2_Light green, Status=R.png",
                ["07"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744011177663_Buds 2_Orange, Status=R.png"
            }
        },
        ["B185"] = new()
        {
            ModelId = "B185",
            ProductName = "CMF Buds 2a",
            Brand = DeviceBrand.Cmf,
            FormFactor = DeviceFormFactor.Earbuds,
            Family = DeviceFamily.CmfBuds2Plus,
            AncLevelMask = 49,
            HasDiracEq = true,
            SupportsUltraBass = true,
            SpatialAudioMask = 0,
            SupportsInEarDetection = false,
            SupportsDualConnection = true,
            SimpleEqFreqHigh = 6900.0f,
            DefaultControlHex = "080201020902010308020107160201090103010209030103080301071603010901",
            DefaultColorId = "01",
            ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744791169426_blackbuds.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744791094137_lightgreybuds.png",
                ["07"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744790726389_orange buds.png"
            },
            LeftImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744791169589_blackleftbuds.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744791094331_lightgreyleft buds.png",
                ["07"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744790726489_orange left buds.png"
            },
            RightImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744791169631_blackrightbuds.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744791094372_lightgreyrightbuds.png",
                ["07"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744790726527_orange right buds.png"
            }
        },
        ["B174"] = new()
        {
            ModelId = "B174",
            ProductName = "Nothing Ear (open)",
            Brand = DeviceBrand.Nothing,
            FormFactor = DeviceFormFactor.OpenEar,
            Family = DeviceFamily.NothingEar,
            AncLevelMask = 0,
            SupportsAdvancedEq = true,
            SupportsUltraBass = false,
            SupportsInEarDetection = false,
            SupportsDualConnection = true,
            SimpleEqFreqHigh = 3400.0f,
            DefaultControlHex = "080201020903010209020103080301030802010713030107120201090103010901",
            DefaultColorId = "02",
            ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743583621333_Model=ear (open), Status=Group.png",
                ["03"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1777347516490_Ear%20open%20blue%20-%20group.png"
            },
            LeftImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743688041865_1730719703745_left.png",
                ["03"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1777347516615_Bule%20left.png"
            },
            RightImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743688041920_1730719704231_right.png",
                ["03"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1777347516680_Bule%20right.png"
            }
        },
        ["B155"] = new()
        {
            ModelId = "B155",
            ProductName = "Nothing Ear (2)",
            Brand = DeviceBrand.Nothing,
            FormFactor = DeviceFormFactor.Earbuds,
            Family = DeviceFamily.NothingEar,
            AncLevelMask = 63,
            SupportsAdvancedEq = true,
            SupportsUltraBass = false,
            HighQualityAudioMask = 2,
            SupportsInEarDetection = true,
            SupportsDualConnection = true,
            SupportsEarTipFitTest = true,
            SimpleEqFreqHigh = 3400.0f,
            DefaultControlHex = "080201020903010209020103080301030802010716030107160201090103010901",
            DefaultColorId = "01",
            ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744032848673_Model=ear (2)_White, Status=Group.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744032893429_Model=ear (2)_Black, Status=Group.png"
            },
            LeftImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744032848953_Model=ear (2)_White, Status=L.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744032893637_Model=ear (2)_Black, Status=L.png"
            },
            RightImageUrls = new(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744032849071_Model=ear (2)_White, Status=R.png",
                ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1744032893686_Model=ear (2)_Black, Status=R.png"
            }
        }
    };

    private static DeviceCapabilities CreateHeadphoneA(string modelId) => new()
    {
        ModelId = modelId,
        ProductName = "Nothing Headphone (a)",
        Brand = DeviceBrand.Nothing,
        FormFactor = DeviceFormFactor.Headphones,
        Family = DeviceFamily.NothingHeadphone,
        IsSingleBattery = true,
        ControlFrameDeviceType = NothingPacket.DEVICE_TYPE_TWS, // UnknownProtocol -> 0x0160
        PayloadEndpointType = 0x06, // Verified HeadsetSppConnector.payloadWithEndpoint -> [0x06] on empty queries
        AncLevelMask = 63,
        HasDiracEq = false,
        SupportsAdvancedEq = true,
        SupportsUltraBass = true,
        SpatialAudioMask = 28, // Concert + Cinema + Off (verified via libapp.so @ 0x01c334b0)
        HighQualityAudioMask = 4, // LDAC
        SupportsInEarDetection = false, // earDetection=0 in ear_white_list.json
        SupportsDualConnection = true,
        SupportsFindDevice = true,
        SupportsAutoPowerOff = true, // powerOffTime=1 in ear_white_list.json
        SimpleEqFreqHigh = 3500.0f,
        DefaultControlHex = "0306010716060A010B060A0701",
        DefaultColorId = "01",
        ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1769408980339_Elekid%20-%20Black.png",
            ["02"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1769408937554_Elekid%20-%20White.png",
            ["08"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1769408702018_Elekid%20-%20Yellow.png",
            ["10"] = "https://d1zc89dd4u2mk2.cloudfront.net/device_sku/1769408841600_Elekid%20-%20Pink.png"
        }
    };

    private static DeviceCapabilities CreateEarA(string modelId) => new()
    {
        ModelId = modelId,
        ProductName = "Nothing Ear (a)",
        Brand = DeviceBrand.Nothing,
        FormFactor = DeviceFormFactor.Earbuds,
        Family = DeviceFamily.NothingEar,
        AncLevelMask = 63,
        SupportsAdvancedEq = false,
        SupportsUltraBass = true,
        HighQualityAudioMask = 4,
        SupportsInEarDetection = true,
        SupportsDualConnection = true,
        SupportsEarTipFitTest = true,
        SimpleEqFreqHigh = 3400.0f,
        DefaultControlHex = "080201020903010209020103080301030802010716030107160201090103010901",
        DefaultColorId = "01",
        ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749876861_Model=Cleffa_Black, Status=Group.png",
            ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749823800_Model=Cleffa_White, Status=Group.png",
            ["08"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749930563_Model=Cleffa_Yellow, Status=Group.png"
        },
        LeftImageUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749877131_Model=Cleffa_Black, Status=L.png",
            ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749824041_Model=Cleffa_White, Status=L.png",
            ["08"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741749930809_Model=Cleffa_Yellow, Status=L.png"
        },
        RightImageUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743516929180_Model=ear (a)_Black, Status=R.png",
            ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743516945770_Model=ear (a)_White, Status=R.png",
            ["08"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743516913758_Model=ear (a)_Yellow, Status=R.png"
        }
    };

    private static DeviceCapabilities CreateEar3(string modelId) => new()
    {
        ModelId = modelId,
        ProductName = "Nothing Ear (3)",
        Brand = DeviceBrand.Nothing,
        FormFactor = DeviceFormFactor.Earbuds,
        Family = DeviceFamily.NothingEar,
        AncLevelMask = 63,
        SupportsAdvancedEq = true,
        SupportsUltraBass = true,
        SpatialAudioMask = 6,
        HighQualityAudioMask = 4,
        SupportsInEarDetection = true,
        SupportsDualConnection = true,
        SupportsEarTipFitTest = true,
        SupportsAudiodo = true,
        SimpleEqFreqHigh = 3400.0f,
        DefaultControlHex = "0902010209030102090201030803010308020107160301071602010901030109010401070B",
        DefaultColorId = "01",
        ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1756293884673_Nothing.png",
            ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1756293927722_devices.png"
        },
        LeftImageUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1756373565755_Fera_Black_transparent 1.png",
            ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1756373547450_Fera_Black_transparent 1(2).png"
        },
        RightImageUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1756373565928_Fera_Black_transparent 1(1).png",
            ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1756373547574_Fera_Black_transparent 1(3).png"
        }
    };

    private static DeviceCapabilities CreateBudsPro2(string modelId) => new()
    {
        ModelId = modelId,
        ProductName = "CMF Buds Pro 2",
        Brand = DeviceBrand.Cmf,
        FormFactor = DeviceFormFactor.Earbuds,
        Family = DeviceFamily.CmfBuds2Plus,
        AncLevelMask = 63,
        HasDiracEq = true,
        SupportsUltraBass = true,
        SpatialAudioMask = 6,
        HighQualityAudioMask = 4,
        SupportsInEarDetection = true,
        SupportsDualConnection = true,
        SupportsEarTipFitTest = true,
        SimpleEqFreqHigh = 6900.0f,
        DefaultControlHex = "080201020902010308020107160201090103010209030103080301071603010901",
        DefaultColorId = "01",
        ColorImageUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741769767287_Model=Buds Pro 2_Black, Status=Group.png",
            ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741769879554_Model=Buds Pro 2_White, Status=Group.png",
            ["03"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741769974135_Model=Buds Pro 2_Blue, Status=Group.png",
            ["07"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741769918851_Model=Buds Pro 2_Orange, Status=Group.png"
        },
        LeftImageUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741769767533_Model=Buds Pro 2_Black, Status=L.png",
            ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741769879819_Model=Buds Pro 2_White, Status=L.png",
            ["03"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741769974381_Model=Buds Pro 2_Blue, Status=L.png",
            ["07"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1741769919101_Model=Buds Pro 2_Orange, Status=L.png"
        },
        RightImageUrls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743517514216_Model=Buds Pro 2_Black, Status=R.png",
            ["02"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743517505290_Model=Buds Pro 2_White, Status=R.png",
            ["03"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743517527693_Model=Buds Pro 2_Blue, Status=R.png",
            ["07"] = "https://dmen2t88o28qi.cloudfront.net/device_sku/1743517497436_Model=Buds Pro 2_Orange, Status=R.png"
        }
    };
}
