using System.IO;
using System.Windows.Media;
using Microsoft.Extensions.Logging;
using WakeUp.Core.Interfaces;
using WakeUp.Infrastructure.Persistence;

namespace WakeUp.App.Services;

/// <summary>
/// Synthesizes pleasant, dependency-free WAV alarm tones on disk under %LocalAppData%\WakeUpByBipin\sounds
/// and plays them with WPF MediaPlayer for smooth looping and live volume control.
/// </summary>
public sealed class FallbackSoundService : IFallbackSoundService, IDisposable
{
    public const string ClassicChime = "ClassicChime";
    public const string GentlePulse = "GentlePulse";
    public const string DigitalBeep = "DigitalBeep";

    private static readonly string[] Sounds = { ClassicChime, GentlePulse, DigitalBeep };

    private readonly ILogger<FallbackSoundService> _logger;
    private readonly string _soundsDir;
    private readonly object _sync = new();
    private MediaPlayer? _player;
    private bool _isPlaying;
    private bool _loop;
    private int _currentVolume = 80;

    public IReadOnlyList<string> AvailableSounds => Sounds;

    public bool IsPlaying
    {
        get
        {
            lock (_sync) return _isPlaying;
        }
    }

    public FallbackSoundService(ILogger<FallbackSoundService> logger)
    {
        _logger = logger;
        _soundsDir = Path.Combine(AppDataPaths.GetAppDataDirectory(), "sounds");
        Directory.CreateDirectory(_soundsDir);
    }

    public void Play(string soundName, int volume, bool loop = true)
    {
        var normalized = Sounds.FirstOrDefault(s => s.Equals(soundName, StringComparison.OrdinalIgnoreCase))
            ?? ClassicChime;
        var filePath = EnsureSoundFile(normalized);
        _currentVolume = Math.Clamp(volume, 0, 100);
        _loop = loop;

        RunOnStaThread(() =>
        {
            try
            {
                StopInternal();
                var player = new MediaPlayer();
                player.MediaEnded += (_, _) =>
                {
                    if (_loop && _isPlaying)
                    {
                        player.Position = TimeSpan.Zero;
                        player.Play();
                    }
                    else
                    {
                        lock (_sync) _isPlaying = false;
                    }
                };
                player.Open(new Uri(filePath, UriKind.Absolute));
                player.Volume = _currentVolume / 100.0;
                player.Play();

                lock (_sync)
                {
                    _player = player;
                    _isPlaying = true;
                }
                _logger.LogInformation("Fallback alarm sound started: {Sound} at volume {Volume}% (loop={Loop})",
                    normalized, _currentVolume, loop);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to play fallback alarm sound {Sound}", normalized);
            }
        });
    }

    public void SetVolume(int volume)
    {
        _currentVolume = Math.Clamp(volume, 0, 100);
        RunOnStaThread(() =>
        {
            lock (_sync)
            {
                if (_player is not null)
                {
                    _player.Volume = _currentVolume / 100.0;
                }
            }
        });
    }

    public void Stop()
    {
        RunOnStaThread(StopInternal);
    }

    private void StopInternal()
    {
        lock (_sync)
        {
            _isPlaying = false;
            if (_player is not null)
            {
                try
                {
                    _player.Stop();
                    _player.Close();
                }
                catch { }
                _player = null;
            }
        }
    }

    private string EnsureSoundFile(string soundName)
    {
        var path = Path.Combine(_soundsDir, $"{soundName}.wav");
        if (File.Exists(path) && new FileInfo(path).Length > 1000)
            return path;

        var bytes = GenerateWav(soundName);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static byte[] GenerateWav(string soundName)
    {
        const int sampleRate = 44100;
        const double durationSeconds = 2.4;
        var sampleCount = (int)(sampleRate * durationSeconds);
        var samples = new short[sampleCount];

        for (var i = 0; i < sampleCount; i++)
        {
            var t = i / (double)sampleRate;
            var value = soundName switch
            {
                GentlePulse => GenerateGentlePulse(t),
                DigitalBeep => GenerateDigitalBeep(t),
                _ => GenerateClassicChime(t)
            };
            samples[i] = (short)(Math.Clamp(value, -1.0, 1.0) * short.MaxValue * 0.85);
        }

        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);

        var dataSize = samples.Length * 2;
        bw.Write("RIFF"u8);
        bw.Write(36 + dataSize);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // Mono
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataSize);

        foreach (var s in samples)
            bw.Write(s);

        return ms.ToArray();
    }

    private static double GenerateClassicChime(double t)
    {
        // Warm ascending C5-E5-G5-C6 chime pattern
        double[] notes = { 523.25, 659.25, 783.99, 1046.50 };
        var sum = 0.0;
        for (var n = 0; n < notes.Length; n++)
        {
            var start = n * 0.25;
            var localT = t - start;
            if (localT >= 0 && localT < 1.2)
            {
                var env = Math.Exp(-localT * 3.8) * Math.Min(1.0, localT * 60.0);
                sum += (Math.Sin(2 * Math.PI * notes[n] * localT) * 0.7
                      + Math.Sin(2 * Math.PI * notes[n] * 2 * localT) * 0.2) * env;
            }
        }
        return sum * 0.55;
    }

    private static double GenerateGentlePulse(double t)
    {
        var lfo = 0.5 + 0.5 * Math.Sin(2 * Math.PI * 1.25 * t - Math.PI / 2);
        var chord = Math.Sin(2 * Math.PI * 440.0 * t) * 0.45
                  + Math.Sin(2 * Math.PI * 554.37 * t) * 0.30
                  + Math.Sin(2 * Math.PI * 659.25 * t) * 0.25;
        return chord * lfo * 0.85;
    }

    private static double GenerateDigitalBeep(double t)
    {
        var cycle = t % 0.6;
        var active = (cycle >= 0.0 && cycle < 0.11) || (cycle >= 0.16 && cycle < 0.27);
        if (!active) return 0.0;
        var env = 1.0;
        return (Math.Sin(2 * Math.PI * 880.0 * t) * 0.75 + Math.Sin(2 * Math.PI * 1760.0 * t) * 0.18) * env;
    }

    private static void RunOnStaThread(Action action)
    {
        var app = System.Windows.Application.Current;
        if (app?.Dispatcher is not null && !app.Dispatcher.CheckAccess())
        {
            app.Dispatcher.Invoke(action);
        }
        else
        {
            action();
        }
    }

    public void Dispose() => Stop();
}
