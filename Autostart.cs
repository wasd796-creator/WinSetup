using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WinSetup;

public static class Autostart
{
    private static readonly string[] BadExeParts =
    {
        "unins", "uninstall", "setup", "install", "update", "updater", "crash", "helper", "repair", "elevate", "notification", "createdump",
    };

    private static string LnkPath(string id) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), id + ".lnk");

    public static bool Exists(string id) => File.Exists(LnkPath(id));

    public static bool Delete(string id)
    {
        try
        {
            var path = LnkPath(id);
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }
        catch { return false; }
    }

    public static bool Create(string id, string name, string target, string? args = null)
    {
        dynamic? shell = null, lnk = null;
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return false;
            // COM через позднее связывание, чтобы не тащить ссылку на Interop.WScript
            shell = Activator.CreateInstance(type);
            if (shell is null) return false;
            lnk = shell.CreateShortcut(LnkPath(id));
            lnk.TargetPath = target;
            if (!string.IsNullOrEmpty(args)) lnk.Arguments = args;
            lnk.WorkingDirectory = Path.GetDirectoryName(target) ?? "";
            lnk.Description = name;
            lnk.Save();
            return true;
        }
        catch { return false; }
        finally
        {
            if (lnk is not null) Marshal.FinalReleaseComObject(lnk);
            if (shell is not null) Marshal.FinalReleaseComObject(shell);
        }
    }

    // Ищет исполняемый файл для ярлыка автозагрузки: явный путь из каталога, папка установки,
    // ярлык в меню «Пуск» или запись в списке установленных программ.
    public static string? ResolveTarget(AppItem app, string? location)
    {
        string known = string.IsNullOrWhiteSpace(app.AutostartTarget) ? "" : Environment.ExpandEnvironmentVariables(app.AutostartTarget.Trim());
        bool knownRelative = known.Length > 0 && !Path.IsPathRooted(known);

        // GitHub-архивы распаковываются в выбранную папку, ExtractTo или %LOCALAPPDATA%\WinSetup\<id>
        string defaultExtract = app.IsGitHub
            ? (!string.IsNullOrWhiteSpace(app.ExtractTo) ? Environment.ExpandEnvironmentVariables(app.ExtractTo.Trim())
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinSetup", app.Id))
            : "";
        string? effectiveLocation = !string.IsNullOrWhiteSpace(location) && Directory.Exists(location) ? location
            : app.IsGitHub && defaultExtract.Length > 0 && Directory.Exists(defaultExtract) ? defaultExtract
            : null;

        if (knownRelative)
        {
            if (effectiveLocation == null) return null;
            string direct = Path.Combine(effectiveLocation, known);
            if (File.Exists(direct)) return direct;
            try
            {
                // в архиве Zapret файлы лежат ещё и во вложенной папке версии
                var found = Directory.EnumerateFiles(effectiveLocation, Path.GetFileName(known), SearchOption.AllDirectories)
                    .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                if (found != null) return found;
            }
            catch { /* нет доступа к папке */ }
            known = "";
        }

        if (effectiveLocation != null)
        {
            var fromLocation = FindExeInDir(effectiveLocation, app, known.Length > 0 ? Path.GetFileName(known) : null);
            if (fromLocation != null) return fromLocation;
        }
        if (known.Length > 0 && File.Exists(known)) return known;
        return FindStartMenuTarget(app) ?? FindUninstallTarget(app);
    }

    private static List<string> MatchNames(AppItem app)
    {
        var id = !string.IsNullOrWhiteSpace(app.WingetId) ? app.WingetId : app.Id;
        var parts = id.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var names = new List<string> { Normalize(app.Name) };
        if (parts.Length > 0) names.Add(Normalize(parts[^1]));
        return names.Where(n => n.Length > 0).Distinct().ToList();
    }

    private static string Normalize(string value)
    {
        var chars = value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray();
        return new string(chars);
    }

    private static int MatchScore(string candidate, List<string> targets)
    {
        int best = 0;
        foreach (var target in targets)
        {
            if (candidate.Equals(target, StringComparison.Ordinal)) return 100;
            if (target.Length >= 5 && candidate.Contains(target, StringComparison.Ordinal)) best = Math.Max(best, 75);
            if (candidate.Length >= 4 && target.Contains(candidate, StringComparison.Ordinal)) best = Math.Max(best, 65);
        }
        return best;
    }

    private static bool IsBadExe(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        return BadExeParts.Any(name.Contains);
    }

    private static string? FindExeInDir(string dir, AppItem app, string? exactFile)
    {
        var files = new List<string>();
        var queue = new Queue<(string Dir, int Depth)>();
        queue.Enqueue((dir, 0));
        while (queue.Count > 0 && files.Count < 500)
        {
            var (d, depth) = queue.Dequeue();
            try { files.AddRange(Directory.EnumerateFiles(d, "*.exe", SearchOption.TopDirectoryOnly)); }
            catch { /* нет доступа к папке — пропускаем */ }
            if (depth >= 3) continue;
            try
            {
                foreach (var sub in Directory.EnumerateDirectories(d))
                {
                    var name = Path.GetFileName(sub).ToLowerInvariant();
                    if (!name.Contains("unins") && !name.Contains("install") && !name.Contains("update")) queue.Enqueue((sub, depth + 1));
                }
            }
            catch { /* нет доступа к папке — пропускаем */ }
        }

        if (!string.IsNullOrEmpty(exactFile))
        {
            var exact = files.FirstOrDefault(f => Path.GetFileName(f).Equals(exactFile, StringComparison.OrdinalIgnoreCase) && !IsBadExe(f));
            if (exact != null) return exact;
        }

        var names = MatchNames(app);
        string? best = null;
        int bestScore = 0, bestLength = int.MaxValue;
        foreach (var file in files)
        {
            if (IsBadExe(file)) continue;
            int score = MatchScore(Normalize(Path.GetFileNameWithoutExtension(file)), names);
            if (score == 0) continue;
            if (score > bestScore || (score == bestScore && file.Length < bestLength))
            {
                best = file;
                bestScore = score;
                bestLength = file.Length;
            }
        }
        return best;
    }

    private static string? ResolveShortcut(string lnkPath)
    {
        dynamic? shell = null, lnk = null;
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return null;
            shell = Activator.CreateInstance(type);
            if (shell is null) return null;
            lnk = shell.CreateShortcut(lnkPath);
            var target = (string?)lnk.TargetPath;
            return string.IsNullOrWhiteSpace(target) ? null : Environment.ExpandEnvironmentVariables(target);
        }
        catch { return null; }
        finally
        {
            if (lnk is not null) Marshal.FinalReleaseComObject(lnk);
            if (shell is not null) Marshal.FinalReleaseComObject(shell);
        }
    }

    private static string? FindStartMenuTarget(AppItem app)
    {
        var names = MatchNames(app);
        string? best = null;
        int bestScore = 0;
        var roots = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs"),
        };
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            IEnumerable<string> links;
            try { links = Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories).ToList(); }
            catch { continue; }
            foreach (var link in links)
            {
                var title = Normalize(Path.GetFileNameWithoutExtension(link));
                if (title.Contains("uninstall") || title.Contains("удал")) continue;
                int score = MatchScore(title, names);
                if (score <= bestScore) continue;
                var target = ResolveShortcut(link);
                if (target is null || !File.Exists(target) || IsBadExe(target)) continue;
                best = target;
                bestScore = score;
                if (score >= 100) return best;
            }
        }
        return bestScore >= 65 ? best : null;
    }

    private static string? FindUninstallTarget(AppItem app)
    {
        var names = MatchNames(app);
        const string uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var root = baseKey.OpenSubKey(uninstall);
                if (root is null) continue;
                foreach (var subName in root.GetSubKeyNames())
                {
                    try
                    {
                        using var key = root.OpenSubKey(subName);
                        if (key is null) continue;
                        var display = key.GetValue("DisplayName") as string;
                        if (string.IsNullOrWhiteSpace(display)) continue;
                        // Точное совпадение надёжнее: в реестре много похожих версий и дополнений
                        if (MatchScore(Normalize(display), names) < 75) continue;

                        var icon = key.GetValue("DisplayIcon") as string;
                        var exe = ExeFromDisplayIcon(icon);
                        if (exe != null) return exe;

                        var location = key.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrWhiteSpace(location) && Directory.Exists(location))
                        {
                            var fromLocation = FindExeInDir(location, app, null);
                            if (fromLocation != null) return fromLocation;
                        }
                    }
                    catch { /* пропускаем недоступную запись */ }
                }
            }
            catch { /* нет доступа к ветке реестра */ }
        }
        return null;
    }

    private static string? ExeFromDisplayIcon(string? icon)
    {
        if (string.IsNullOrWhiteSpace(icon)) return null;
        var value = Environment.ExpandEnvironmentVariables(icon.Trim());
        if (value.StartsWith('"'))
        {
            int end = value.IndexOf('"', 1);
            if (end > 1) value = value[1..end];
        }
        else
        {
            int comma = value.LastIndexOf(',');
            if (comma > 0 && int.TryParse(value[(comma + 1)..].Trim(), out _)) value = value[..comma];
        }
        value = value.Trim();
        return value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(value) ? value : null;
    }
}
