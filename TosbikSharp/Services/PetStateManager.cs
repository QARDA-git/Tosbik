using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TosbikSharp.Services;

public record FoodItem(string Id, string Name, string ShortName, string[] EatMsgs);

public class PetDataModel
{
    [JsonPropertyName("pet_name")] public string PetName { get; set; } = "Tosbik";
    [JsonPropertyName("feed_interval_minutes")] public int FeedIntervalMinutes { get; set; } = 15;
    [JsonPropertyName("next_food_index")] public int NextFoodIndex { get; set; } = 0;
    [JsonPropertyName("last_fed_ts")] public double? LastFedTs { get; set; } = null;
    [JsonPropertyName("total_feeds")] public int TotalFeeds { get; set; } = 0;
    [JsonPropertyName("pet_count")] public int PetCount { get; set; } = 0;
    [JsonPropertyName("xp")] public int Xp { get; set; } = 0;
    [JsonPropertyName("accessory")] public string Accessory { get; set; } = "auto";
    [JsonPropertyName("season_override")] public string SeasonOverride { get; set; } = "auto";
    [JsonPropertyName("time_override")] public string TimeOverride { get; set; } = "auto";
    [JsonPropertyName("window_x")] public int? WindowX { get; set; } = null;
    [JsonPropertyName("window_y")] public int? WindowY { get; set; } = null;
    [JsonPropertyName("window_scale")] public double? WindowScale { get; set; } = null;
}

public class PetStatus
{
    public string PetName { get; init; } = "Tosbik";
    public int FeedIntervalMinutes { get; init; } = 15;
    public bool IsFull { get; init; }
    public int Fullness { get; init; }
    public int RemainingSeconds { get; init; }
    public string RemainingLabel { get; init; } = "Hazır!";
    public FoodItem NextFood { get; init; } = PetStateManager.FoodSequence[0];
    public int TotalFeeds { get; init; }
    public int PetCount { get; init; }
    public string Accessory { get; init; } = "auto";
    public string SeasonOverride { get; init; } = "auto";
    public string TimeOverride { get; init; } = "auto";
    public int Xp { get; init; }
    public int Level { get; init; } = 1;
    public string LevelTitle { get; init; } = "Minik Yavru";
    public int XpInLevel { get; init; }
    public int XpForNext { get; init; } = 40;
    public int XpPct { get; init; }
}

public record FeedResult(
    bool Fed,
    bool IsFull,
    FoodItem? FoodEaten,
    string ApproachMessage,
    string Message,
    bool LeveledUp,
    PetStatus Status);

public record PetTouchResult(
    string Message,
    string Reaction,
    int PetCount,
    bool LeveledUp,
    PetStatus Status);

public sealed class PetStateManager
{
    public static readonly FoodItem[] FoodSequence =
    [
        new("marul", "Taze Marul", "Marul", [
            "Kıtır kıtır taze marul! Tam ağzıma layık! 🥬",
            "Oh mis! En çıtır yaprağı seçmişsin! 🥬",
            "Marul yiyince enerjim hemen yerine geliyor! 🐢"
        ]),
        new("cilek", "Tatlı Çilek", "Çilek", [
            "Mmm tatlı çilek! Kabuğum resmen parladı! 🍓",
            "Çilek kokusu bütün çimenliği sardı, harika! 🍓",
            "Tatlı krizime ilaç gibi geldi! 😋"
        ]),
        new("salatalik", "Salatalık", "Salatalık", [
            "Serin serin salatalık, ferahladım! 🥒",
            "Çıtır çıtır, tam kaplumbağa gurmesi işi! 🥒",
            "Su gibi gitti, çok ferahmış! 🐢"
        ]),
        new("havuc", "Kıtır Havuç", "Havuç", [
            "Hart hurt havuç! Gözlerim kartal gibi oldu! 🥕",
            "Kıtır havuç, en sağlam vitamin deposu! 🥕",
            "Turuncu enerji yüklendi, tam gaz devam! ⚡"
        ]),
        new("karpuz", "Karpuz Dilimi", "Karpuz", [
            "Sulu sulu karpuz! Yaz geldi sandım! 🍉",
            "En sevdiğim tatlı ödül, eline sağlık! 🍉",
            "Oh be, hem tatlı hem serin! Bayıldım! 😋"
        ]),
        new("yaban_mersini", "Yaban Mersini", "Mersin", [
            "Minik yaban mersinleri, lokum gibi! 🫐",
            "Tek tek yuvarlanıyorlar ama kaçamazlar! 😋",
            "Hem tatlı hem havalı, nefis atıştırmalık! 🫐"
        ]),
        new("karahindiba", "Karahindiba", "Karahindiba", [
            "Doğal karahindiba, tam doğa harikası! 🌼",
            "Çiçek gibi öğün! Kabuğum hafifledi! 🌼",
            "Kırların en lezzetli yaprağı bu! 🐢"
        ]),
        new("domates", "Çeri Domates", "Domates", [
            "Sulu çeri domates! Tek lokmada bitti! 🍅",
            "Kırmızı kırmızı, çok tatlıymış! 🍅",
            "Küçük ama lezzeti kocaman! 😋"
        ]),
    ];

    private static readonly string[] ApproachMessages =
    [
        "Ooh {food}! Hemen geliyorum! 🏃",
        "Kokusu buraya kadar geldi! {food}! 😋",
        "Bekle beni {food}, tam gaz koşuyorum!",
        "Yaşasın, {food} vakti! 🐢",
    ];

    private static readonly string[] FullMessages =
    [
        "Şu an tıka basa tokum! {wait} sonra {next_food} düşer!",
        "Göbeğim davul gibi oldu! ({wait} kaldı) 🐢",
        "Biraz sindireyim, {wait} sonra {next_food} yerim!",
        "Şimdilik doyduğum yeter, {wait} sonra yine buradayım!",
    ];

    private static readonly Dictionary<string, string[]> ReactionMessages = new()
    {
        ["love"] = [
            "Hehe, kabuğumu sevince içim ısınıyor! 💚",
            "Seninle masaüstünde takılmak en güzeli! ❤️",
            "Oh be, tam sırtımın ortasını kaşıdın! 🐢",
            "Sevgi deposu %100 doldu! 💕",
        ],
        ["hop"] = [
            "Hoppalaa! Kaplumbağa da zıplar! ⭐",
            "Enerjim tavan yaptı, bugün her işi hallederiz! ✨",
            "Yıldız gibi parlıyorum değil mi? 🌟",
            "Süper güçlerim açıldı, komut ver yeter! ⚡",
        ],
        ["dance"] = [
            "La la la~ Küçük kaplumbağa dansı! 🎵",
            "Ritim tutuyorum, fena dans etmiyorum ha! 🎶",
            "Keyfim gıcır, müzik açsak mı? 🎵",
            "Sağa dön, sola dön… Pist benim! 🐢",
        ],
        ["wink"] = [
            "Kabuğum bugün fazla mı parlıyor ne? 😉",
            "Havalı mıyım neyim? ✨🐢",
            "Yavaş olabilirim ama stilim on numara! 😎",
            "Bir şeye ihtiyacın olursa 🎤 veya 💬 yeter! 😉",
        ],
        ["shy"] = [
            "Hoop! Gıdıklandım, kabuğuma saklandım! 🙈",
            "Böö! Buradayım, sadece biraz utandım! 🌸",
            "Kabuğumun içi çok rahat, bir bakıp çıkacağım! 🐢",
            "Tık tık! Kim o? Ben buradayım! 🌼",
        ],
        ["party"] = [
            "Parti zamanı! Konfetiler havaya! 🎉",
            "Sürpriz kutlama! En iyi ekip biziz! 🎊",
            "Vuhuu! Masaüstünde şenlik var! 🥳",
            "Kombo tıklama bonusu! Süpersin! 🎉🐢",
        ],
        ["eating"] = [
            "Dur bir saniye, lokmamı yutayım! 😋",
            "Hımm? Ağzım dolu, bitirince konuşalım! 🐢",
            "Yemeğimi bölme, çok lezzetli! 🍓",
        ],
    };

    private static readonly string[] LevelTitles =
    [
        "Minik Yavru",
        "Meraklı Tosbik",
        "Çimen Kaşifi",
        "Akıllı Dost",
        "Masaüstü Ustası",
        "Efsane Tosbik",
    ];

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private readonly object _lock = new();
    private readonly Random _rng = new();
    private readonly Dictionary<string, string> _lastMessages = new();
    private readonly string _dataPath;

    public PetDataModel Data { get; private set; }

    public PetStateManager(string? dataPath = null)
    {
        _dataPath = dataPath ?? AppPaths.PetDataFile;
        Data = Load();
    }

    private PetDataModel Load()
    {
        try
        {
            if (File.Exists(_dataPath))
            {
                var parsed = JsonSerializer.Deserialize<PetDataModel>(File.ReadAllText(_dataPath));
                if (parsed != null)
                {
                    if (parsed.NextFoodIndex < 0 || parsed.NextFoodIndex >= FoodSequence.Length)
                        parsed.NextFoodIndex = 0;
                    if (parsed.FeedIntervalMinutes < 1 || parsed.FeedIntervalMinutes > 240)
                        parsed.FeedIntervalMinutes = 15;
                    if (string.IsNullOrWhiteSpace(parsed.PetName))
                        parsed.PetName = "Tosbik";
                    return parsed;
                }
            }
        }
        catch { }
        return new PetDataModel();
    }

    public void Save()
    {
        lock (_lock)
        {
            try
            {
                File.WriteAllText(_dataPath, JsonSerializer.Serialize(Data, JsonOpts));
            }
            catch { }
        }
    }

    private string PickNoRepeat(string bucket, string[] options)
    {
        if (options.Length == 0) return "";
        if (options.Length == 1) return options[0];
        _lastMessages.TryGetValue(bucket, out var last);
        var pool = options.Where(m => m != last).ToArray();
        if (pool.Length == 0) pool = options;
        var chosen = pool[_rng.Next(pool.Length)];
        _lastMessages[bucket] = chosen;
        return chosen;
    }

    public static (int Level, string Title, int InLvl, int ForNext, int Pct) ComputeLevel(int xp)
    {
        int totalXp = Math.Max(0, xp);
        int[] thresholds = [0, 40, 100, 180, 280, 400];
        int level = 1, curFloor = 0, nextCap = 40;
        if (totalXp < thresholds[^1])
        {
            for (int i = 0; i < thresholds.Length - 1; i++)
            {
                if (totalXp >= thresholds[i])
                {
                    level = i + 1;
                    curFloor = thresholds[i];
                    nextCap = thresholds[i + 1];
                }
            }
        }
        else
        {
            int extra = totalXp - thresholds[^1];
            int extraLvls = extra / 120;
            level = thresholds.Length + extraLvls;
            curFloor = thresholds[^1] + extraLvls * 120;
            nextCap = curFloor + 120;
        }
        int inLvl = totalXp - curFloor;
        int needed = Math.Max(1, nextCap - curFloor);
        int pct = Math.Min(100, (int)Math.Round(inLvl * 100.0 / needed));
        string title = LevelTitles[Math.Min(level - 1, LevelTitles.Length - 1)];
        return (level, title, inLvl, needed, pct);
    }

    public static string FormatWaitTr(int seconds)
    {
        seconds = Math.Max(1, seconds);
        int mins = seconds / 60;
        int secs = seconds % 60;
        if (mins > 0 && secs > 0) return $"{mins} dk {secs} sn";
        if (mins > 0) return $"{mins} dk";
        return $"{secs} sn";
    }

    public PetStatus GetStatus()
    {
        lock (_lock)
        {
            double now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            int intervalSec = Math.Max(60, Data.FeedIntervalMinutes * 60);
            int remainingSec;
            int fullness;
            bool isFull;

            if (Data.LastFedTs is null)
            {
                remainingSec = 0;
                fullness = 35;
                isFull = false;
            }
            else
            {
                double elapsed = Math.Max(0.0, now - Data.LastFedTs.Value);
                remainingSec = Math.Max(0, (int)Math.Round(intervalSec - elapsed));
                if (remainingSec > 0)
                {
                    double ratio = remainingSec / (double)intervalSec;
                    fullness = (int)Math.Round(40 + 60 * ratio);
                    isFull = true;
                }
                else
                {
                    double overtime = elapsed - intervalSec;
                    int extraDrop = Math.Min(35, (int)((overtime / intervalSec) * 35));
                    fullness = Math.Max(5, 35 - extraDrop);
                    isFull = false;
                }
            }

            int idx = ((Data.NextFoodIndex % FoodSequence.Length) + FoodSequence.Length) % FoodSequence.Length;
            var nextFood = FoodSequence[idx];
            var lvl = ComputeLevel(Data.Xp);

            return new PetStatus
            {
                PetName = Data.PetName,
                FeedIntervalMinutes = Data.FeedIntervalMinutes,
                IsFull = isFull,
                Fullness = fullness,
                RemainingSeconds = remainingSec,
                RemainingLabel = remainingSec > 0 ? FormatWaitTr(remainingSec) : "Hazır!",
                NextFood = nextFood,
                TotalFeeds = Data.TotalFeeds,
                PetCount = Data.PetCount,
                Accessory = Data.Accessory,
                SeasonOverride = Data.SeasonOverride,
                TimeOverride = Data.TimeOverride,
                Xp = Data.Xp,
                Level = lvl.Level,
                LevelTitle = lvl.Title,
                XpInLevel = lvl.InLvl,
                XpForNext = lvl.ForNext,
                XpPct = lvl.Pct,
            };
        }
    }

    public bool AwardXp(int amount)
    {
        lock (_lock)
        {
            int oldLvl = ComputeLevel(Data.Xp).Level;
            Data.Xp = Math.Max(0, Data.Xp + amount);
            Save();
            return ComputeLevel(Data.Xp).Level > oldLvl;
        }
    }

    public FeedResult TryFeed()
    {
        lock (_lock)
        {
            var st = GetStatus();
            if (st.IsFull)
            {
                string waitTxt = FormatWaitTr(st.RemainingSeconds);
                string msg = PickNoRepeat("full", FullMessages)
                    .Replace("{wait}", waitTxt)
                    .Replace("{next_food}", st.NextFood.Name);
                return new FeedResult(false, true, null, "", msg, false, st);
            }

            int idx = Data.NextFoodIndex % FoodSequence.Length;
            var eaten = FoodSequence[idx];
            Data.NextFoodIndex = (idx + 1) % FoodSequence.Length;
            Data.LastFedTs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            Data.TotalFeeds++;
            Save();

            var newSt = GetStatus();
            string eatMsg = PickNoRepeat($"eat_{eaten.Id}", eaten.EatMsgs);
            if (Data.TotalFeeds > 0 && Data.TotalFeeds % 10 == 0)
                eatMsg = $"{eatMsg} ({Data.TotalFeeds}. öğün! 🏆)";

            string approach = PickNoRepeat("approach", ApproachMessages).Replace("{food}", eaten.Name);
            return new FeedResult(true, false, eaten, approach, eatMsg, false, newSt);
        }
    }

    public PetTouchResult PetTurtle(string reaction = "")
    {
        lock (_lock)
        {
            string key = (reaction ?? "").Trim().ToLowerInvariant();
            if (key != "eating")
            {
                Data.PetCount++;
                Save();
            }
            string msg = ReactionMessages.TryGetValue(key, out var pool)
                ? PickNoRepeat($"pet_{key}", pool)
                : PickNoRepeat("pet_any", ReactionMessages["love"]);

            var st = GetStatus();
            if (key != "eating" && Data.PetCount > 0 && Data.PetCount % 25 == 0)
                msg = $"{Data.PetCount}. kez sevdin! En iyi dostumsun! 🏆💚";

            return new PetTouchResult(msg, string.IsNullOrEmpty(key) ? "love" : key, Data.PetCount, false, st);
        }
    }

    public PetStatus UpdatePreferences(
        string? petName = null,
        int? feedIntervalMinutes = null,
        string? accessory = null,
        string? seasonOverride = null,
        string? timeOverride = null,
        bool resetHunger = false)
    {
        lock (_lock)
        {
            if (!string.IsNullOrWhiteSpace(petName))
                Data.PetName = petName.Trim()[..Math.Min(18, petName.Trim().Length)];
            if (feedIntervalMinutes is >= 1 and <= 240)
                Data.FeedIntervalMinutes = feedIntervalMinutes.Value;
            if (accessory is "auto" or "none" or "glasses" or "scarf" or "flower" or "leaf" or "crown" or "party_hat" or "headphones" or "bow")
                Data.Accessory = accessory;
            if (seasonOverride is "auto" or "winter" or "spring" or "summer" or "autumn")
                Data.SeasonOverride = seasonOverride;
            if (timeOverride is "auto" or "morning" or "noon" or "afternoon" or "evening")
                Data.TimeOverride = timeOverride;
            if (resetHunger)
                Data.LastFedTs = null;
            Save();
            return GetStatus();
        }
    }

    public void SaveWindowPos(int x, int y, double? scale = null)
    {
        lock (_lock)
        {
            Data.WindowX = x;
            Data.WindowY = y;
            if (scale.HasValue)
                Data.WindowScale = Math.Round(scale.Value, 3);
            Save();
        }
    }

    public void SaveWindowScale(double scale)
    {
        lock (_lock)
        {
            Data.WindowScale = Math.Round(scale, 3);
            Save();
        }
    }
}
