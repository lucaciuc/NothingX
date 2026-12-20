namespace NothingX.Models;

/// <summary>Device brand (Nothing vs CMF by Nothing)</summary>
public enum DeviceBrand
{
    Cmf = 0,
    Nothing = 1
}

/// <summary>Physical form factor from Nothing X 3.10.7 ear_white_list.json (style field)</summary>
public enum DeviceFormFactor
{
    Earbuds = 0,
    Neckband = 1,
    OpenEar = 2,
    Headphones = 3
}

/// <summary>Identifies the device family for dynamic feature switching</summary>
public enum DeviceFamily
{
    NothingEar,
    CmfBuds2Plus,
    NothingHeadphone,
    CmfHeadphone
}

/// <summary>ANC (Active Noise Cancellation) modes — verified from 3.10.7 DeviceNoiseReduction</summary>
public enum AncMode : byte
{
    NoiseCancellation = 1,
    Transparency = 7,
    Adaptive = 4,
    Off = 5
}

/// <summary>EQ preset modes for Nothing Ear / Headphone devices (0xC01F / 0xF010)</summary>
public enum EqPreset : byte
{
    Balanced = 0,
    Voice = 1,
    MoreTreble = 2,
    MoreBass = 3,
    DiracOpteo = 4,
    Custom = 5
}

/// <summary>EQ preset modes for CMF Dirac Opteo EQ devices (0xC050 / 0xF01D)</summary>
public enum CmfEqPreset : byte
{
    Rock = 1,
    Electronic = 2,
    Pop = 3,
    EnhanceVocals = 4,
    Classical = 5,
    Custom = 6
}

/// <summary>
/// Spatial audio modes — wire encoding verified from Nothing X 3.10.7 libapp.so @ 0x01c334b0:
/// Off = [0,0], Fixed = [1,0], HeadTracking = [1,1], Concert = [2,0], Cinema = [3,0].
/// </summary>
public enum SpatialAudioMode : byte
{
    Off = 0,
    Fixed = 1,
    HeadTracking = 2,
    Concert = 3,
    Cinema = 4
}
