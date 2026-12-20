using System.Text.Json;

namespace NothingX.Models;

/// <summary>
/// Portable JSON schema for saving, sharing, and importing Nothing X 3-band Simple EQ
/// and 8-band Advanced Parametric EQ profiles on PC.
/// </summary>
public sealed class EqProfileExport
{
    public int FormatVersion { get; set; } = 1;
    public string Name { get; set; } = "Custom EQ";
    public string Mode { get; set; } = "Simple"; // "Simple" or "Advanced"
    public string ModelId { get; set; } = "";
    public float TotalGain { get; set; }
    public List<EqBandExport> Bands { get; set; } = [];

    public sealed class EqBandExport
    {
        public byte FilterType { get; set; }
        public float Gain { get; set; }
        public float Frequency { get; set; }
        public float Quality { get; set; }
    }

    public static EqProfileExport FromSimpleEq(SimpleEq eq, string name, string modelId)
    {
        eq.RecalculateTotalGain();
        return new EqProfileExport
        {
            Name = name,
            Mode = "Simple",
            ModelId = modelId,
            TotalGain = eq.TotalGain,
            Bands = eq.Bands.Select(b => new EqBandExport
            {
                FilterType = b.FilterType,
                Gain = b.Gain,
                Frequency = b.Frequency,
                Quality = b.Quality
            }).ToList()
        };
    }

    public static EqProfileExport FromCustomEq(CustomEq eq, string name, string modelId)
    {
        eq.RecalculateTotalGain();
        return new EqProfileExport
        {
            Name = name,
            Mode = "Advanced",
            ModelId = modelId,
            TotalGain = eq.TotalGain,
            Bands = eq.Bands.Select(b => new EqBandExport
            {
                FilterType = b.FilterType,
                Gain = b.Gain,
                Frequency = b.Frequency,
                Quality = b.Quality
            }).ToList()
        };
    }

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });

    public static EqProfileExport? FromJson(string json)
        => JsonSerializer.Deserialize<EqProfileExport>(json);
}
