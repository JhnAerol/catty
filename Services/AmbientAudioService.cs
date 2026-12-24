using System.IO;
using System.Media;

namespace Catty.Services;

/// <summary>
/// Generates gentle looping ambient focus audio (Rain, Cat Purr, Soft Hum)
/// completely in-memory as WAV streams — zero external asset files needed.
/// </summary>
public sealed class AmbientAudioService : IDisposable
{
    private SoundPlayer? _player;
    private MemoryStream? _stream;
    private string _currentMode = "Off";

    public string CurrentMode => _currentMode;

    public void SetMode(string? mode)
    {
        var normalized = string.IsNullOrWhiteSpace(mode) ? "Off" : mode.Trim();
        if (string.Equals(_currentMode, normalized, StringComparison.OrdinalIgnoreCase))
            return;

        Stop();
        _currentMode = normalized;

        if (normalized.Equals("Off", StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            byte[] wav = normalized.ToLowerInvariant() switch
            {
                "rain" => BuildRainWav(seconds: 4, sampleRate: 16000),
                "purr" => BuildPurrWav(seconds: 4, sampleRate: 16000),
                "hum" => BuildHumWav(seconds: 4, sampleRate: 16000),
                _ => BuildRainWav(seconds: 4, sampleRate: 16000)
            };

            _stream = new MemoryStream(wav);
            _player = new SoundPlayer(_stream);
            _player.PlayLooping();
        }
        catch
        {
            Stop();
            _currentMode = "Off";
        }
    }

    public void Stop()
    {
        try { _player?.Stop(); } catch { }
        try { _player?.Dispose(); } catch { }
        try { _stream?.Dispose(); } catch { }
        _player = null;
        _stream = null;
        _currentMode = "Off";
    }

    private static byte[] BuildRainWav(int seconds, int sampleRate)
    {
        int count = seconds * sampleRate;
        var samples = new short[count];
        var rng = new Random(42);
        double lp = 0;

        for (int i = 0; i < count; i++)
        {
            double white = rng.NextDouble() * 2.0 - 1.0;
            // Warm low-pass filtered rain noise
            lp = lp * 0.90 + white * 0.10;
            double val = lp * 0.22;
            samples[i] = (short)Math.Clamp(val * short.MaxValue, short.MinValue, short.MaxValue);
        }

        return EncodeMonoWav(samples, sampleRate);
    }

    private static byte[] BuildPurrWav(int seconds, int sampleRate)
    {
        int count = seconds * sampleRate;
        var samples = new short[count];
        var rng = new Random(7);
        double lp = 0;

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / sampleRate;
            // Gentle breathing envelope (~0.5 Hz)
            double breath = 0.55 + 0.45 * Math.Sin(2 * Math.PI * 0.5 * t);
            // Soft ~26 Hz purr rumble
            double rumble = Math.Sin(2 * Math.PI * 26.0 * t) * 0.55
                          + Math.Sin(2 * Math.PI * 52.0 * t) * 0.22;
            double white = rng.NextDouble() * 2.0 - 1.0;
            lp = lp * 0.94 + white * 0.06;
            double val = (rumble + lp * 0.28) * breath * 0.18;
            samples[i] = (short)Math.Clamp(val * short.MaxValue, short.MinValue, short.MaxValue);
        }

        return EncodeMonoWav(samples, sampleRate);
    }

    private static byte[] BuildHumWav(int seconds, int sampleRate)
    {
        int count = seconds * sampleRate;
        var samples = new short[count];

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / sampleRate;
            double val = (Math.Sin(2 * Math.PI * 110.0 * t) * 0.45
                        + Math.Sin(2 * Math.PI * 165.0 * t) * 0.25
                        + Math.Sin(2 * Math.PI * 220.0 * t) * 0.12) * 0.08;
            samples[i] = (short)Math.Clamp(val * short.MaxValue, short.MinValue, short.MaxValue);
        }

        return EncodeMonoWav(samples, sampleRate);
    }

    private static byte[] EncodeMonoWav(short[] samples, int sampleRate)
    {
        using var ms = new MemoryStream(44 + samples.Length * 2);
        using var bw = new BinaryWriter(ms);

        int byteRate = sampleRate * 2;
        int dataSize = samples.Length * 2;

        bw.Write("RIFF"u8);
        bw.Write(36 + dataSize);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // Mono
        bw.Write(sampleRate);
        bw.Write(byteRate);
        bw.Write((short)2); // Block align
        bw.Write((short)16); // Bits per sample
        bw.Write("data"u8);
        bw.Write(dataSize);

        for (int i = 0; i < samples.Length; i++)
            bw.Write(samples[i]);

        return ms.ToArray();
    }

    public void Dispose() => Stop();
}
