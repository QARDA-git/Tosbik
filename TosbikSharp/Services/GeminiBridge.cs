using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace TosbikSharp.Services;

public class PetConfigModel
{
    [JsonPropertyName("api_key")] public string ApiKey { get; set; } = "";
    [JsonPropertyName("model")] public string Model { get; set; } = GeminiBridge.DefaultModel;
    [JsonPropertyName("mic_device")] public string MicDevice { get; set; } = "";
    [JsonPropertyName("background_mode")] public bool BackgroundMode { get; set; } = true;
    [JsonPropertyName("perm_web")] public bool PermWeb { get; set; } = true;
    [JsonPropertyName("perm_apps")] public bool PermApps { get; set; } = true;
    [JsonPropertyName("perm_files")] public bool PermFiles { get; set; } = true;
    [JsonPropertyName("perm_system")] public bool PermSystem { get; set; } = true;
    [JsonPropertyName("perm_automation")] public bool PermAutomation { get; set; } = true;
    [JsonPropertyName("perm_vision")] public bool PermVision { get; set; } = true;
    [JsonPropertyName("visual_always")] public bool VisualAlways { get; set; } = false;
    [JsonPropertyName("max_visual_steps")] public int MaxVisualSteps { get; set; } = 18;
    [JsonPropertyName("tts_mode")] public string TtsMode { get; set; } = "voice_only";
    [JsonPropertyName("sfx_enabled")] public bool SfxEnabled { get; set; } = true;
    [JsonPropertyName("show_click_marker")] public bool ShowClickMarker { get; set; } = true;
}

public record BridgeEvent(string Type, string Text = "", string Name = "", bool Voice = false, bool Running = false);

public sealed class GeminiBridge
{
    public const string DefaultModel = "gemini-4-hydrogen";
    public const string FallbackModel = "gemini-3.5-flash-lite";
    public static readonly string[] AllowedModels =
    [
        "gemini-4-hydrogen",
        "gemini-4-neon",
        "gemini-4-argon",
        "gemini-4-carbon",
        "gemini-3.8-flash",
        "gemini-3.5-flash-lite",
    ];

    private static readonly HashSet<string> ComputerUseActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "click", "double_click", "triple_click", "middle_click", "right_click",
        "mouse_down", "mouse_up", "move", "type", "drag_and_drop", "wait",
        "press_key", "key_down", "key_up", "hotkey", "take_screenshot", "scroll"
    };

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(40) };

    private readonly Action<BridgeEvent> _onEvent;
    private readonly MemoryAndRoutinesManager _memory;
    private readonly ActionAuditLogger _audit;
    private readonly DesktopTools _tools;
    private readonly object _lock = new();
    private readonly List<(string Role, string Text)> _history = [];

    private CancellationTokenSource? _cts;
    private bool _busy;
    private bool _visualRunning;
    private string _activeModel = DefaultModel;
    private string _activePetName = "Tosbik";

    public PetConfigModel Config { get; private set; }
    public bool IsBusy { get { lock (_lock) return _busy; } }
    public bool IsVisualRunning => _visualRunning;
    public DesktopTools Tools => _tools;

    public GeminiBridge(
        Action<BridgeEvent> onEvent,
        MemoryAndRoutinesManager memory,
        ActionAuditLogger audit,
        Func<IntPtr>? getUserHwnd = null)
    {
        _onEvent = onEvent;
        _memory = memory;
        _audit = audit;
        Config = LoadConfig();
        _tools = new DesktopTools(
            getPerms: GetPermissions,
            memory: _memory,
            audit: _audit,
            onToolEvent: (name, summary) => _onEvent(new("tool", summary, name)),
            onInspectScreen: InspectScreenAsync,
            onVisualControl: (goal, maxSteps, ct) => RunVisualComputerAgentAsync(goal, null, maxSteps, _activePetName, ct),
            getUserHwnd: getUserHwnd);
    }

    private PetConfigModel LoadConfig()
    {
        var cfg = new PetConfigModel();
        if (!File.Exists(AppPaths.ConfigFile)) return cfg;
        try
        {
            var loaded = JsonSerializer.Deserialize<PetConfigModel>(File.ReadAllText(AppPaths.ConfigFile));
            if (loaded != null)
            {
                if (!AllowedModels.Contains(loaded.Model)) loaded.Model = DefaultModel;
                if (loaded.TtsMode is not ("off" or "voice_only" or "always")) loaded.TtsMode = "voice_only";
                loaded.MaxVisualSteps = Math.Clamp(loaded.MaxVisualSteps, 5, 35);
                return loaded;
            }
        }
        catch { }
        return cfg;
    }

    public void SaveConfig()
    {
        lock (_lock)
        {
            try
            {
                File.WriteAllText(AppPaths.ConfigFile, JsonSerializer.Serialize(Config, JsonOpts), Encoding.UTF8);
            }
            catch { }
        }
    }

    public string GetEffectiveApiKey()
    {
        if (!string.IsNullOrWhiteSpace(Config.ApiKey)) return Config.ApiKey.Trim();
        return (Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? Environment.GetEnvironmentVariable("GOOGLE_API_KEY") ?? "").Trim();
    }

    public Dictionary<string, bool> GetPermissions() => new()
    {
        ["perm_web"] = Config.PermWeb,
        ["perm_apps"] = Config.PermApps,
        ["perm_files"] = Config.PermFiles,
        ["perm_system"] = Config.PermSystem,
        ["perm_automation"] = Config.PermAutomation,
        ["perm_vision"] = Config.PermVision,
        ["background_mode"] = Config.BackgroundMode && !_visualRunning,
    };

    public (bool Ok, string Error) SendMessage(string prompt, string petName = "Tosbik", bool forceVisual = false)
    {
        prompt = (prompt ?? "").Trim();
        if (prompt.Length == 0) return (false, "Boş mesaj gönderilemez.");
        return DispatchWorker(prompt, null, petName, forceVisual);
    }

    public (bool Ok, string Error) SendVoiceCommand(byte[] audioWav, string petName = "Tosbik", bool forceVisual = false)
    {
        if (audioWav == null || audioWav.Length < 400)
            return (false, "Ses kaydı çok kısa, lütfen tekrar konuş.");
        return DispatchWorker(null, audioWav, petName, forceVisual);
    }

    private (bool Ok, string Error) DispatchWorker(string? prompt, byte[]? audioWav, string petName, bool forceVisual)
    {
        string apiKey = GetEffectiveApiKey();
        if (string.IsNullOrEmpty(apiKey))
            return (false, "Gemini API anahtarı gerekli. Sağdaki ⚙ simgesinden anahtarını ekle.");

        CancellationToken ct;
        lock (_lock)
        {
            if (_busy) return (false, "Önceki komut işleniyor...");
            _busy = true;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            ct = _cts.Token;
        }

        Task.Run(() => RunWorkerAsync(prompt, audioWav, apiKey, petName, forceVisual, ct));
        return (true, "");
    }

    public void CancelCurrent()
    {
        lock (_lock) { try { _cts?.Cancel(); } catch { } }
    }

    public void ResetSession()
    {
        CancelCurrent();
        lock (_lock) _history.Clear();
    }

    private static bool IsTransientRetryable(string err) =>
        err.Contains("429") || err.Contains("RESOURCE_EXHAUSTED") ||
        err.Contains("500") || err.Contains("INTERNAL") ||
        err.Contains("503") || err.Contains("504") ||
        err.Contains("404") || err.Contains("NOT_FOUND") ||
        err.Contains("UNAVAILABLE") || err.Contains("DEADLINE_EXCEEDED") ||
        err.Contains("Timeout", StringComparison.OrdinalIgnoreCase);

    private async Task<JsonDocument> PostGeminiJsonAsync(string url, JsonObject body, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        using var resp = await Http.SendAsync(req, ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)resp.StatusCode}: {text[..Math.Min(400, text.Length)]}");
        return JsonDocument.Parse(text);
    }

    private async Task<string> InspectScreenAsync(string question, CancellationToken ct)
    {
        ScreenController.CheckAbort(ct);
        var (jpg, w, h) = ScreenController.CaptureScreenJpeg(1440, 78);
        string active = SystemWin.GetActiveWindowTitle();
        string apiKey = GetEffectiveApiKey();

        async Task<string> Ask(string model)
        {
            var body = new JsonObject
            {
                ["systemInstruction"] = new JsonObject
                {
                    ["parts"] = new JsonArray
                    {
                        new JsonObject { ["text"] = "Kullanıcının Windows bilgisayar ekran görüntüsünü inceliyorsun. Küçük yeşil piksel kaplumbağa widget'ını (Tosbik) sadece sorulursa dikkate al. Kısa, net ve doğal Türkçe yanıt ver." }
                    }
                },
                ["contents"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["role"] = "user",
                        ["parts"] = new JsonArray
                        {
                            new JsonObject { ["inlineData"] = new JsonObject { ["mimeType"] = "image/jpeg", ["data"] = Convert.ToBase64String(jpg) } },
                            new JsonObject { ["text"] = $"Ekran ({w}x{h}, aktif pencere: {(active.Length > 0 ? active : "-")}). Soru: {question}" }
                        }
                    }
                }
            };
            if (model.StartsWith("gemini-4-", StringComparison.OrdinalIgnoreCase))
                body["generationConfig"] = new JsonObject { ["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = "LOW" } };

            string url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={Uri.EscapeDataString(apiKey)}";
            using var doc = await PostGeminiJsonAsync(url, body, ct);
            return ExtractGenerateContentText(doc.RootElement) ?? "Ekran incelendi.";
        }

        try { return await Ask(_activeModel); }
        catch (Exception ex) when (_activeModel != FallbackModel && IsTransientRetryable(ex.Message))
        {
            return await Ask(FallbackModel);
        }
    }

    private static string? ExtractGenerateContentText(JsonElement root)
    {
        if (!root.TryGetProperty("candidates", out var cands) || cands.GetArrayLength() == 0) return null;
        var c0 = cands[0];
        if (!c0.TryGetProperty("content", out var content) || !content.TryGetProperty("parts", out var parts)) return null;
        var sb = new StringBuilder();
        foreach (var p in parts.EnumerateArray())
        {
            if (p.TryGetProperty("thought", out var th) && th.ValueKind == JsonValueKind.True) continue;
            if (p.TryGetProperty("text", out var t)) sb.Append(t.GetString());
        }
        var res = sb.ToString().Trim();
        return res.Length > 0 ? res : null;
    }

    private static List<(string Name, string CallId, JsonElement Args)> ExtractFunctionCalls(JsonElement root)
    {
        var list = new List<(string, string, JsonElement)>();
        if (!root.TryGetProperty("candidates", out var cands) || cands.GetArrayLength() == 0) return list;
        if (!cands[0].TryGetProperty("content", out var content) || !content.TryGetProperty("parts", out var parts)) return list;
        foreach (var p in parts.EnumerateArray())
        {
            if (p.TryGetProperty("functionCall", out var fc))
            {
                string name = fc.TryGetProperty("name", out var ne) ? (ne.GetString() ?? "") : "";
                string cid = fc.TryGetProperty("id", out var ie) ? (ie.GetString() ?? "") : "";
                var args = fc.TryGetProperty("args", out var ae) ? ae.Clone() : JsonDocument.Parse("{}").RootElement;
                if (name.Length > 0) list.Add((name, cid, args));
            }
        }
        return list;
    }

    private async Task<string> CallModelWithToolsAsync(string apiKey, string model, JsonArray contents, string systemInstruction, CancellationToken ct)
    {
        var toolDecls = _tools.BuildToolDeclarations(includeVision: true);
        var convo = (JsonArray)contents.DeepClone();
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={Uri.EscapeDataString(apiKey)}";

        for (int step = 0; step < 8; step++)
        {
            ScreenController.CheckAbort(ct);
            var body = new JsonObject
            {
                ["systemInstruction"] = new JsonObject
                {
                    ["parts"] = new JsonArray { new JsonObject { ["text"] = systemInstruction } }
                },
                ["contents"] = (JsonArray)convo.DeepClone(),
                ["tools"] = new JsonArray { new JsonObject { ["functionDeclarations"] = (JsonArray)toolDecls.DeepClone() } },
            };
            if (model.StartsWith("gemini-4-", StringComparison.OrdinalIgnoreCase))
                body["generationConfig"] = new JsonObject { ["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = "LOW" } };

            using var doc = await PostGeminiJsonAsync(url, body, ct);
            var fcalls = ExtractFunctionCalls(doc.RootElement);
            if (fcalls.Count == 0)
                return ExtractGenerateContentText(doc.RootElement) ?? "";

            // Append raw model turn preserving thought signatures if present
            if (doc.RootElement.TryGetProperty("candidates", out var cands) && cands.GetArrayLength() > 0 &&
                cands[0].TryGetProperty("content", out var modelContent))
            {
                convo.Add(JsonNode.Parse(modelContent.GetRawText()));
            }

            // Order visual control last if chained with setup tool
            var ordered = fcalls.OrderBy(fc => fc.Name == "control_screen_visually" ? 1 : 0).ToList();
            var respParts = new JsonArray();
            string? visualFinal = null;
            bool didSetupLaunch = false;

            foreach (var (fname, cid, fargs) in ordered)
            {
                ScreenController.CheckAbort(ct);
                if (fname == "control_screen_visually" && didSetupLaunch)
                    await Task.Delay(1100, ct);

                string resultStr;
                try { resultStr = await _tools.InvokeToolAsync(fname, fargs, ct); }
                catch (AgentAbortedException) { throw; }
                catch (Exception ex) { resultStr = $"Araç hatası ({fname}): {ex.Message}"; }

                if (fname is "open_app" or "open_url" or "youtube_search" or "google_search")
                    didSetupLaunch = true;
                if (fname == "control_screen_visually")
                    visualFinal = resultStr;

                var fnRespObj = new JsonObject
                {
                    ["name"] = fname,
                    ["response"] = new JsonObject { ["result"] = resultStr },
                };
                if (!string.IsNullOrEmpty(cid)) fnRespObj["id"] = cid;
                respParts.Add(new JsonObject { ["functionResponse"] = fnRespObj });
            }

            if (visualFinal != null) return visualFinal;
            convo.Add(new JsonObject { ["role"] = "user", ["parts"] = respParts });
        }
        return "Tamamlandı! 🐢";
    }

    private static string ExtractInteractionText(JsonElement root)
    {
        if (root.TryGetProperty("output_text", out var ot) && !string.IsNullOrWhiteSpace(ot.GetString()))
            return ot.GetString()!.Trim();
        var sb = new StringBuilder();
        if (root.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array)
        {
            foreach (var step in steps.EnumerateArray())
            {
                if (step.TryGetProperty("type", out var st) && st.GetString() == "model_output" &&
                    step.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
                {
                    foreach (var blk in content.EnumerateArray())
                    {
                        if (blk.TryGetProperty("type", out var bt) && bt.GetString() == "text" &&
                            blk.TryGetProperty("text", out var tx))
                        {
                            var s = tx.GetString();
                            if (!string.IsNullOrWhiteSpace(s))
                            {
                                if (sb.Length > 0) sb.Append(' ');
                                sb.Append(s.Trim());
                            }
                        }
                    }
                }
            }
        }
        return sb.ToString().Trim();
    }

    private async Task<string> RunVisualComputerAgentAsync(string? goal, byte[]? audioWav, int maxSteps, string petName, CancellationToken ct)
    {
        _visualRunning = true;
        _onEvent(new("visual_state", Running: true));
        string apiKey = GetEffectiveApiKey();
        string endpoint = $"https://generativelanguage.googleapis.com/v1beta/interactions?key={Uri.EscapeDataString(apiKey)}";

        try
        {
            ScreenController.CheckAbort(ct);
            _onEvent(new("status", "👁 Ekran görüntüsü alınıyor..."));
            var (jpg, physW, physH) = ScreenController.CaptureScreenJpeg(1280, 74);
            string activeWin = SystemWin.GetActiveWindowTitle();
            var (spotState, spotTitle) = ScreenController.GetSpotifyPlaybackStatus();
            string spotLine = spotState.Length > 0
                ? $"\nSpotify durumu: {(spotState == "playing" ? "ŞU AN ÇALIYOR: " + spotTitle : "Açık (duraklatıldı)")}"
                : "";

            var toolsArr = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "computer_use",
                    ["environment"] = "desktop",
                }
            };
            foreach (var h in _tools.BuildVisualHelperTools()) toolsArr.Add(h?.DeepClone());

            string memCtx = _memory.BuildPromptContext();
            string sysInst =
                $"Sen {petName} içinde çalışan tam yetkili Windows 11 görsel masaüstü ajanısın. Ekran {physW}x{physH} piksel. " +
                "Küçük yeşil piksel kaplumbağa penceresi (Tosbik) senin kendi pencerendir; istenmedikçe ona tıklama. " +
                "Spotify'da şarkı çalmak için `spotify_open_search` ile arayıp Play (▶) butonuna tek tıkla veya şarkı satırına double_click yap; " +
                "spotify_status 'ŞU AN ÇALIYOR' gösteriyorsa hemen bitir. " +
                (memCtx.Length > 0 ? memCtx + " " : "") +
                "Görev bitince tek cümlelik sade, samimi Türkçe yanıt ver; teknik kontrol ifadeleri kullanma.";

            var initialInput = new JsonArray();
            if (audioWav != null)
            {
                initialInput.Add(new JsonObject { ["type"] = "audio", ["data"] = Convert.ToBase64String(audioWav), ["mime_type"] = "audio/wav" });
                initialInput.Add(new JsonObject { ["type"] = "text", ["text"] = $"Bu ses kaydı TÜRKÇE (tr-TR) bir konuşmadır. Önce Türkçe komutu dikkatle anla ve ekrandaki duruma göre (Aktif pencere: {activeWin}{spotLine}) tamamla. Son yanıtının en başına mutlaka `[DUYULAN: duyduğun kısa Türkçe cümle]` yazıp alt satıra kısa samimi yanıtını yaz. Gerçekten konuşma yoksa sadece 'Seni duyamadım, tekrar söyler misin?' yaz." });
            }
            else
            {
                initialInput.Add(new JsonObject { ["type"] = "text", ["text"] = $"Görev: {goal}\nAktif pencere: {activeWin}{spotLine}" });
            }
            initialInput.Add(new JsonObject { ["type"] = "image", ["data"] = Convert.ToBase64String(jpg), ["mime_type"] = "image/jpeg" });

            string activeVisModel = _activeModel;
            JsonObject MakeBody(string m, JsonArray inputArr, string? prevId)
            {
                var o = new JsonObject
                {
                    ["model"] = m,
                    ["input"] = inputArr,
                    ["tools"] = (JsonArray)toolsArr.DeepClone(),
                };
                if (prevId == null) o["system_instruction"] = sysInst;
                else o["previous_interaction_id"] = prevId;
                if (m.StartsWith("gemini-4-", StringComparison.OrdinalIgnoreCase))
                    o["generation_config"] = new JsonObject { ["thinking_level"] = "low" };
                return o;
            }

            JsonDocument interactionDoc;
            try
            {
                interactionDoc = await PostGeminiJsonAsync(endpoint, MakeBody(activeVisModel, initialInput, null), ct);
            }
            catch (Exception ex) when (activeVisModel != FallbackModel && IsTransientRetryable(ex.Message))
            {
                activeVisModel = FallbackModel;
                interactionDoc = await PostGeminiJsonAsync(endpoint, MakeBody(activeVisModel, initialInput, null), ct);
            }

            string lastSpotState = spotState;
            string lastSpotTitle = spotTitle;
            string notifiedTitle = "";

            for (int stepIdx = 1; stepIdx <= maxSteps; stepIdx++)
            {
                ScreenController.CheckAbort(ct);
                using var curDoc = interactionDoc;
                var root = curDoc.RootElement;
                string interactionId = root.TryGetProperty("id", out var idEl) ? (idEl.GetString() ?? "") : "";

                var fcalls = new List<(string Name, string CallId, JsonElement Args)>();
                if (root.TryGetProperty("steps", out var stepsEl) && stepsEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var s in stepsEl.EnumerateArray())
                    {
                        if (s.TryGetProperty("type", out var te) && te.GetString() == "function_call")
                        {
                            string fn = s.TryGetProperty("name", out var ne) ? (ne.GetString() ?? "") : "";
                            string cid = s.TryGetProperty("id", out var ce) ? (ce.GetString() ?? "") : "";
                            var a = s.TryGetProperty("arguments", out var ae) ? ae.Clone() : JsonDocument.Parse("{}").RootElement;
                            if (fn.Length > 0) fcalls.Add((fn, cid, a));
                        }
                    }
                }

                if (fcalls.Count == 0)
                {
                    var extracted = ExtractInteractionText(root);
                    return string.IsNullOrWhiteSpace(extracted) ? "Tamamdır! 🐢" : extracted;
                }

                if (notifiedTitle.Length > 0)
                {
                    var (cs, ctitle) = ScreenController.GetSpotifyPlaybackStatus();
                    if (cs == "playing" && ctitle == notifiedTitle)
                        return $"Spotify'da **{ctitle}** çalmaya başladı! 🎵";
                    notifiedTitle = "";
                }

                var execResults = new List<(string Name, string CallId, Dictionary<string, object> Res)>();
                bool openedApp = false;

                foreach (var (fname, cid, fargs) in fcalls)
                {
                    ScreenController.CheckAbort(ct);
                    string intent = fargs.TryGetProperty("intent", out var ie) ? (ie.GetString() ?? fname) : fname;
                    _onEvent(new("status", $"👁 {stepIdx}/{maxSteps}: {intent[..Math.Min(36, intent.Length)]}"));

                    Dictionary<string, object> res;
                    if (ComputerUseActions.Contains(fname))
                    {
                        res = ScreenController.ExecuteComputerAction(fname, fargs, physW, physH, ct);
                        _audit.Log("visual", fname, intent, "ok");
                    }
                    else
                    {
                        var rStr = await _tools.InvokeToolAsync(fname, fargs, ct);
                        res = new() { ["result"] = rStr };
                        if (fname is "open_app" or "open_url" or "youtube_search" or "spotify_open_search") openedApp = true;
                    }
                    execResults.Add((fname, cid, res));
                }

                await Task.Delay(openedApp ? 1100 : 550, ct);
                ScreenController.CheckAbort(ct);

                (jpg, physW, physH) = ScreenController.CaptureScreenJpeg(1280, 74);
                activeWin = SystemWin.GetActiveWindowTitle();
                (spotState, spotTitle) = ScreenController.GetSpotifyPlaybackStatus();

                string note = "";
                if (spotState == "playing" && (lastSpotState != "playing" || spotTitle != lastSpotTitle))
                {
                    notifiedTitle = spotTitle;
                    note = $"Spotify ŞU AN ÇALIYOR: '{spotTitle}'. İstenen şarkıysa görevi HEMEN bitir!";
                }
                lastSpotState = spotState;
                lastSpotTitle = spotTitle;

                var fnResponses = new JsonArray();
                string b64 = Convert.ToBase64String(jpg);
                foreach (var (fname, cid, res) in execResults)
                {
                    res["active_window"] = activeWin;
                    if (spotState.Length > 0)
                        res["spotify_status"] = spotState == "playing" ? $"ŞU AN ÇALIYOR: {spotTitle}" : "Açık (duraklatıldı)";
                    if (note.Length > 0) res["note"] = note;

                    fnResponses.Add(new JsonObject
                    {
                        ["type"] = "function_result",
                        ["name"] = fname,
                        ["call_id"] = cid,
                        ["result"] = new JsonArray
                        {
                            new JsonObject { ["type"] = "text", ["text"] = JsonSerializer.Serialize(res) },
                            new JsonObject { ["type"] = "image", ["data"] = b64, ["mime_type"] = "image/jpeg" },
                        }
                    });
                }

                interactionDoc = await PostGeminiJsonAsync(endpoint, MakeBody(activeVisModel, fnResponses, interactionId), ct);
            }

            interactionDoc.Dispose();
            return $"Maksimum görsel adım sınırına ({maxSteps}) ulaşıldı. 🐢";
        }
        finally
        {
            _visualRunning = false;
            _onEvent(new("visual_state", Running: false));
        }
    }

    private async Task RunWorkerAsync(string? prompt, byte[]? audioWav, string apiKey, string petName, bool forceVisual, CancellationToken ct)
    {
        bool isVoice = audioWav != null;
        _onEvent(new("start", Voice: isVoice));
        _onEvent(new("status", isVoice ? "Dinledim, bakıyorum..." : "Bakıyorum..."));

        try
        {
            _activeModel = string.IsNullOrWhiteSpace(Config.Model) ? DefaultModel : Config.Model;
            _activePetName = petName;
            var perms = GetPermissions();
            bool useDirectVisual = (forceVisual || Config.VisualAlways) && perms["perm_vision"];

            string replyText;
            if (useDirectVisual)
            {
                replyText = await RunVisualComputerAgentAsync(prompt, audioWav, Config.MaxVisualSteps, petName, ct);
            }
            else
            {
                string memCtx = _memory.BuildPromptContext();
                string bgRule = perms["background_mode"]
                    ? " ARKA PLAN KURALI: Uygulama/oyun açma (open_app), site/Google (open_url/google_search), YouTube video oynatma (youtube_play), Spotify şarkı oynatma (spotify_play_track), medya/ses/parlaklık, dosya/not/pano/PowerShell/hafıza/rutin işlerini HER ZAMAN doğrudan hızlı araçlarla yap (`bring_to_front=false`, `open_window=false`). Sadece uygulama/site açmak için ASLA `control_screen_visually` çağırma!"
                    : "";

                string systemInstruction =
                    $"Sen {petName} adlı piksel masaüstü kaplumbağasının içinde çalışan hızlı ve samimi Türkçe bilgisayar asistanısın." +
                    bgRule +
                    (memCtx.Length > 0 ? " " + memCtx : "") +
                    " ÖNEMLİ MEDYA VE OYUN KURALLARI: " +
                    "1) Kullanıcı belirli bir video veya şarkıyı YouTube'da aç/çal derse ASLA `youtube_search` kullanma — DOĞRUDAN videoyu başlatan `youtube_play(query)` aracını çağır! `youtube_search` sadece 'ara/listele' derse kullanılır. " +
                    "2) Kullanıcı Spotify'da belirli bir şarkı çal derse `spotify_play_track(query)` çağır. Eğer bu araç şarkının henüz çalmaya başlamadığını dönerse ve ekran iznin açıksa, şarkıyı başlatmak için `control_screen_visually` çağır. " +
                    "3) Masaüstündeki oyun veya uygulamaları açarken `open_app(app_name)` çağır; bulunamazsa önce `list_installed_apps` ile tam adını görüp tekrar `open_app` çağır. " +
                    "4) Ekranda ne olduğunu sorarsa `inspect_screen` çağır. " +
                    "KONUŞMA TARZI: Cevapların kısa, sade, doğal ve içten Türkçe olsun (genelde tek kısa cümle). " +
                    "'Arka planda açtım', 'işini bölmedim', 'bilgisayarını kontrol ettim', 'aracı çalıştırdım' gibi teknik/mekanik ifadeler ASLA kullanma. " +
                    "Örnekler: 'Spotify hazır, keyifli dinlemeler! 🎵', 'YouTube'da açtım!', 'Notunu masaüstüne bıraktım 🐢', 'Sesi biraz kıstım.'.";

                var contents = new JsonArray();
                List<(string Role, string Text)> histSnap;
                lock (_lock) histSnap = _history.TakeLast(14).ToList();
                foreach (var (r, t) in histSnap)
                {
                    contents.Add(new JsonObject
                    {
                        ["role"] = r == "user" ? "user" : "model",
                        ["parts"] = new JsonArray { new JsonObject { ["text"] = t } }
                    });
                }

                if (isVoice && audioWav != null)
                {
                    contents.Add(new JsonObject
                    {
                        ["role"] = "user",
                        ["parts"] = new JsonArray
                        {
                            new JsonObject { ["inlineData"] = new JsonObject { ["mimeType"] = "audio/wav", ["data"] = Convert.ToBase64String(audioWav) } },
                            new JsonObject { ["text"] = "Bu ses kaydı TÜRKÇE (tr-TR) bir konuşmadır. Sesi kesinlikle Türkçe olarak dinle ve anla (sadece Spotify, YouTube, Chrome gibi özel isimler yabancı olabilir). Gerekli aracı hemen çalıştır. Son metin yanıtının en başına mutlaka `[DUYULAN: duyduğun kısa Türkçe cümle]` etiketini koy, alt satıra ise kısa ve samimi Türkçe yanıtını yaz. Eğer gerçekten konuşma duyulmuyorsa sadece 'Seni duyamadım, tekrar söyler misin?' yaz." }
                        }
                    });
                }
                else
                {
                    contents.Add(new JsonObject
                    {
                        ["role"] = "user",
                        ["parts"] = new JsonArray { new JsonObject { ["text"] = prompt ?? "" } }
                    });
                }

                try
                {
                    replyText = await CallModelWithToolsAsync(apiKey, _activeModel, contents, systemInstruction, ct);
                }
                catch (AgentAbortedException) { throw; }
                catch (Exception ex) when (_activeModel != FallbackModel && IsTransientRetryable(ex.Message))
                {
                    _onEvent(new("status", $"{FallbackModel} ile devam ediliyor..."));
                    _activeModel = FallbackModel;
                    replyText = await CallModelWithToolsAsync(apiKey, FallbackModel, contents, systemInstruction, ct);
                }
            }

            if (ct.IsCancellationRequested)
            {
                _onEvent(new("token", "⏹ Durduruldu."));
                return;
            }

            var rawReply = string.IsNullOrWhiteSpace(replyText) ? "Tamamdır! 🐢" : replyText.Trim();
            string heardText = "";
            string finalReply = rawReply;
            if (isVoice)
            {
                var m = System.Text.RegularExpressions.Regex.Match(rawReply, @"^\s*\[DUYULAN\s*:\s*([^\]]+)\]\s*", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    heardText = m.Groups[1].Value.Trim();
                    finalReply = rawReply[m.Length..].Trim();
                    if (string.IsNullOrWhiteSpace(finalReply)) finalReply = "Tamamdır! 🐢";
                    if (heardText.Length > 0) _onEvent(new("transcript", heardText));
                }
            }
            _onEvent(new("token", finalReply, Voice: isVoice));
            lock (_lock)
            {
                _history.Add(("user", isVoice ? (heardText.Length > 0 ? $"[🎤 {heardText}]" : "[🎤 Sesli Komut]") : (prompt ?? "")));
                _history.Add(("model", finalReply));
            }
        }
        catch (OperationCanceledException)
        {
            _onEvent(new("token", "⏹ Durduruldu."));
        }
        catch (AgentAbortedException aex)
        {
            _onEvent(new("token", $"⏹ {aex.Message}"));
        }
        catch (Exception ex)
        {
            string err = ex.Message;
            if (err.Contains("API_KEY_INVALID") || err.Contains("API key not valid"))
                err = "Gemini API anahtarı geçersiz görünüyor. Ayarlardan (⚙) kontrol et.";
            else if (err.Contains("429") || err.Contains("RESOURCE_EXHAUSTED"))
                err = "Seçili modelde kota sınırına ulaşıldı (429).";
            else if (err.Contains("403"))
                err = "API anahtarı yetkisiz (403).";
            _onEvent(new("error", err));
        }
        finally
        {
            lock (_lock) _busy = false;
            _onEvent(new("done"));
        }
    }
}
