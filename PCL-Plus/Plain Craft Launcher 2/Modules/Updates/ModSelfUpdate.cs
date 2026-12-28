using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PCL;

public enum SelfUpdateStage
{
    Idle,
    Checking,
    Downloading,
    Verifying,
    Installing,
    Restarting,
    Completed,
    Failed
}

public sealed record SelfUpdateProgress(
    SelfUpdateStage Stage,
    double Percent,
    string Message,
    long BytesReceived = 0,
    long TotalBytes = 0);

public sealed class SelfUpdateException : Exception
{
    public SelfUpdateException(SelfUpdateStage stage, string message, Exception? inner = null)
        : base(message, inner)
    {
        Stage = stage;
    }

    public SelfUpdateStage Stage { get; }
}

public sealed class UpdateInfo
{
    public string Version { get; init; } = "";
    public string Title { get; init; } = "";
    public string Notes { get; init; } = "";
    public string DownloadUrl { get; init; } = "";
    public string Sha256 { get; init; } = "";
    public long Size { get; init; }
    public string FileName { get; init; } = "";
    public string PageUrl { get; init; } = "";
    public bool IsGitHubRelease { get; init; }
}

public sealed class UpdateCheckResult
{
    public bool UpdateAvailable { get; init; }
    public UpdateInfo? Info { get; init; }
    public string Message { get; init; } = "";
}

/// <summary>
///     PCL+ 一键更新核心：支持 GitHub Releases API 与通用 JSON 清单两种更新源，
///     提供版本检查、断点无关的重试下载、SHA-256 完整性校验、PE 头检查与更新程序拉起。
///     更新源必须是可访问的 http / https 远程地址，不允许本机回环地址；核心逻辑不依赖 WPF，便于离线测试。
/// </summary>
public static class ModSelfUpdate
{
    public const string DefaultSourceUrl = "https://api.github.com/repos/Heliumqwq/PCL-Plus/releases/latest";
    public const string DefaultReleasesPageUrl = "https://github.com/Heliumqwq/PCL-Plus/releases";

    private const string UserAgent = "PCL-Plus-Updater/1.0";
    private const int MaxMetadataBytes = 512 * 1024;
    private const int MaxChecksumBytes = 64 * 1024;
    private const int MaxAttempts = 3;
    private const int BufferSize = 64 * 1024;

    /// <summary>校验更新源地址：必须是 http/https 远程地址，拒绝空地址、相对地址与本机回环地址。</summary>
    public static bool ValidateSourceUrl(string? url, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(url))
        {
            error = "更新源地址不能为空。";
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            error = "更新源地址必须是完整的 http:// 或 https:// 地址。";
            return false;
        }

        return ValidateUri(uri, "更新源", out error);
    }

    private static bool ValidateUri(Uri uri, string what, out string error)
    {
        error = "";
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            error = $"{what}必须使用 http:// 或 https:// 协议。";
            return false;
        }

        var host = uri.Host.Trim().Trim('[', ']');
        if (string.IsNullOrWhiteSpace(host))
        {
            error = $"{what}地址缺少主机名。";
            return false;
        }

        if (uri.IsLoopback || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                          || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
        {
            error = $"{what}不能指向本机回环地址（localhost / 127.0.0.1 / ::1）。";
            return false;
        }

        if (IPAddress.TryParse(host, out var ip) &&
            (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)))
        {
            error = $"{what}不能指向本机回环或未指定地址。";
            return false;
        }

        return true;
    }

    /// <summary>解析版本号：允许 v1.2.3、1.2.3-beta、1.2.3+build 等格式，取主版本部分比较。</summary>
    public static Version? ParseVersion(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var s = text.Trim();
        if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s[1..];
        var cut = s.IndexOfAny(['-', '+', ' ']);
        if (cut > 0) s = s[..cut];
        if (!Version.TryParse(s, out var version)) return null;
        if (version.Major < 0 || version.Minor < 0) return null;
        return new Version(version.Major, Math.Max(0, version.Minor), Math.Max(0, version.Build),
            Math.Max(0, version.Revision));
    }

    public static int CompareVersions(string left, string right)
    {
        var a = ParseVersion(left) ?? throw new ArgumentException("无法解析版本号：" + left, nameof(left));
        var b = ParseVersion(right) ?? throw new ArgumentException("无法解析版本号：" + right, nameof(right));
        return a.CompareTo(b);
    }

    private static string FormatVersion(Version version)
    {
        return version.Revision > 0
            ? $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}"
            : $"{version.Major}.{version.Minor}.{version.Build}";
    }

    private static string? ParseSha256(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim();
        if (s.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) s = s[7..].Trim();
        if (s.Length != 64) return null;
        foreach (var ch in s)
            if (!Uri.IsHexDigit(ch))
                return null;
        return s.ToLowerInvariant();
    }

    private static string SanitizeFileName(string text)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = (text ?? "").Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        var result = new string(chars).Trim().TrimEnd('.', ' ');
        return result.Length == 0 ? "unknown" : result;
    }

    /// <summary>检查更新。</summary>
    public static async Task<UpdateCheckResult> CheckAsync(string sourceUrl, string currentVersion,
        HttpMessageHandler? handler = null, CancellationToken cancellationToken = default)
    {
        if (!ValidateSourceUrl(sourceUrl, out var urlError))
            throw new SelfUpdateException(SelfUpdateStage.Checking, urlError);

        var current = ParseVersion(currentVersion)
                      ?? throw new SelfUpdateException(SelfUpdateStage.Checking,
                          $"当前版本号无法解析：{currentVersion}");

        var sourceUri = new Uri(sourceUrl.Trim(), UriKind.Absolute);
        using var http = CreateClient(handler);
        var text = await FetchTextAsync(http, sourceUri, "application/json", MaxMetadataBytes, cancellationToken)
            .ConfigureAwait(false);
        return await ParsePayloadAsync(text, sourceUri, current, currentVersion, http, cancellationToken)
            .ConfigureAwait(false);
    }

    private static HttpClient CreateClient(HttpMessageHandler? handler)
    {
        var client = handler is null
            ? new HttpClient()
            : new HttpClient(handler, disposeHandler: false);
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return client;
    }

    private static async Task<string> FetchTextAsync(HttpClient http, Uri uri, string accept, int maxBytes,
        CancellationToken cancellationToken)
    {
        Exception? last = null;
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(25));
                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                request.Headers.Accept.ParseAdd(accept);
                using var response = await http
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                    .ConfigureAwait(false);
                if (IsTransientStatus(response.StatusCode))
                    throw new HttpRequestException(DescribeHttpStatus(response), null, response.StatusCode);
                if (!response.IsSuccessStatusCode)
                    throw new SelfUpdateException(SelfUpdateStage.Checking, DescribeHttpStatus(response));

                await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token).ConfigureAwait(false);
                return await ReadTextBoundedAsync(stream, maxBytes, timeoutCts.Token).ConfigureAwait(false);
            }
            catch (SelfUpdateException)
            {
                throw;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                last = ex;
                if (attempt < MaxAttempts)
                    await Task.Delay(600 * attempt, cancellationToken).ConfigureAwait(false);
            }
        }

        throw new SelfUpdateException(SelfUpdateStage.Checking,
            $"无法连接更新源（已重试 {MaxAttempts} 次）：{FriendlyError(last)}", last);
    }

    private static async Task<string> ReadTextBoundedAsync(Stream stream, int maxBytes,
        CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (memory.Length + read > maxBytes)
                throw new SelfUpdateException(SelfUpdateStage.Checking, "更新源返回的数据过大，已中止解析。");
            memory.Write(buffer, 0, read);
        }

        return Encoding.UTF8.GetString(memory.GetBuffer(), 0, (int)memory.Length);
    }

    private static bool IsTransientStatus(HttpStatusCode status)
    {
        var code = (int)status;
        return code is 408 or 425 or 429 or >= 500 and <= 599;
    }

    private static string DescribeHttpStatus(HttpResponseMessage response)
    {
        var code = (int)response.StatusCode;
        return code switch
        {
            403 => "HTTP 403：更新源拒绝访问（GitHub API 对匿名请求有每小时 60 次的限制，请稍后重试，或在更新源设置中改用自托管 JSON 清单地址）。",
            404 => "HTTP 404：找不到更新源（请检查地址是否正确，或对应版本尚未发布）。",
            429 => "HTTP 429：请求过于频繁，请稍后重试。",
            >= 500 and <= 599 => $"HTTP {code}：更新服务器暂时不可用。",
            _ => $"HTTP {code} {response.ReasonPhrase}"
        };
    }

    private static string FriendlyError(Exception? ex)
    {
        return ex switch
        {
            null => "未知错误",
            HttpRequestException { StatusCode: not null } httpEx =>
                $"HTTP {(int)httpEx.StatusCode.Value}（{httpEx.StatusCode.Value}）",
            HttpRequestException httpEx => "网络连接失败：" + (httpEx.InnerException?.Message ?? httpEx.Message),
            TaskCanceledException or TimeoutException => "请求超时",
            _ => ex.Message
        };
    }

    private static async Task<UpdateCheckResult> ParsePayloadAsync(string text, Uri sourceUri, Version current,
        string currentText, HttpClient http, CancellationToken cancellationToken)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(text);
        }
        catch (JsonException ex)
        {
            throw new SelfUpdateException(SelfUpdateStage.Checking,
                "更新源返回的不是有效的 JSON 数据，可能被网络劫持或地址有误。", ex);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new SelfUpdateException(SelfUpdateStage.Checking, "更新源返回的 JSON 顶层不是对象。");

            UpdateInfo info;
            Version latest;
            if (root.TryGetProperty("tag_name", out _) && root.TryGetProperty("assets", out var assetsElement) &&
                assetsElement.ValueKind == JsonValueKind.Array)
            {
                (info, latest) = await ParseGitHubReleaseAsync(root, sourceUri, http, cancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                (info, latest) = ParseManifest(root, sourceUri);
            }

            var available = latest > current;
            var message = available
                ? $"发现新版本 PCL+ {info.Version}（当前 {currentText}）。"
                : $"已是最新版本（当前 {currentText}，更新源版本 {info.Version}）。";
            return new UpdateCheckResult { UpdateAvailable = available, Info = info, Message = message };
        }
    }

    private static async Task<(UpdateInfo Info, Version Version)> ParseGitHubReleaseAsync(JsonElement root, Uri sourceUri,
        HttpClient http, CancellationToken cancellationToken)
    {
        var tag = GetString(root, "tag_name") ?? "";
        var latest = ParseVersion(tag)
                     ?? throw new SelfUpdateException(SelfUpdateStage.Checking, $"更新源的版本标签无法解析：{tag}");
        var versionText = FormatVersion(latest);
        var title = GetString(root, "name");
        if (string.IsNullOrWhiteSpace(title)) title = "PCL+ " + versionText;
        var notes = GetString(root, "body") ?? "";
        var pageUrl = GetString(root, "html_url") ?? "";
        if (!IsRemoteHttpUrl(pageUrl)) pageUrl = "";

        var exeAssets = new List<JsonElement>();
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.ValueKind != JsonValueKind.Object) continue;
            var name = GetString(asset, "name") ?? "";
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                && !name.Contains("source", StringComparison.OrdinalIgnoreCase))
                exeAssets.Add(asset);
        }

        if (exeAssets.Count == 0)
            throw new SelfUpdateException(SelfUpdateStage.Checking, "更新发布中没有可用的 Windows 可执行文件（.exe）。");

        var versionDigits = $"{latest.Major}.{latest.Minor}.{latest.Build}";
        var chosen = exeAssets.FirstOrDefault(a =>
                         (GetString(a, "name") ?? "").Contains(versionDigits, StringComparison.OrdinalIgnoreCase));
        if (chosen.ValueKind == JsonValueKind.Undefined)
            chosen = exeAssets.FirstOrDefault(a =>
                (GetString(a, "name") ?? "").Contains("pcl", StringComparison.OrdinalIgnoreCase));
        if (chosen.ValueKind == JsonValueKind.Undefined)
            chosen = exeAssets[0];

        var fileName = GetString(chosen, "name") ?? $"PCL+ {versionText}.exe";
        var downloadRaw = GetString(chosen, "browser_download_url") ?? "";
        var downloadUrl = ResolveRemoteUrl(downloadRaw, sourceUri, "更新包下载地址");
        var size = GetLong(chosen, "size");
        if (size is < 0) size = 0;
        var sha256 = ParseSha256(GetString(chosen, "digest"));
        if (sha256 is null)
            sha256 = await TryFindChecksumAsync(root, fileName, sourceUri, http, cancellationToken)
                .ConfigureAwait(false);
        if (sha256 is null)
            throw new SelfUpdateException(SelfUpdateStage.Checking,
                "更新发布未提供该可执行文件的 SHA-256 校验值，出于安全考虑已中止更新（可在发布中附带 digest 或 SHA256SUMS 文件）。");

        var info = new UpdateInfo
        {
            Version = versionText,
            Title = title,
            Notes = notes,
            DownloadUrl = downloadUrl,
            Sha256 = sha256,
            Size = size,
            FileName = fileName,
            PageUrl = pageUrl,
            IsGitHubRelease = true
        };
        return (info, latest);
    }

    private static async Task<string?> TryFindChecksumAsync(JsonElement root, string exeFileName, Uri sourceUri,
        HttpClient http, CancellationToken cancellationToken)
    {
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.ValueKind != JsonValueKind.Object) continue;
            var name = GetString(asset, "name") ?? "";
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
            var isChecksum = name.Contains("sha256", StringComparison.OrdinalIgnoreCase)
                             || name.Contains("checksum", StringComparison.OrdinalIgnoreCase)
                             || name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase);
            if (!isChecksum) continue;
            var rawUrl = GetString(asset, "browser_download_url");
            if (!ValidateSourceUrl(rawUrl, out _)) continue;
            try
            {
                var text = await FetchTextAsync(http, new Uri(rawUrl!.Trim(), UriKind.Absolute), "*/*",
                    MaxChecksumBytes, cancellationToken).ConfigureAwait(false);
                foreach (var rawLine in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
                {
                    var line = rawLine.Trim();
                    if (line.Length == 0) continue;
                    // 支持 "hash  filename"、"SHA256 (filename) = hash" 与裸 hash 三种常见格式
                    var tokens = line.Split([' ', '\t', '='], StringSplitOptions.RemoveEmptyEntries);
                    if (tokens.Length == 0) continue;
                    string? candidate = null;
                    if (tokens.Length >= 2 && line.Contains(exeFileName, StringComparison.OrdinalIgnoreCase))
                        candidate = tokens.FirstOrDefault(t => ParseSha256(t) is not null);
                    else if (tokens.Length == 1)
                        candidate = tokens[0];
                    else if (line.StartsWith("SHA256", StringComparison.OrdinalIgnoreCase))
                        candidate = tokens.LastOrDefault();
                    var parsed = ParseSha256(candidate);
                    if (parsed is not null) return parsed;
                }
            }
            catch (SelfUpdateException)
            {
                // 校验文件不可用时继续尝试其他校验文件
            }
            catch (Exception)
            {
                // 忽略单个校验文件读取失败
            }
        }

        return null;
    }

    private static (UpdateInfo Info, Version Version) ParseManifest(JsonElement root, Uri sourceUri)
    {
        var versionRaw = GetString(root, "version") ?? GetString(root, "tag_name") ?? GetString(root, "tag") ?? "";
        var version = ParseVersion(versionRaw)
                      ?? throw new SelfUpdateException(SelfUpdateStage.Checking,
                          $"更新清单的 version 字段无效：{versionRaw}");
        var versionText = FormatVersion(version);
        var urlRaw = GetString(root, "url") ?? GetString(root, "download_url") ?? GetString(root, "downloadUrl")
            ?? GetString(root, "asset_url") ?? "";
        if (string.IsNullOrWhiteSpace(urlRaw))
            throw new SelfUpdateException(SelfUpdateStage.Checking, "更新清单缺少下载地址字段（url）。");
        var downloadUrl = ResolveRemoteUrl(urlRaw, sourceUri, "更新包下载地址");
        var shaRaw = GetString(root, "sha256") ?? GetString(root, "checksum") ?? "";
        var sha256 = ParseSha256(shaRaw)
                     ?? throw new SelfUpdateException(SelfUpdateStage.Checking,
                         "更新清单缺少有效的 sha256 字段（应为 64 位十六进制），无法验证更新包完整性。");
        var size = GetLong(root, "size");
        if (size is < 0) size = 0;
        var title = GetString(root, "title") ?? GetString(root, "name");
        if (string.IsNullOrWhiteSpace(title)) title = "PCL+ " + versionText;
        var notes = GetString(root, "notes") ?? GetString(root, "changelog") ?? GetString(root, "body") ?? "";
        var pageUrl = GetString(root, "page") ?? GetString(root, "html_url") ?? "";
        if (!IsRemoteHttpUrl(pageUrl)) pageUrl = "";
        var fileName = GetString(root, "file_name") ?? GetString(root, "fileName") ?? $"PCL+ {versionText}.exe";

        var info = new UpdateInfo
        {
            Version = versionText,
            Title = title,
            Notes = notes,
            DownloadUrl = downloadUrl,
            Sha256 = sha256,
            Size = size,
            FileName = fileName,
            PageUrl = pageUrl,
            IsGitHubRelease = false
        };
        return (info, version);
    }

    private static string ResolveRemoteUrl(string raw, Uri sourceUri, string what)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new SelfUpdateException(SelfUpdateStage.Checking, $"{what}为空。");
        if (!Uri.TryCreate(sourceUri, raw.Trim(), out var resolved))
            throw new SelfUpdateException(SelfUpdateStage.Checking, $"{what}不是有效的 URL：{raw}");
        if (!ValidateUri(resolved, what, out var error))
            throw new SelfUpdateException(SelfUpdateStage.Checking, error);
        return resolved.AbsoluteUri;
    }

    private static bool IsRemoteHttpUrl(string? raw)
    {
        return ValidateSourceUrl(raw, out _);
    }

    private static string? GetString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static long GetLong(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value)) return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)) return number;
        if (value.ValueKind == JsonValueKind.String &&
            long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
            return number;
        return 0;
    }

    /// <summary>校验本地文件的大小与 SHA-256。</summary>
    public static bool VerifyFile(string path, string expectedSha256, long expectedSize, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            error = "更新包文件不存在。";
            return false;
        }

        var expected = ParseSha256(expectedSha256);
        if (expected is null)
        {
            error = "更新源提供的 SHA-256 校验值无效。";
            return false;
        }

        try
        {
            var info = new FileInfo(path);
            if (expectedSize > 0 && info.Length != expectedSize)
            {
                error = $"更新包大小不符：期望 {expectedSize} 字节，实际 {info.Length} 字节。";
                return false;
            }

            string actual;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize,
                       FileOptions.SequentialScan))
            using (var sha = SHA256.Create())
            {
                actual = Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
            }

            if (!FixedTimeEqualsHex(actual, expected))
            {
                error = $"更新包 SHA-256 校验失败：期望 {expected}，实际 {actual}。文件可能已损坏或来源不可信。";
                return false;
            }

            if (!HasPeHeader(path))
            {
                error = "下载的文件不是有效的 Windows 可执行文件（缺少 MZ 头）。";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = "校验更新包失败：" + ex.Message;
            return false;
        }
    }

    private static bool FixedTimeEqualsHex(string left, string right)
    {
        if (left.Length != right.Length) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(left), Encoding.ASCII.GetBytes(right));
    }

    private static bool HasPeHeader(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var header = new byte[2];
            return stream.Read(header, 0, 2) == 2 && header[0] == (byte)'M' && header[1] == (byte)'Z';
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    ///     下载并校验更新包，返回校验通过后的本地路径。支持自动重试与取消；
    ///     任一次尝试失败都会删除未完成的 .part 文件，不会污染目标目录。
    /// </summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, string destinationDirectory,
        IProgress<SelfUpdateProgress>? progress = null, HttpMessageHandler? handler = null,
        CancellationToken cancellationToken = default)
    {
        if (info is null) throw new ArgumentNullException(nameof(info));
        if (!ValidateSourceUrl(info.DownloadUrl, out var urlError))
            throw new SelfUpdateException(SelfUpdateStage.Checking, urlError);
        var expected = ParseSha256(info.Sha256)
                       ?? throw new SelfUpdateException(SelfUpdateStage.Checking, "更新源提供的 SHA-256 校验值无效。");
        if (string.IsNullOrWhiteSpace(destinationDirectory))
            throw new SelfUpdateException(SelfUpdateStage.Downloading, "更新下载目录无效。");

        Directory.CreateDirectory(destinationDirectory);
        var targetPath = Path.Combine(destinationDirectory, $"PCL+ {SanitizeFileName(info.Version)}.exe");
        var partPath = targetPath + ".part";
        var downloadUri = new Uri(info.DownloadUrl, UriKind.Absolute);

        Exception? last = null;
        SelfUpdateStage lastStage = SelfUpdateStage.Downloading;
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TryDelete(partPath);
            try
            {
                using var http = CreateClient(handler);
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromMinutes(10));
                progress?.Report(new SelfUpdateProgress(SelfUpdateStage.Downloading, 0,
                    $"正在下载 PCL+ {info.Version}（第 {attempt}/{MaxAttempts} 次）…", 0, info.Size));

                using var request = new HttpRequestMessage(HttpMethod.Get, downloadUri);
                using var response = await http
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                    .ConfigureAwait(false);
                if (IsTransientStatus(response.StatusCode))
                    throw new HttpRequestException(DescribeHttpStatus(response), null, response.StatusCode);
                if (!response.IsSuccessStatusCode)
                    throw new SelfUpdateException(SelfUpdateStage.Downloading, DescribeHttpStatus(response));

                var total = response.Content.Headers.ContentLength ?? info.Size;
                if (total <= 0) total = info.Size;
                if (response.Content.Headers.ContentLength is > 0 && info.Size > 0
                                                              && response.Content.Headers.ContentLength.Value != info.Size)
                    throw new HttpRequestException(
                        $"服务器返回的文件大小（{response.Content.Headers.ContentLength.Value} 字节）与更新源描述（{info.Size} 字节）不一致。");

                long received = 0;
                var lastReport = 0L;
                string actualHash;
                await using (var httpStream = await response.Content.ReadAsStreamAsync(timeoutCts.Token)
                                 .ConfigureAwait(false))
                await using (var fileStream = new FileStream(partPath, FileMode.Create, FileAccess.Write,
                                 FileShare.None, BufferSize, useAsync: true))
                using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                {
                    var buffer = new byte[BufferSize];
                    int read;
                    while ((read = await httpStream.ReadAsync(buffer, timeoutCts.Token).ConfigureAwait(false)) > 0)
                    {
                        await fileStream.WriteAsync(buffer.AsMemory(0, read), timeoutCts.Token).ConfigureAwait(false);
                        sha.AppendData(buffer, 0, read);
                        received += read;
                        if (info.Size > 0 && received > info.Size)
                            throw new SelfUpdateException(SelfUpdateStage.Downloading,
                                $"下载数据超出更新源描述的大小（{info.Size} 字节），已中止。");
                        var now = Environment.TickCount64;
                        var percent = total > 0 ? Math.Min(100d, received * 100d / total) : 0d;
                        if (now - lastReport >= 80 || (total > 0 && received >= total))
                        {
                            lastReport = now;
                            progress?.Report(new SelfUpdateProgress(SelfUpdateStage.Downloading,
                                total > 0 ? percent : 0d,
                                total > 0
                                    ? $"正在下载 PCL+ {info.Version}… {FormatBytes(received)} / {FormatBytes(total)} ({percent:0.0}%)"
                                    : $"正在下载 PCL+ {info.Version}… {FormatBytes(received)}",
                                received, total));
                        }
                    }

                    actualHash = Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
                }

                progress?.Report(new SelfUpdateProgress(SelfUpdateStage.Verifying, 100,
                    "下载完成，正在校验 SHA-256 与文件完整性…", received, total));

                if (info.Size > 0 && received != info.Size)
                {
                    lastStage = SelfUpdateStage.Verifying;
                    throw new IOException($"下载文件大小不符：期望 {info.Size} 字节，实际 {received} 字节。");
                }

                if (!FixedTimeEqualsHex(actualHash, expected))
                {
                    lastStage = SelfUpdateStage.Verifying;
                    throw new IOException($"SHA-256 校验失败：期望 {expected}，实际 {actualHash}。");
                }

                if (!HasPeHeader(partPath))
                {
                    lastStage = SelfUpdateStage.Verifying;
                    throw new IOException("下载的文件不是有效的 Windows 可执行文件（缺少 MZ 头）。");
                }

                File.Move(partPath, targetPath, true);
                progress?.Report(new SelfUpdateProgress(SelfUpdateStage.Completed, 100,
                    $"PCL+ {info.Version} 更新包已下载并通过校验。", received, total));
                return targetPath;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                TryDelete(partPath);
                throw;
            }
            catch (SelfUpdateException ex)
            {
                TryDelete(partPath);
                if (ex.Stage == SelfUpdateStage.Downloading &&
                    (ex.Message.StartsWith("HTTP 4", StringComparison.Ordinal) || ex.Message.Contains("超出")))
                    throw;
                last = ex;
                lastStage = ex.Stage;
            }
            catch (Exception ex)
            {
                TryDelete(partPath);
                last = ex;
                lastStage = ex is IOException { Message: var msg } &&
                            (msg.Contains("SHA-256") || msg.Contains("文件大小") || msg.Contains("MZ 头"))
                    ? SelfUpdateStage.Verifying
                    : SelfUpdateStage.Downloading;
            }

            if (attempt < MaxAttempts)
            {
                progress?.Report(new SelfUpdateProgress(lastStage, 0,
                    $"下载失败：{FriendlyError(last)}，{600 * attempt} 毫秒后重试（{attempt}/{MaxAttempts}）…"));
                await Task.Delay(600 * attempt, cancellationToken).ConfigureAwait(false);
            }
        }

        if (lastStage == SelfUpdateStage.Verifying)
            throw new SelfUpdateException(SelfUpdateStage.Verifying,
                $"更新包完整性校验失败（已重试 {MaxAttempts} 次）：{FriendlyError(last)}", last);
        throw new SelfUpdateException(SelfUpdateStage.Downloading,
            $"下载更新失败（已重试 {MaxAttempts} 次）：{FriendlyError(last)}", last);
    }

    /// <summary>启动更新程序：由新版本 exe 以 update 模式等待旧进程退出、备份、替换并重启。</summary>
    public static Process ApplyAndRestart(string downloadedFile, string currentExePath, string expectedSha256,
        long expectedSize = 0)
    {
        var source = Path.GetFullPath(downloadedFile);
        var target = Path.GetFullPath(currentExePath);
        if (!VerifyFile(source, expectedSha256, expectedSize, out var error))
            throw new SelfUpdateException(SelfUpdateStage.Verifying, error);
        if (!File.Exists(target))
            throw new SelfUpdateException(SelfUpdateStage.Installing, "找不到当前启动器文件：" + target);
        if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
            throw new SelfUpdateException(SelfUpdateStage.Installing, "更新包路径与当前启动器路径相同，无需更新。");

        try
        {
            var psi = new ProcessStartInfo(source)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(source) ?? Path.GetTempPath()
            };
            psi.ArgumentList.Add("update");
            psi.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
            psi.ArgumentList.Add(target);
            psi.ArgumentList.Add(source);
            psi.ArgumentList.Add("true");
            var process = Process.Start(psi);
            if (process is null)
                throw new SelfUpdateException(SelfUpdateStage.Installing, "无法启动更新程序（系统未返回进程句柄）。");
            return process;
        }
        catch (SelfUpdateException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new SelfUpdateException(SelfUpdateStage.Installing,
                "无法启动更新程序，可能被安全软件拦截：" + ex.Message, ex);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // 忽略临时文件清理失败
        }
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024d:0.0} KB";
        return $"{bytes / 1024d / 1024d:0.00} MB";
    }
}
