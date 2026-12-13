using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace TosbikSharp.Services;

public sealed class MemoryAndRoutinesManager
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private readonly string _path;
    private readonly object _lock = new();
    private List<string> _facts = [];
    private Dictionary<string, List<Dictionary<string, JsonElement>>> _routines = new(StringComparer.OrdinalIgnoreCase);

    public MemoryAndRoutinesManager(string? path = null)
    {
        _path = path ?? AppPaths.MemoryFile;
        Load();
    }

    private static Dictionary<string, List<Dictionary<string, JsonElement>>> BuildDefaults()
    {
        const string defJson = """
        {
          "çalışma modu": [
            {"type":"app","value":"vscode"},
            {"type":"volume","value":30}
          ],
          "mola modu": [
            {"type":"url","value":"https://www.youtube.com"},
            {"type":"volume","value":50}
          ]
        }
        """;
        return JsonSerializer.Deserialize<Dictionary<string, List<Dictionary<string, JsonElement>>>>(defJson)
               ?? new(StringComparer.OrdinalIgnoreCase);
    }

    private void Load()
    {
        _routines = BuildDefaults();
        if (!File.Exists(_path)) return;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(_path));
            if (doc.RootElement.TryGetProperty("facts", out var fEl) && fEl.ValueKind == JsonValueKind.Array)
            {
                _facts = fEl.EnumerateArray()
                    .Select(x => x.GetString()?.Trim() ?? "")
                    .Where(s => s.Length > 0)
                    .TakeLast(50)
                    .ToList();
            }
            if (doc.RootElement.TryGetProperty("routines", out var rEl) && rEl.ValueKind == JsonValueKind.Object)
            {
                var parsed = JsonSerializer.Deserialize<Dictionary<string, List<Dictionary<string, JsonElement>>>>(rEl.GetRawText());
                if (parsed != null) _routines = new(parsed, StringComparer.OrdinalIgnoreCase);
            }
        }
        catch { }
    }

    private void Save()
    {
        try
        {
            var payload = new { facts = _facts, routines = _routines };
            File.WriteAllText(_path, JsonSerializer.Serialize(payload, JsonOpts));
        }
        catch { }
    }

    public string RememberFact(string fact)
    {
        var clean = string.Join(" ", (fact ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (clean.Length == 0) return "Kaydedilecek bilgi boş.";
        lock (_lock)
        {
            if (_facts.Any(f => string.Equals(f, clean, StringComparison.OrdinalIgnoreCase)))
                return $"Bunu zaten hatırlıyorum: {clean}";
            _facts.Add(clean[..Math.Min(220, clean.Length)]);
            if (_facts.Count > 50) _facts = _facts.TakeLast(50).ToList();
            Save();
        }
        return $"Hafızaya kaydedildi: {clean}";
    }

    public string ForgetFact(string keyword)
    {
        var q = (keyword ?? "").Trim().ToLowerInvariant();
        if (q.Length == 0) return "Unutulacak kelime gerekli.";
        int removed;
        lock (_lock)
        {
            int before = _facts.Count;
            _facts = _facts.Where(f => !f.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            removed = before - _facts.Count;
            if (removed > 0) Save();
        }
        return removed == 0 ? $"'{keyword}' ile eşleşen kayıt yok." : $"Hafızadan {removed} kayıt silindi.";
    }

    public List<string> ListFacts()
    {
        lock (_lock) return [.. _facts];
    }

    public string SaveRoutine(string name, string actionsJson)
    {
        var key = (name ?? "").Trim().ToLowerInvariant();
        if (key.Length == 0) return "Rutin adı boş olamaz.";
        List<Dictionary<string, JsonElement>>? steps;
        try
        {
            steps = JsonSerializer.Deserialize<List<Dictionary<string, JsonElement>>>(actionsJson);
        }
        catch (Exception ex)
        {
            return $"Geçersiz actions_json: {ex.Message}";
        }
        if (steps == null || steps.Count == 0) return "Rutin için en az 1 adım gerekli.";
        lock (_lock)
        {
            _routines[key] = steps.Take(12).ToList();
            Save();
        }
        return $"'{name}' rutini kaydedildi ({Math.Min(12, steps.Count)} adım).";
    }

    public string DeleteRoutine(string name)
    {
        var key = (name ?? "").Trim().ToLowerInvariant();
        lock (_lock)
        {
            if (_routines.Remove(key))
            {
                Save();
                return $"'{name}' rutini silindi.";
            }
        }
        return $"'{name}' adında rutin bulunamadı.";
    }

    public (string Name, List<Dictionary<string, JsonElement>> Steps)? GetRoutine(string name)
    {
        var q = (name ?? "").Trim().ToLowerInvariant();
        if (q.Length == 0) return null;
        lock (_lock)
        {
            if (_routines.TryGetValue(q, out var exact)) return (q, [.. exact]);
            foreach (var kv in _routines)
            {
                if (kv.Key.Contains(q, StringComparison.OrdinalIgnoreCase) || q.Contains(kv.Key, StringComparison.OrdinalIgnoreCase))
                    return (kv.Key, [.. kv.Value]);
            }
        }
        return null;
    }

    public Dictionary<string, int> ListRoutinesSummary()
    {
        lock (_lock) return _routines.ToDictionary(kv => kv.Key, kv => kv.Value.Count);
    }

    public string BuildPromptContext()
    {
        List<string> facts;
        List<string> rnames;
        lock (_lock)
        {
            facts = _facts.TakeLast(20).ToList();
            rnames = [.. _routines.Keys];
        }
        var parts = new List<string>();
        if (facts.Count > 0) parts.Add("Kalıcı kullanıcı hafızası: " + string.Join(" | ", facts));
        if (rnames.Count > 0) parts.Add("Kayıtlı rutinler (run_routine ile çalıştırılabilir): " + string.Join(", ", rnames));
        return string.Join(" ", parts);
    }
}

public sealed class ActionAuditLogger
{
    private readonly string _path;
    private readonly object _lock = new();
    private int _writes;

    public ActionAuditLogger(string? path = null)
    {
        _path = path ?? AppPaths.AuditLogFile;
    }

    public void Log(string source, string action, string summary, string result = "")
    {
        var line = JsonSerializer.Serialize(new
        {
            ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            source,
            action,
            summary = summary.Length > 160 ? summary[..160] : summary,
            result = result.Length > 220 ? result[..220] : result,
        });
        lock (_lock)
        {
            try
            {
                File.AppendAllText(_path, line + Environment.NewLine);
                if (++_writes % 40 == 0)
                {
                    var lines = File.ReadAllLines(_path);
                    if (lines.Length > 300)
                        File.WriteAllLines(_path, lines.TakeLast(300));
                }
            }
            catch { }
        }
    }

    public List<string> GetRecentFormatted(int limit = 15)
    {
        lock (_lock)
        {
            if (!File.Exists(_path)) return [];
            try
            {
                var lines = File.ReadAllLines(_path).TakeLast(Math.Clamp(limit, 1, 30));
                var outList = new List<string>();
                foreach (var ln in lines)
                {
                    if (string.IsNullOrWhiteSpace(ln)) continue;
                    var node = JsonNode.Parse(ln);
                    if (node != null)
                        outList.Add($"[{node["ts"]}] {node["action"]}: {node["summary"]}");
                }
                return outList;
            }
            catch { return []; }
        }
    }
}
