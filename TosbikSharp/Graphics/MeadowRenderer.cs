using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TosbikSharp.Graphics;

public sealed class MeadowRenderer
{
    public const int W = 100;
    public const int H = 56;
    private const int GroundY = 34;
    private const int TurtleW = 30;
    private const int TurtleH = 22;
    private const double WalkMinX = 3;
    private const double WalkMaxX = W - TurtleW - 14;

    private static readonly string[] PetReactions = ["love", "hop", "dance", "wink", "shy", "party"];

    private static readonly Dictionary<string, Bgra[]> FoodCrumbs = new()
    {
        ["marul"] = [Bgra.FromHex("#8be05f"), Bgra.FromHex("#58b947"), Bgra.FromHex("#c9f59d")],
        ["cilek"] = [Bgra.FromHex("#ff6b6b"), Bgra.FromHex("#e63946"), Bgra.FromHex("#ffe066")],
        ["salatalik"] = [Bgra.FromHex("#c8e6a0"), Bgra.FromHex("#66bb6a"), Bgra.FromHex("#eef8d5")],
        ["havuc"] = [Bgra.FromHex("#ff8c24"), Bgra.FromHex("#ffb347"), Bgra.FromHex("#d9620f")],
        ["karpuz"] = [Bgra.FromHex("#ff4d5a"), Bgra.FromHex("#ff7a84"), Bgra.FromHex("#388e3c")],
        ["yaban_mersini"] = [Bgra.FromHex("#7986cb"), Bgra.FromHex("#3f51b5"), Bgra.FromHex("#c5cae9")],
        ["karahindiba"] = [Bgra.FromHex("#ffd54f"), Bgra.FromHex("#fff176"), Bgra.FromHex("#7ed957")],
        ["domates"] = [Bgra.FromHex("#e53935"), Bgra.FromHex("#ff8a80"), Bgra.FromHex("#4ea832")],
    };

    private static readonly Dictionary<string, Bgra[]> SkyPalettes = new()
    {
        ["morning"] = [Bgra.FromHex("#5f8fd4"), Bgra.FromHex("#8db8ea"), Bgra.FromHex("#d9c6cf"), Bgra.FromHex("#f9d6b5")],
        ["noon"] = [Bgra.FromHex("#2f7ce0"), Bgra.FromHex("#55a0f5"), Bgra.FromHex("#86c5fc"), Bgra.FromHex("#c4e6ff")],
        ["afternoon"] = [Bgra.FromHex("#4e4e8f"), Bgra.FromHex("#a95d7b"), Bgra.FromHex("#e38c54"), Bgra.FromHex("#fcc875")],
        ["evening"] = [Bgra.FromHex("#0d142c"), Bgra.FromHex("#162147"), Bgra.FromHex("#203263"), Bgra.FromHex("#2d4477")],
    };

    private record SeasonPalette(
        Bgra HillFar, Bgra HillNear, Bgra GrassTop, Bgra GrassMid, Bgra GrassDark,
        Bgra Tuft, Bgra Snow, Bgra Trunk, Bgra Foliage1, Bgra Foliage2, Bgra FoliageCap);

    private class FruitObj
    {
        public string Id = "marul";
        public double X = 8, Y = 10, Vy = 0, TargetY = 40, Phase = 0, EatTimer = 1.4;
        public bool Landed, Hover, Eating;
        public Action? OnEaten;
    }

    private class Particle
    {
        public string Type = "heart";
        public double X, Y, Vx, Vy, WaveAmp, WavePhase, Gravity, Life, MaxLife;
        public Bgra Color = Bgra.FromHex("#ffd43b");
        public int Size = 2;
    }

    private class WeatherDrop
    {
        public double X, Y, Vx, Vy, Phase;
        public int Size, ColorIdx;
    }

    private class CloudObj
    {
        public double X, Y, Speed;
        public int W;
    }

    private readonly byte[] _buf = new byte[W * H * 4];
    private readonly Random _rng = new();
    public WriteableBitmap Bitmap { get; }

    public string SeasonOverride { get; private set; } = "auto";
    public string TimeOverride { get; private set; } = "auto";
    public string AccessoryOverride { get; private set; } = "auto";
    public string Season { get; private set; } = "spring";
    public string Tod { get; private set; } = "noon";

    private double _tick, _lastEnvCheck;
    private string _lastReaction = "";
    private int _clickCombo;

    // Turtle state
    private double _tx = 34, _ty = 32;
    private bool _facingRight;
    private string _state = "idle";
    private string _reaction = "";
    private double? _targetX;
    private double _stateTimer = 2.0, _stateDuration = 1.5, _walkPhase, _blinkTimer = 2.8, _idleSeconds, _shakeTimer, _danceFlipAcc;
    private bool _isBlinking, _thinking;

    public bool KeyLeft { get; set; }
    public bool KeyRight { get; set; }

    private FruitObj? _waitingFruit;
    private FruitObj? _activeFood;
    private readonly List<Particle> _effects = [];
    private readonly List<WeatherDrop> _weather = [];
    private readonly CloudObj[] _clouds =
    [
        new() { X = 10, Y = 7, W = 15, Speed = 1.3 },
        new() { X = 52, Y = 5, W = 18, Speed = 0.9 },
    ];
    private readonly (int X, int Y, double Phase)[] _stars;
    private readonly int[] _grassTufts = [6, 20, 38, 55, 72, 84];
    private readonly (int X, int Y, Bgra C)[] _flowers =
    [
        (14, 40, Bgra.FromHex("#ff8fb1")),
        (34, 50, Bgra.FromHex("#ffe066")),
        (64, 49, Bgra.FromHex("#ffffff")),
        (80, 41, Bgra.FromHex("#ff8fb1")),
    ];
    private readonly (int X, int Y)[] _mushrooms = [(24, 48), (76, 49)];
    private readonly (int X, int Y, int W)[] _snowPatches = [(4, 40, 16), (38, 50, 22), (68, 42, 16)];

    public event Action? FruitClicked;
    public event Action<string>? PetClicked;

    public MeadowRenderer()
    {
        Bitmap = new WriteableBitmap(W, H, 96, 96, PixelFormats.Bgra32, null);
        _stars = Enumerable.Range(0, 14)
            .Select(i => (((i * 19 + 5) % (W - 16)) + 3, ((i * 11 + 3) % 22) + 2, i * 0.9))
            .ToArray();
        RefreshEnvironment();
        InitWeather();
        Render();
    }

    public static string ResolveSeason(string ov)
    {
        if (ov is "winter" or "spring" or "summer" or "autumn") return ov;
        int m = DateTime.Now.Month;
        if (m is 12 or 1 or 2) return "winter";
        if (m is >= 3 and <= 5) return "spring";
        if (m is >= 6 and <= 8) return "summer";
        return "autumn";
    }

    public static string ResolveTod(string ov)
    {
        if (ov is "morning" or "noon" or "afternoon" or "evening") return ov;
        double hm = DateTime.Now.Hour + DateTime.Now.Minute / 60.0;
        if (hm is >= 6.0 and < 12.0) return "morning";
        if (hm is >= 12.0 and < 16.0) return "noon";
        if (hm is >= 16.0 and < 19.5) return "afternoon";
        return "evening";
    }

    public void RefreshEnvironment()
    {
        string prev = Season;
        Season = ResolveSeason(SeasonOverride);
        Tod = ResolveTod(TimeOverride);
        if (Season != prev) InitWeather();
    }

    public void SetOverrides(string seasonOv, string timeOv, string accOv)
    {
        SeasonOverride = string.IsNullOrEmpty(seasonOv) ? "auto" : seasonOv;
        TimeOverride = string.IsNullOrEmpty(timeOv) ? "auto" : timeOv;
        AccessoryOverride = string.IsNullOrEmpty(accOv) ? "auto" : accOv;
        RefreshEnvironment();
    }

    public void SetThinking(bool thinking)
    {
        _thinking = thinking;
        if (thinking && _state == "sleep") { _state = "idle"; _idleSeconds = 0; }
    }

    public void SyncAvailableFruit(bool isHungry, string foodId)
    {
        if (!isHungry) { _waitingFruit = null; return; }
        if (_activeFood != null) return;
        if (_waitingFruit == null || _waitingFruit.Id != foodId)
            _waitingFruit = new FruitObj { Id = foodId, X = 8, Y = 10, TargetY = 40 };
    }

    public void EatWaitingFruit(string foodId, Action? onEaten)
    {
        double fx = _waitingFruit?.X ?? 8;
        double fy = _waitingFruit?.Y ?? 40;
        bool landed = _waitingFruit?.Landed ?? true;
        _waitingFruit = null;
        _activeFood = new FruitObj { Id = foodId, X = fx, Y = fy, TargetY = 40, Landed = landed, EatTimer = 1.4, OnEaten = onEaten };
        _idleSeconds = 0;
        _shakeTimer = 0;
        _reaction = "";
        if (_state is "sleep" or "react") _state = "idle";
    }

    public void TriggerFullReaction()
    {
        _state = "full";
        _reaction = "full";
        _stateTimer = 2.4;
        _stateDuration = 2.4;
        _shakeTimer = 0.65;
        _targetX = null;
        _idleSeconds = 0;
    }

    public string TriggerPetReaction(string preferred = "")
    {
        if (_activeFood != null) { SpawnParticles("wink"); return "eating"; }
        _clickCombo++;
        string kind = preferred;
        if (string.IsNullOrEmpty(kind) || !PetReactions.Contains(kind))
        {
            if (_clickCombo % 5 == 0 && _lastReaction != "party") kind = "party";
            else
            {
                var pool = PetReactions.Where(r => r != _lastReaction).ToArray();
                kind = pool[_rng.Next(pool.Length)];
            }
        }
        _lastReaction = kind;
        double dur = kind switch { "love" => 1.5, "hop" => 1.45, "dance" => 1.85, "wink" => 1.5, "shy" => 1.7, "party" => 1.9, _ => 1.5 };
        _state = "react";
        _reaction = kind;
        _stateTimer = dur;
        _stateDuration = dur;
        _danceFlipAcc = 0;
        _shakeTimer = kind == "shy" ? 0.45 : 0;
        _targetX = null;
        _idleSeconds = 0;
        SpawnParticles(kind);
        return kind;
    }

    public bool IsPointOnFruitOrTurtle(double px, double py)
    {
        if (_waitingFruit != null && _activeFood == null &&
            px >= _waitingFruit.X - 4 && px <= _waitingFruit.X + 14 &&
            py >= _waitingFruit.Y - 4 && py <= _waitingFruit.Y + 14) return true;
        if (px >= _tx - 2 && px <= _tx + TurtleW + 2 && py >= _ty - 3 && py <= _ty + TurtleH + 3) return true;
        return false;
    }

    public void HandleHover(double px, double py)
    {
        if (_waitingFruit == null) return;
        _waitingFruit.Hover = px >= _waitingFruit.X - 4 && px <= _waitingFruit.X + 14 &&
                              py >= _waitingFruit.Y - 4 && py <= _waitingFruit.Y + 14;
    }

    public void ClearHover()
    {
        if (_waitingFruit != null) _waitingFruit.Hover = false;
    }

    public void HandleClick(double px, double py)
    {
        if (_waitingFruit != null && _activeFood == null &&
            px >= _waitingFruit.X - 4 && px <= _waitingFruit.X + 14 &&
            py >= _waitingFruit.Y - 4 && py <= _waitingFruit.Y + 14)
        {
            FruitClicked?.Invoke();
            return;
        }
        if (px >= _tx - 2 && px <= _tx + TurtleW + 2 && py >= _ty - 3 && py <= _ty + TurtleH + 3)
        {
            string kind = TriggerPetReaction();
            PetClicked?.Invoke(kind);
            return;
        }
        if (_activeFood == null && py >= GroundY - 10)
        {
            double minX = _waitingFruit != null ? 22 : WalkMinX;
            _targetX = Math.Clamp(px - TurtleW / 2.0, minX, WalkMaxX);
            _state = "walk";
            _idleSeconds = 0;
        }
    }

    private void InitWeather()
    {
        _weather.Clear();
        int count = Season == "winter" ? 28 : Season == "autumn" ? 11 : 10;
        for (int i = 0; i < count; i++)
        {
            _weather.Add(new WeatherDrop
            {
                X = _rng.NextDouble() * W,
                Y = _rng.NextDouble() * (H - 4),
                Vx = (_rng.NextDouble() - 0.5) * 6,
                Vy = 5 + _rng.NextDouble() * 8,
                Phase = _rng.NextDouble() * Math.PI * 2,
                Size = _rng.NextDouble() > 0.72 ? 2 : 1,
                ColorIdx = i % 3,
            });
        }
    }

    private void SpawnParticles(string kind)
    {
        double cx = _tx + TurtleW / 2.0;
        if (kind == "love")
        {
            for (int i = 0; i < 3; i++)
                _effects.Add(new() { Type = "heart", X = _tx + 6 + i * 6 + (_rng.NextDouble() * 3 - 1.5), Y = _ty - 2 - i * 2, Vx = (_rng.NextDouble() - 0.5) * 6, Vy = -11 - _rng.NextDouble() * 5, WaveAmp = 4, WavePhase = i * 1.4, Life = 1.15 + i * 0.18, MaxLife = 1.4 });
        }
        else if (kind == "hop")
        {
            for (int i = 0; i < 4; i++)
            {
                double a = -Math.PI * 0.85 + (i / 3.0) * (Math.PI * 0.7);
                _effects.Add(new() { Type = "star", X = cx - 3 + (_rng.NextDouble() * 4 - 2), Y = _ty + 2, Vx = Math.Cos(a) * (14 + _rng.NextDouble() * 8), Vy = Math.Sin(a) * (18 + _rng.NextDouble() * 8), Gravity = 28, Life = 0.95 + _rng.NextDouble() * 0.35, MaxLife = 1.3 });
            }
        }
        else if (kind == "dance")
        {
            for (int i = 0; i < 3; i++)
                _effects.Add(new() { Type = "music", X = _tx + 5 + i * 7, Y = _ty - 2 - i * 3, Vx = (i - 1) * 4, Vy = -10 - _rng.NextDouble() * 4, WaveAmp = 8, WavePhase = i * 2.1, Life = 1.3 + i * 0.2, MaxLife = 1.6 });
        }
        else if (kind == "wink")
        {
            (int ox, int oy)[] offs = [(-2, 2), (TurtleW - 4, 1), (10, -5), (20, -4)];
            for (int i = 0; i < offs.Length; i++)
                _effects.Add(new() { Type = "sparkle", X = _tx + offs[i].ox, Y = _ty + offs[i].oy, Vx = (offs[i].ox - 12) * 0.35, Vy = -7 - _rng.NextDouble() * 4, Life = 0.95 + i * 0.14, MaxLife = 1.35 });
        }
        else if (kind == "shy")
        {
            for (int i = 0; i < 3; i++)
                _effects.Add(new() { Type = "flower", X = _tx + 6 + i * 7, Y = _ty - 1 - i * 2, Vx = (i - 1) * 7, Vy = -9 - _rng.NextDouble() * 4, WaveAmp = 6, WavePhase = i * 1.7, Life = 1.2 + i * 0.18, MaxLife = 1.5 });
        }
        else if (kind == "party")
        {
            Bgra[] pal = [Bgra.FromHex("#ff4d6d"), Bgra.FromHex("#ffd43b"), Bgra.FromHex("#4ce0f5"), Bgra.FromHex("#9ef01a"), Bgra.FromHex("#ff922b"), Bgra.FromHex("#d0bfff")];
            for (int i = 0; i < 12; i++)
                _effects.Add(new() { Type = "confetti", X = cx + (_rng.NextDouble() * 8 - 4), Y = _ty + 1, Vx = (_rng.NextDouble() - 0.5) * 44, Vy = -22 - _rng.NextDouble() * 20, Gravity = 54, Color = pal[i % pal.Length], Size = i % 3 == 0 ? 2 : 1, Life = 1.15 + _rng.NextDouble() * 0.45, MaxLife = 1.6 });
            for (int i = 0; i < 2; i++)
                _effects.Add(new() { Type = "star", X = _tx + 6 + i * 14, Y = _ty - 3, Vx = (i == 0 ? -1 : 1) * 8, Vy = -14, Gravity = 16, Life = 1.1, MaxLife = 1.1 });
        }
        else if (kind == "fed_celebrate")
        {
            for (int i = 0; i < 2; i++)
                _effects.Add(new() { Type = "heart", X = _tx + 7 + i * 11, Y = _ty - 2 - i * 2, Vx = i == 0 ? -3 : 3, Vy = -12, Life = 1.2, MaxLife = 1.2 });
            for (int i = 0; i < 2; i++)
                _effects.Add(new() { Type = "sparkle", X = _tx + 11 + i * 8, Y = _ty - 5, Vx = i == 0 ? -5 : 5, Vy = -9, Life = 1.05, MaxLife = 1.05 });
        }
    }

    public void Step(double dt)
    {
        dt = Math.Min(0.08, Math.Max(0.001, dt));
        _tick += dt;
        if (_tick - _lastEnvCheck >= 5.0)
        {
            _lastEnvCheck = _tick;
            RefreshEnvironment();
        }
        Update(dt);
        Render();
    }

    private void Update(double dt)
    {
        foreach (var c in _clouds)
        {
            c.X += c.Speed * dt;
            if (c.X > W + 8) c.X = -c.W - 4;
        }
        foreach (var p in _weather)
        {
            p.Phase += dt * 2.2;
            if (Season == "winter")
            {
                p.Y += p.Vy * dt; p.X += (Math.Sin(p.Phase) * 4 - 2.5) * dt;
                if (p.Y > H) { p.Y = -2; p.X = _rng.NextDouble() * (W + 10); }
                if (p.X < -3) p.X = W + 2;
            }
            else if (Season == "spring")
            {
                p.Y += p.Vy * 0.5 * dt; p.X += (Math.Sin(p.Phase) * 6 + 3) * dt;
                if (p.Y > H) { p.Y = -2; p.X = _rng.NextDouble() * W; }
                if (p.X > W + 3) p.X = -2;
            }
            else if (Season == "autumn")
            {
                p.Y += p.Vy * 0.65 * dt; p.X += (Math.Cos(p.Phase * 1.2) * 8 + 4) * dt;
                if (p.Y > H) { p.Y = -3; p.X = _rng.NextDouble() * W; }
                if (p.X > W + 3) p.X = -2;
            }
            else if (Tod == "evening")
            {
                p.X += Math.Sin(p.Phase * 0.9) * 6 * dt; p.Y += Math.Cos(p.Phase * 1.3) * 4 * dt;
                if (p.Y < 28) p.Y = 32; if (p.Y > H - 4) p.Y = H - 7;
                if (p.X < 4) p.X = W - 18; if (p.X > W - 16) p.X = 6;
            }
            else
            {
                p.X += Math.Sin(p.Phase) * 5 * dt; p.Y -= 3.5 * dt;
                if (p.Y < 10) { p.Y = H - 8; p.X = _rng.NextDouble() * (W - 14); }
            }
        }

        if (_waitingFruit != null)
        {
            _waitingFruit.Phase += dt * 4;
            if (!_waitingFruit.Landed)
            {
                _waitingFruit.Vy += 145 * dt;
                _waitingFruit.Y += _waitingFruit.Vy * dt;
                if (_waitingFruit.Y >= _waitingFruit.TargetY)
                {
                    _waitingFruit.Y = _waitingFruit.TargetY;
                    if (Math.Abs(_waitingFruit.Vy) > 28) _waitingFruit.Vy = -_waitingFruit.Vy * 0.36;
                    else { _waitingFruit.Landed = true; _waitingFruit.Vy = 0; }
                }
            }
        }

        if (_activeFood != null)
        {
            var f = _activeFood;
            if (!f.Landed)
            {
                f.Vy += 150 * dt; f.Y += f.Vy * dt;
                if (f.Y >= f.TargetY)
                {
                    f.Y = f.TargetY;
                    if (Math.Abs(f.Vy) > 30) f.Vy = -f.Vy * 0.35;
                    else { f.Landed = true; f.Vy = 0; }
                }
            }
            double mouthX = _facingRight ? _tx + TurtleW - 4 : _tx + 4;
            double dist = (f.X + 5) - (_tx + TurtleW / 2.0);
            if (!f.Eating)
            {
                if (Math.Abs(dist) > 13)
                {
                    _facingRight = dist > 0;
                    _state = "walk";
                    _tx += (dist > 0 ? 1 : -1) * 28 * dt;
                    _walkPhase += dt * 9;
                }
                else if (f.Landed)
                {
                    _facingRight = dist > 0;
                    f.Eating = true;
                    _state = "eat";
                }
            }
            else
            {
                f.EatTimer -= dt;
                _walkPhase += dt * 7;
                if (_rng.NextDouble() < dt * 8)
                {
                    var pal = FoodCrumbs.GetValueOrDefault(f.Id, FoodCrumbs["marul"]);
                    _effects.Add(new() { Type = "crumb", X = mouthX, Y = f.Y + 4, Vx = (_rng.NextDouble() - 0.5) * 20, Vy = -14 - _rng.NextDouble() * 12, Life = 0.44, MaxLife = 0.44, Color = pal[_rng.Next(pal.Length)] });
                }
                if (f.EatTimer <= 0)
                {
                    var cb = f.OnEaten;
                    _activeFood = null;
                    _state = "happy"; _reaction = "love"; _stateTimer = 1.6; _stateDuration = 1.6; _targetX = null; _idleSeconds = 0;
                    SpawnParticles("fed_celebrate");
                    cb?.Invoke();
                }
            }
        }
        else if (KeyLeft || KeyRight)
        {
            _targetX = null; _idleSeconds = 0; _shakeTimer = 0; _reaction = ""; _state = "walk";
            int dir = KeyRight ? 1 : -1;
            _facingRight = dir > 0;
            _tx = Math.Clamp(_tx + dir * 25 * dt, WalkMinX, WalkMaxX);
            _walkPhase += dt * 8;
        }
        else if (_state is "happy" or "full" or "react")
        {
            _stateTimer -= dt;
            if (_shakeTimer > 0) _shakeTimer -= dt;
            if (_state == "react" && _reaction is "dance" or "party")
            {
                _walkPhase += dt * 10;
                _danceFlipAcc += dt;
                if (_danceFlipAcc >= (_reaction == "party" ? 0.24 : 0.34)) { _danceFlipAcc = 0; _facingRight = !_facingRight; }
            }
            if (_stateTimer <= 0) { _state = "idle"; _reaction = ""; _stateTimer = 2.0 + _rng.NextDouble() * 2.5; }
        }
        else if (_targetX.HasValue)
        {
            double diff = _targetX.Value - _tx;
            if (Math.Abs(diff) <= 1.2)
            {
                _tx = _targetX.Value; _targetX = null; _state = "idle"; _stateTimer = 2.5 + _rng.NextDouble() * 3.5;
            }
            else
            {
                int dir = diff > 0 ? 1 : -1;
                _facingRight = dir > 0; _state = "walk"; _tx += dir * 16 * dt; _walkPhase += dt * 6.5;
            }
        }
        else
        {
            _stateTimer -= dt; _idleSeconds += dt;
            if (Tod == "evening" && !_thinking && _idleSeconds > 10)
            {
                _state = "sleep";
                if (_rng.NextDouble() < dt * 0.9)
                    _effects.Add(new() { Type = "zzz", X = _facingRight ? _tx + TurtleW - 6 : _tx + 4, Y = _ty - 2, Vy = -6, Life = 1.5, MaxLife = 1.5 });
            }
            else if (_state == "sleep") { _state = "idle"; _idleSeconds = 0; }

            if (_state != "sleep" && _stateTimer <= 0)
            {
                if (_rng.NextDouble() < 0.72)
                {
                    double minX = _waitingFruit != null ? 22 : WalkMinX;
                    _targetX = minX + _rng.NextDouble() * (WalkMaxX - minX);
                    _state = "walk"; _idleSeconds = 0;
                }
                else { _facingRight = !_facingRight; _stateTimer = 2.2 + _rng.NextDouble() * 2.5; }
            }
        }

        _blinkTimer -= dt;
        if (_blinkTimer <= 0)
        {
            _isBlinking = !_isBlinking;
            _blinkTimer = _isBlinking ? 0.14 : 2.6 + _rng.NextDouble() * 3.2;
        }

        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            var e = _effects[i];
            e.Life -= dt;
            if (e.Life <= 0) { _effects.RemoveAt(i); continue; }
            e.X += e.Vx * dt; e.Y += e.Vy * dt;
            if (e.WaveAmp != 0) e.X += Math.Sin(_tick * 7 + e.WavePhase) * e.WaveAmp * dt;
            if (e.Gravity != 0) e.Vy += e.Gravity * dt;
            else if (e.Type == "crumb") e.Vy += 60 * dt;
        }
    }

    // ==================== LOW-LEVEL PIXEL DRAWING ====================
    private void SetPx(int x, int y, Bgra c)
    {
        if ((uint)x >= W || (uint)y >= H) return;
        int idx = (y * W + x) * 4;
        if (c.A == 255)
        {
            _buf[idx] = c.B; _buf[idx + 1] = c.G; _buf[idx + 2] = c.R; _buf[idx + 3] = 255;
        }
        else if (c.A > 0)
        {
            int a = c.A, inv = 255 - a;
            _buf[idx] = (byte)((c.B * a + _buf[idx] * inv) / 255);
            _buf[idx + 1] = (byte)((c.G * a + _buf[idx + 1] * inv) / 255);
            _buf[idx + 2] = (byte)((c.R * a + _buf[idx + 2] * inv) / 255);
            _buf[idx + 3] = 255;
        }
    }

    private void FillRect(int x, int y, int w, int h, Bgra c)
    {
        int x0 = Math.Max(0, x), y0 = Math.Max(0, y);
        int x1 = Math.Min(W, x + w), y1 = Math.Min(H, y + h);
        for (int py = y0; py < y1; py++)
            for (int px = x0; px < x1; px++)
                SetPx(px, py, c);
    }

    private void DrawGrid(string[] grid, Dictionary<char, Bgra> pal, double x, double y, bool flipX = false)
    {
        int rx = (int)Math.Round(x), ry = (int)Math.Round(y);
        int cols = grid[0].Length;
        for (int r = 0; r < grid.Length; r++)
        {
            var row = grid[r];
            for (int c = 0; c < cols; c++)
            {
                char ch = row[c];
                if (ch is '.' or ' ') continue;
                if (!pal.TryGetValue(ch, out var col)) continue;
                int dc = flipX ? cols - 1 - c : c;
                SetPx(rx + dc, ry + r, col);
            }
        }
    }

    private SeasonPalette GetSeasonPalette()
    {
        bool night = Tod == "evening", sunset = Tod == "afternoon", morning = Tod == "morning";
        if (Season == "winter")
        {
            if (night) return new(Bgra.FromHex("#32496b"), Bgra.FromHex("#435e82"), Bgra.FromHex("#8da6c2"), Bgra.FromHex("#6f88a6"), Bgra.FromHex("#4d6480"), Bgra.FromHex("#48685c"), Bgra.FromHex("#b9d0e8"), Bgra.FromHex("#3b2c26"), Bgra.FromHex("#234a45"), Bgra.FromHex("#2f6158"), Bgra.FromHex("#bfd6ed"));
            if (sunset) return new(Bgra.FromHex("#b99cb0"), Bgra.FromHex("#d9b9b8"), Bgra.FromHex("#f5dec8"), Bgra.FromHex("#d9c5b2"), Bgra.FromHex("#b5a092"), Bgra.FromHex("#688255"), Bgra.FromHex("#ffe8d6"), Bgra.FromHex("#5c4033"), Bgra.FromHex("#2f5e46"), Bgra.FromHex("#427a5b"), Bgra.FromHex("#fff0e2"));
            return new(Bgra.FromHex(morning ? "#b6cde6" : "#a8c7e8"), Bgra.FromHex(morning ? "#d4e3f2" : "#cde0f5"), Bgra.FromHex("#ebf4fc"), Bgra.FromHex("#d5e6f5"), Bgra.FromHex("#b4cde3"), Bgra.FromHex("#5c9154"), Bgra.FromHex("#ffffff"), Bgra.FromHex("#5c4333"), Bgra.FromHex("#2d634a"), Bgra.FromHex("#3f7d5d"), Bgra.FromHex("#f7fbff"));
        }
        if (Season == "spring")
        {
            if (night) return new(Bgra.FromHex("#20403b"), Bgra.FromHex("#275243"), Bgra.FromHex("#2f6b47"), Bgra.FromHex("#25573a"), Bgra.FromHex("#1c432d"), Bgra.FromHex("#3e8255"), Bgra.FromHex("#ffffff"), Bgra.FromHex("#3d2b24"), Bgra.FromHex("#915371"), Bgra.FromHex("#b87495"), Bgra.FromHex("#d69bb7"));
            if (sunset) return new(Bgra.FromHex("#6c7a49"), Bgra.FromHex("#7d9448"), Bgra.FromHex("#89b048"), Bgra.FromHex("#709638"), Bgra.FromHex("#55752a"), Bgra.FromHex("#a6c752"), Bgra.FromHex("#ffffff"), Bgra.FromHex("#634133"), Bgra.FromHex("#d66b8d"), Bgra.FromHex("#f092a9"), Bgra.FromHex("#ffc4cc"));
            return new(Bgra.FromHex("#68b865"), Bgra.FromHex("#59a853"), Bgra.FromHex("#75d457"), Bgra.FromHex("#5aba43"), Bgra.FromHex("#429932"), Bgra.FromHex("#92e86b"), Bgra.FromHex("#ffffff"), Bgra.FromHex("#6b4735"), Bgra.FromHex("#e67eab"), Bgra.FromHex("#f7a8cb"), Bgra.FromHex("#ffd4e7"));
        }
        if (Season == "autumn")
        {
            if (night) return new(Bgra.FromHex("#3d332d"), Bgra.FromHex("#4d3e31"), Bgra.FromHex("#545230"), Bgra.FromHex("#424024"), Bgra.FromHex("#302f1a"), Bgra.FromHex("#6e683a"), Bgra.FromHex("#ffffff"), Bgra.FromHex("#38261e"), Bgra.FromHex("#7a3520"), Bgra.FromHex("#9c4e24"), Bgra.FromHex("#b8702e"));
            if (sunset) return new(Bgra.FromHex("#9e663f"), Bgra.FromHex("#b0763d"), Bgra.FromHex("#b59d3c"), Bgra.FromHex("#947f2e"), Bgra.FromHex("#706021"), Bgra.FromHex("#cfb648"), Bgra.FromHex("#ffffff"), Bgra.FromHex("#593827"), Bgra.FromHex("#bf4326"), Bgra.FromHex("#e3722b"), Bgra.FromHex("#f7ab3e"));
            return new(Bgra.FromHex("#b08245"), Bgra.FromHex("#9e8c3f"), Bgra.FromHex("#b0b342"), Bgra.FromHex("#929932"), Bgra.FromHex("#747a25"), Bgra.FromHex("#c9c953"), Bgra.FromHex("#ffffff"), Bgra.FromHex("#63402c"), Bgra.FromHex("#c94b2a"), Bgra.FromHex("#e87e2c"), Bgra.FromHex("#f7b538"));
        }
        if (night) return new(Bgra.FromHex("#1a3b38"), Bgra.FromHex("#214c3f"), Bgra.FromHex("#28613f"), Bgra.FromHex("#1e4d32"), Bgra.FromHex("#153a26"), Bgra.FromHex("#35784d"), Bgra.FromHex("#ffffff"), Bgra.FromHex("#3b2a22"), Bgra.FromHex("#1d4a34"), Bgra.FromHex("#286342"), Bgra.FromHex("#357a4e"));
        if (sunset) return new(Bgra.FromHex("#5d8542"), Bgra.FromHex("#66963d"), Bgra.FromHex("#7bb33e"), Bgra.FromHex("#60962d"), Bgra.FromHex("#467320"), Bgra.FromHex("#99cc4b"), Bgra.FromHex("#ffffff"), Bgra.FromHex("#5e3d2c"), Bgra.FromHex("#3b752f"), Bgra.FromHex("#54963c"), Bgra.FromHex("#7bb54a"));
        return new(Bgra.FromHex("#52a858"), Bgra.FromHex("#419648"), Bgra.FromHex("#5ec947"), Bgra.FromHex("#47ad34"), Bgra.FromHex("#328a26"), Bgra.FromHex("#7ce058"), Bgra.FromHex("#ffffff"), Bgra.FromHex("#664331"), Bgra.FromHex("#2c7d36"), Bgra.FromHex("#429e44"), Bgra.FromHex("#66bf52"));
    }

    private string[] ResolveAccessoryKeys()
    {
        if (AccessoryOverride == "none") return [];
        if (AccessoryOverride == "scarf") return ["scarf", "beanie"];
        if (AccessoryOverride != "auto") return [AccessoryOverride];
        return Season switch { "winter" => ["scarf", "beanie"], "summer" => ["glasses"], "spring" => ["flower"], "autumn" => ["leaf"], _ => [] };
    }

    private void Render()
    {
        var sky = SkyPalettes.GetValueOrDefault(Tod, SkyPalettes["noon"]);
        var pal = GetSeasonPalette();

        // 1. Sky bands
        for (int b = 0; b < 4; b++)
        {
            FillRect(0, b * 9, W, 11, sky[b]);
            if (b < 3)
            {
                int yEdge = (b + 1) * 9 - 1;
                for (int x = 0; x < W; x += 2) SetPx(x + (b % 2), yEdge, sky[b + 1]);
            }
        }

        // 2. Sky objects
        if (Tod == "evening")
        {
            foreach (var (sx, sy, ph) in _stars)
            {
                double tw = Math.Sin(_tick * 2.6 + ph);
                if (tw > -0.3) SetPx(sx, sy, tw > 0.55 ? Bgra.FromHex("#ffffff") : Bgra.FromHex("#9db8f2"));
            }
            int mx = 74, my = 9;
            FillRect(mx - 3, my - 3, 7, 6, Bgra.FromHex("#fff3b0"));
            FillRect(mx - 2, my - 4, 5, 8, Bgra.FromHex("#fff3b0"));
            FillRect(mx, my - 4, 4, 6, sky[0]);
        }
        else
        {
            int sx = 50, sy = 9;
            Bgra core = Bgra.FromHex("#fff39c"), halo = Bgra.FromHex("#ffe880", 90);
            if (Tod == "morning") { sx = 18; sy = 16; core = Bgra.FromHex("#ffe08a"); halo = Bgra.FromHex("#ffd28c", 90); }
            else if (Tod == "afternoon") { sx = 74; sy = 17; core = Bgra.FromHex("#ff9d47"); halo = Bgra.FromHex("#ff914d", 90); }
            FillRect(sx - 6, sy - 4, 12, 8, halo);
            FillRect(sx - 4, sy - 6, 8, 12, halo);
            FillRect(sx - 3, sy - 3, 6, 6, core);
            FillRect(sx - 4, sy - 2, 8, 4, core);
            FillRect(sx - 2, sy - 4, 4, 8, core);
            FillRect(sx - 1, sy - 1, 2, 2, Bgra.FromHex("#ffffff"));
        }

        // 3. Clouds
        var (cTop, cBot) = Tod switch
        {
            "morning" => (Bgra.FromHex("#fff3e8"), Bgra.FromHex("#f3c7c2")),
            "afternoon" => (Bgra.FromHex("#ffd5a8"), Bgra.FromHex("#d98982")),
            "evening" => (Bgra.FromHex("#364b7d"), Bgra.FromHex("#25355c")),
            _ => (Bgra.FromHex("#ffffff"), Bgra.FromHex("#dbeafe")),
        };
        foreach (var c in _clouds)
        {
            int cx = (int)Math.Round(c.X), cy = (int)Math.Round(c.Y);
            FillRect(cx + 3, cy, c.W - 6, 3, cTop);
            FillRect(cx + 5, cy - 2, c.W - 11, 2, cTop);
            FillRect(cx, cy + 2, c.W, 3, cTop);
            FillRect(cx + 1, cy + 4, c.W - 2, 2, cBot);
        }

        // 4. Hills
        for (int x = 0; x < W; x++)
        {
            int hf = (int)Math.Round(Math.Sin(x * 0.065) * 4 + Math.Cos(x * 0.035 + 1.2) * 3 + 27);
            FillRect(x, hf, 1, GroundY - hf + 3, pal.HillFar);
            int hn = (int)Math.Round(Math.Sin(x * 0.08 + 2.4) * 3 + Math.Cos(x * 0.04) * 2 + 30);
            FillRect(x, hn, 1, GroundY - hn + 3, pal.HillNear);
        }

        // 5. Trees & props
        bool pine = Season == "winter";
        DrawTree(18, GroundY + 1, pal, pine);
        DrawTree(80, GroundY + 1, pal, pine);
        if (Season == "winter")
        {
            var sm = PixelSprites.PropSprites["snowman"];
            DrawGrid(sm.Grid, sm.Palette, 60, GroundY - 12);
        }
        else if (Season == "summer")
        {
            foreach (int sx in new[] { 62, 70 })
            {
                FillRect(sx, GroundY - 7, 1, 7, Bgra.FromHex("#3c852e"));
                FillRect(sx - 2, GroundY - 10, 5, 5, Bgra.FromHex("#ffd54f"));
                FillRect(sx - 1, GroundY - 9, 3, 3, Bgra.FromHex("#6e3f1c"));
            }
        }
        if (Tod == "evening")
        {
            int lx = 4, ly = GroundY - 6;
            byte a = (byte)Math.Round((0.22 + 0.06 * Math.Sin(_tick * 4)) * 255);
            FillRect(lx - 4, ly - 3, 15, 14, Bgra.FromHex("#ffd166", a));
            var ln = PixelSprites.PropSprites["lantern"];
            DrawGrid(ln.Grid, ln.Palette, lx, ly);
        }

        // 6. Ground
        FillRect(0, GroundY, W, 6, pal.GrassTop);
        FillRect(0, GroundY + 6, W, 8, pal.GrassMid);
        FillRect(0, GroundY + 14, W, H - (GroundY + 14), pal.GrassDark);
        for (int x = 0; x < W; x += 3) FillRect(x, GroundY + 6, 2, 1, pal.GrassTop);
        for (int x = 1; x < W; x += 3) FillRect(x, GroundY + 14, 2, 1, pal.GrassMid);
        foreach (int tx in _grassTufts)
        {
            int ty = GroundY + 3 + ((tx * 7) % 10);
            FillRect(tx, ty, 1, 2, pal.Tuft);
            FillRect(tx + 2, ty - 1, 1, 3, pal.Tuft);
        }
        if (Season == "winter")
        {
            foreach (var (sx, sy, sw) in _snowPatches)
            {
                FillRect(sx, sy, sw, 2, pal.Snow);
                FillRect(sx + 2, sy - 1, sw - 4, 1, pal.Snow);
            }
        }
        else if (Season is "spring" or "summer")
        {
            foreach (var (fx, fy, fc) in _flowers)
            {
                FillRect(fx, fy + 1, 1, 2, pal.Tuft);
                FillRect(fx - 1, fy, 3, 1, fc);
                FillRect(fx, fy - 1, 1, 3, fc);
                SetPx(fx, fy, Bgra.FromHex("#ffca28"));
            }
        }
        else if (Season == "autumn")
        {
            foreach (var (mx, my) in _mushrooms)
            {
                FillRect(mx, my + 1, 2, 2, Bgra.FromHex("#f2e6d0"));
                FillRect(mx - 1, my - 1, 4, 2, Bgra.FromHex("#d1412c"));
                SetPx(mx, my - 1, Bgra.FromHex("#fff5e4"));
            }
            FillRect(48, 47, 2, 1, Bgra.FromHex("#d96b27"));
            FillRect(74, 52, 2, 1, Bgra.FromHex("#d96b27"));
        }

        // 7. Waiting & Active Fruit
        if (_waitingFruit != null && PixelSprites.FoodSprites.TryGetValue(_waitingFruit.Id, out var wfs))
        {
            int bob = _waitingFruit.Landed ? (int)Math.Round(Math.Sin(_waitingFruit.Phase) * 0.8) : 0;
            FillRect((int)Math.Round(_waitingFruit.X + 1), (int)_waitingFruit.TargetY + 8, 8, 2, new Bgra(0, 0, 0, 64));
            if (_waitingFruit.Hover)
                FillRect((int)Math.Round(_waitingFruit.X - 1), (int)Math.Round(_waitingFruit.Y + bob - 1), 12, 12, Bgra.FromHex("#fff5a0", 96));
            DrawGrid(wfs.Grid, wfs.Palette, _waitingFruit.X, _waitingFruit.Y + bob);
            if (_waitingFruit.Landed && Math.Sin(_waitingFruit.Phase * 1.4) > 0.25)
            {
                var sp = Bgra.FromHex("#fff8b8");
                FillRect((int)Math.Round(_waitingFruit.X + 9), (int)Math.Round(_waitingFruit.Y + bob - 2), 1, 3, sp);
                FillRect((int)Math.Round(_waitingFruit.X + 8), (int)Math.Round(_waitingFruit.Y + bob - 1), 3, 1, sp);
            }
        }
        if (_activeFood != null && PixelSprites.FoodSprites.TryGetValue(_activeFood.Id, out var afs))
        {
            FillRect((int)Math.Round(_activeFood.X + 1), (int)_activeFood.TargetY + 8, 8, 2, new Bgra(0, 0, 0, 56));
            DrawGrid(afs.Grid, afs.Palette, _activeFood.X, _activeFood.Y);
        }

        // 8. Turtle
        DrawTurtle();

        // 9. Foreground tufts
        var edgeCol = Season == "winter" ? pal.Snow : pal.Tuft;
        for (int x = 2; x < W; x += 8) { int h = (x % 3) + 2; FillRect(x, H - h, 1, h, edgeCol); }

        // 10. Weather
        foreach (var p in _weather)
        {
            int px = (int)Math.Round(p.X), py = (int)Math.Round(p.Y);
            if (Season == "winter")
            {
                var col = Tod == "evening" ? Bgra.FromHex(p.Size == 2 ? "#d8e9ff" : "#9dbce6") : Bgra.FromHex("#ffffff");
                FillRect(px, py, p.Size, p.Size, col);
            }
            else if (Season == "spring")
            {
                Bgra[] cols = [Bgra.FromHex("#ffc2dc"), Bgra.FromHex("#ff9ec7"), Bgra.FromHex("#ffe4f0")];
                FillRect(px, py, 2, 1, cols[p.ColorIdx]);
            }
            else if (Season == "autumn")
            {
                Bgra[] cols = [Bgra.FromHex("#e86f2c"), Bgra.FromHex("#f5a623"), Bgra.FromHex("#c94028")];
                FillRect(px, py, 2, 2, cols[p.ColorIdx]);
            }
            else if (Tod == "evening")
            {
                byte a = (byte)Math.Round((0.45 + 0.55 * Math.Sin(_tick * 4 + p.Phase)) * 255);
                FillRect(px, py, 2, 2, Bgra.FromHex("#daff70", a));
            }
            else SetPx(px, py, Bgra.FromHex("#fffac8", 178));
        }

        // 11. Effects
        foreach (var e in _effects)
        {
            if (PixelSprites.PropSprites.TryGetValue(e.Type, out var sp))
                DrawGrid(sp.Grid, sp.Palette, e.X, e.Y);
            else if (e.Type is "confetti" or "crumb")
                FillRect((int)Math.Round(e.X), (int)Math.Round(e.Y), e.Type == "crumb" ? 2 : e.Size, e.Type == "crumb" ? 2 : e.Size, e.Color);
            else if (e.Type == "zzz")
            {
                int zx = (int)Math.Round(e.X), zy = (int)Math.Round(e.Y);
                var zc = Bgra.FromHex("#d8e6ff");
                FillRect(zx, zy, 4, 1, zc); SetPx(zx + 2, zy + 1, zc); SetPx(zx + 1, zy + 2, zc); FillRect(zx, zy + 3, 4, 1, zc);
            }
        }

        Bitmap.Lock();
        try
        {
            System.Runtime.InteropServices.Marshal.Copy(_buf, 0, Bitmap.BackBuffer, _buf.Length);
            Bitmap.AddDirtyRect(new Int32Rect(0, 0, W, H));
        }
        finally
        {
            Bitmap.Unlock();
        }
    }

    private void DrawTree(int x, int baseY, SeasonPalette pal, bool isPine)
    {
        FillRect(x - 1, baseY - 7, 3, 7, pal.Trunk);
        if (isPine)
        {
            (int y, int w)[] tiers = [(baseY - 19, 3), (baseY - 16, 7), (baseY - 12, 11), (baseY - 8, 13)];
            foreach (var (ty, tw) in tiers)
            {
                FillRect(x - tw / 2, ty, tw, 4, pal.Foliage1);
                FillRect(x - tw / 2 + 1, ty, Math.Max(1, tw - 3), 2, pal.Foliage2);
                FillRect(x - tw / 2 + 1, ty, Math.Max(2, tw - 2), 1, pal.FoliageCap);
            }
        }
        else
        {
            FillRect(x - 6, baseY - 16, 13, 9, pal.Foliage1);
            FillRect(x - 4, baseY - 18, 9, 12, pal.Foliage1);
            FillRect(x - 5, baseY - 16, 9, 6, pal.Foliage2);
            FillRect(x - 3, baseY - 18, 6, 4, pal.Foliage2);
            FillRect(x - 3, baseY - 17, 5, 2, pal.FoliageCap);
        }
    }

    private void DrawTurtle()
    {
        string frameKey = "idle";
        int bobY = 0;

        if (_state == "sleep") frameKey = "sleep";
        else if (_state == "eat") frameKey = ((int)_walkPhase % 2 == 0) ? "eat" : "happy";
        else if (_state == "react")
        {
            double el = Math.Max(0, _stateDuration - _stateTimer);
            switch (_reaction)
            {
                case "love": frameKey = "happy"; bobY = -(int)Math.Abs(Math.Round(Math.Sin(_tick * 12) * 2)); break;
                case "hop": frameKey = "excited"; bobY = -(int)Math.Round(Math.Abs(Math.Sin(el * Math.PI * 2.2)) * 6); break;
                case "dance": frameKey = ((int)_walkPhase % 2 == 0) ? "happy" : "walk1"; bobY = -(int)Math.Abs(Math.Round(Math.Sin(el * 14) * 2.5)); break;
                case "wink": frameKey = "wink"; bobY = -(int)Math.Round(Math.Max(0, Math.Sin(el * Math.PI * 1.4)) * 2); break;
                case "shy": frameKey = _stateTimer > 0.35 ? "shell_hide" : "wink"; bobY = _stateTimer > 0.35 ? 1 : -1; break;
                case "party": frameKey = ((int)_walkPhase % 2 == 0) ? "excited" : "happy"; bobY = -(int)Math.Round(Math.Abs(Math.Sin(el * Math.PI * 3.0)) * 5.5); break;
                default: frameKey = "happy"; bobY = -(int)Math.Abs(Math.Round(Math.Sin(_tick * 12) * 2)); break;
            }
        }
        else if (_state == "happy") { frameKey = "happy"; bobY = -(int)Math.Abs(Math.Round(Math.Sin(_tick * 12) * 2)); }
        else if (_state == "full") frameKey = "full";
        else if (_state == "walk") frameKey = ((int)_walkPhase % 2 == 0) ? "walk1" : "walk2";
        else if (_isBlinking) { frameKey = "blink"; bobY = (int)Math.Round(Math.Sin(_tick * 2.5) * 0.5); }
        else bobY = (int)Math.Round(Math.Sin(_tick * 2.5) * 0.5);

        int shakeX = _shakeTimer > 0 ? (int)Math.Round(Math.Sin(_tick * 34) * 1.5) : 0;
        int drawX = (int)Math.Round(_tx + shakeX);
        int drawY = (int)Math.Round(_ty + bobY);

        int shrink = Math.Clamp(-bobY / 2, 0, 4);
        var shadow = Tod == "evening" ? new Bgra(0, 0, 0, 97) : new Bgra(18, 38, 20, 62);
        FillRect(drawX + 5 + shrink, (int)_ty + TurtleH - 3, Math.Max(8, TurtleW - 10 - shrink * 2), 3, shadow);

        DrawGrid(PixelSprites.TurtleFrames[frameKey], PixelSprites.TurtlePalette, drawX, drawY, _facingRight);

        if (frameKey != "shell_hide")
        {
            int headShiftY = frameKey is "walk1" or "sleep" ? 1 : 0;
            foreach (var ak in ResolveAccessoryKeys())
            {
                if (!PixelSprites.AccessorySprites.TryGetValue(ak, out var acc)) continue;
                int accW = acc.Grid[0].Length;
                int ax = _facingRight ? drawX + TurtleW - acc.Dx - accW : drawX + acc.Dx;
                int ay = drawY + acc.Dy + headShiftY;
                DrawGrid(acc.Grid, acc.Palette, ax, ay, _facingRight);
            }
        }

        if (_thinking)
        {
            var bulb = PixelSprites.PropSprites["bulb"];
            int bx = drawX + (_facingRight ? 16 : 6);
            int by = drawY - 9 + (int)Math.Round(Math.Sin(_tick * 6));
            DrawGrid(bulb.Grid, bulb.Palette, bx, by);
        }
    }
}
