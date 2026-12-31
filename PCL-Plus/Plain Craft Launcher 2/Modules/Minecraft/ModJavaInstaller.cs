using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;
using PCL.Core.Minecraft;
using PCL.Core.Minecraft.Java;
using PCL.Core.Utils.OS;

namespace PCL;

public enum JavaInstallStage
{
    Preparing,
    Querying,
    Downloading,
    Verifying,
    Extracting,
    Validating,
    Configuring,
    Completed,
    Canceled,
    Failed
}

public sealed record JavaInstallProgress(JavaInstallStage Stage, double Percent, string Title, string Detail);

public sealed class JavaInstallOutcome
{
    public bool Success { get; init; }
    public bool Canceled { get; init; }
    public string Message { get; init; } = "";
    public string ErrorDetail { get; init; } = "";
    public string JavaExePath { get; init; } = "";
    public string JavaVersion { get; init; } = "";
    public string InstallFolder { get; init; } = "";
    public bool SetAsDefault { get; init; }
    public double ElapsedSeconds { get; init; }
}

public enum JavaDownloadSource
{
    Auto = 0,
    Official = 1
}

public sealed record JavaInstallPackage(
    int FeatureVersion,
    string ImageType,
    string Architecture,
    string VersionName,
    string ReleaseName,
    string DownloadUrl,
    string Checksum,
    long Size,
    string FileName);

public sealed record JavaUninstallOutcome(bool Removed, bool FilesDeleted, string Message);

/// <summary>
///     Java 快捷安装与卸载后端：
///     从 Adoptium（Eclipse Temurin）官方 API 获取安装包 → 下载并报告进度 → SHA-256 校验 → 解压到 PCL\Java
///     → 运行 java.exe -version 验证 → 登记到 JavaManager 并可设为全局默认 Java。
///     所有临时文件在取消或失败时清理，绝不在校验通过前替换已有安装目录。
/// </summary>
public static class ModJavaInstaller
{
    private static readonly HttpClient Http = _CreateHttpClient();

    public static string ManagedRoot => Path.Combine(ModBase.exePath, "PCL", "Java");

    public static string CurrentArchitecture =>
        SystemInfo.IsArm64System ? "aarch64" : SystemInfo.Is32BitSystem ? "x86" : "x64";

    private static HttpClient _CreateHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(20),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        };
        var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("PCLPlus-JavaManager/1.0");
        return client;
    }

    public static string TargetFolder(int feature, bool isJdk)
    {
        var image = isJdk ? "jdk" : "jre";
        return Path.Combine(ManagedRoot, $"Temurin-{feature}-{image}-{CurrentArchitecture}");
    }

    public static string DisplayName(int feature, bool isJdk) =>
        $"Temurin Java {feature} {(isJdk ? "JDK" : "JRE")}（{CurrentArchitecture}）";

    public static string FormatSize(long bytes)
    {
        if (bytes < 0) bytes = 0;
        if (bytes >= 1024L * 1024 * 1024) return $"{bytes / 1024.0 / 1024.0 / 1024.0:0.00} GB";
        if (bytes >= 1024L * 1024) return $"{bytes / 1024.0 / 1024.0:0.0} MB";
        if (bytes >= 1024) return $"{bytes / 1024.0:0.0} KB";
        return $"{bytes} B";
    }

    #region 快捷安装

    public static async Task<JavaInstallOutcome> InstallAsync(int feature, bool isJdk, bool setDefault,
        JavaDownloadSource downloadSource, IProgress<JavaInstallProgress>? progress, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var image = isJdk ? "jdk" : "jre";
        var arch = CurrentArchitecture;
        string? workDir = null;
        string? zipPath = null;
        string? stagingDir = null;
        string? finalDir = null;
        var createdFinal = false;

        void Report(JavaInstallStage stage, double percent, string title, string detail = "") =>
            progress?.Report(new JavaInstallProgress(stage, Math.Clamp(percent, 0, 100), title, detail));

        try
        {
            ct.ThrowIfCancellationRequested();
            Report(JavaInstallStage.Preparing, 1, "准备安装", $"{DisplayName(feature, isJdk)} → {TargetFolder(feature, isJdk)}");

            // 1. 查询 Adoptium 最新版本信息（失败时回退到二进制直链，仅缺少校验值）
            JavaInstallPackage? package = null;
            string? apiError = null;
            try
            {
                Report(JavaInstallStage.Querying, 2, "正在获取下载信息", $"正在查询 Adoptium Temurin Java {feature} {image.ToUpperInvariant()}（{arch}）最新版本…");
                package = await _FetchPackageAsync(feature, image, arch, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                apiError = ex.Message;
                ModBase.Log(ex, $"[JavaInstaller] Adoptium API 查询失败，尝试回退直链：{ex.Message}", ModBase.LogLevel.Debug);
            }

            if (package is null)
            {
                package = new JavaInstallPackage(feature, image, arch, $"Java {feature}（最新版）", $"temurin-{feature}",
                    $"https://api.adoptium.net/v3/binary/latest/{feature}/ga/windows/{arch}/{image}/hotspot/normal/eclipse",
                    "", 0, $"Temurin-{feature}-{image}-{arch}.zip");
                Report(JavaInstallStage.Querying, 3, "已回退到直链下载", $"元数据接口不可用（{apiError}），将直接下载并依赖 java -version 验证。");
            }
            else
            {
                Report(JavaInstallStage.Querying, 4, "已获取下载信息",
                    $"{package.VersionName} · {FormatSize(package.Size)} · 校验方式：{(string.IsNullOrEmpty(package.Checksum) ? "java -version" : "SHA-256")}");
            }

            // 2. 磁盘空间检查（安装包 + 解压后约 2 倍，保留 256 MB 余量）
            Directory.CreateDirectory(ManagedRoot);
            var required = Math.Max(package.Size, 0) * 3 + 256L * 1024 * 1024;
            try
            {
                var root = Path.GetPathRoot(ManagedRoot);
                if (!string.IsNullOrEmpty(root))
                {
                    var drive = new DriveInfo(root);
                    if (drive.IsReady && drive.AvailableFreeSpace < required)
                        throw new IOException($"磁盘空间不足：安装 {DisplayName(feature, isJdk)} 至少需要约 {FormatSize(required)} 可用空间，当前 {root} 仅剩 {FormatSize(drive.AvailableFreeSpace)}。");
                }
            }
            catch (IOException)
            {
                throw;
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[JavaInstaller] 检查磁盘空间失败，继续安装", ModBase.LogLevel.Debug);
            }

            // 3. 下载到临时目录
            workDir = Path.Combine(Path.GetTempPath(), "PCLPlus-Java-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workDir);
            zipPath = Path.Combine(workDir, "package.zip");
            var sources = _BuildDownloadSources(package, downloadSource);
            Report(JavaInstallStage.Downloading, 5, "正在下载 Java 安装包",
                (package.Size > 0 ? $"{package.FileName}（{FormatSize(package.Size)}）" : package.FileName) +
                $" · 来源：{string.Join(" → ", sources.Select(x => x.Label))}");
            await _DownloadAsync(package, sources, zipPath, (received, total, speed, sourceLabel) =>
            {
                double percent;
                string sizeText;
                if (total > 0)
                {
                    percent = 5 + Math.Clamp(received / (double)total, 0, 1) * 67;
                    sizeText = $"{FormatSize(received)} / {FormatSize(total)}（{received * 100.0 / total:0.0}%）";
                }
                else
                {
                    percent = 5 + Math.Min(60, received / (30.0 * 1024 * 1024) * 60);
                    sizeText = $"已下载 {FormatSize(received)}（总大小未知）";
                }

                Report(JavaInstallStage.Downloading, percent, "正在下载 Java 安装包",
                    $"{package.FileName} · {sizeText} · {FormatSize((long)speed)}/s · 来源：{sourceLabel}");
            }, ct).ConfigureAwait(false);

            // 4. 校验 SHA-256
            if (!string.IsNullOrWhiteSpace(package.Checksum))
            {
                Report(JavaInstallStage.Verifying, 73, "正在校验安装包", "正在计算 SHA-256 并比对官方校验值…");
                var actual = await _ComputeSha256Async(zipPath, ct).ConfigureAwait(false);
                if (!actual.Equals(package.Checksum, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"安装包 SHA-256 校验失败：期望 {package.Checksum}，实际 {actual}。文件可能在下载过程中损坏，请重试。");
                Report(JavaInstallStage.Verifying, 75, "安装包校验通过", $"SHA-256：{actual[..16]}…");
            }
            else
            {
                Report(JavaInstallStage.Verifying, 75, "跳过 SHA-256 校验", "下载源未提供校验值，稍后通过 java.exe -version 验证安装包是否可用。");
            }

            // 5. 解压到工作目录
            stagingDir = Path.Combine(workDir, "extract");
            Directory.CreateDirectory(stagingDir);
            Report(JavaInstallStage.Extracting, 76, "正在解压 Java", "读取压缩包目录…");
            await Task.Run(() => _ExtractZip(zipPath!, stagingDir!, (done, total) =>
            {
                var percent = 76 + 16.0 * done / Math.Max(1, total);
                Report(JavaInstallStage.Extracting, percent, "正在解压 Java", $"已解压 {done} / {total} 个文件");
            }, ct), ct).ConfigureAwait(false);

            // 6. 定位 java.exe 并移动到 PCL\Java 下的固定目录
            ct.ThrowIfCancellationRequested();
            var extractedExe = _FindJavaExe(stagingDir) ??
                               throw new InvalidDataException("解压完成，但安装包中未找到 bin\\java.exe，安装包可能不完整或不受支持。");
            var extractedHome = Path.GetDirectoryName(Path.GetDirectoryName(extractedExe)!) ??
                                throw new InvalidDataException("无法确定 Java 根目录。");
            finalDir = Path.Combine(ManagedRoot, $"Temurin-{feature}-{image}-{arch}");
            if (!_IsUnderDirectory(finalDir, ManagedRoot) || Path.GetFullPath(finalDir).Equals(Path.GetFullPath(ManagedRoot), StringComparison.OrdinalIgnoreCase))
                throw new IOException("安装目录计算异常，已中止以避免误删文件。");
            if (Directory.Exists(finalDir)) _SafeDeleteDirectory(finalDir);
            Directory.CreateDirectory(ManagedRoot);
            Directory.Move(extractedHome, finalDir);
            createdFinal = true;
            var finalExe = Path.Combine(finalDir, "bin", "java.exe");
            if (!File.Exists(finalExe)) throw new IOException("移动 Java 文件后未找到 java.exe。");

            // 7. 运行 java -version 验证
            Report(JavaInstallStage.Validating, 94, "正在验证 Java 版本", "运行 java.exe -version 检查可执行文件…");
            var versionText = await _RunJavaVersionAsync(finalExe, ct).ConfigureAwait(false);
            if (!versionText.Contains("version", StringComparison.OrdinalIgnoreCase) && !versionText.Contains("openjdk", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("java.exe -version 返回了异常输出：" + versionText);
            var firstLine = versionText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? versionText.Trim();

            // 8. 登记到 JavaManager 并配置来源、启用状态与默认版本
            Report(JavaInstallStage.Configuring, 97, "正在写入配置", "登记到 Java 列表…（不会启动游戏）");
            var installed = await Task.Run(() =>
            {
                var entry = ModJava.Javas.AddOrGet(finalExe) ??
                            throw new InvalidDataException("新安装的 Java 无法被解析（可能缺少必要的运行时文件），已回滚安装目录。");
                if (entry.Installation.MajorVersion != feature)
                    throw new InvalidDataException($"安装包版本不符：期望 Java {feature}，实际识别为 Java {entry.Installation.MajorVersion}（{entry.Installation.Version}）。");
                entry.IsEnabled = true;
                entry.Source = JavaSource.AutoInstalled;
                ModJava.Javas.SaveConfig();
                if (setDefault)
                {
                    Config.Launch.SelectedJava = entry.Installation.JavaExePath;
                    if (!string.Equals(Config.Launch.SelectedJava, entry.Installation.JavaExePath, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("写入默认 Java 配置失败，配置可能为只读或正被占用。");
                }

                return entry;
            }, ct).ConfigureAwait(false);

            var elapsed = sw.Elapsed.TotalSeconds;
            var detail = $"{installed.Installation}｜{firstLine}";
            Report(JavaInstallStage.Completed, 100, "安装完成",
                $"{DisplayName(feature, isJdk)} 已安装并登记，耗时 {elapsed:0.0} 秒" + (setDefault ? "；已设为全局默认 Java。" : "；未更改默认 Java。"));
            ModBase.Log($"[JavaInstaller] 安装成功：{detail} → {installed.Installation.JavaFolder}" +
                        (setDefault ? "（已设为默认）" : ""), ModBase.LogLevel.Normal);
            return new JavaInstallOutcome
            {
                Success = true,
                Message = detail,
                JavaExePath = installed.Installation.JavaExePath,
                JavaVersion = installed.Installation.Version.ToString(),
                InstallFolder = finalDir,
                SetAsDefault = setDefault,
                ElapsedSeconds = elapsed
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            if (createdFinal && finalDir is not null) _SafeDeleteDirectory(finalDir);
            Report(JavaInstallStage.Canceled, 0, "已取消安装", "临时文件已清理，未修改 Java 列表与默认配置。");
            ModBase.Log("[JavaInstaller] 用户取消了 Java 安装", ModBase.LogLevel.Normal);
            return new JavaInstallOutcome
            {
                Canceled = true,
                Message = "安装已取消，临时文件已清理。",
                ElapsedSeconds = sw.Elapsed.TotalSeconds
            };
        }
        catch (Exception ex)
        {
            if (createdFinal && finalDir is not null) _SafeDeleteDirectory(finalDir);
            var friendly = _FriendlyError(ex);
            ModBase.Log(ex, $"[JavaInstaller] 安装 Java {feature} {image} 失败：{friendly}", ModBase.LogLevel.Debug);
            Report(JavaInstallStage.Failed, 0, "安装失败", friendly);
            return new JavaInstallOutcome
            {
                Success = false,
                Message = friendly,
                ErrorDetail = ex.GetType().Name + "：" + ex.Message,
                ElapsedSeconds = sw.Elapsed.TotalSeconds
            };
        }
        finally
        {
            if (workDir is not null) _SafeDeleteDirectory(workDir);
        }
    }

    /// <summary>按下载源策略生成候选地址：自动模式优先清华 TUNA 的 Adoptium 镜像，失败后回退 GitHub 官方发布页。</summary>
    private static List<(string Url, string Label)> _BuildDownloadSources(JavaInstallPackage package,
        JavaDownloadSource source)
    {
        var result = new List<(string Url, string Label)>();
        var canMirror = !string.IsNullOrWhiteSpace(package.FileName) &&
                        !package.DownloadUrl.Contains("/v3/binary/", StringComparison.OrdinalIgnoreCase);
        if (canMirror && source == JavaDownloadSource.Auto)
        {
            var mirror = $"https://mirrors.tuna.tsinghua.edu.cn/Adoptium/{package.FeatureVersion}/{package.ImageType}/{package.Architecture}/windows/{Uri.EscapeDataString(package.FileName)}";
            result.Add((mirror, "清华镜像"));
        }

        result.Add((package.DownloadUrl,
            package.DownloadUrl.Contains("/v3/binary/", StringComparison.OrdinalIgnoreCase)
                ? "Adoptium 直链"
                : "GitHub 官方"));
        return result;
    }

    private static async Task<JavaInstallPackage> _FetchPackageAsync(int feature, string image, string arch,
        CancellationToken ct)
    {
        var url = $"https://api.adoptium.net/v3/assets/latest/{feature}/hotspot?architecture={arch}&image_type={image}&os=windows&vendor=eclipse";
        Exception? last = null;
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                var json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Array)
                    throw new InvalidDataException("Adoptium API 返回的不是数组。");
                var count = 0;
                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    count++;
                    if (!item.TryGetProperty("binary", out var binary)) continue;
                    if (binary.TryGetProperty("os", out var os) && !string.Equals(os.GetString(), "windows", StringComparison.OrdinalIgnoreCase)) continue;
                    if (binary.TryGetProperty("image_type", out var img) && !string.Equals(img.GetString(), image, StringComparison.OrdinalIgnoreCase)) continue;
                    if (binary.TryGetProperty("architecture", out var a) && !string.Equals(a.GetString(), arch, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!binary.TryGetProperty("package", out var pkg) || pkg.ValueKind != JsonValueKind.Object) continue;
                    var link = pkg.TryGetProperty("link", out var linkEl) ? linkEl.GetString() ?? "" : "";
                    if (string.IsNullOrWhiteSpace(link)) continue;
                    var checksum = pkg.TryGetProperty("checksum", out var csEl) ? csEl.GetString() ?? "" : "";
                    var size = pkg.TryGetProperty("size", out var sizeEl) && sizeEl.TryGetInt64(out var sz) ? sz : 0L;
                    var name = pkg.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? "" : "";
                    var versionName = item.TryGetProperty("version", out var ver) && ver.TryGetProperty("semver", out var sv)
                        ? sv.GetString() ?? ""
                        : "";
                    if (string.IsNullOrWhiteSpace(versionName))
                        versionName = item.TryGetProperty("release_name", out var rn) ? rn.GetString() ?? $"Java {feature}" : $"Java {feature}";
                    var releaseName = item.TryGetProperty("release_name", out var rn2) ? rn2.GetString() ?? "" : "";
                    return new JavaInstallPackage(feature, image, arch, versionName, releaseName, link, checksum, size,
                        string.IsNullOrWhiteSpace(name) ? $"Temurin-{feature}-{image}-{arch}.zip" : name);
                }

                throw new InvalidDataException($"Adoptium API 返回了 {count} 个条目，但没有找到适用于 Windows / {arch} / {image.ToUpperInvariant()} 的 Temurin {feature} 安装包。");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                last = ex;
                if (attempt < 2)
                {
                    try
                    {
                        await Task.Delay(700 * attempt, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        throw;
                    }
                }
            }
        }

        throw new InvalidOperationException("获取 Java 下载信息失败：" + _FriendlyError(last ?? new Exception("未知错误")), last);
    }

    private static async Task _DownloadAsync(JavaInstallPackage package, List<(string Url, string Label)> sources,
        string targetPath, Action<long, long, double, string> onProgress, CancellationToken ct)
    {
        Exception? last = null;
        foreach (var (url, label) in sources)
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                        throw new HttpRequestException($"{label} 返回 HTTP {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);
                    var total = response.Content.Headers.ContentLength ?? package.Size;
                    await using var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                    await using var output = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
                    var buffer = new byte[81920];
                    long received = 0;
                    var sw = Stopwatch.StartNew();
                    var lastReport = 0L;
                    while (true)
                    {
                        ct.ThrowIfCancellationRequested();
                        // 单次读取 30 秒无数据视为连接卡死，切换重试或回退下一来源
                        using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        readCts.CancelAfter(TimeSpan.FromSeconds(30));
                        int read;
                        try
                        {
                            read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), readCts.Token).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                        {
                            throw new TimeoutException($"{label} 下载超时（30 秒未收到新数据）");
                        }

                        if (read <= 0) break;
                        await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                        received += read;
                        var now = sw.ElapsedMilliseconds;
                        if (now - lastReport >= 120)
                        {
                            lastReport = now;
                            onProgress(received, total, received / Math.Max(0.001, sw.Elapsed.TotalSeconds), label);
                        }
                    }

                    await output.FlushAsync(ct).ConfigureAwait(false);
                    if (total > 0 && received != total)
                        throw new IOException($"{label} 下载不完整：期望 {total} 字节，实际只收到 {received} 字节。");
                    if (received == 0)
                        throw new IOException($"{label} 返回了空文件。");
                    onProgress(received, total > 0 ? total : received, received / Math.Max(0.001, sw.Elapsed.TotalSeconds), label);
                    return;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    last = ex;
                    try
                    {
                        if (File.Exists(targetPath)) File.Delete(targetPath);
                    }
                    catch
                    {
                        // 忽略清理失败
                    }

                    if (attempt < 2)
                    {
                        try
                        {
                            await Task.Delay(600 * attempt, ct).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (ct.IsCancellationRequested)
                        {
                            throw;
                        }
                    }
                }
            }
        }

        throw new InvalidOperationException("下载 Java 安装包失败：" + _FriendlyError(last ?? new Exception("未知错误")), last);
    }

    private static async Task<string> _ComputeSha256Async(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        var hash = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
        return Convert.ToHexString(hash);
    }

    private static void _ExtractZip(string zipPath, string stagingDir, Action<int, int> onProgress, CancellationToken ct)
    {
        var stagingFull = Path.GetFullPath(stagingDir);
        if (!stagingFull.EndsWith(Path.DirectorySeparatorChar)) stagingFull += Path.DirectorySeparatorChar;
        using var archive = ZipFile.OpenRead(zipPath);
        var entries = archive.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
        var done = 0;
        var lastTick = 0L;
        foreach (var entry in entries)
        {
            ct.ThrowIfCancellationRequested();
            var dest = Path.GetFullPath(Path.Combine(stagingDir, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!dest.StartsWith(stagingFull, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"安装包包含不安全的路径：{entry.FullName}");
            var parent = Path.GetDirectoryName(dest);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            entry.ExtractToFile(dest, true);
            done++;
            var now = Environment.TickCount64;
            if (now - lastTick >= 80 || done == entries.Count)
            {
                lastTick = now;
                onProgress(done, entries.Count);
            }
        }

        if (entries.Count == 0) throw new InvalidDataException("安装包为空或不是有效的 ZIP 文件。");
    }

    private static string? _FindJavaExe(string extractDir)
    {
        var direct = Path.Combine(extractDir, "bin", "java.exe");
        if (File.Exists(direct)) return direct;
        try
        {
            foreach (var dir in Directory.GetDirectories(extractDir))
            {
                var candidate = Path.Combine(dir, "bin", "java.exe");
                if (File.Exists(candidate)) return candidate;
            }

            return Directory.GetFiles(extractDir, "java.exe", SearchOption.AllDirectories).FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    private static async Task<string> _RunJavaVersionAsync(string javaExe, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(javaExe, "-version")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(javaExe) ?? ""
        };
        using var process = new Process { StartInfo = psi };
        if (!process.Start()) throw new InvalidOperationException("无法启动新安装的 java.exe 进行版本验证。");
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited) process.Kill(true);
            }
            catch
            {
                // 忽略
            }

            // 终止进程后等待输出读取任务结束，避免残留未观察的任务或释放竞争
            try
            {
                Task.WaitAll([stdoutTask, stderrTask], 1500);
            }
            catch
            {
                // 忽略已终止进程的输出读取异常
            }

            if (ct.IsCancellationRequested) throw;
            throw new TimeoutException("运行 java.exe -version 超时（12 秒），安装包可能损坏或与当前系统不兼容。");
        }

        var output = ((await stdoutTask.ConfigureAwait(false)) + "\n" + (await stderrTask.ConfigureAwait(false))).Trim();
        if (process.ExitCode != 0)
            throw new InvalidDataException($"java.exe -version 返回退出码 {process.ExitCode}：{output}");
        if (string.IsNullOrWhiteSpace(output))
            throw new InvalidDataException("java.exe -version 没有任何输出。");
        return output;
    }

    private static string _FriendlyError(Exception ex)
    {
        var e = ex;
        while (e is AggregateException agg && agg.InnerException is not null) e = agg.InnerException;
        if (e is OperationCanceledException) return "操作超时，请检查网络连接后重试。";
        if (e is HttpRequestException http)
        {
            if (http.StatusCode is not null) return $"下载服务器返回 HTTP {(int)http.StatusCode}（{http.StatusCode}），请稍后重试或检查网络/代理设置。";
            if (http.InnerException is SocketException) return "无法连接到下载服务器，请检查网络连接、DNS 或代理设置后重试。";
            return "网络请求失败：" + http.Message;
        }

        if (e is SocketException) return "无法连接到下载服务器，请检查网络连接、DNS 或代理设置后重试。";
        if (e is JsonException) return "下载源返回的数据格式异常，可能接口已变更或网络被劫持，请稍后重试。";
        if (e is UnauthorizedAccessException) return "没有权限写入安装目录 " + ManagedRoot + "，请检查目录权限或安全软件拦截。";
        if (e is InvalidDataException or IOException or TimeoutException or InvalidOperationException) return e.Message;
        return "安装失败：" + e.Message;
    }

    #endregion

    #region 已有 Java 管理

    /// <summary>强制重新扫描本机 Java（注册表、默认路径、PATH、Microsoft Store、where 命令），移除已失效条目并保存。</summary>
    public static async Task<List<JavaEntry>> DetectAsync()
    {
        await ModJava.Javas.ScanJavaAsync(true).ConfigureAwait(false);
        ModJava.Javas.CheckAllAvailability();
        ModJava.Javas.SaveConfig();
        return ModJava.Javas.GetSortedJavaList();
    }

    public static (JavaEntry? Entry, bool AlreadyExists, string Message) AddExisting(string selectedPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(selectedPath) || !File.Exists(selectedPath))
                return (null, false, "所选文件不存在。");
            var path = selectedPath;
            if (Path.GetFileName(path).Equals("javaw.exe", StringComparison.OrdinalIgnoreCase))
            {
                var java = Path.Combine(Path.GetDirectoryName(path) ?? "", "java.exe");
                if (File.Exists(java)) path = java;
            }

            if (!Path.GetFileName(path).Equals("java.exe", StringComparison.OrdinalIgnoreCase))
                return (null, false, "请选择 Java 安装目录 bin 下的 java.exe。");

            var existing = ModJava.Javas.Get(path);
            if (existing is not null && ModJava.Javas.Exist(existing.Installation.JavaExePath))
                return (existing, true, "该 Java 已在列表中。");

            var entry = ModJava.Javas.AddOrGet(path);
            if (entry is null)
                return (null, false, "无法解析该文件，它不是有效的 Java 可执行文件（缺少版本信息或位数不受支持）。");
            entry.IsEnabled = true;
            ModJava.Javas.SaveConfig();
            return (entry, false, $"已添加 {entry.Installation}");
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[JavaManager] 添加已有 Java 失败", ModBase.LogLevel.Debug);
            return (null, false, "添加失败：" + ex.Message);
        }
    }

    /// <summary>将指定 Java 设为全局默认；若它被禁用则自动启用。传入 null 表示恢复自动选择。</summary>
    public static (bool Success, string Message) SetDefault(JavaEntry? entry)
    {
        try
        {
            if (entry is null)
            {
                Config.Launch.SelectedJava = "";
                return (true, "已恢复为自动选择 Java。");
            }

            if (!entry.Installation.IsStillAvailable)
                return (false, "该 Java 的 java.exe 已丢失，无法设为默认。请重新检测或卸载该条目。");
            if (!entry.IsEnabled)
            {
                entry.IsEnabled = true;
                ModJava.Javas.SaveConfig();
            }

            Config.Launch.SelectedJava = entry.Installation.JavaExePath;
            if (!string.Equals(Config.Launch.SelectedJava, entry.Installation.JavaExePath, StringComparison.OrdinalIgnoreCase))
                return (false, "写入默认 Java 配置失败，配置可能为只读或正被占用。");
            return (true, $"已设为全局默认 Java：{entry.Installation}");
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[JavaManager] 设置默认 Java 失败", ModBase.LogLevel.Debug);
            return (false, "设置默认 Java 失败：" + ex.Message);
        }
    }

    public static bool IsManagedInstallation(JavaEntry entry) =>
        entry.Source == JavaSource.AutoInstalled &&
        _IsUnderDirectory(entry.Installation.JavaFolder, ManagedRoot);

    /// <summary>
    ///     卸载 Java：从 Java 列表移除；如果是 PCL 快捷安装到 PCL\Java 的 Java 且未指定保留文件，则同时删除其安装目录。
    ///     系统自动检测或手动添加的 Java 只从列表移除，绝不删除磁盘文件。
    /// </summary>
    public static JavaUninstallOutcome Uninstall(JavaEntry entry, bool deleteManagedFiles)
    {
        try
        {
            var exePath = entry.Installation.JavaExePath;
            var removed = ModJava.Javas.Remove(exePath);
            var wasDefault = string.Equals(Config.Launch.SelectedJava, exePath, StringComparison.OrdinalIgnoreCase);
            if (wasDefault) Config.Launch.SelectedJava = "";

            var filesDeleted = false;
            var message = "";
            if (removed)
            {
                message = $"已从 Java 列表移除 {entry.Installation}。";
                if (wasDefault) message += " 原先的全局默认已恢复为自动选择。";
            }
            else
            {
                message = "该 Java 已不在 Java 列表中。";
            }

            if (removed && deleteManagedFiles && IsManagedInstallation(entry))
            {
                var binDir = entry.Installation.JavaFolder;
                var home = Directory.GetParent(binDir)?.FullName ?? "";
                if (home.Length > 0 && _IsUnderDirectory(home, ManagedRoot) &&
                    !Path.GetFullPath(home).Equals(Path.GetFullPath(ManagedRoot), StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        _SafeDeleteDirectory(home);
                        filesDeleted = !Directory.Exists(home);
                        message += filesDeleted ? $" 已删除安装目录：{home}" : $" 未能完全删除安装目录：{home}（文件可能正被占用）";
                    }
                    catch (Exception ex)
                    {
                        ModBase.Log(ex, "[JavaManager] 删除 Java 安装目录失败", ModBase.LogLevel.Debug);
                        message += " 删除安装目录失败：" + ex.Message;
                    }
                }
            }
            else if (removed)
            {
                message += " 磁盘上的 Java 文件未被删除。";
            }

            return new JavaUninstallOutcome(removed, filesDeleted, message);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[JavaManager] 卸载 Java 失败", ModBase.LogLevel.Debug);
            return new JavaUninstallOutcome(false, false, "卸载失败：" + ex.Message);
        }
    }

    #endregion

    #region 路径与清理工具

    private static bool _IsUnderDirectory(string path, string root)
    {
        try
        {
            var full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return full.Equals(rootFull, StringComparison.OrdinalIgnoreCase) ||
                   full.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static void _SafeDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"[JavaInstaller] 清理目录失败：{path}", ModBase.LogLevel.Debug);
        }
    }

    #endregion
}
