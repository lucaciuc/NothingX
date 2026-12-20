namespace NothingX.Models;

/// <summary>
/// Represents the Simple 3-band equalizer configuration.
/// Wire format (0xC044 / 0xF041): 1 byte band count + 4 bytes TotalGain (float32 LE) + 3 * 13 bytes = 44 bytes.
/// </summary>
public class SimpleEq
{
    public float TotalGain { get; set; } = 0.0f;
    public EqBand[] Bands { get; } = new EqBand[3];

    public SimpleEq()
        : this(140.0f, 0.8f, 980.0f, 0.66f, 3500.0f, 1.0f)
    {
    }

    /// <summary>
    /// Computes DSP headroom preamp gain matching Nothing X 3.10.7 BaseEqualizerViewModel.setCustomEQ
    /// (verified live on B184: Bass +4/Mid -1/Treble +2 -> TotalGain = -4.0f; Bass 0/Mid -1/Treble +2 -> -2.0f).
    /// </summary>
    public void RecalculateTotalGain()
    {
        float maxPositive = 0.0f;
        for (int i = 0; i < Bands.Length; i++)
        {
            if (Bands[i].Gain > maxPositive)
                maxPositive = Bands[i].Gain;
        }
        TotalGain = maxPositive > 0.0f ? -maxPositive : 0.0f;
    }

    public SimpleEq(float freqLow, float qLow, float freqMid, float qMid, float freqHigh, float qHigh)
    {
        // Band order matches Nothing X 3.10.7 wire order (0xC044/0xF041):
        // Band 0 = Mid (Peak), Band 1 = Treble (High Shelf), Band 2 = Bass (Low Shelf)
        Bands[0] = new EqBand { FilterType = 1, Gain = 0, Frequency = freqMid, Quality = qMid };
        Bands[1] = new EqBand { FilterType = 2, Gain = 0, Frequency = freqHigh, Quality = qHigh };
        Bands[2] = new EqBand { FilterType = 0, Gain = 0, Frequency = freqLow, Quality = qLow };
    }

    public static SimpleEq CreateDefault(DeviceCapabilities caps)
    {
        return new SimpleEq(
            caps.SimpleEqFreqLow, caps.SimpleEqQLow,
            caps.SimpleEqFreqMid, caps.SimpleEqQMid,
            caps.SimpleEqFreqHigh, caps.SimpleEqQHigh);
    }

    public byte[] ToPayload()
    {
        RecalculateTotalGain();
        int size = Bands.Length;
        byte[] payload = new byte[5 + size * 13];

        payload[0] = (byte)size;
        var gainBytes = BitConverter.GetBytes(TotalGain);
        Array.Copy(gainBytes, 0, payload, 1, 4);

        int offset = 5;
        for (int i = 0; i < size; i++)
        {
            Bands[i].WriteToPayload(payload, ref offset);
        }

        return payload;
    }

    public static SimpleEq FromPayload(byte[] payload, DeviceCapabilities? caps = null)
    {
        var eq = caps != null ? CreateDefault(caps) : new SimpleEq();
        if (payload.Length >= 5)
        {
            int size = payload[0];
            eq.TotalGain = BitConverter.ToSingle(payload, 1);

            int offset = 5;
            for (int i = 0; i < Math.Min(size, 3); i++)
            {
                if (offset + 13 > payload.Length) break;
                eq.Bands[i].ReadFromPayload(payload, ref offset);
            }
        }
        return eq;
    }
}
