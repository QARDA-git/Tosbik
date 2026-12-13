using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using TosbikSharp.Services;

namespace TosbikSharp;

public partial class App : System.Windows.Application
{
    private static Mutex? _singleInstanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Software rendering for our tiny 100x56 pixel-art widget avoids loading 160+ MB of GPU/Direct3D driver DLLs!
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        base.OnStartup(e);

        bool createdNew;
        _singleInstanceMutex = new Mutex(true, "Local\\TosbikAntigravityPetSingleInstance_v2", out createdNew);
        if (!createdNew)
        {
            SystemWin.BringExistingToFront();
            Shutdown();
            return;
        }

        var win = new MainWindow();
        MainWindow = win;
        win.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _singleInstanceMutex?.ReleaseMutex(); } catch { }
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
