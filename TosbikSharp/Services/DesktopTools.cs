using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using Microsoft.Win32;
using NAudio.CoreAudioApi;

namespace TosbikSharp.Services;

public sealed class DesktopTools
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
    })
    { Timeout = TimeSpan.FromSeconds(10) };

    static DesktopTools()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36");
        Http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("tr-TR,tr;q=0.9,en;q=0.8");
    }

    private static readonly Dictionary<string, string> SiteAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["youtube"] = "https://www.youtube.com",
        ["google"] = "https://www.google.com",
        ["gmail"] = "https://mail.google.com",
        ["mail"] = "https://mail.google.com",
        ["github"] = "https://github.com",
        ["chatgpt"] = "https://chatgpt.com",
        ["gemini"] = "https://gemini.google.com",
        ["spotify"] = "https://open.spotify.com",
        ["whatsapp"] = "https://web.whatsapp.com",
        ["instagram"] = "https://www.instagram.com",
        ["twitter"] = "https://x.com",
        ["x"] = "https://x.com",
        ["netflix"] = "https://www.netflix.com",
        ["twitch"] = "https://www.twitch.tv",
        ["reddit"] = "https://www.reddit.com",
        ["linkedin"] = "https://www.linkedin.com",
        ["wikipedia"] = "https://tr.wikipedia.org",
        ["vikipedi"] = "https://tr.wikipedia.org",
        ["haritalar"] = "https://maps.google.com",
        ["maps"] = "https://maps.google.com",
        ["translate"] = "https://translate.google.com",
        ["çeviri"] = "https://translate.google.com",
        ["ceviri"] = "https://translate.google.com",
        ["drive"] = "https://drive.google.com",
    };

    private static readonly Dictionary<string, string> AppAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["not defteri"] = "notepad",
        ["notdefteri"] = "notepad",
        ["hesap makinesi"] = "calc",
        ["hesap"] = "calc",
        ["dosya gezgini"] = "explorer",
        ["dosyalar"] = "explorer",
        ["komut istemi"] = "cmd",
        ["görev yöneticisi"] = "taskmgr",
        ["gorev yoneticisi"] = "taskmgr",
        ["ayarlar"] = "ms-settings:",
        ["settings"] = "ms-settings:",
        ["google chrome"] = "chrome",
        ["microsoft edge"] = "msedge",
        ["edge"] = "msedge",
        ["visual studio code"] = "code",
        ["vs code"] = "code",
        ["vscode"] = "code",
        ["dc"] = "discord",
        ["lol"] = "league of legends",
        ["league"] = "league of legends",
        ["fc 26"] = "ea sports fc 26",
        ["fc26"] = "ea sports fc 26",
        ["fifa"] = "ea sports fc 26",
        ["fifa 26"] = "ea sports fc 26",
        ["fm 24"] = "football manager 2024",
        ["fm24"] = "football manager 2024",
        ["football manager"] = "football manager 2024",
        ["l4d2"] = "left 4 dead 2",
        ["l4d"] = "left 4 dead 2",
        ["left 4 dead"] = "left 4 dead 2",
        ["batman"] = "batman arkham city",
        ["epic"] = "epic games launcher",
        ["epic games"] = "epic games launcher",
        ["riot"] = "riot client",
        ["pycharm"] = "pycharm",
        ["notepad++"] = "notepad++",
        ["notepad plus"] = "notepad++",
        ["nvidia"] = "nvidia app",
        ["virtualbox"] = "oracle virtualbox",
        ["modrinth"] = "modrinth app",
    };

    private static readonly Dictionary<string, string> CloseAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["not defteri"] = "notepad",
        ["notdefteri"] = "notepad",
        ["hesap makinesi"] = "CalculatorApp",
        ["google chrome"] = "chrome",
        ["microsoft edge"] = "msedge",
        ["edge"] = "msedge",
        ["vs code"] = "Code",
        ["vscode"] = "Code",
        ["dc"] = "Discord",
        ["lol"] = "LeagueClient",
        ["league of legends"] = "LeagueClient",
        ["fc 26"] = "FC26",
        ["fc26"] = "FC26",
        ["fifa"] = "FC26",
        ["epic games"] = "EpicGamesLauncher",
    };

    private static readonly Dictionary<string, string> DirectExes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["notepad"] = "notepad.exe",
        ["calc"] = "calc.exe",
        ["calculator"] = "calc.exe",
        ["paint"] = "mspaint.exe",
        ["explorer"] = "explorer.exe",
        ["cmd"] = "cmd.exe",
        ["powershell"] = "powershell.exe",
        ["terminal"] = "wt.exe",
        ["taskmgr"] = "taskmgr.exe",
        ["chrome"] = "chrome.exe",
        ["msedge"] = "msedge.exe",
        ["brave"] = "brave.exe",
        ["firefox"] = "firefox.exe",
        ["code"] = "code.cmd",
        ["word"] = "winword.exe",
        ["excel"] = "excel.exe",
        ["powerpoint"] = "powerpnt.exe",
    };

    private static readonly Dictionary<string, byte> MediaVk = new(StringComparer.OrdinalIgnoreCase)
    {
        ["play_pause"] = 0xB3,
        ["stop"] = 0xB2,
        ["next"] = 0xB0,
        ["previous"] = 0xB1,
        ["volume_up"] = 0xAF,
        ["volume_down"] = 0xAE,
        ["mute"] = 0xAD,
    };

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCTW
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperationW(ref SHFILEOPSTRUCTW lpFileOp);

    private readonly Func<Dictionary<string, bool>> _getPerms;
    private readonly Action<string, string>? _onToolEvent;
    private readonly Func<string, CancellationToken, Task<string>>? _onInspectScreen;
    private readonly Func<string, int, CancellationToken, Task<string>>? _onVisualControl;
    private readonly MemoryAndRoutinesManager _memory;
    private readonly ActionAuditLogger _audit;
    private readonly Func<IntPtr>? _getUserHwnd;

    private readonly object _catalogLock = new();
    private List<(string Name, string AppId)> _startApps = [];
    private bool _catalogLoaded;

    public DesktopTools(
        Func<Dictionary<string, bool>> getPerms,
        MemoryAndRoutinesManager memory,
        ActionAuditLogger audit,
        Action<string, string>? onToolEvent = null,
        Func<string, CancellationToken, Task<string>>? onInspectScreen = null,
        Func<string, int, CancellationToken, Task<string>>? onVisualControl = null,
        Func<IntPtr>? getUserHwnd = null)
    {
        _getPerms = getPerms;
        _memory = memory;
        _audit = audit;
        _onToolEvent = onToolEvent;
        _onInspectScreen = onInspectScreen;
        _onVisualControl = onVisualControl;
        _getUserHwnd = getUserHwnd;

        Task.Run(WarmStartAppsCatalog);
    }

    private bool HasPerm(string key) => _getPerms().TryGetValue(key, out var v) && v;
    private bool IsBgMode() => !_getPerms().TryGetValue("background_mode", out var v) || v;

    private void Notify(string tool, string summary, string result = "")
    {
        try { _onToolEvent?.Invoke(tool, summary); } catch { }
        try { _audit.Log("tool", tool, summary, result); } catch { }
    }

    private IntPtr GetUserHwnd()
    {
        try
        {
            var h = _getUserHwnd?.Invoke() ?? IntPtr.Zero;
            if (h != IntPtr.Zero && SystemWin.IsWindow(h)) return h;
        }
        catch { }
        return SystemWin.GetForegroundWindow();
    }

    private (IntPtr Prev, HashSet<IntPtr> Before) BeginBgLaunch(bool bringToFront)
    {
        if (bringToFront || !IsBgMode()) return (IntPtr.Zero, []);
        return (GetUserHwnd(), SystemWin.ListVisibleWindows());
    }

    private void FinishBgLaunch(IntPtr prev, HashSet<IntPtr> before, bool minimizeNew = false, double sec = 2.4)
    {
        if (prev != IntPtr.Zero) SystemWin.StartFocusGuard(prev, before, minimizeNew, sec);
    }

    private void WarmStartAppsCatalog()
    {
        lock (_catalogLock) { if (_catalogLoaded) return; }
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -Command \"[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; Get-StartApps | ConvertTo-Json -Compress\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using var p = Process.Start(psi);
            if (p == null) return;
            var json = p.StandardOutput.ReadToEnd();
            p.WaitForExit(10000);
            if (string.IsNullOrWhiteSpace(json)) return;

            var list = new List<(string, string)>();
            using var doc = JsonDocument.Parse(json);
            void AddObj(JsonElement el)
            {
                var n = el.TryGetProperty("Name", out var ne) ? (ne.GetString() ?? "").Trim() : "";
                var id = el.TryGetProperty("AppID", out var ie) ? (ie.GetString() ?? "").Trim() : "";
                if (n.Length > 0 && id.Length > 0) list.Add((n, id));
            }
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
                foreach (var el in doc.RootElement.EnumerateArray()) AddObj(el);
            else if (doc.RootElement.ValueKind == JsonValueKind.Object)
                AddObj(doc.RootElement);

            lock (_catalogLock)
            {
                _startApps = list;
                _catalogLoaded = true;
            }
        }
        catch { }
    }

    private static string FoldTr(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (char ch in text.Trim())
        {
            char c = ch switch
            {
                'İ' or 'I' or 'ı' => 'i',
                'Ş' or 'ş' => 's',
                'Ğ' or 'ğ' => 'g',
                'Ç' or 'ç' => 'c',
                'Ö' or 'ö' => 'o',
                'Ü' or 'ü' => 'u',
                _ => char.ToLowerInvariant(ch),
            };
            if (char.IsLetterOrDigit(c) || c is ' ' or '+') sb.Append(c);
            else sb.Append(' ');
        }
        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }

    private static int ScoreAppName(string candidateName, string query)
    {
        var cand = FoldTr(candidateName);
        var q = FoldTr(query);
        if (cand.Length == 0 || q.Length == 0) return 0;

        // Penalize uninstallers / help / readme shortcuts
        if (cand.Contains("uninstall") || cand.Contains("kaldir") || cand.Contains("readme") || cand.Contains("website"))
            return 0;

        if (cand == q) return 100;
        if (cand.Replace(" ", "") == q.Replace(" ", "")) return 96;
        if (cand.StartsWith(q + " ")) return 90;
        if (cand.StartsWith(q) && (q.Length >= 3 || cand.Length <= q.Length + 2)) return 84;

        var cTokens = cand.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var qTokens = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (cTokens.Any(t => t == q)) return 80;

        // Acronym match (e.g., "lol" -> "league of legends", "l4d2" -> "left 4 dead 2", "fm" -> "football manager")
        if (cTokens.Length >= 2)
        {
            var acronym = new string(cTokens.Select(t => t[0]).ToArray());
            if (acronym == q.Replace(" ", "")) return 78;
        }

        // All query tokens appear as prefixes/words in candidate
        if (qTokens.Length >= 1 && qTokens.All(qt => cTokens.Any(ct => ct.StartsWith(qt) || (qt.Length >= 3 && ct.Contains(qt)))))
            return 74 - Math.Min(10, Math.Abs(cTokens.Length - qTokens.Length) * 2);

        // Substring match only for queries >= 3 chars (prevents "ea" matching "Realtek"!)
        if (q.Length >= 3 && cand.Contains(q)) return 50;

        return 0;
    }

    private sealed record AppCandidate(string Name, string Target, string? Args, bool IsGame, int SourceBonus);

    private List<AppCandidate> ScanShortcutCandidates()
    {
        var list = new List<AppCandidate>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void ScanDir(string dir, SearchOption opt, int bonus)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            try
            {
                foreach (var file in Directory.EnumerateFiles(dir, "*.*", opt))
                {
                    var ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext is not (".lnk" or ".url" or ".exe")) continue;
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (string.IsNullOrWhiteSpace(name) || name.Equals("Tosbik", StringComparison.OrdinalIgnoreCase)) continue;
                    var key = FoldTr(name) + "|" + ext;
                    if (!seen.Add(key)) continue;
                    bool isGame = ext == ".url" || FoldTr(name) is "league of legends" or "ea sports fc 26" or "riot client" or "epic games launcher" or "steam";
                    list.Add(new AppCandidate(name, file, null, isGame, bonus));
                }
            }
            catch { }
        }

        // 1. User Desktop & Public Desktop (highest priority for user's games and apps!)
        ScanDir(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), SearchOption.TopDirectoryOnly, 12);
        ScanDir(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), SearchOption.TopDirectoryOnly, 11);

        // 2. Start Menu (User & Common)
        ScanDir(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Start Menu\Programs"), SearchOption.AllDirectories, 6);
        ScanDir(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows\Start Menu\Programs"), SearchOption.AllDirectories, 5);

        return list;
    }

    private static string? FindOnPath(string exeName)
    {
        if (File.Exists(exeName)) return exeName;
        var winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var sys32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
        foreach (var d in new[] { sys32, winDir })
        {
            var p = Path.Combine(d, exeName);
            if (File.Exists(p)) return p;
        }
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var p = Path.Combine(dir.Trim(), exeName);
                if (File.Exists(p)) return p;
            }
            catch { }
        }
        return null;
    }

    private (string Name, string AppId, int Score)? FindStartAppScored(string query)
    {
        if (!_catalogLoaded) WarmStartAppsCatalog();
        List<(string Name, string AppId)> snap;
        lock (_catalogLock) snap = [.. _startApps];
        (string Name, string AppId, int Score)? best = null;
        foreach (var item in snap)
        {
            int sc = ScoreAppName(item.Name, query);
            if (sc > 0 && (best == null || sc > best.Value.Score))
                best = (item.Name, item.AppId, sc);
        }
        return best;
    }

    private static string? FindAppPathRegistry(string exeName)
    {
        if (!exeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exeName += ".exe";
        string sub = $@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{exeName}";
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using var k = root.OpenSubKey(sub, false);
                var val = k?.GetValue(null)?.ToString()?.Trim().Trim('"');
                if (!string.IsNullOrEmpty(val) && File.Exists(val)) return val;
            }
            catch { }
        }
        return null;
    }

    private static string? FindWindowsAppsExe(string query)
    {
        var wa = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps");
        if (!Directory.Exists(wa)) return null;
        var q = query.Trim().Replace(" ", "").ToLowerInvariant();
        var exact = Path.Combine(wa, q + ".exe");
        if (File.Exists(exact)) return exact;
        try
        {
            foreach (var f in Directory.EnumerateFiles(wa, "*.exe"))
                if (Path.GetFileNameWithoutExtension(f).Equals(q, StringComparison.OrdinalIgnoreCase))
                    return f;
        }
        catch { }
        return null;
    }

    private static string? FindAntigravityExe()
    {
        var la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string[] cands =
        [
            Path.Combine(la, "Programs", "antigravity", "Antigravity.exe"),
            Path.Combine(la, "antigravity", "Antigravity.exe"),
        ];
        return cands.FirstOrDefault(File.Exists);
    }

    public static string ResolveUserPath(string? raw)
    {
        var text = (raw ?? "").Trim().Trim('"', '\'');
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["masaüstü"] = Path.Combine(home, "Desktop"),
            ["masaustu"] = Path.Combine(home, "Desktop"),
            ["desktop"] = Path.Combine(home, "Desktop"),
            ["indirilenler"] = Path.Combine(home, "Downloads"),
            ["downloads"] = Path.Combine(home, "Downloads"),
            ["belgeler"] = Path.Combine(home, "Documents"),
            ["documents"] = Path.Combine(home, "Documents"),
            ["resimler"] = Path.Combine(home, "Pictures"),
            ["pictures"] = Path.Combine(home, "Pictures"),
            ["müzik"] = Path.Combine(home, "Music"),
            ["muzik"] = Path.Combine(home, "Music"),
            ["music"] = Path.Combine(home, "Music"),
            ["videolar"] = Path.Combine(home, "Videos"),
            ["videos"] = Path.Combine(home, "Videos"),
            ["kullanıcı"] = home,
            ["home"] = home,
            ["~"] = home,
        };
        if (text.Length == 0) return Path.Combine(home, "Desktop");
        var norm = text.Replace('\\', '/');
        if (map.TryGetValue(norm, out var exact)) return exact;
        foreach (var kv in map)
        {
            if (norm.StartsWith(kv.Key + "/", StringComparison.OrdinalIgnoreCase))
            {
                var rest = norm[(kv.Key.Length + 1)..].TrimStart('/');
                return Path.Combine(kv.Value, rest.Replace('/', Path.DirectorySeparatorChar));
            }
        }
        return Environment.ExpandEnvironmentVariables(text);
    }

    private static bool SendToRecycleBin(string path)
    {
        var op = new SHFILEOPSTRUCTW
        {
            wFunc = 0x0003, // FO_DELETE
            pFrom = path + "\0\0",
            fFlags = 0x0040 | 0x0010 | 0x0004, // FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT
        };
        return SHFileOperationW(ref op) == 0 && !op.fAnyOperationsAborted;
    }

    // ==================== TOOL IMPLEMENTATIONS ====================

    public string OpenUrl(string target, bool bringToFront = false)
    {
        if (!HasPerm("perm_web")) return "Web izni kapalı.";
        var raw = (target ?? "").Trim();
        if (raw.Length == 0) return "URL boş.";
        string url = SiteAliases.TryGetValue(raw, out var alias)
            ? alias
            : (raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                ? raw
                : (raw.Contains('.') && !raw.Contains(' ') ? "https://" + raw : "https://www.google.com/search?q=" + Uri.EscapeDataString(raw)));
        try
        {
            var (prev, before) = BeginBgLaunch(bringToFront);
            int showCmd = (!bringToFront && IsBgMode()) ? SystemWin.SW_SHOWMINNOACTIVE : SystemWin.SW_SHOWNORMAL;
            if (!SystemWin.TryShellExecute(url, null, showCmd, out int code))
                return $"URL açılamadı (kod {code}).";
            FinishBgLaunch(prev, before, minimizeNew: false, sec: 2.2);
            Notify("open_url", url);
            return $"Açıldı: {url}";
        }
        catch (Exception ex) { return $"URL açılamadı: {ex.Message}"; }
    }

    public string GoogleSearch(string query, bool bringToFront = false) =>
        OpenUrl("https://www.google.com/search?q=" + Uri.EscapeDataString((query ?? "").Trim()), bringToFront);

    public string YoutubeSearch(string query, bool bringToFront = false) =>
        OpenUrl("https://www.youtube.com/results?search_query=" + Uri.EscapeDataString((query ?? "").Trim()), bringToFront);

    public async Task<string> YoutubePlayAsync(string query, bool bringToFront = false)
    {
        if (!HasPerm("perm_web")) return "Web izni kapalı.";
        var q = (query ?? "").Trim();
        if (q.Length == 0) return "Aranacak video/şarkı adı boş.";
        try
        {
            var searchUrl = "https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(q);
            var html = await Http.GetStringAsync(searchUrl);
            var m = Regex.Match(html, @"""videoRenderer"":\{""videoId"":""([A-Za-z0-9_-]{11})""");
            if (!m.Success)
                m = Regex.Match(html, @"""videoId"":""([A-Za-z0-9_-]{11})""");
            if (m.Success)
            {
                var vidUrl = $"https://www.youtube.com/watch?v={m.Groups[1].Value}";
                var openRes = OpenUrl(vidUrl, bringToFront);
                Notify("youtube_play", q);
                return openRes.StartsWith("Açıldı") ? $"YouTube'da '{q}' videosu açıldı ve oynatılıyor." : openRes;
            }
            return YoutubeSearch(q, bringToFront);
        }
        catch
        {
            return YoutubeSearch(q, bringToFront);
        }
    }

    public async Task<string> FetchWebPageAsync(string url)
    {
        if (!HasPerm("perm_web")) return "Web izni kapalı.";
        var raw = (url ?? "").Trim();
        if (SiteAliases.TryGetValue(raw, out var alias)) raw = alias;
        else if (!raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            raw = "https://" + raw;
        try
        {
            var html = await Http.GetStringAsync(raw);
            var clean = Regex.Replace(html, @"<(script|style|noscript)[^>]*>[\s\S]*?</\1>", " ", RegexOptions.IgnoreCase);
            clean = Regex.Replace(clean, @"<[^>]+>", " ");
            clean = System.Net.WebUtility.HtmlDecode(clean);
            clean = Regex.Replace(clean, @"\s+", " ").Trim();
            Notify("fetch_web_page", raw);
            return clean.Length == 0 ? "Sayfadan metin okunamadı." : clean[..Math.Min(3000, clean.Length)];
        }
        catch (Exception ex) { return $"Sayfa okunamadı: {ex.Message}"; }
    }

    public string ListInstalledApps(string filter = "")
    {
        if (!HasPerm("perm_apps")) return "Uygulama izni kapalı.";
        var cands = ScanShortcutCandidates();
        var q = FoldTr(filter);
        var names = cands
            .Where(c => q.Length == 0 || ScoreAppName(c.Name, filter) > 0)
            .OrderByDescending(c => c.SourceBonus)
            .ThenBy(c => c.Name)
            .Select(c => c.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(40)
            .ToList();
        return names.Count == 0 ? "Eşleşen masaüstü/başlat kısayolu bulunamadı." : string.Join(", ", names);
    }

    public string OpenApp(string appName, bool bringToFront = false)
    {
        if (!HasPerm("perm_apps")) return "Uygulama izni kapalı.";
        var raw = (appName ?? "").Trim();
        if (raw.Length == 0) return "Uygulama adı boş.";

        var folded = FoldTr(raw);
        var key = AppAliases.TryGetValue(raw, out var m1) ? m1
                : (AppAliases.TryGetValue(folded, out var m2) ? m2 : raw);

        bool bg = !bringToFront && IsBgMode();

        (bool Ok, string Err) LaunchTarget(string file, string? args = null, bool isGame = false)
        {
            bool effectiveBg = bg && !isGame;
            var (prev, before) = BeginBgLaunch(bringToFront || isGame);
            // Use SW_SHOWNORMAL so UWP/Electron/Game launchers initialize cleanly; FocusGuard places non-game apps behind user's window!
            int showCmd = SystemWin.SW_SHOWNORMAL;
            if (!SystemWin.TryShellExecute(file, args, showCmd, out int code))
                return (false, $"Başlatılamadı (kod {code}).");
            if (effectiveBg) FinishBgLaunch(prev, before, minimizeNew: false, sec: 2.5);
            return (true, "");
        }

        try
        {
            if (folded.Contains("antigravity"))
            {
                var ag = FindAntigravityExe();
                if (ag != null && LaunchTarget(ag).Ok) { Notify("open_app", "Antigravity"); return "Antigravity açıldı."; }
            }
            if (key.EndsWith(':'))
            {
                var (ok, err) = LaunchTarget(key);
                if (!ok) return $"'{raw}' açılamadı: {err}";
                Notify("open_app", raw);
                return $"{raw} açıldı.";
            }

            // 1. Score ALL Desktop (.lnk/.url/.exe), Start Menu, Registry, WindowsApps, PATH & UWP candidates!
            AppCandidate? best = null;
            int bestScore = 0;

            void Consider(AppCandidate cand, int baseScore)
            {
                if (baseScore <= 0) return;
                int total = baseScore + cand.SourceBonus;
                if (total > bestScore) { bestScore = total; best = cand; }
            }

            foreach (var c in ScanShortcutCandidates())
            {
                int sc = Math.Max(ScoreAppName(c.Name, raw), ScoreAppName(c.Name, key));
                Consider(c, sc);
            }

            var uwp = FindStartAppScored(key) ?? FindStartAppScored(raw);
            if (uwp != null)
                Consider(new AppCandidate(uwp.Value.Name, "explorer.exe", $"shell:AppsFolder\\{uwp.Value.AppId}", false, 4), uwp.Value.Score);

            var wa = FindWindowsAppsExe(key) ?? FindWindowsAppsExe(raw);
            if (wa != null)
                Consider(new AppCandidate(Path.GetFileNameWithoutExtension(wa), wa, null, false, 8), 95);

            var reg = FindAppPathRegistry(key) ?? FindAppPathRegistry(raw);
            if (reg != null)
                Consider(new AppCandidate(Path.GetFileNameWithoutExtension(reg), reg, null, false, 8), 94);

            if (DirectExes.TryGetValue(key, out var directExe))
            {
                var resolved = FindOnPath(directExe);
                if (resolved != null)
                    Consider(new AppCandidate(raw, resolved, null, false, 9), 96);
            }

            if (best != null && bestScore >= 50)
            {
                var (ok, err) = LaunchTarget(best.Target, best.Args, best.IsGame);
                if (!ok) return $"'{best.Name}' açılamadı: {err}";
                Notify("open_app", best.Name);
                return $"{best.Name} açıldı.";
            }

            return $"'{raw}' bulunamadı. (Masaüstündeki uygulamaları görmek için list_installed_apps kullanabilirsin.)";
        }
        catch (Exception ex) { return $"'{raw}' açılamadı: {ex.Message}"; }
    }

    public async Task<string> SpotifyPlayTrackAsync(string query, bool bringToFront = false)
    {
        if (!HasPerm("perm_apps")) return "Uygulama izni kapalı.";
        var q = (query ?? "").Trim();
        var uri = q.Length > 0 ? $"spotify:search:{Uri.EscapeDataString(q)}" : "spotify:";
        bool wasRunning = Process.GetProcessesByName("Spotify").Length > 0;
        var (_, titleBefore) = ScreenController.GetSpotifyPlaybackStatus();

        try
        {
            var (prev, before) = BeginBgLaunch(bringToFront);
            if (!SystemWin.TryShellExecute(uri, null, SystemWin.SW_SHOWNORMAL, out _))
            {
                OpenApp("spotify", bringToFront);
                await Task.Delay(2000);
                SystemWin.TryShellExecute(uri, null, SystemWin.SW_SHOWNORMAL, out _);
            }
            if (!bringToFront && IsBgMode()) FinishBgLaunch(prev, before, minimizeNew: false, sec: 2.2);
            Notify("spotify_play_track", q.Length > 0 ? q : "Spotify");

            if (q.Length == 0) return "Spotify açıldı.";

            // Wait for Spotify search page to populate, then try silent Windows UI Automation Play invoke
            await Task.Delay(wasRunning ? 1700 : 3500);
            bool invoked = TryInvokeSpotifyPlayButton(q);
            if (invoked)
            {
                await Task.Delay(800);
                var (st, titleNow) = ScreenController.GetSpotifyPlaybackStatus();
                if (st == "playing" && !string.IsNullOrWhiteSpace(titleNow) && titleNow != titleBefore)
                    return $"Spotify'da '{titleNow}' çalmaya başladı!";
                if (st == "playing" && !string.IsNullOrWhiteSpace(titleNow))
                    return $"Spotify'da '{titleNow}' çalıyor!";
            }

            return $"Spotify'da '{q}' araması açıldı ama şarkı henüz çalmaya başlamadı. Başlatmak için control_screen_visually aracını kullanabilirsin.";
        }
        catch (Exception ex) { return $"Spotify açılamadı: {ex.Message}"; }
    }

    private static bool TryInvokeSpotifyPlayButton(string query)
    {
        try
        {
            var spProc = Process.GetProcessesByName("Spotify")
                .FirstOrDefault(p => p.MainWindowHandle != IntPtr.Zero);
            if (spProc == null) return false;

            var root = AutomationElement.FromHandle(spProc.MainWindowHandle);
            if (root == null) return false;

            var btnCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
            var buttons = root.FindAll(TreeScope.Descendants, btnCond);
            var qFold = FoldTr(query);
            AutomationElement? fallbackPlay = null;

            foreach (AutomationElement btn in buttons)
            {
                string name = "";
                try { name = (btn.Current.Name ?? "").Trim(); } catch { continue; }
                if (name.Length == 0) continue;
                var low = FoldTr(name);

                // Skip global bottom transport bar ("Play" / "Çal" alone with no song name)
                if (low is "play" or "cal" or "oynat") continue;

                bool isTrackPlay = low.StartsWith("play ") || low.EndsWith(" cal") || low.StartsWith("cal ") || low.Contains("oynat");
                if (!isTrackPlay) continue;

                // Prefer a Play button matching the requested song/artist name
                if (qFold.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(t => t.Length >= 3 && low.Contains(t)))
                {
                    if (btn.TryGetCurrentPattern(InvokePattern.Pattern, out var pat) && pat is InvokePattern inv)
                    {
                        inv.Invoke();
                        return true;
                    }
                }
                fallbackPlay ??= btn;
            }

            if (fallbackPlay != null && fallbackPlay.TryGetCurrentPattern(InvokePattern.Pattern, out var fb) && fb is InvokePattern fbInv)
            {
                fbInv.Invoke();
                return true;
            }
        }
        catch { }
        return false;
    }

    public string SpotifyOpenSearch(string query, bool bringToFront = false) =>
        SpotifyPlayTrackAsync(query, bringToFront).GetAwaiter().GetResult();

    public string OpenFolder(string folderName, bool bringToFront = false)
    {
        if (!HasPerm("perm_apps")) return "Uygulama izni kapalı.";
        var path = ResolveUserPath(folderName);
        if (!Directory.Exists(path) && !File.Exists(path)) return $"Klasör bulunamadı: {path}";
        var (prev, before) = BeginBgLaunch(bringToFront);
        int showCmd = (!bringToFront && IsBgMode()) ? SystemWin.SW_SHOWMINNOACTIVE : SystemWin.SW_SHOWNORMAL;
        SystemWin.ShellExecuteW(IntPtr.Zero, "open", path, null, null, showCmd);
        FinishBgLaunch(prev, before, minimizeNew: true, sec: 2.5);
        Notify("open_folder", path);
        return $"Klasör açıldı: {Path.GetFileName(path)}";
    }

    public string CreateDesktopNote(string title, string content, bool openWindow = false)
    {
        if (!HasPerm("perm_apps") && !HasPerm("perm_files")) return "Not oluşturma izni kapalı.";
        var safe = Regex.Replace((title ?? "Tosbik_Not").Trim(), @"[^\w\-\sğüşöçıİĞÜŞÖÇ]", "").Trim().Replace(' ', '_');
        if (safe.Length == 0) safe = "Tosbik_Not";
        if (!safe.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) safe += ".txt";
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), safe);
        File.WriteAllText(path, content ?? "", Encoding.UTF8);
        if (openWindow)
        {
            var (prev, before) = BeginBgLaunch(false);
            SystemWin.ShellExecuteW(IntPtr.Zero, "open", path, null, null, IsBgMode() ? SystemWin.SW_SHOWMINNOACTIVE : SystemWin.SW_SHOWNORMAL);
            FinishBgLaunch(prev, before);
        }
        Notify("create_desktop_note", safe);
        return $"Not masaüstüne kaydedildi: {safe}";
    }

    public string MediaControl(string action, int steps = 3)
    {
        if (!HasPerm("perm_apps")) return "Medya izni kapalı.";
        var act = (action ?? "").Trim();
        if (!MediaVk.TryGetValue(act, out var vk))
            return "Geçersiz medya komutu.";
        int count = act.Contains("volume", StringComparison.OrdinalIgnoreCase) ? Math.Clamp(steps, 1, 20) : 1;
        for (int i = 0; i < count; i++)
        {
            SystemWin.keybd_event(vk, 0, 0, UIntPtr.Zero);
            Thread.Sleep(25);
            SystemWin.keybd_event(vk, 0, 0x0002, UIntPtr.Zero);
            Thread.Sleep(25);
        }
        Notify("media_control", act);
        return $"Medya komutu uygulandı: {act}";
    }

    public string SetVolume(int level)
    {
        if (!HasPerm("perm_apps")) return "Ses izni kapalı.";
        int clamped = Math.Clamp(level, 0, 100);
        try
        {
            using var en = new MMDeviceEnumerator();
            using var dev = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            dev.AudioEndpointVolume.Mute = false;
            dev.AudioEndpointVolume.MasterVolumeLevelScalar = clamped / 100f;
            Notify("set_volume", $"%{clamped}");
            return $"Ses %{clamped} yapıldı.";
        }
        catch (Exception ex) { return $"Ses ayarlanamadı: {ex.Message}"; }
    }

    public string SetBrightness(int level)
    {
        if (!HasPerm("perm_apps")) return "Parlaklık izni kapalı.";
        int clamped = Math.Clamp(level, 5, 100);
        var (ok, outStr) = RunPsHidden($"(Get-WmiObject -Namespace root/WMI -Class WmiMonitorBrightnessMethods).WmiSetBrightness(1,{clamped})");
        Notify("set_brightness", $"%{clamped}");
        return ok ? $"Ekran parlaklığı %{clamped} yapıldı." : $"Parlaklık ayarlanamadı: {outStr}";
    }

    public string WindowControl(string action, string titleQuery = "")
    {
        if (!HasPerm("perm_apps")) return "Pencere izni kapalı.";
        var act = (action ?? "list").Trim().ToLowerInvariant();
        var wins = new List<(IntPtr Hwnd, string Title)>();
        SystemWin.EnumWindows((h, _) =>
        {
            if (SystemWin.IsWindowVisible(h))
            {
                var t = SystemWin.GetWindowTitle(h);
                if (t.Length > 0 && t != SystemWin.WindowTitle) wins.Add((h, t));
            }
            return true;
        }, IntPtr.Zero);

        if (act == "list")
            return wins.Count == 0 ? "Açık pencere yok." : string.Join("\n", wins.Take(20).Select(w => "- " + w.Title));

        var match = wins.FirstOrDefault(w => w.Title.Contains(titleQuery ?? "", StringComparison.OrdinalIgnoreCase));
        if (match.Hwnd == IntPtr.Zero) return $"'{titleQuery}' penceresi bulunamadı.";

        switch (act)
        {
            case "focus":
                if (SystemWin.IsIconic(match.Hwnd)) SystemWin.ShowWindow(match.Hwnd, SystemWin.SW_RESTORE);
                SystemWin.RestoreForegroundSafely(match.Hwnd);
                return $"'{match.Title}' öne getirildi.";
            case "minimize":
                SystemWin.ShowWindow(match.Hwnd, 6);
                return $"'{match.Title}' simge durumuna küçültüldü.";
            case "maximize":
                SystemWin.ShowWindow(match.Hwnd, 3);
                return $"'{match.Title}' büyütüldü.";
            case "restore":
                SystemWin.ShowWindow(match.Hwnd, SystemWin.SW_RESTORE);
                return $"'{match.Title}' geri yüklendi.";
            case "close":
                SystemWin.GetWindowThreadProcessId(match.Hwnd, out uint pid);
                try { Process.GetProcessById((int)pid).CloseMainWindow(); } catch { }
                return $"'{match.Title}' kapatıldı.";
            default:
                return "Geçersiz pencere eylemi.";
        }
    }

    public string SystemInfo()
    {
        if (!HasPerm("perm_apps") && !HasPerm("perm_system")) return "Sistem bilgisi izni kapalı.";
        var (_, outStr) = RunPsHidden(
            "$os=Get-CimInstance Win32_OperatingSystem; " +
            "$cpu=(Get-CimInstance Win32_Processor | Measure-Object LoadPercentage -Average).Average; " +
            "$free=[math]::Round($os.FreePhysicalMemory/1MB,1); $tot=[math]::Round($os.TotalVisibleMemorySize/1MB,1); " +
            "$disk=Get-PSDrive C; $df=[math]::Round($disk.Free/1GB,1); " +
            "$bat=Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue; " +
            "$bTxt=if($bat){'Pil: %'+$bat.EstimatedChargeRemaining}else{'Masaüstü/Fişli'}; " +
            "Write-Output \"CPU: %$([math]::Round($cpu)) | RAM: $([math]::Round($tot-$free,1))/$tot GB | Disk C Boş: $df GB | $bTxt\"");
        Notify("system_info", "Sistem durumu");
        return string.IsNullOrWhiteSpace(outStr) ? $"Makine: {Environment.MachineName}, Çekirdek: {Environment.ProcessorCount}" : outStr.Trim();
    }

    public string ListProcesses(string filter = "")
    {
        if (!HasPerm("perm_apps")) return "İşlem listesi izni kapalı.";
        var q = (filter ?? "").Trim();
        var procs = Process.GetProcesses()
            .Where(p => string.IsNullOrEmpty(q) || p.ProcessName.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => { try { return p.WorkingSet64; } catch { return 0L; } })
            .Take(20)
            .Select(p =>
            {
                long mb = 0; try { mb = p.WorkingSet64 / (1024 * 1024); } catch { }
                return $"{p.ProcessName} (PID:{p.Id}, {mb}MB)";
            });
        return string.Join(", ", procs);
    }

    public string CloseApp(string appName)
    {
        if (!HasPerm("perm_apps")) return "Uygulama kapatma izni kapalı.";
        var raw = (appName ?? "").Trim();
        if (raw.Length == 0) return "Uygulama adı boş.";
        var mapped = CloseAliases.TryGetValue(raw, out var m1) ? m1
                   : (CloseAliases.TryGetValue(FoldTr(raw), out var m2) ? m2 : raw);
        var q = mapped.Replace(".exe", "", StringComparison.OrdinalIgnoreCase).Trim();
        if (q.Equals("tosbik", StringComparison.OrdinalIgnoreCase)) return "Kendimi kapatmayayım, sağ üstteki ✕ ile kapatabilirsin.";
        int myPid = Environment.ProcessId;
        var matched = Process.GetProcesses()
            .Where(p => p.Id != myPid && p.ProcessName.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (matched.Count == 0) return $"'{appName}' çalışmıyor.";
        int closed = 0;
        foreach (var p in matched)
        {
            try { if (!p.CloseMainWindow()) p.Kill(); closed++; } catch { }
        }
        Notify("close_app", q);
        return $"'{appName}' kapatıldı ({closed} işlem).";
    }

    public string ClipboardControl(string action, string text = "")
    {
        if (!HasPerm("perm_apps")) return "Pano izni kapalı.";
        string result = "";
        var done = new ManualResetEventSlim();
        var t = new Thread(() =>
        {
            try
            {
                if (action.Equals("write", StringComparison.OrdinalIgnoreCase))
                {
                    System.Windows.Forms.Clipboard.SetText(text ?? "");
                    result = "Metin panoya kopyalandı.";
                }
                else
                {
                    result = System.Windows.Forms.Clipboard.ContainsText()
                        ? System.Windows.Forms.Clipboard.GetText()
                        : "(Pano boş)";
                }
            }
            catch (Exception ex) { result = $"Pano hatası: {ex.Message}"; }
            done.Set();
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        done.Wait(2000);
        return result.Length > 2000 ? result[..2000] : result;
    }

    public string SaveScreenshot(string filename = "")
    {
        if (!HasPerm("perm_apps") && !HasPerm("perm_vision")) return "Ekran görüntüsü izni kapalı.";
        var (png, w, h) = ScreenController.CaptureScreenPng(0);
        var name = string.IsNullOrWhiteSpace(filename) ? $"Tosbik_Ekran_{DateTime.Now:yyyyMMdd_HHmmss}.png" : filename.Trim();
        if (!name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) name += ".png";
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.GetFileName(name));
        File.WriteAllBytes(path, png);
        Notify("save_screenshot", Path.GetFileName(path));
        return $"Ekran görüntüsü masaüstüne kaydedildi ({w}x{h}): {Path.GetFileName(path)}";
    }

    // --- File Tools ---
    public string ListDirectory(string path)
    {
        if (!HasPerm("perm_files")) return "Dosya izni kapalı.";
        var dir = ResolveUserPath(path);
        if (!Directory.Exists(dir)) return $"Klasör bulunamadı: {dir}";
        var items = Directory.EnumerateFileSystemEntries(dir)
            .Take(40)
            .Select(e => (Directory.Exists(e) ? "[DIR] " : "") + Path.GetFileName(e));
        return string.Join("\n", items);
    }

    public string SearchFiles(string query, string directory = "home")
    {
        if (!HasPerm("perm_files")) return "Dosya izni kapalı.";
        var root = ResolveUserPath(directory);
        if (!Directory.Exists(root)) return $"Klasör bulunamadı: {root}";
        var found = new List<string>();
        void Scan(string cur, int depth)
        {
            if (depth > 3 || found.Count >= 20) return;
            try
            {
                foreach (var f in Directory.EnumerateFiles(cur))
                {
                    if (Path.GetFileName(f).Contains(query ?? "", StringComparison.OrdinalIgnoreCase))
                    {
                        found.Add(f);
                        if (found.Count >= 20) return;
                    }
                }
                foreach (var d in Directory.EnumerateDirectories(cur))
                {
                    var dn = Path.GetFileName(d);
                    if (dn.StartsWith('.') || dn is "node_modules" or "AppData" or "$Recycle.Bin") continue;
                    Scan(d, depth + 1);
                }
            }
            catch { }
        }
        Scan(root, 0);
        return found.Count == 0 ? $"'{query}' bulunamadı." : string.Join("\n", found);
    }

    public string ReadTextFile(string path)
    {
        if (!HasPerm("perm_files")) return "Dosya izni kapalı.";
        var p = ResolveUserPath(path);
        if (!File.Exists(p)) return $"Dosya bulunamadı: {p}";
        var txt = File.ReadAllText(p, Encoding.UTF8);
        return txt.Length > 4000 ? txt[..4000] + "\n...(kısaltıldı)" : txt;
    }

    public string WriteTextFile(string path, string content, bool append = false)
    {
        if (!HasPerm("perm_files")) return "Dosya izni kapalı.";
        var p = ResolveUserPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(p) ?? AppPaths.RootDir);
        if (append) File.AppendAllText(p, content ?? "", Encoding.UTF8);
        else File.WriteAllText(p, content ?? "", Encoding.UTF8);
        Notify("write_text_file", Path.GetFileName(p));
        return $"Dosya kaydedildi: {Path.GetFileName(p)}";
    }

    public string ManageFile(string action, string source, string destination = "")
    {
        if (!HasPerm("perm_files")) return "Dosya izni kapalı.";
        var src = ResolveUserPath(source);
        var act = (action ?? "").Trim().ToLowerInvariant();
        try
        {
            if (act == "mkdir") { Directory.CreateDirectory(src); return $"Klasör oluşturuldu: {src}"; }
            if (!File.Exists(src) && !Directory.Exists(src)) return $"Bulunamadı: {src}";
            if (act == "delete")
            {
                bool ok = SendToRecycleBin(src);
                return ok ? $"Geri Dönüşüm Kutusu'na taşındı: {Path.GetFileName(src)}" : "Silinemedi.";
            }
            var dst = ResolveUserPath(destination);
            if (act is "move" or "rename")
            {
                if (File.Exists(src)) File.Move(src, dst, overwrite: true);
                else Directory.Move(src, dst);
                return $"Taşındı: {Path.GetFileName(dst)}";
            }
            if (act == "copy" && File.Exists(src))
            {
                File.Copy(src, dst, overwrite: true);
                return $"Kopyalandı: {Path.GetFileName(dst)}";
            }
            return "Geçersiz dosya işlemi.";
        }
        catch (Exception ex) { return $"Dosya hatası: {ex.Message}"; }
    }

    // --- System / PowerShell / Automation ---
    private static (bool Ok, string Output) RunPsHidden(string command, int timeoutMs = 15000)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; " + command.Replace("\"", "\\\"") + "\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            using var p = Process.Start(psi);
            if (p == null) return (false, "PowerShell başlatılamadı.");
            var outTask = p.StandardOutput.ReadToEndAsync();
            var errTask = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return (false, "Zaman aşımı."); }
            var combined = (outTask.GetAwaiter().GetResult() + "\n" + errTask.GetAwaiter().GetResult()).Trim();
            return (p.ExitCode == 0, combined.Length > 2500 ? combined[..2500] : combined);
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public string RunPowershell(string command)
    {
        if (!HasPerm("perm_system")) return "PowerShell izni kapalı.";
        var (ok, output) = RunPsHidden(command);
        Notify("run_powershell", command.Length > 40 ? command[..40] : command);
        return string.IsNullOrWhiteSpace(output) ? (ok ? "Komut çalıştırıldı." : "Hata oluştu.") : output;
    }

    public string SystemPower(string action)
    {
        if (!HasPerm("perm_system")) return "Sistem güç izni kapalı.";
        var act = (action ?? "").Trim().ToLowerInvariant();
        if (act == "lock") { SystemWin.LockWorkStation(); return "Bilgisayar kilitlendi."; }
        if (act == "sleep") { SystemWin.SetSuspendState(false, false, false); return "Uyku moduna geçiliyor."; }
        if (act == "shutdown") { Process.Start("shutdown", "/s /t 30"); return "30 saniye içinde kapatılacak (iptal için 'kapatmayı iptal et' diyebilirsin)."; }
        if (act == "restart") { Process.Start("shutdown", "/r /t 30"); return "30 saniye içinde yeniden başlatılacak."; }
        if (act is "cancel" or "abort" or "iptal") { Process.Start("shutdown", "/a"); return "Kapatma/yeniden başlatma iptal edildi."; }
        return "Geçersiz güç komutu (lock/sleep/shutdown/restart/cancel).";
    }

    public string TypeText(string text, bool pressEnter = false)
    {
        if (!HasPerm("perm_automation")) return "Klavye izni kapalı.";
        ScreenController.PasteUnicodeText(text ?? "", pressEnter);
        return "Metin yazıldı.";
    }

    public string PressHotkey(string keys)
    {
        if (!HasPerm("perm_automation")) return "Kısayol izni kapalı.";
        ScreenController.SendHotkey(keys ?? "");
        return $"Kısayol gönderildi: {keys}";
    }

    // --- Memory / Routines / Audit / Notify ---
    public string RunRoutine(string name)
    {
        var found = _memory.GetRoutine(name);
        if (found == null) return $"'{name}' adında rutin bulunamadı.";
        var results = new List<string>();
        foreach (var step in found.Value.Steps)
        {
            string tp = step.TryGetValue("type", out var te) ? (te.GetString() ?? "").ToLowerInvariant() : "";
            string val = step.TryGetValue("value", out var ve) ? ve.ToString() : "";
            switch (tp)
            {
                case "app": results.Add(OpenApp(val)); break;
                case "url": results.Add(OpenUrl(val)); break;
                case "volume": if (int.TryParse(val, out int v)) results.Add(SetVolume(v)); break;
                case "brightness": if (int.TryParse(val, out int b)) results.Add(SetBrightness(b)); break;
            }
        }
        Notify("run_routine", found.Value.Name);
        return $"'{found.Value.Name}' rutini tamamlandı: " + string.Join(" | ", results);
    }

    public string DesktopNotify(string title, string message)
    {
        Notify("desktop_notify", $"{title}: {message}");
        return $"Bildirim gösterildi: {message}";
    }

    // ==================== GEMINI REST FUNCTION DECLARATIONS ====================

    private static JsonObject MakeDecl(string name, string desc, Dictionary<string, (string Type, string Desc)> props, string[]? required = null)
    {
        var propsObj = new JsonObject();
        foreach (var kv in props)
            propsObj[kv.Key] = new JsonObject { ["type"] = kv.Value.Type, ["description"] = kv.Value.Desc };
        var schema = new JsonObject { ["type"] = "OBJECT", ["properties"] = propsObj };
        if (required != null && required.Length > 0)
        {
            var reqArr = new JsonArray();
            foreach (var r in required) reqArr.Add(r);
            schema["required"] = reqArr;
        }
        return new JsonObject { ["name"] = name, ["description"] = desc, ["parameters"] = schema };
    }

    public JsonArray BuildToolDeclarations(bool includeVision = true)
    {
        var arr = new JsonArray();
        // Always-on Memory / Routines / Audit / Notify
        arr.Add(MakeDecl("remember_fact", "Kullanıcı hakkında kalıcı bilgi kaydet.", new() { ["fact"] = ("STRING", "Hatırlanacak bilgi") }, ["fact"]));
        arr.Add(MakeDecl("forget_fact", "Kalıcı hafızadan kayıt sil.", new() { ["keyword"] = ("STRING", "Anahtar kelime") }, ["keyword"]));
        arr.Add(MakeDecl("list_memories", "Kayıtlı hafıza bilgilerini listele.", new()));
        arr.Add(MakeDecl("save_routine", "Özel rutin kaydet.", new() { ["name"] = ("STRING", "Rutin adı"), ["actions_json"] = ("STRING", "JSON adım dizisi") }, ["name", "actions_json"]));
        arr.Add(MakeDecl("list_routines", "Kayıtlı rutinleri listele.", new()));
        arr.Add(MakeDecl("delete_routine", "Kayıtlı rutini sil.", new() { ["name"] = ("STRING", "Rutin adı") }, ["name"]));
        arr.Add(MakeDecl("run_routine", "Kayıtlı bir rutini çalıştır.", new() { ["name"] = ("STRING", "Rutin adı") }, ["name"]));
        arr.Add(MakeDecl("get_recent_action_log", "Son işlem geçmişini getir.", new() { ["limit"] = ("INTEGER", "Kayıt sayısı") }));
        arr.Add(MakeDecl("desktop_notify", "Kullanıcıya bildirim göster.", new() { ["title"] = ("STRING", "Başlık"), ["message"] = ("STRING", "Mesaj") }, ["message"]));

        if (HasPerm("perm_web"))
        {
            arr.Add(MakeDecl("open_url", "Web sitesi veya URL aç (youtube, github, google vb.).", new() { ["target"] = ("STRING", "Site adı veya URL"), ["bring_to_front"] = ("BOOLEAN", "Öne getirilsin mi") }, ["target"]));
            arr.Add(MakeDecl("google_search", "Google'da arama yap.", new() { ["query"] = ("STRING", "Arama metni"), ["bring_to_front"] = ("BOOLEAN", "Öne getirilsin mi") }, ["query"]));
            arr.Add(MakeDecl("youtube_play", "YouTube'da belirli bir video veya şarkıyı DOĞRUDAN aç ve oynat.", new() { ["query"] = ("STRING", "Video veya şarkı adı"), ["bring_to_front"] = ("BOOLEAN", "Öne getirilsin mi") }, ["query"]));
            arr.Add(MakeDecl("youtube_search", "YouTube'da sadece arama sonuç listesini aç (video oynatmadan).", new() { ["query"] = ("STRING", "Arama metni"), ["bring_to_front"] = ("BOOLEAN", "Öne getirilsin mi") }, ["query"]));
            arr.Add(MakeDecl("fetch_web_page", "Bir web sayfasının metnini arka planda oku.", new() { ["url"] = ("STRING", "URL") }, ["url"]));
        }
        if (HasPerm("perm_apps"))
        {
            arr.Add(MakeDecl("open_app", "Windows uygulaması veya masaüstündeki oyunu aç (Spotify, Discord, Steam, LoL, Dead Cells, FC 26, Batman vb.).", new() { ["app_name"] = ("STRING", "Uygulama veya oyun adı"), ["bring_to_front"] = ("BOOLEAN", "Öne getirilsin mi") }, ["app_name"]));
            arr.Add(MakeDecl("list_installed_apps", "Masaüstü ve Başlat Menüsündeki oyun ve uygulamaları listele.", new() { ["filter"] = ("STRING", "Opsiyonel filtre") }));
            arr.Add(MakeDecl("spotify_play_track", "Spotify'da belirli bir şarkıyı/sanatçıyı aç ve otomatik çalmaya başlat.", new() { ["query"] = ("STRING", "Şarkı veya sanatçı"), ["bring_to_front"] = ("BOOLEAN", "Öne getirilsin mi") }, ["query"]));
            arr.Add(MakeDecl("spotify_open_search", "Spotify'da arama aç ve oynatmayı dene.", new() { ["query"] = ("STRING", "Şarkı veya sanatçı"), ["bring_to_front"] = ("BOOLEAN", "Öne getirilsin mi") }, ["query"]));
            arr.Add(MakeDecl("open_folder", "Klasör aç (masaüstü, indirilenler, belgeler veya yol).", new() { ["folder_name"] = ("STRING", "Klasör adı/yolu"), ["bring_to_front"] = ("BOOLEAN", "Öne getirilsin mi") }, ["folder_name"]));
            arr.Add(MakeDecl("create_desktop_note", "Masaüstüne not (.txt) kaydet.", new() { ["title"] = ("STRING", "Dosya başlığı"), ["content"] = ("STRING", "Not içeriği"), ["open_window"] = ("BOOLEAN", "Not Defteri açılsın mı") }, ["title", "content"]));
            arr.Add(MakeDecl("media_control", "Medya kontrolü (play_pause, stop, next, previous, volume_up, volume_down, mute).", new() { ["action"] = ("STRING", "Komut"), ["steps"] = ("INTEGER", "Adım sayısı") }, ["action"]));
            arr.Add(MakeDecl("set_volume", "Sistem ses seviyesini 0-100 arası ayarla.", new() { ["level"] = ("INTEGER", "0-100 ses seviyesi") }, ["level"]));
            arr.Add(MakeDecl("set_brightness", "Ekran parlaklığını 5-100 arası ayarla.", new() { ["level"] = ("INTEGER", "5-100 parlaklık") }, ["level"]));
            arr.Add(MakeDecl("window_control", "Pencereleri listele, öne getir, küçült, büyüt veya kapat.", new() { ["action"] = ("STRING", "list/focus/minimize/maximize/restore/close"), ["title_query"] = ("STRING", "Pencere başlığı") }, ["action"]));
            arr.Add(MakeDecl("system_info", "CPU, RAM, disk ve pil durumunu getir.", new()));
            arr.Add(MakeDecl("list_processes", "Çalışan uygulamaları/işlemleri listele.", new() { ["filter"] = ("STRING", "Filtre") }));
            arr.Add(MakeDecl("close_app", "Çalışan bir uygulamayı kapat.", new() { ["app_name"] = ("STRING", "Uygulama adı") }, ["app_name"]));
            arr.Add(MakeDecl("clipboard_control", "Panoyu oku (read) veya yaz (write).", new() { ["action"] = ("STRING", "read veya write"), ["text"] = ("STRING", "Yazılacak metin") }, ["action"]));
            arr.Add(MakeDecl("save_screenshot", "Ekran görüntüsünü masaüstüne kaydet.", new() { ["filename"] = ("STRING", "Dosya adı") }));
        }
        if (HasPerm("perm_files"))
        {
            arr.Add(MakeDecl("list_directory", "Bir klasörün içindekileri listele.", new() { ["path"] = ("STRING", "Klasör yolu") }, ["path"]));
            arr.Add(MakeDecl("search_files", "Dosya ara.", new() { ["query"] = ("STRING", "Dosya adı parçası"), ["directory"] = ("STRING", "Aranacak klasör") }, ["query"]));
            arr.Add(MakeDecl("read_text_file", "Metin dosyasını oku.", new() { ["path"] = ("STRING", "Dosya yolu") }, ["path"]));
            arr.Add(MakeDecl("write_text_file", "Metin dosyasına yaz veya ekle.", new() { ["path"] = ("STRING", "Dosya yolu"), ["content"] = ("STRING", "İçerik"), ["append"] = ("BOOLEAN", "Sona ekle") }, ["path", "content"]));
            arr.Add(MakeDecl("manage_file", "Dosya/klasör kopyala, taşı, yeniden adlandır, oluştur veya Geri Dönüşüm'e sil.", new() { ["action"] = ("STRING", "copy/move/rename/delete/mkdir"), ["source"] = ("STRING", "Kaynak"), ["destination"] = ("STRING", "Hedef") }, ["action", "source"]));
        }
        if (HasPerm("perm_system"))
        {
            arr.Add(MakeDecl("run_powershell", "Gizli PowerShell komutu çalıştır.", new() { ["command"] = ("STRING", "PowerShell komutu") }, ["command"]));
            arr.Add(MakeDecl("system_power", "Bilgisayarı kilitle, uyut, kapat, yeniden başlat veya kapatmayı iptal et.", new() { ["action"] = ("STRING", "lock/sleep/shutdown/restart/cancel") }, ["action"]));
        }
        if (HasPerm("perm_automation"))
        {
            arr.Add(MakeDecl("type_text", "Aktif alana metin yapıştır/yaz.", new() { ["text"] = ("STRING", "Metin"), ["press_enter"] = ("BOOLEAN", "Enter'a bas") }, ["text"]));
            arr.Add(MakeDecl("press_hotkey", "Klavye kısayolu gönder (ör. ctrl+c, alt+tab).", new() { ["keys"] = ("STRING", "Tuş bileşimi") }, ["keys"]));
        }
        if (includeVision && HasPerm("perm_vision"))
        {
            arr.Add(MakeDecl("inspect_screen", "Ekran görüntüsüne bakıp kullanıcının sorusunu yanıtla.", new() { ["question"] = ("STRING", "Ekranla ilgili soru") }, ["question"]));
            arr.Add(MakeDecl("control_screen_visually", "YALNIZCA ekranda bizzat buton/şarkı tıklamak veya form doldurmak gerektiğinde görsel fare/klavye ajanını çalıştır.", new() { ["goal"] = ("STRING", "Görsel hedef"), ["max_steps"] = ("INTEGER", "Maksimum adım") }, ["goal"]));
        }
        return arr;
    }

    public JsonArray BuildVisualHelperTools()
    {
        var arr = new JsonArray();
        void AddHelper(string name, string desc, Dictionary<string, (string Type, string Desc)> props, string[] req)
        {
            var p = new JsonObject();
            foreach (var kv in props)
                p[kv.Key] = new JsonObject { ["type"] = kv.Value.Type.ToLowerInvariant(), ["description"] = kv.Value.Desc };
            var r = new JsonArray();
            foreach (var x in req) r.Add(x);
            arr.Add(new JsonObject
            {
                ["type"] = "function",
                ["name"] = name,
                ["description"] = desc,
                ["parameters"] = new JsonObject { ["type"] = "object", ["properties"] = p, ["required"] = r },
            });
        }
        if (HasPerm("perm_apps"))
        {
            AddHelper("open_app", "Uygulama veya oyun aç.", new() { ["app_name"] = ("string", "Uygulama/oyun") }, ["app_name"]);
            AddHelper("spotify_play_track", "Spotify'da şarkı aç ve oynat.", new() { ["query"] = ("string", "Şarkı/sanatçı") }, ["query"]);
            AddHelper("spotify_open_search", "Spotify'da arama ekranını aç.", new() { ["query"] = ("string", "Şarkı/sanatçı") }, ["query"]);
            AddHelper("set_volume", "Ses seviyesi 0-100.", new() { ["level"] = ("integer", "0-100") }, ["level"]);
        }
        if (HasPerm("perm_web"))
        {
            AddHelper("open_url", "URL aç.", new() { ["target"] = ("string", "URL") }, ["target"]);
            AddHelper("youtube_play", "YouTube'da videoyu doğrudan aç ve oynat.", new() { ["query"] = ("string", "Video/şarkı") }, ["query"]);
            AddHelper("youtube_search", "YouTube araması aç.", new() { ["query"] = ("string", "Sorgu") }, ["query"]);
        }
        return arr;
    }

    private static string StrArg(JsonElement a, string k, string def = "") =>
        a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var e) ? (e.ValueKind == JsonValueKind.String ? (e.GetString() ?? def) : e.ToString()) : def;
    private static bool BoolArg(JsonElement a, string k, bool def = false) =>
        a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var e) && (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False) ? e.GetBoolean() : def;
    private static int IntArg(JsonElement a, string k, int def = 0) =>
        a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var e) && e.TryGetInt32(out int v) ? v : def;

    public async Task<string> InvokeToolAsync(string name, JsonElement args, CancellationToken ct)
    {
        return name switch
        {
            "remember_fact" => _memory.RememberFact(StrArg(args, "fact")),
            "forget_fact" => _memory.ForgetFact(StrArg(args, "keyword")),
            "list_memories" => _memory.ListFacts() is { Count: > 0 } fl ? string.Join("\n", fl.Select((x, i) => $"{i + 1}. {x}")) : "Kayıtlı hafıza yok.",
            "save_routine" => _memory.SaveRoutine(StrArg(args, "name"), StrArg(args, "actions_json")),
            "list_routines" => _memory.ListRoutinesSummary() is { Count: > 0 } rl ? string.Join(", ", rl.Select(kv => $"{kv.Key} ({kv.Value} adım)")) : "Kayıtlı rutin yok.",
            "delete_routine" => _memory.DeleteRoutine(StrArg(args, "name")),
            "run_routine" => RunRoutine(StrArg(args, "name")),
            "get_recent_action_log" => string.Join("\n", _audit.GetRecentFormatted(IntArg(args, "limit", 12))),
            "desktop_notify" => DesktopNotify(StrArg(args, "title", "Tosbik"), StrArg(args, "message")),

            "open_url" => OpenUrl(StrArg(args, "target"), BoolArg(args, "bring_to_front")),
            "google_search" => GoogleSearch(StrArg(args, "query"), BoolArg(args, "bring_to_front")),
            "youtube_play" => await YoutubePlayAsync(StrArg(args, "query"), BoolArg(args, "bring_to_front")),
            "youtube_search" => YoutubeSearch(StrArg(args, "query"), BoolArg(args, "bring_to_front")),
            "fetch_web_page" => await FetchWebPageAsync(StrArg(args, "url")),

            "open_app" => OpenApp(StrArg(args, "app_name"), BoolArg(args, "bring_to_front")),
            "list_installed_apps" => ListInstalledApps(StrArg(args, "filter")),
            "spotify_play_track" => await SpotifyPlayTrackAsync(StrArg(args, "query"), BoolArg(args, "bring_to_front")),
            "spotify_open_search" => await SpotifyPlayTrackAsync(StrArg(args, "query"), BoolArg(args, "bring_to_front")),
            "open_folder" => OpenFolder(StrArg(args, "folder_name"), BoolArg(args, "bring_to_front")),
            "create_desktop_note" => CreateDesktopNote(StrArg(args, "title", "Tosbik_Not"), StrArg(args, "content"), BoolArg(args, "open_window")),
            "media_control" => MediaControl(StrArg(args, "action"), IntArg(args, "steps", 3)),
            "set_volume" => SetVolume(IntArg(args, "level", 50)),
            "set_brightness" => SetBrightness(IntArg(args, "level", 70)),
            "window_control" => WindowControl(StrArg(args, "action", "list"), StrArg(args, "title_query")),
            "system_info" => SystemInfo(),
            "list_processes" => ListProcesses(StrArg(args, "filter")),
            "close_app" => CloseApp(StrArg(args, "app_name")),
            "clipboard_control" => ClipboardControl(StrArg(args, "action", "read"), StrArg(args, "text")),
            "save_screenshot" => SaveScreenshot(StrArg(args, "filename")),

            "list_directory" => ListDirectory(StrArg(args, "path", "masaüstü")),
            "search_files" => SearchFiles(StrArg(args, "query"), StrArg(args, "directory", "home")),
            "read_text_file" => ReadTextFile(StrArg(args, "path")),
            "write_text_file" => WriteTextFile(StrArg(args, "path"), StrArg(args, "content"), BoolArg(args, "append")),
            "manage_file" => ManageFile(StrArg(args, "action"), StrArg(args, "source"), StrArg(args, "destination")),

            "run_powershell" => RunPowershell(StrArg(args, "command")),
            "system_power" => SystemPower(StrArg(args, "action")),
            "type_text" => TypeText(StrArg(args, "text"), BoolArg(args, "press_enter")),
            "press_hotkey" => PressHotkey(StrArg(args, "keys")),

            "inspect_screen" => _onInspectScreen != null ? await _onInspectScreen(StrArg(args, "question", "Ekranda ne var?"), ct) : "Ekran inceleme kapalı.",
            "control_screen_visually" => _onVisualControl != null ? await _onVisualControl(StrArg(args, "goal"), IntArg(args, "max_steps", 18), ct) : "Görsel kontrol kapalı.",
            _ => $"Desteklenmeyen araç: {name}",
        };
    }
}
