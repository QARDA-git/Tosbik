using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace TosbikSharp.Services;

public static class SystemWin
{
    public const string WindowTitle = "Tosbik — Antigravity Pet";
    private const string StartupRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValueName = "TosbikAntigravityPet";

    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public static readonly IntPtr HWND_BOTTOM = new(1);
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;
    public const int SW_RESTORE = 9;
    public const int SW_SHOWMINNOACTIVE = 7;
    public const int SW_SHOWNORMAL = 1;
    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_NOREPEAT = 0x4000;
    public const uint VK_F9 = 0x78;
    public const int WM_HOTKEY = 0x0312;
    public const int WM_APP_SHOW_TOSBIK = 0x802A;
    public const int HOTKEY_ID = 0x5442;
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOOLWINDOW = 0x00000080L;
    private const long WS_EX_APPWINDOW = 0x00040000L;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindowW(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextLengthW(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool PostMessageW(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    public static void ApplyToolWindowStyle(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            long exStyle = IntPtr.Size == 8
                ? GetWindowLongPtr64(hwnd, GWL_EXSTYLE).ToInt64()
                : GetWindowLong32(hwnd, GWL_EXSTYLE);
            exStyle = (exStyle | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
            if (IntPtr.Size == 8)
                SetWindowLongPtr64(hwnd, GWL_EXSTYLE, new IntPtr(exStyle));
            else
                SetWindowLong32(hwnd, GWL_EXSTYLE, (int)exStyle);
        }
        catch { }
    }

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    [DllImport("user32.dll")]
    public static extern bool LockWorkStation();

    [DllImport("powrprof.dll")]
    public static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr ShellExecuteW(IntPtr hwnd, string lpOperation, string lpFile, string? lpParameters, string? lpDirectory, int nShowCmd);

    public static string GetWindowTitle(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return "";
        int len = GetWindowTextLengthW(hwnd);
        if (len <= 0) return "";
        var sb = new StringBuilder(len + 1);
        GetWindowTextW(hwnd, sb, sb.Capacity);
        return sb.ToString().Trim();
    }

    public static string GetActiveWindowTitle() => GetWindowTitle(GetForegroundWindow());

    public static HashSet<IntPtr> ListVisibleWindows()
    {
        var set = new HashSet<IntPtr>();
        EnumWindows((h, _) =>
        {
            if (IsWindowVisible(h)) set.Add(h);
            return true;
        }, IntPtr.Zero);
        return set;
    }

    public static void EnforceTopmost(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || IsIconic(hwnd)) return;
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    public static bool BringExistingToFront()
    {
        var hwnd = FindWindowW(null, WindowTitle);
        if (hwnd == IntPtr.Zero) return false;
        PostMessageW(hwnd, WM_APP_SHOW_TOSBIK, IntPtr.Zero, IntPtr.Zero);
        if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
        SetForegroundWindow(hwnd);
        return true;
    }

    public static void RestoreForegroundSafely(IntPtr targetHwnd)
    {
        if (targetHwnd == IntPtr.Zero || !IsWindow(targetHwnd) || IsIconic(targetHwnd)) return;
        var curFg = GetForegroundWindow();
        if (curFg == targetHwnd) return;
        uint fgTid = curFg != IntPtr.Zero ? GetWindowThreadProcessId(curFg, out _) : 0;
        uint targetTid = GetWindowThreadProcessId(targetHwnd, out _);
        uint myTid = GetCurrentThreadId();
        bool a1 = false, a2 = false;
        try
        {
            if (fgTid != 0 && fgTid != myTid) a1 = AttachThreadInput(myTid, fgTid, true);
            if (targetTid != 0 && targetTid != myTid) a2 = AttachThreadInput(myTid, targetTid, true);
            SetForegroundWindow(targetHwnd);
        }
        finally
        {
            if (a1) AttachThreadInput(myTid, fgTid, false);
            if (a2) AttachThreadInput(myTid, targetTid, false);
        }
    }

    public static bool TryShellExecute(string file, string? args, int showCmd, out int resultCode)
    {
        var res = ShellExecuteW(IntPtr.Zero, "open", file, args, null, showCmd);
        resultCode = (int)res.ToInt64();
        return resultCode > 32;
    }

    public static void StartFocusGuard(IntPtr prevHwnd, HashSet<IntPtr> beforeHwnds, bool minimizeNew = false, double durationSec = 2.4)
    {
        if (prevHwnd == IntPtr.Zero || !IsWindow(prevHwnd) || IsIconic(prevHwnd)) return;
        if (GetWindowTitle(prevHwnd) == WindowTitle) return;
        Task.Run(async () =>
        {
            var handled = new HashSet<IntPtr>();
            var deadline = DateTime.UtcNow.AddSeconds(durationSec);
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(80);
                var curFg = GetForegroundWindow();
                if (curFg == IntPtr.Zero || curFg == prevHwnd) continue;
                if (GetWindowTitle(curFg) == WindowTitle) continue;
                bool isNew = !beforeHwnds.Contains(curFg);
                if (handled.Contains(curFg)) continue;
                if (isNew)
                {
                    handled.Add(curFg);
                    if (minimizeNew)
                        ShowWindow(curFg, SW_SHOWMINNOACTIVE);
                    else
                        SetWindowPos(curFg, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    RestoreForegroundSafely(prevHwnd);
                }
                else
                {
                    handled.Add(curFg);
                    SetWindowPos(curFg, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    RestoreForegroundSafely(prevHwnd);
                }
            }
        });
    }

    public static bool IsStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, false);
            var val = key?.GetValue(StartupValueName)?.ToString();
            return !string.IsNullOrWhiteSpace(val);
        }
        catch { return false; }
    }

    public static (bool Ok, bool Enabled, string Message) SetStartupEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, true)
                ?? Registry.CurrentUser.CreateSubKey(StartupRegPath);
            if (enabled)
            {
                var exe = Path.Combine(AppPaths.RootDir, "Tosbik.exe");
                if (!File.Exists(exe)) exe = Environment.ProcessPath ?? exe;
                key.SetValue(StartupValueName, $"\"{exe}\"");
                return (true, true, "Başlangıca eklendi ✓");
            }
            key.DeleteValue(StartupValueName, false);
            return (true, false, "Başlangıçtan kaldırıldı ✓");
        }
        catch (Exception ex)
        {
            return (false, IsStartupEnabled(), $"Başlangıç hatası: {ex.Message}");
        }
    }

    public static (bool Allowed, string Label) GetWindowsMicPermission()
    {
        string[] paths =
        [
            @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone",
            @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged",
        ];
        bool allowed = true;
        foreach (var p in paths)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(p, false);
                var v = key?.GetValue("Value")?.ToString()?.Trim().ToLowerInvariant();
                if (v == "deny") allowed = false;
            }
            catch { }
        }
        return (allowed, allowed ? "İzin Açık ✓" : "İzin Kapalı ✕");
    }

    public static void OpenWindowsMicSettings()
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:privacy-microphone") { UseShellExecute = true }); }
        catch { }
    }
}
