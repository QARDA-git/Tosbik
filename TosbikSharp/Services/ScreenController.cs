using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace TosbikSharp.Services;

public class AgentAbortedException(string msg) : Exception(msg);

public static class ScreenController
{
    private const int VK_F12 = 0x7B;

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint dwFlags, int dx, int dy, int dwData, UIntPtr dwExtraInfo);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
    private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
    private const uint MOUSEEVENTF_WHEEL = 0x0800;

    private static readonly Dictionary<string, byte> KeyVkMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["enter"] = 0x0D, ["return"] = 0x0D, ["kp_enter"] = 0x0D,
        ["esc"] = 0x1B, ["escape"] = 0x1B,
        ["tab"] = 0x09, ["space"] = 0x20, [" "] = 0x20,
        ["backspace"] = 0x08, ["back_space"] = 0x08,
        ["delete"] = 0x2E, ["del"] = 0x2E, ["insert"] = 0x2D,
        ["home"] = 0x24, ["end"] = 0x23, ["pageup"] = 0x21, ["page_up"] = 0x21, ["pagedown"] = 0x22, ["page_down"] = 0x22,
        ["up"] = 0x26, ["arrowup"] = 0x26, ["down"] = 0x28, ["arrowdown"] = 0x28,
        ["left"] = 0x25, ["arrowleft"] = 0x25, ["right"] = 0x27, ["arrowright"] = 0x27,
        ["ctrl"] = 0x11, ["control"] = 0x11, ["control_l"] = 0x11, ["ctrl_l"] = 0x11,
        ["alt"] = 0x12, ["alt_l"] = 0x12, ["option"] = 0x12,
        ["shift"] = 0x10, ["shift_l"] = 0x10,
        ["win"] = 0x5B, ["windows"] = 0x5B, ["super"] = 0x5B, ["meta"] = 0x5B, ["command"] = 0x5B,
        ["f1"] = 0x70, ["f2"] = 0x71, ["f3"] = 0x72, ["f4"] = 0x73, ["f5"] = 0x74, ["f6"] = 0x75,
        ["f7"] = 0x76, ["f8"] = 0x77, ["f9"] = 0x78, ["f10"] = 0x79, ["f11"] = 0x7A, ["f12"] = 0x7B,
    };

    public static (int Width, int Height) GetScreenSize()
    {
        int w = GetSystemMetrics(0);
        int h = GetSystemMetrics(1);
        return (w > 0 ? w : 1920, h > 0 ? h : 1080);
    }

    public static void CheckAbort(CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
            throw new AgentAbortedException("Durduruldu.");
        if ((SystemWin.GetAsyncKeyState(VK_F12) & 0x8000) != 0)
            throw new AgentAbortedException("F12 ile durduruldu.");
        if (GetCursorPos(out var pt) && pt.X <= 1 && pt.Y <= 1)
            throw new AgentAbortedException("Fare köşe güvenliği ile durduruldu.");
    }

    public static (byte[] PngBytes, int PhysW, int PhysH) CaptureScreenPng(int maxWidth = 1280)
    {
        var (w, h) = GetScreenSize();
        using var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(0, 0, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
        }

        Bitmap toSave = bmp;
        Bitmap? resized = null;
        if (maxWidth > 0 && w > maxWidth)
        {
            int nh = Math.Max(1, (int)Math.Round(h * (maxWidth / (double)w)));
            resized = new Bitmap(maxWidth, nh, PixelFormat.Format24bppRgb);
            using var g2 = System.Drawing.Graphics.FromImage(resized);
            g2.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g2.DrawImage(bmp, 0, 0, maxWidth, nh);
            toSave = resized;
        }
        try
        {
            using var ms = new MemoryStream();
            toSave.Save(ms, ImageFormat.Png);
            return (ms.ToArray(), w, h);
        }
        finally
        {
            resized?.Dispose();
        }
    }

    public static (byte[] JpegBytes, int PhysW, int PhysH) CaptureScreenJpeg(int maxWidth = 1280, long quality = 75L)
    {
        var (w, h) = GetScreenSize();
        using var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(0, 0, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
        }

        Bitmap toSave = bmp;
        Bitmap? resized = null;
        if (maxWidth > 0 && w > maxWidth)
        {
            int nh = Math.Max(1, (int)Math.Round(h * (maxWidth / (double)w)));
            resized = new Bitmap(maxWidth, nh, PixelFormat.Format24bppRgb);
            using var g2 = System.Drawing.Graphics.FromImage(resized);
            g2.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g2.DrawImage(bmp, 0, 0, maxWidth, nh);
            toSave = resized;
        }
        try
        {
            var jpegCodec = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using var ms = new MemoryStream();
            if (jpegCodec != null)
            {
                using var ep = new EncoderParameters(1);
                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, Math.Clamp(quality, 40L, 95L));
                toSave.Save(ms, jpegCodec, ep);
            }
            else
            {
                toSave.Save(ms, ImageFormat.Jpeg);
            }
            return (ms.ToArray(), w, h);
        }
        finally
        {
            resized?.Dispose();
        }
    }

    public static (string State, string Title) GetSpotifyPlaybackStatus()
    {
        try
        {
            var procs = Process.GetProcessesByName("Spotify");
            string best = "";
            foreach (var p in procs)
            {
                try
                {
                    var t = p.MainWindowTitle?.Trim() ?? "";
                    if (t.Length > best.Length) best = t;
                }
                catch { }
            }
            if (string.IsNullOrEmpty(best)) return ("", "");
            var low = best.ToLowerInvariant();
            if (low is "spotify" or "spotify free" or "spotify premium" or "spotify desktop")
                return ("paused", best);
            if (best.Contains(" - ") || best.Contains(" – "))
                return ("playing", best);
            return ("paused", best);
        }
        catch { return ("", ""); }
    }

    private static bool TryResolveVk(string key, out byte vk)
    {
        var p = (key ?? "").Trim();
        if (KeyVkMap.TryGetValue(p, out vk)) return true;
        if (p.Length == 1)
        {
            char c = char.ToUpperInvariant(p[0]);
            if (c is >= 'A' and <= 'Z' || c is >= '0' and <= '9') { vk = (byte)c; return true; }
        }
        vk = 0;
        return false;
    }

    public static void SendHotkey(string keysSpec)
    {
        var parts = (keysSpec ?? "").Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var vks = new List<byte>();
        foreach (var p in parts)
        {
            if (KeyVkMap.TryGetValue(p, out var vk)) vks.Add(vk);
            else if (p.Length == 1)
            {
                char c = char.ToUpperInvariant(p[0]);
                if (c is >= 'A' and <= 'Z' || c is >= '0' and <= '9') vks.Add((byte)c);
            }
        }
        if (vks.Count == 0) return;
        foreach (var vk in vks) { SystemWin.keybd_event(vk, 0, 0, UIntPtr.Zero); Thread.Sleep(20); }
        for (int i = vks.Count - 1; i >= 0; i--) { SystemWin.keybd_event(vks[i], 0, 0x0002, UIntPtr.Zero); Thread.Sleep(20); }
    }

    public static void PasteUnicodeText(string text, bool pressEnter = false)
    {
        // Set clipboard cleanly on STA thread, then send Ctrl+V
        var done = new ManualResetEventSlim();
        var t = new Thread(() =>
        {
            try { System.Windows.Forms.Clipboard.SetText(text); } catch { }
            done.Set();
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        done.Wait(1500);
        Thread.Sleep(40);
        SendHotkey("ctrl+v");
        if (pressEnter) { Thread.Sleep(50); SendHotkey("enter"); }
    }

    private static int DenormX(JsonElement el, int w) => Math.Clamp((int)Math.Round(el.GetDouble() / 1000.0 * w), 1, w - 2);
    private static int DenormY(JsonElement el, int h) => Math.Clamp((int)Math.Round(el.GetDouble() / 1000.0 * h), 1, h - 2);

    public static Dictionary<string, object> ExecuteComputerAction(
        string actionName,
        JsonElement args,
        int physW,
        int physH,
        CancellationToken ct)
    {
        CheckAbort(ct);
        int x = args.TryGetProperty("x", out var xEl) ? DenormX(xEl, physW) : physW / 2;
        int y = args.TryGetProperty("y", out var yEl) ? DenormY(yEl, physH) : physH / 2;

        switch (actionName)
        {
            case "click":
                SetCursorPos(x, y); Thread.Sleep(30);
                mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                return new() { ["ok"] = true };
            case "double_click":
                SetCursorPos(x, y); Thread.Sleep(30);
                for (int i = 0; i < 2; i++)
                {
                    mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                    mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                    Thread.Sleep(60);
                }
                return new() { ["ok"] = true };
            case "triple_click":
                SetCursorPos(x, y); Thread.Sleep(30);
                for (int i = 0; i < 3; i++)
                {
                    mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                    mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                    Thread.Sleep(50);
                }
                return new() { ["ok"] = true };
            case "right_click":
                SetCursorPos(x, y); Thread.Sleep(30);
                mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, UIntPtr.Zero);
                mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, UIntPtr.Zero);
                return new() { ["ok"] = true };
            case "middle_click":
                SetCursorPos(x, y); Thread.Sleep(30);
                mouse_event(MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, UIntPtr.Zero);
                mouse_event(MOUSEEVENTF_MIDDLEUP, 0, 0, 0, UIntPtr.Zero);
                return new() { ["ok"] = true };
            case "move":
                SetCursorPos(x, y);
                return new() { ["ok"] = true };
            case "mouse_down":
                SetCursorPos(x, y);
                mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                return new() { ["ok"] = true };
            case "mouse_up":
                SetCursorPos(x, y);
                mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                return new() { ["ok"] = true };
            case "drag_and_drop":
            {
                int dx = args.TryGetProperty("destination_x", out var dxEl) ? DenormX(dxEl, physW) : x;
                int dy = args.TryGetProperty("destination_y", out var dyEl) ? DenormY(dyEl, physH) : y;
                SetCursorPos(x, y); Thread.Sleep(30);
                mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                for (int i = 1; i <= 10; i++)
                {
                    SetCursorPos(x + (dx - x) * i / 10, y + (dy - y) * i / 10);
                    Thread.Sleep(20);
                }
                mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                return new() { ["ok"] = true };
            }
            case "scroll":
            {
                SetCursorPos(x, y); Thread.Sleep(20);
                string dir = args.TryGetProperty("direction", out var dEl) ? (dEl.GetString() ?? "down").ToLowerInvariant() : "down";
                int mag = args.TryGetProperty("magnitude", out var mEl) ? mEl.GetInt32() : 400;
                int delta = Math.Max(120, mag / 2) * (dir == "up" ? 1 : -1);
                mouse_event(MOUSEEVENTF_WHEEL, 0, 0, delta, UIntPtr.Zero);
                return new() { ["ok"] = true };
            }
            case "type":
            {
                if (args.TryGetProperty("x", out _) && args.TryGetProperty("y", out _))
                {
                    SetCursorPos(x, y); Thread.Sleep(30);
                    mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                    mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                    Thread.Sleep(60);
                }
                string txt = args.TryGetProperty("text", out var tEl) ? (tEl.GetString() ?? "") : "";
                bool enter = args.TryGetProperty("press_enter", out var eEl) && eEl.GetBoolean();
                PasteUnicodeText(txt, enter);
                return new() { ["ok"] = true };
            }
            case "press_key":
            {
                string key = args.TryGetProperty("key", out var kEl) ? (kEl.GetString() ?? "") : "";
                SendHotkey(key);
                return new() { ["ok"] = true };
            }
            case "key_down":
            {
                string key = args.TryGetProperty("key", out var kEl) ? (kEl.GetString() ?? "") : "";
                if (TryResolveVk(key, out byte vk)) SystemWin.keybd_event(vk, 0, 0, UIntPtr.Zero);
                return new() { ["ok"] = true };
            }
            case "key_up":
            {
                string key = args.TryGetProperty("key", out var kEl) ? (kEl.GetString() ?? "") : "";
                if (TryResolveVk(key, out byte vk)) SystemWin.keybd_event(vk, 0, 0x0002, UIntPtr.Zero);
                return new() { ["ok"] = true };
            }
            case "hotkey":
            {
                if (args.TryGetProperty("keys", out var ks))
                {
                    string spec = ks.ValueKind == JsonValueKind.Array
                        ? string.Join("+", ks.EnumerateArray().Select(e => e.GetString() ?? ""))
                        : (ks.GetString() ?? "");
                    SendHotkey(spec);
                }
                return new() { ["ok"] = true };
            }
            case "wait":
            {
                double secs = args.TryGetProperty("seconds", out var sEl) ? Math.Clamp(sEl.GetDouble(), 0.2, 5.0) : 1.0;
                var end = DateTime.UtcNow.AddSeconds(secs);
                while (DateTime.UtcNow < end) { CheckAbort(ct); Thread.Sleep(50); }
                return new() { ["ok"] = true };
            }
            case "take_screenshot":
                return new() { ["ok"] = true };
            default:
                return new() { ["error"] = $"Bilinmeyen görsel eylem: {actionName}" };
        }
    }
}
