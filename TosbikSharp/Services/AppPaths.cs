using System.IO;

namespace TosbikSharp.Services;

/// <summary>
/// Resolves shared data paths in the project root so C# and existing JSON files stay 100% compatible.
/// </summary>
public static class AppPaths
{
    public static string RootDir { get; } = ResolveRootDir();

    public static string PetDataFile => Path.Combine(RootDir, "pet_data.json");
    public static string ConfigFile => Path.Combine(RootDir, "pet_config.json");
    public static string MemoryFile => Path.Combine(RootDir, "pet_memory.json");
    public static string TimersFile => Path.Combine(RootDir, "pet_timers.json");
    public static string AuditLogFile => Path.Combine(RootDir, "pet_action_log.jsonl");
    public static string IconFile => Path.Combine(RootDir, "ui", "tosbik.ico");

    private static string ResolveRootDir()
    {
        var baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var cur = new DirectoryInfo(baseDir);
        for (int i = 0; i < 6 && cur != null; i++)
        {
            if (File.Exists(Path.Combine(cur.FullName, "pet_config.json")) ||
                File.Exists(Path.Combine(cur.FullName, "pet_data.json")) ||
                Directory.Exists(Path.Combine(cur.FullName, "ui")))
            {
                return cur.FullName;
            }
            cur = cur.Parent;
        }
        return baseDir;
    }
}
