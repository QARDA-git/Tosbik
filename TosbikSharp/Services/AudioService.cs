using System.IO;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace TosbikSharp.Services;

public record MicDeviceInfo(string Id, string Name, bool IsDefault);

public sealed class AudioService : IDisposable
{
    public bool SfxEnabled { get; set; } = true;
    public string TtsMode { get; set; } = "voice_only"; // off | voice_only | always

    private SpeechSynthesizer? _tts;
    private WaveOutEvent? _oneCoreOut;
    private CancellationTokenSource? _ttsCts;
    private readonly object _ttsLock = new();

    // Voice recorder state (NAudio WASAPI)
    private readonly object _recLock = new();
    private WasapiCapture? _capture;
    private readonly List<float> _samples = [];
    private int _captureSr = 48000;
    private int _captureCh = 1;
    private bool _recording;
    private string _deviceLabel = "";
    private DateTime _startUtc;
    private bool _speechStarted;
    private int _speechHits;
    private DateTime _lastSpeechUtc;
    private readonly List<float> _noiseSamples = [];
    private float _noiseFloor = 0.003f;
    private DateTime _lastLevelEmitUtc;
    private Action<int, bool>? _onLevel;
    private Action<byte[]?, bool, string>? _onAutoComplete;

    public bool IsRecording
    {
        get { lock (_recLock) return _recording; }
    }

    public AudioService()
    {
        // SpeechSynthesizer is lazy-loaded on first Speak() to keep idle RAM ultra-low!
    }

    private SpeechSynthesizer? EnsureTts()
    {
        if (_tts != null) return _tts;
        try
        {
            var synth = new SpeechSynthesizer();
            synth.SetOutputToDefaultAudioDevice();
            var tr = synth.GetInstalledVoices()
                .FirstOrDefault(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName.Equals("tr", StringComparison.OrdinalIgnoreCase));
            if (tr != null) synth.SelectVoice(tr.VoiceInfo.Name);
            synth.Rate = 1;
            _tts = synth;
        }
        catch { }
        return _tts;
    }

    // --- WASAPI Microphone Listing & Selection ---
    public static List<MicDeviceInfo> ListMicrophones()
    {
        var result = new List<MicDeviceInfo>();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            string defaultId = "";
            try { defaultId = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications).ID; }
            catch
            {
                try { defaultId = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console).ID; } catch { }
            }
            foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                result.Add(new MicDeviceInfo(dev.FriendlyName, dev.FriendlyName, dev.ID == defaultId));
            }
        }
        catch { }
        return result;
    }

    private static MMDevice? ResolveDevice(string? wantedName)
    {
        using var enumerator = new MMDeviceEnumerator();
        var wanted = (wantedName ?? "").Trim();
        if (wanted.Length > 0)
        {
            foreach (var d in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                if (d.FriendlyName.Equals(wanted, StringComparison.OrdinalIgnoreCase) ||
                    d.FriendlyName.Contains(wanted, StringComparison.OrdinalIgnoreCase))
                    return d;
            }
        }
        try { return enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications); }
        catch
        {
            try { return enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console); }
            catch { return enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active).FirstOrDefault(); }
        }
    }

    public async Task<(bool Ok, string Message, int Level)> TestMicrophoneAsync(string? deviceName, double durationSec = 1.2)
    {
        if (IsRecording) return (false, "Kayıt devam ederken test yapılamaz.", 0);
        return await Task.Run(async () =>
        {
            try
            {
                using var dev = ResolveDevice(deviceName);
                if (dev == null) return (false, "Mikrofon bulunamadı.", 0);
                using var cap = new WasapiCapture(dev);
                float peak = 0;
                double sumSq = 0;
                long count = 0;
                cap.DataAvailable += (_, e) =>
                {
                    var floats = ExtractMonoFloats(e.Buffer, e.BytesRecorded, cap.WaveFormat);
                    foreach (var s in floats)
                    {
                        float a = Math.Abs(s);
                        if (a > peak) peak = a;
                        sumSq += s * s;
                        count++;
                    }
                };
                cap.StartRecording();
                await Task.Delay((int)(durationSec * 1000));
                cap.StopRecording();
                double rms = count > 0 ? Math.Sqrt(sumSq / count) : 0;
                int lvl = Math.Min(100, (int)Math.Round(peak * 320));
                bool ok = peak > 0.004f || rms > 0.0012;
                return (true, ok ? $"Ses alındı (%{lvl}) ✓" : "Çok sessiz/kapalı! Konuşarak dene veya başka giriş seç.", lvl);
            }
            catch (Exception ex)
            {
                return (false, $"Mikrofon açılamadı: {ex.Message}", 0);
            }
        });
    }

    public (bool Ok, string DeviceOrError) StartVoiceCapture(
        string? deviceName,
        Action<int, bool>? onLevel,
        Action<byte[]?, bool, string>? onAutoComplete)
    {
        lock (_recLock)
        {
            if (_recording) return (true, _deviceLabel);
            MMDevice? dev;
            try { dev = ResolveDevice(deviceName); }
            catch (Exception ex) { return (false, $"Mikrofon hatası: {ex.Message}"); }
            if (dev == null) return (false, "Aktif mikrofon bulunamadı.");

            try
            {
                // Play start cue BEFORE opening capture so the laptop mic doesn't record the beep!
                if (SfxEnabled)
                {
                    PlayMic(true);
                    Thread.Sleep(95);
                }

                var cap = new WasapiCapture(dev);
                _captureSr = cap.WaveFormat.SampleRate;
                _captureCh = cap.WaveFormat.Channels;
                _deviceLabel = dev.FriendlyName;
                _samples.Clear();
                _noiseSamples.Clear();
                _noiseFloor = 0.0025f;
                _speechStarted = false;
                _speechHits = 0;
                _startUtc = DateTime.UtcNow;
                _lastSpeechUtc = _startUtc;
                _lastLevelEmitUtc = DateTime.MinValue;
                _onLevel = onLevel;
                _onAutoComplete = onAutoComplete;

                cap.DataAvailable += OnCaptureData;
                cap.StartRecording();
                _capture = cap;
                _recording = true;
                return (true, _deviceLabel);
            }
            catch (Exception ex)
            {
                return (false, $"Mikrofon açılamadı: {ex.Message}");
            }
        }
    }

    private void OnCaptureData(object? sender, WaveInEventArgs e)
    {
        WasapiCapture? cap;
        lock (_recLock)
        {
            if (!_recording || _capture == null) return;
            cap = _capture;
        }
        var mono = ExtractMonoFloats(e.Buffer, e.BytesRecorded, cap.WaveFormat);
        if (mono.Length == 0) return;

        double sumSq = 0;
        for (int i = 0; i < mono.Length; i++) sumSq += mono[i] * mono[i];
        float rms = (float)Math.Sqrt(sumSq / mono.Length);

        bool shouldFinish = false;
        int emitLevel = -1;
        bool emitSpeech = false;

        lock (_recLock)
        {
            if (!_recording) return;
            _samples.AddRange(mono);

            var now = DateTime.UtcNow;
            double elapsed = (now - _startUtc).TotalSeconds;
            if (elapsed < 0.25)
            {
                _noiseSamples.Add(rms);
                var sorted = _noiseSamples.OrderBy(x => x).ToList();
                float p25 = sorted[sorted.Count / 4];
                _noiseFloor = Math.Clamp(p25 * 2.1f + 0.0018f, 0.0022f, 0.015f);
            }
            if (elapsed >= 0.12)
            {
                if (rms > _noiseFloor)
                {
                    _speechHits++;
                    _lastSpeechUtc = now;
                    if (_speechHits >= 2) _speechStarted = true;
                }
                else if (!_speechStarted)
                {
                    _speechHits = 0;
                }
            }

            if ((now - _lastLevelEmitUtc).TotalMilliseconds >= 85)
            {
                _lastLevelEmitUtc = now;
                emitLevel = Math.Min(100, (int)Math.Round((rms / Math.Max(0.032f, _noiseFloor * 4.5f)) * 100));
                emitSpeech = _speechStarted;
            }

            if (_speechStarted && (now - _lastSpeechUtc).TotalSeconds >= 1.55) shouldFinish = true;
            else if (!_speechStarted && elapsed >= 6.0) shouldFinish = true;
            else if (elapsed >= 15.0) shouldFinish = true;

            if (shouldFinish) _recording = false;
        }

        if (emitLevel >= 0)
        {
            try { _onLevel?.Invoke(emitLevel, emitSpeech); } catch { }
        }

        if (shouldFinish)
        {
            Task.Run(() =>
            {
                var (wav, hadSpeech, label) = StopAndEncodeInternal();
                try { _onAutoComplete?.Invoke(wav, hadSpeech, label); } catch { }
            });
        }
    }

    public (byte[]? WavBytes, bool HadSpeech, string DeviceLabel) StopVoiceCapture()
    {
        return StopAndEncodeInternal();
    }

    public void CancelVoiceCapture()
    {
        WasapiCapture? cap;
        lock (_recLock)
        {
            _recording = false;
            cap = _capture;
            _capture = null;
            _samples.Clear();
        }
        DisposeCapture(cap);
    }

    private (byte[]? Wav, bool HadSpeech, string Label) StopAndEncodeInternal()
    {
        WasapiCapture? cap;
        float[] data;
        int sr;
        bool hadSpeech;
        float floor;
        string label;

        lock (_recLock)
        {
            _recording = false;
            cap = _capture;
            _capture = null;
            data = [.. _samples];
            _samples.Clear();
            sr = _captureSr;
            hadSpeech = _speechStarted;
            floor = _noiseFloor;
            label = _deviceLabel;
        }
        DisposeCapture(cap);
        PlayMic(false);

        if (data.Length < 400) return (null, false, label);
        float peak = 0;
        for (int i = 0; i < data.Length; i++)
        {
            float a = Math.Abs(data[i]);
            if (a > peak) peak = a;
        }
        if (!hadSpeech && peak > Math.Max(0.008f, floor * 1.8f)) hadSpeech = true;
        return (EncodeMonoWav(data, sr), hadSpeech, label);
    }

    private static void DisposeCapture(WasapiCapture? cap)
    {
        if (cap == null) return;
        try { cap.StopRecording(); } catch { }
        try { cap.Dispose(); } catch { }
    }

    private static float[] ExtractMonoFloats(byte[] buffer, int bytesRecorded, WaveFormat fmt)
    {
        int ch = Math.Max(1, fmt.Channels);
        if (fmt.Encoding == WaveFormatEncoding.IeeeFloat || (fmt.Encoding == WaveFormatEncoding.Extensible && fmt.BitsPerSample == 32))
        {
            int frames = bytesRecorded / (4 * ch);
            var outArr = new float[frames];
            for (int f = 0; f < frames; f++)
            {
                float sum = 0;
                for (int c = 0; c < ch; c++)
                    sum += BitConverter.ToSingle(buffer, (f * ch + c) * 4);
                outArr[f] = sum / ch;
            }
            return outArr;
        }
        if (fmt.BitsPerSample == 16)
        {
            int frames = bytesRecorded / (2 * ch);
            var outArr = new float[frames];
            for (int f = 0; f < frames; f++)
            {
                float sum = 0;
                for (int c = 0; c < ch; c++)
                    sum += BitConverter.ToInt16(buffer, (f * ch + c) * 2) / 32768f;
                outArr[f] = sum / ch;
            }
            return outArr;
        }
        return [];
    }

    private static byte[] EncodeMonoWav(float[] src, int srcSr)
    {
        // DC offset removal + gentle high-pass (80Hz) to remove rumble while keeping crisp Turkish speech
        double mean = 0;
        for (int i = 0; i < src.Length; i++) mean += src[i];
        mean /= src.Length;

        float prevIn = 0, prevOut = 0;
        const float hpAlpha = 0.988f;
        float peak = 0;
        for (int i = 0; i < src.Length; i++)
        {
            float x = src[i] - (float)mean;
            float y = hpAlpha * (prevOut + x - prevIn);
            prevIn = x;
            prevOut = y;
            src[i] = y;
            float a = Math.Abs(y);
            if (a > peak) peak = a;
        }
        float gain = peak > 0.0015f ? Math.Min(8.5f, 0.85f / peak) : 1.0f;

        // Clean anti-aliased decimation to 24kHz (exact 2:1 boxcar avg from 48kHz -> zero aliasing on Turkish s/ş/ç/f/t!)
        const int targetSr = 24000;
        double ratio = (double)srcSr / targetSr;
        int newLen = Math.Max(1, (int)Math.Floor(src.Length / ratio));

        using var ms = new MemoryStream();
        using (var writer = new WaveFileWriter(ms, new WaveFormat(targetSr, 16, 1)))
        {
            var pcm = new byte[newLen * 2];
            for (int i = 0; i < newLen; i++)
            {
                int s0 = Math.Clamp((int)Math.Floor(i * ratio), 0, src.Length - 1);
                int s1 = Math.Clamp((int)Math.Floor((i + 1) * ratio), s0 + 1, src.Length);
                double sum = 0;
                for (int k = s0; k < s1; k++) sum += src[k];
                float val = (float)((sum / (s1 - s0)) * gain);
                short s16 = (short)Math.Clamp((int)Math.Round(val * 32767f), short.MinValue, short.MaxValue);
                pcm[i * 2] = (byte)(s16 & 0xFF);
                pcm[i * 2 + 1] = (byte)((s16 >> 8) & 0xFF);
            }
            writer.Write(pcm, 0, pcm.Length);
        }
        return ms.ToArray();
    }

    // --- Synthesized Retro Pixel SFX (Zero external audio files!) ---
    private record ToneNote(double FreqStart, double FreqEnd, double StartSec, double DurationSec, string Wave, double Gain);

    private void PlaySequence(ToneNote[] notes, bool ignoreMute = false)
    {
        if (!ignoreMute && !SfxEnabled) return;
        Task.Run(() =>
        {
            try
            {
                const int sr = 22050;
                double totalSec = notes.Max(n => n.StartSec + n.DurationSec) + 0.04;
                int totalSamples = (int)(totalSec * sr);
                var mix = new float[totalSamples];

                foreach (var n in notes)
                {
                    int startIdx = (int)(n.StartSec * sr);
                    int len = Math.Max(1, (int)(n.DurationSec * sr));
                    double phase = 0;
                    for (int i = 0; i < len && startIdx + i < totalSamples; i++)
                    {
                        double t = i / (double)len;
                        double freq = n.FreqStart + (n.FreqEnd - n.FreqStart) * t;
                        phase += 2.0 * Math.PI * freq / sr;
                        double raw = n.Wave switch
                        {
                            "square" => Math.Sin(phase) >= 0 ? 1.0 : -1.0,
                            "triangle" => (2.0 / Math.PI) * Math.Asin(Math.Sin(phase)),
                            _ => Math.Sin(phase),
                        };
                        double env = t < 0.08 ? t / 0.08 : Math.Pow(1.0 - t, 1.5);
                        mix[startIdx + i] += (float)(raw * n.Gain * env);
                    }
                }

                var pcm = new byte[totalSamples * 2];
                for (int i = 0; i < totalSamples; i++)
                {
                    short s = (short)Math.Clamp((int)(mix[i] * 32767f), short.MinValue, short.MaxValue);
                    pcm[i * 2] = (byte)(s & 0xFF);
                    pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
                }

                using var ms = new MemoryStream(pcm);
                using var rs = new RawSourceWaveStream(ms, new WaveFormat(sr, 16, 1));
                using var wo = new WaveOutEvent();
                wo.Init(rs);
                wo.Play();
                while (wo.PlaybackState == PlaybackState.Playing) Thread.Sleep(25);
            }
            catch { }
        });
    }

    public void PlayEat() => PlaySequence([
        new(260, 180, 0.00, 0.06, "triangle", 0.25),
        new(330, 210, 0.11, 0.06, "triangle", 0.25),
        new(440, 587, 0.22, 0.09, "square", 0.15),
    ]);

    public void PlayFull() => PlaySequence([
        new(240, 190, 0.00, 0.09, "triangle", 0.22),
        new(190, 150, 0.11, 0.12, "triangle", 0.20),
    ]);

    public void PlayLevelUp() => PlaySequence([
        new(523, 523, 0.00, 0.09, "square", 0.15),
        new(659, 659, 0.09, 0.09, "square", 0.15),
        new(784, 784, 0.18, 0.09, "square", 0.15),
        new(1046, 1046, 0.27, 0.09, "square", 0.15),
        new(1318, 1318, 0.36, 0.24, "square", 0.16),
    ]);

    public void PlayTimerDone() => PlaySequence([
        new(587.33, 587.33, 0.00, 0.48, "sine", 0.30),
        new(1174.66, 1174.66, 0.00, 0.24, "sine", 0.08),
        new(880.0, 880.0, 0.14, 0.56, "sine", 0.32),
        new(1174.66, 1174.66, 0.28, 0.72, "sine", 0.26),
    ], ignoreMute: true);

    public void PlayMic(bool starting) => PlaySequence([
        starting ? new(520, 740, 0.0, 0.06, "sine", 0.18) : new(660, 460, 0.0, 0.06, "sine", 0.16),
    ]);

    public void PlayPet(string reaction)
    {
        ToneNote[] notes = reaction switch
        {
            "hop" => [new(340, 720, 0.0, 0.11, "square", 0.14), new(520, 880, 0.13, 0.12, "square", 0.14)],
            "dance" => [new(523, 523, 0.0, 0.08, "square", 0.13), new(659, 659, 0.09, 0.08, "square", 0.13), new(784, 784, 0.18, 0.08, "square", 0.13), new(659, 659, 0.27, 0.11, "square", 0.14)],
            "wink" => [new(784, 784, 0.0, 0.06, "sine", 0.22), new(1175, 1175, 0.07, 0.11, "sine", 0.20)],
            "shy" => [new(440, 290, 0.0, 0.08, "triangle", 0.22), new(330, 490, 0.10, 0.09, "triangle", 0.20)],
            "party" => [new(523, 523, 0.0, 0.11, "square", 0.14), new(659, 659, 0.08, 0.11, "square", 0.14), new(784, 784, 0.16, 0.11, "square", 0.14), new(1046, 1046, 0.24, 0.14, "square", 0.15)],
            "eating" => [new(310, 310, 0.0, 0.06, "triangle", 0.18)],
            _ => [new(523, 523, 0.0, 0.08, "sine", 0.20), new(659, 659, 0.08, 0.10, "sine", 0.20), new(784, 784, 0.17, 0.13, "sine", 0.18)],
        };
        PlaySequence(notes);
    }

    // --- Native Windows Turkish TTS (WinRT OneCore Microsoft Tolga tr-TR -> SAPI5 fallback) ---
    public void StopSpeech()
    {
        lock (_ttsLock)
        {
            try { _ttsCts?.Cancel(); } catch { }
            try { _oneCoreOut?.Stop(); _oneCoreOut?.Dispose(); _oneCoreOut = null; } catch { }
            try { _tts?.SpeakAsyncCancelAll(); } catch { }
        }
    }

    public void Speak(string text, bool isVoiceReply = false, bool isAlert = false, bool force = false)
    {
        if (!force)
        {
            if (TtsMode == "off") return;
            if (TtsMode == "voice_only" && !isVoiceReply && !isAlert) return;
        }
        var clean = Regex.Replace(text ?? "", @"```[\s\S]*?```", " kod bloğu ");
        clean = Regex.Replace(clean, @"https?://\S+", "");
        clean = Regex.Replace(clean, @"[*_`#>~]", " ");
        clean = Regex.Replace(clean, @"[\uD800-\uDBFF][\uDC00-\uDFFF]|[\u2600-\u27BF]", " ");
        clean = Regex.Replace(clean, @"\s+", " ").Trim();
        if (clean.Length == 0) return;
        if (clean.Length > 240) clean = clean[..237] + "...";

        StopSpeech();
        var cts = new CancellationTokenSource();
        lock (_ttsLock) _ttsCts = cts;

        Task.Run(async () =>
        {
            if (await TrySpeakOneCoreTurkishAsync(clean, cts.Token)) return;
            if (cts.IsCancellationRequested) return;
            lock (_ttsLock)
            {
                try
                {
                    var tts = EnsureTts();
                    if (tts == null) return;
                    tts.SpeakAsyncCancelAll();
                    tts.SpeakAsync(clean);
                }
                catch { }
            }
        });
    }

    private async Task<bool> TrySpeakOneCoreTurkishAsync(string text, CancellationToken ct)
    {
        try
        {
            using var synth = new Windows.Media.SpeechSynthesis.SpeechSynthesizer();
            var trVoice = Windows.Media.SpeechSynthesis.SpeechSynthesizer.AllVoices
                .FirstOrDefault(v => v.Language.StartsWith("tr", StringComparison.OrdinalIgnoreCase));
            if (trVoice != null) synth.Voice = trVoice;
            using var stream = await synth.SynthesizeTextToStreamAsync(text);
            if (ct.IsCancellationRequested) return true;
            using var netStream = stream.AsStreamForRead();
            using var ms = new MemoryStream();
            await netStream.CopyToAsync(ms, ct);
            ms.Position = 0;

            using var reader = new WaveFileReader(ms);
            using var wo = new WaveOutEvent();
            lock (_ttsLock)
            {
                if (ct.IsCancellationRequested) return true;
                _oneCoreOut = wo;
            }
            wo.Init(reader);
            wo.Play();
            while (wo.PlaybackState == PlaybackState.Playing && !ct.IsCancellationRequested)
                await Task.Delay(30, ct);
            wo.Stop();
            lock (_ttsLock) { if (_oneCoreOut == wo) _oneCoreOut = null; }
            return true;
        }
        catch (OperationCanceledException) { return true; }
        catch { return false; }
    }

    public void Dispose()
    {
        CancelVoiceCapture();
        StopSpeech();
        try { _tts?.Dispose(); } catch { }
    }
}
