using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace WinSetup;

public sealed class GitHubAsset
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("browser_download_url")] public string BrowserDownloadUrl { get; set; } = "";
    [JsonPropertyName("size")] public long Size { get; set; }
}

public sealed class GitHubRelease
{
    [JsonPropertyName("tag_name")] public string TagName { get; set; } = "";
    [JsonPropertyName("prerelease")] public bool Prerelease { get; set; }
    [JsonPropertyName("assets")] public List<GitHubAsset> Assets { get; set; } = new();
}

public sealed class InstallOptions
{
    public string Location { get; init; } = "";
    public string Override { get; init; } = "";
    public string Architecture { get; init; } = "";
    public string Version { get; init; } = "";
    public bool Force { get; init; }
}

public static class Winget
{
    private const string BaseArgs = "--disable-interactivity --silent --accept-package-agreements --accept-source-agreements";

    // GitHub требует User-Agent, иначе отвечает 403
    private static readonly HttpClient Http = CreateHttp();
    private static readonly Dictionary<string, List<GitHubRelease>> ReleaseCache = new(StringComparer.OrdinalIgnoreCase);

    private static HttpClient CreateHttp()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("WinSetup-App");
        return http;
    }

    // Релизы кэшируются на сессию: без токена у GitHub API лимит 60 запросов в час
    public static async Task<List<GitHubRelease>> GetReleasesAsync(string repo, CancellationToken ct = default)
    {
        repo = repo.Trim().Trim('/');
        if (ReleaseCache.TryGetValue(repo, out var cached)) return cached;
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repo}/releases?per_page=10");
        req.Headers.UserAgent.ParseAdd("WinSetup-App");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        var list = await resp.Content.ReadFromJsonAsync<List<GitHubRelease>>(cancellationToken: ct).ConfigureAwait(false) ?? new();
        ReleaseCache[repo] = list;
        return list;
    }

    public static async Task<bool> IsAvailableAsync(CancellationToken ct = default)
    {
        try { return await RunProcessAsync("winget", "--version", null, ct) == 0; }
        catch { return false; }
    }

    // Один вызов winget list на весь каталог: поштучная проверка была бы в разы дольше
    public static async Task<HashSet<string>> GetInstalledAsync(CancellationToken ct, Action<string>? log = null)
    {
        var lines = new List<string>();
        try
        {
            await RunProcessAsync("winget", "list --disable-interactivity --accept-source-agreements", l => { lock (lines) lines.Add(l); }, ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            log?.Invoke("Не удалось получить список установленных: " + ex.Message);
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
        return ParseInstalled(lines);
    }

    // winget list для программ из обычного установщика (Edge, Discord и т.п.) отдаёт ARP-идентификаторы
    // вместо winget-ID, поэтому дополнительно сверяемся с именами из реестра установленных программ
    public static HashSet<string> GetInstalledNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(RegistryKey root, string subPath)
        {
            try
            {
                using var key = root.OpenSubKey(subPath);
                if (key == null) return;
                foreach (var sub in key.GetSubKeyNames())
                {
                    try
                    {
                        using var item = key.OpenSubKey(sub);
                        if (item == null) continue;
                        if (item.GetValue("DisplayName") is string dn && dn.Trim().Length > 0)
                        {
                            dn = dn.Trim();
                            names.Add(dn);
                            // «MSI Afterburner 4.6.6», «Inno Setup 7.1.1» → базовое имя без хвостовой версии
                            string baseName = Regex.Replace(dn, @"\s+v?\d+(\.\d+)*$", "").Trim();
                            if (baseName.Length > 0) names.Add(baseName);
                        }
                        if (sub.Trim().Length > 0) names.Add(sub.Trim());
                    }
                    catch { /* нет доступа к ключу — пропускаем */ }
                }
            }
            catch { /* ветка реестра недоступна */ }
        }
        const string uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        Add(Registry.LocalMachine, uninstall);
        Add(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\" + uninstall);
        Add(Registry.CurrentUser, uninstall);
        return names;
    }

    // Столбец Id определяется по позиции ячейки "Id"/"ИД" в шапке таблицы, а не делением строки по пробелам:
    // длинные названия программ не сдвигают столбцы
    public static HashSet<string> ParseInstalled(IEnumerable<string> lines)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int idStart = -1, idEnd = int.MaxValue;
        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            if (line.Length == 0 || line.Trim().All(c => c == '-')) continue;

            if (idStart < 0)
            {
                // Ячейки шапки разделены двумя и более пробелами; "Имя"/"Name" может содержать одиночные пробелы
                var cells = Regex.Matches(line, @"\S.*?(?=\s{2,}|$)");
                for (int i = 0; i < cells.Count; i++)
                {
                    var title = cells[i].Value.Trim();
                    if (!title.Equals("Id", StringComparison.OrdinalIgnoreCase) && !title.Equals("Ид", StringComparison.OrdinalIgnoreCase)) continue;
                    idStart = cells[i].Index;
                    idEnd = i + 1 < cells.Count ? cells[i + 1].Index : int.MaxValue;
                    break;
                }
                continue;
            }

            if (idStart >= line.Length) continue;
            var id = line.Substring(idStart, Math.Min(idEnd, line.Length) - idStart).Trim();
            if (id.Length > 0) ids.Add(id);
        }
        return ids;
    }

    public static Task<int> InstallAsync(AppItem app, InstallOptions o, Action<string> onLine, CancellationToken ct)
    {
        // Пакеты Microsoft Store: без --silent/--location, источник msstore
        if (app.IsStore)
            return RunProcessAsync("winget", "install --id " + Quote(app.EffectiveWingetId) + " -e --source msstore --disable-interactivity --accept-package-agreements --accept-source-agreements", onLine, ct);
        var args = new StringBuilder("install --id ").Append(Quote(app.EffectiveWingetId)).Append(" -e --source winget ").Append(BaseArgs);
        if (!string.IsNullOrWhiteSpace(o.Location)) args.Append(" --location ").Append(Quote(o.Location));
        if (!string.IsNullOrWhiteSpace(o.Override)) args.Append(" --override ").Append(Quote(o.Override));
        if (!string.IsNullOrWhiteSpace(o.Architecture)) args.Append(" --architecture ").Append(o.Architecture);
        if (!string.IsNullOrWhiteSpace(o.Version)) args.Append(" --version ").Append(Quote(o.Version));
        if (o.Force) args.Append(" --force"); // --force у winget install = переустановка/обновление поверх установленной версии
        return RunProcessAsync("winget", args.ToString(), onLine, ct);
    }

    // Прямая установка: скачать .exe/.msi в %TEMP%, запустить с silentArgs, удалить файл
    public static async Task<int> InstallDirectAsync(AppItem app, Action<string> log, CancellationToken ct)
    {
        var url = app.DirectUrl!.Trim();
        string file = Path.Combine(Path.GetTempPath(), "WinSetup", FileNameFromUrl(url));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            log($"Скачивание: {url}");
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("WinSetup/1.0"); // некоторые сайты без User-Agent отвечают 403
                using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                resp.EnsureSuccessStatusCode();
                await using var fs = File.Create(file);
                await resp.Content.CopyToAsync(fs, ct).ConfigureAwait(false);
            }
            log($"Скачано: {Path.GetFileName(file)} ({new FileInfo(file).Length / 1048576.0:0.#} МБ)");
            return await InstallDownloadedAsync(file, app.SilentArgs, log, ct).ConfigureAwait(false);
        }
        finally
        {
            try { if (File.Exists(file)) File.Delete(file); } catch { /* установщик ещё держит файл — останется в %TEMP%\WinSetup */ }
        }
    }

    // GitHub Releases: скачать asset выбранного релиза; .exe/.msi запустить, .zip распаковать
    public static async Task<int> InstallGitHubAsync(AppItem app, InstallOptions o, Action<string> log, CancellationToken ct)
    {
        string repo = app.GithubRepo!.Trim().Trim('/');
        log($"GitHub: получение релизов {repo}…");
        var releases = await GetReleasesAsync(repo, ct).ConfigureAwait(false);
        if (releases.Count == 0) throw new InvalidOperationException("У репозитория нет релизов.");

        bool latest = string.IsNullOrWhiteSpace(o.Version) || o.Version.StartsWith("Latest", StringComparison.OrdinalIgnoreCase);
        var release = latest
            ? releases.FirstOrDefault(r => !r.Prerelease) ?? releases[0]
            : releases.FirstOrDefault(r => r.TagName.Equals(o.Version.Trim(), StringComparison.OrdinalIgnoreCase))
              ?? throw new InvalidOperationException($"Релиз «{o.Version}» не найден.");
        var asset = PickAsset(release, app.AssetPattern)
            ?? throw new InvalidOperationException($"В релизе {release.TagName} нет подходящего файла.");
        log($"Релиз: {release.TagName}, файл: {asset.Name}");

        string file = Path.Combine(Path.GetTempPath(), "WinSetup", SafeFileName(asset.Name));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        try
        {
            await DownloadFileAsync(asset.BrowserDownloadUrl, file, asset.Size, log, ct).ConfigureAwait(false);

            if (!file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                return await InstallDownloadedAsync(file, o.Override, log, ct).ConfigureAwait(false);

            string dest = !string.IsNullOrWhiteSpace(o.Location) ? o.Location.Trim()
                : !string.IsNullOrWhiteSpace(app.ExtractTo) ? Environment.ExpandEnvironmentVariables(app.ExtractTo.Trim())
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinSetup", app.Id);
            dest = Path.GetFullPath(dest);
            Directory.CreateDirectory(dest);
            log($"Распаковка в {dest}…");
            ZipFile.ExtractToDirectory(file, dest, overwriteFiles: true); // перезапись — обновление поверх старой версии
            log("Распаковка завершена.");
            return 0;
        }
        finally
        {
            try { if (File.Exists(file)) File.Delete(file); } catch { /* файл ещё занят — останется в %TEMP%\WinSetup */ }
        }
    }

    private static GitHubAsset? PickAsset(GitHubRelease release, string? pattern)
    {
        // автогенерируемые GitHub архивы исходников не устанавливаем
        var assets = release.Assets
            .Where(a => !string.IsNullOrWhiteSpace(a.BrowserDownloadUrl)
                        && !a.Name.StartsWith("Source code", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (assets.Count == 0) return null;

        if (!string.IsNullOrWhiteSpace(pattern))
        {
            string rx = "^" + Regex.Escape(pattern.Trim()).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            var match = assets.FirstOrDefault(a => Regex.IsMatch(a.Name, rx, RegexOptions.IgnoreCase));
            if (match != null) return match;
        }
        return assets.FirstOrDefault(a =>
            a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
            a.Name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) ||
            a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task DownloadFileAsync(string url, string file, long expectedSize, Action<string> log, CancellationToken ct)
    {
        log($"Скачивание: {url}");
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? expectedSize;
        await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var fs = File.Create(file);
        var buf = new byte[81920];
        long done = 0;
        int lastStep = -1;
        var sw = Stopwatch.StartNew();
        int n;
        while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
        {
            await fs.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
            done += n;
            if (total > 0)
            {
                int step = (int)(done * 10 / total); // шаг 10%
                if (step != lastStep)
                {
                    lastStep = step;
                    log($"Прогресс: {done * 100 / total}% ({done / 1048576.0:0.#}/{total / 1048576.0:0.#} МБ)");
                }
            }
            else if (sw.ElapsedMilliseconds >= 2000)
            {
                sw.Restart();
                log($"Скачано: {done / 1048576.0:0.#} МБ");
            }
        }
        log($"Скачано: {Path.GetFileName(file)} ({done / 1048576.0:0.#} МБ)");
    }

    private static string SafeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Length == 0 ? "download.bin" : name;
    }

    // .exe/.msi из %TEMP%: override важнее silentArgs из каталога, для .msi по умолчанию тихий режим
    private static async Task<int> InstallDownloadedAsync(string file, string? overrideArgs, Action<string> log, CancellationToken ct)
    {
        bool msi = file.EndsWith(".msi", StringComparison.OrdinalIgnoreCase);
        string silent = overrideArgs?.Trim() ?? "";
        string args = msi
            ? $"/i {Quote(file)} {(silent.Length > 0 ? silent : "/qn /norestart")}"
            : silent;
        log("Запуск установщика (подтвердите запрос UAC, если он появится)…");
        return await RunElevatedAsync(msi ? "msiexec.exe" : file, args, log, ct).ConfigureAwait(false);
    }

    private static string FileNameFromUrl(string url)
    {
        string name = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? Path.GetFileName(uri.LocalPath) : "";
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Length == 0 || !name.Contains('.') ? "installer.exe" : name;
    }

    // Прямые установщики обычно требуют прав администратора: ShellExecute с runas показывает UAC,
    // но вывод процесса перехватить нельзя — для них это не нужно
    private static async Task<int> RunElevatedAsync(string fileName, string args, Action<string> log, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var psi = new ProcessStartInfo(fileName, args) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
        using var p = new Process { StartInfo = psi };
        try { p.Start(); }
        catch (Win32Exception ex)
        {
            log("Не удалось запустить установщик: " + ex.Message); // 1223 — пользователь отклонил UAC
            return -1;
        }
        using var reg = ct.Register(() => { try { if (!p.HasExited) p.Kill(); } catch { /* процесс с правами администратора без UAC не убить */ } });
        await p.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        return p.ExitCode;
    }

    // ---------- Драйверы: устройства из реестра и обновления через Windows Update ----------

    public static string DescribeDevices(IEnumerable<string> classes)
    {
        var parts = new List<string>();
        foreach (var cls in classes)
        {
            string? text = DescribeClass(cls);
            if (!string.IsNullOrEmpty(text)) parts.Add(text);
        }
        return string.Join(" · ", parts);
    }

    private static readonly Dictionary<string, string> DeviceClassGuids = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Display"] = "{4d36e968-e325-11ce-bfc1-08002be10318}",
        ["Media"] = "{4d36e96c-e325-11ce-bfc1-08002be10318}",
        ["Net"] = "{4d36e972-e325-11ce-bfc1-08002be10318}",
        ["System"] = "{4d36e97d-e325-11ce-bfc1-08002be10318}",
        ["SCSIAdapter"] = "{4d36e97b-e325-11ce-bfc1-08002be10318}",
    };
    private static readonly Dictionary<string, string> DeviceCache = new(StringComparer.OrdinalIgnoreCase);

    private static string DescribeClass(string cls)
    {
        lock (DeviceCache)
        {
            if (DeviceCache.TryGetValue(cls, out var cached)) return cached;
        }
        string result = "";
        try
        {
            if (DeviceClassGuids.TryGetValue(cls, out var guid))
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + guid);
                if (key != null)
                {
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var parts = new List<string>();
                    foreach (var sub in key.GetSubKeyNames())
                    {
                        try
                        {
                            using var item = key.OpenSubKey(sub);
                            if (item == null) continue;
                            string desc = (item.GetValue("DriverDesc") as string ?? "").Trim();
                            string provider = (item.GetValue("ProviderName") as string ?? "").Trim();
                            string match = (item.GetValue("MatchingDeviceId") as string ?? "").Trim();
                            string version = (item.GetValue("DriverVersion") as string ?? "").Trim();
                            if (desc.Length == 0) continue;
                            // Оставляем реальные устройства, а не виртуальные/системные заглушки Microsoft
                            if (provider.Contains("Microsoft", StringComparison.OrdinalIgnoreCase)) continue;
                            if (cls == "Media" && provider.Contains("Valve", StringComparison.OrdinalIgnoreCase)) continue;
                            if (match.StartsWith("ROOT\\", StringComparison.OrdinalIgnoreCase) || match.StartsWith("SW\\", StringComparison.OrdinalIgnoreCase)) continue;
                            if (cls == "System" && (match.StartsWith("*", StringComparison.Ordinal) || match.StartsWith("PCI\\CC_", StringComparison.OrdinalIgnoreCase))) continue;
                            if (!seen.Add(desc)) continue;
                            parts.Add(version.Length > 0 ? $"{desc} ({version})" : desc);
                            if (parts.Count >= 3) break;
                        }
                        catch { /* нет доступа к подключу — пропускаем */ }
                    }
                    result = string.Join(", ", parts);
                }
            }
        }
        catch { /* реестр недоступен */ }
        lock (DeviceCache) { DeviceCache[cls] = result; }
        return result;
    }

    private static string SafeStr(Func<string> get)
    {
        try { return get() ?? ""; } catch { return ""; }
    }

    // Ищем в Windows Update только драйверные обновления для нужных классов устройств
    public static List<object> SearchDriverUpdates(IEnumerable<string> classes, CancellationToken ct)
    {
        var wanted = new HashSet<string>(classes, StringComparer.OrdinalIgnoreCase);
        var found = new List<object>();
        ct.ThrowIfCancellationRequested();
        var sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session")
            ?? throw new InvalidOperationException("Служба Windows Update недоступна.");
        dynamic session = Activator.CreateInstance(sessionType)!;
        dynamic searcher = session.CreateUpdateSearcher();
        dynamic result = searcher.Search("IsInstalled=0 and Type='Driver'");
        dynamic updates = result.Updates;
        int count = updates.Count;
        for (int i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            dynamic u = updates.Item(i);
            string cls = SafeStr(() => u.DriverClass);
            if (!wanted.Contains(cls)) continue;
            found.Add(u);
        }
        return found;
    }

    public static string UpdateTitle(object update)
    {
        dynamic u = update;
        return SafeStr(() => u.Title);
    }

    public static (bool Success, bool RebootRequired, string Message) DownloadAndInstallDriver(object update, CancellationToken ct, Action<string> log)
    {
        ct.ThrowIfCancellationRequested();
        dynamic u = update;
        string title = SafeStr(() => u.Title);
        if (u.EulaAccepted == false) u.AcceptEula();
        var sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session")
            ?? throw new InvalidOperationException("Служба Windows Update недоступна.");
        dynamic session = Activator.CreateInstance(sessionType)!;
        var collType = Type.GetTypeFromProgID("Microsoft.Update.UpdateColl")
            ?? throw new InvalidOperationException("Компонент Windows Update недоступен.");
        dynamic coll = Activator.CreateInstance(collType)!;
        coll.Add(u);

        log($"Скачивание драйвера: {title}…");
        dynamic downloader = session.CreateUpdateDownloader();
        downloader.Updates = coll;
        int dl = downloader.Download();
        if (dl is not (2 or 3)) return (false, false, $"ошибка загрузки, код {dl}");
        ct.ThrowIfCancellationRequested();

        log($"Установка драйвера: {title}…");
        dynamic installer = session.CreateUpdateInstaller();
        installer.Updates = coll;
        dynamic res = installer.Install();
        int rc = res.ResultCode;
        bool reboot = false;
        try { reboot = res.RebootRequired; } catch { /* свойство может отсутствовать */ }
        if (rc is 2 or 3) return (true, reboot, "");
        return (false, reboot, $"ошибка установки, код {rc}");
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

    private static async Task<int> RunProcessAsync(string fileName, string args, Action<string>? onLine, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var psi = new ProcessStartInfo(fileName, args)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            // winget пишет UTF-8; без этого русский текст и прогресс в логе превращаются в кракозябры
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        using var p = new Process { StartInfo = psi };
        p.OutputDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) onLine?.Invoke(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) onLine?.Invoke(e.Data); };
        // Отмена убивает всё дерево процессов (winget + запущенный им установщик)
        using var reg = ct.Register(() => { try { if (!p.HasExited) p.Kill(true); } catch { /* процесс уже завершился */ } });
        p.Start();
        if (ct.IsCancellationRequested) { try { p.Kill(true); } catch { } }
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        // WaitForExitAsync не гарантирует сброс асинхронных потоков, а ждать отмену через токен нельзя — процесс убиваем сами
        await p.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        p.WaitForExit();
        return p.ExitCode;
    }
}
