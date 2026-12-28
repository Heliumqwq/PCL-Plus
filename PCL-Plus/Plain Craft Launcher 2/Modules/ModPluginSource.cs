using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace PCL;

/// <summary>
///     插件源：一个静态索引（JSON），可以从网址或本地文件/文件夹读取，不需要任何后端。
///     索引格式：{ "plugins": [ { "name", "id", "version", "author", "description", "url" } ] }
/// </summary>
public class PluginIndexEntry
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Version { get; init; } = "";
    public string Author { get; init; } = "";
    public string Description { get; init; } = "";
    public string Url { get; init; } = "";
    public string Source { get; init; } = "";

    /// <summary>可选的 SHA-256 校验和；填写后安装前会核对内容。</summary>
    public string Sha256 { get; init; } = "";
}

public static class ModPluginSource
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(20) };
    private const int MaxIndexBytes = 2 * 1024 * 1024;
    private const long MaxPluginBytes = 8 * 1024 * 1024;
    private static readonly string[] AllowedPluginExtensions = [".pclplugin", ".json", ".zip"];

    public static string SourcesFile => ModBase.exePath + @"PCL\Data\plugin-sources.json";

    private static async Task<string> ReadTextBoundedAsync(HttpContent content, int maxBytes)
    {
        if (content.Headers.ContentLength is > MaxIndexBytes)
            throw new InvalidDataException($"索引文件过大（上限 {MaxIndexBytes / 1024 / 1024} MB）");
        using var stream = await content.ReadAsStreamAsync().ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        while (true)
        {
            var read = await stream.ReadAsync(chunk).ConfigureAwait(false);
            if (read <= 0) break;
            if (buffer.Length + read > maxBytes)
                throw new InvalidDataException($"索引文件过大（上限 {maxBytes / 1024 / 1024} MB）");
            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    public static List<string> Load()
    {
        try
        {
            if (!File.Exists(SourcesFile)) return [];
            var node = JsonNode.Parse(File.ReadAllText(SourcesFile)) as JsonArray;
            return node?.Select(x => x?.ToString() ?? "").Where(x => x.Length > 0).ToList() ?? [];
        }
        catch (Exception)
        {
            return [];
        }
    }

    public static void Save(IEnumerable<string> sources)
    {
        var temp = SourcesFile + ".pcltmp";
        try
        {
            var folder = Path.GetDirectoryName(SourcesFile);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            var array = new JsonArray();
            foreach (var source in sources.Distinct(StringComparer.OrdinalIgnoreCase))
                array.Add(source);
            File.WriteAllText(temp, array.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            if (File.Exists(SourcesFile)) File.Replace(temp, SourcesFile, null);
            else File.Move(temp, SourcesFile);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 保存插件源失败", ModBase.LogLevel.Debug);
            try
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
            catch
            {
                // 忽略临时文件清理失败
            }
        }
    }

    /// <summary>
    ///     读取一个源：支持 http(s) 索引地址、本地索引文件、本地插件文件夹。
    /// </summary>
    public static async Task<(List<PluginIndexEntry> Entries, string? Error)> FetchAsync(string source)
    {
        try
        {
            if (Directory.Exists(source))
            {
                var options = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System
                };
                var entries = Directory.EnumerateFiles(source, "*", options)
                    .Where(ModPlugin.IsPluginFile)
                    .Where(f => !Path.GetFileName(f).StartsWith('.'))
                    .Select(file =>
                    {
                        var (plugins, _) = ModPlugin.ParseFile(file);
                        var first = plugins.FirstOrDefault();
                        return new PluginIndexEntry
                        {
                            Id = first?.Id ?? Path.GetFileNameWithoutExtension(file),
                            Name = first?.Name ?? Path.GetFileName(file),
                            Version = first?.Version ?? "",
                            Author = first?.Author ?? "",
                            Description = first?.Description ?? (plugins.Count > 1 ? $"包含 {plugins.Count} 个插件" : ""),
                            Url = file,
                            Source = source
                        };
                    }).ToList();
                return entries.Count == 0 ? ([], "该文件夹里没有插件文件") : (entries, null);
            }

            string text;
            string baseUri = "";
            if (File.Exists(source))
            {
                text = File.ReadAllText(source);
                baseUri = Path.GetDirectoryName(source) ?? "";
            }
            else if (ModPlugin.IsHttpUrl(source))
            {
                using var response = await Client.GetAsync(source, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) return ([], $"读取失败：HTTP {(int)response.StatusCode}");
                text = await ReadTextBoundedAsync(response.Content, MaxIndexBytes).ConfigureAwait(false);
                baseUri = source;
            }
            else
            {
                return ([], "既不是网址，也不是存在的文件或文件夹");
            }

            var node = JsonNode.Parse(text);
            var array = node switch
            {
                JsonArray bare => bare,
                JsonObject obj when obj["plugins"] is JsonArray plugins => plugins,
                _ => null
            };
            if (array is null) return ([], "索引格式不正确（需要 plugins 数组）");

            var result = new List<PluginIndexEntry>();
            foreach (var item in array)
            {
                var url = item?["url"]?.ToString()?.Trim() ?? "";
                if (url.Length == 0) continue;
                if (!ModPlugin.IsHttpUrl(url) && !Path.IsPathRooted(url))
                {
                    // 非 http(s) 的绝对协议（javascript:、file: 等）直接丢弃；其余按来源类型解析相对路径
                    if (Uri.TryCreate(url, UriKind.Absolute, out _)) continue;
                    try
                    {
                        if (ModPlugin.IsHttpUrl(baseUri))
                            url = new Uri(new Uri(baseUri), url).ToString();
                        else if (baseUri.Length > 0)
                            url = Path.GetFullPath(Path.Combine(baseUri, url));
                        else
                            continue;
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                }

                if (!ModPlugin.IsHttpUrl(url) && !Path.IsPathRooted(url)) continue;
                result.Add(new PluginIndexEntry
                {
                    Id = item?["id"]?.ToString() ?? "",
                    Name = item?["name"]?.ToString() ?? url,
                    Version = item?["version"]?.ToString() ?? "",
                    Author = item?["author"]?.ToString() ?? "",
                    Description = item?["description"]?.ToString() ?? "",
                    Url = url,
                    Source = source,
                    Sha256 = item?["sha256"]?.ToString() ?? ""
                });
            }

            return result.Count == 0 ? ([], "索引里没有条目") : (result, null);
        }
        catch (JsonException ex)
        {
            return ([], "索引 JSON 解析失败：" + ex.Message);
        }
        catch (Exception ex)
        {
            return ([], "读取源失败：" + ex.Message);
        }
    }

    /// <summary>
    ///     探测单个条目的可用性与耗时。
    /// </summary>
    public static async Task<(bool Reachable, long Ms, string Detail)> ProbeAsync(PluginIndexEntry entry)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (ModPlugin.IsHttpUrl(entry.Url))
            {
                using var request = new HttpRequestMessage(HttpMethod.Head, entry.Url);
                using var response = await Client.SendAsync(request,
                    HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
                watch.Stop();
                return (response.IsSuccessStatusCode, watch.ElapsedMilliseconds,
                    response.IsSuccessStatusCode ? "HTTP " + (int)response.StatusCode : "HTTP " + (int)response.StatusCode);
            }

            var exists = File.Exists(entry.Url);
            watch.Stop();
            return (exists, watch.ElapsedMilliseconds, exists ? "本地文件存在" : "本地文件不存在");
        }
        catch (Exception ex)
        {
            watch.Stop();
            return (false, watch.ElapsedMilliseconds, ex.GetType().Name);
        }
    }

    /// <summary>
    ///     从源安装：网址先下载到临时文件再校验安装，本地路径直接安装。
    /// </summary>
    public static async Task<(bool Ok, string Message)> InstallAsync(PluginIndexEntry entry)
    {
        string? temp = null;
        try
        {
            string path;
            string? hash = null;
            if (ModPlugin.IsHttpUrl(entry.Url))
            {
                using var response = await Client.GetAsync(entry.Url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                    return (false, $"下载插件失败：HTTP {(int)response.StatusCode}");
                if (response.Content.Headers.ContentLength is > MaxPluginBytes)
                    return (false, "插件文件过大（上限 8 MB），安装已中止");
                var extension = Path.GetExtension(new Uri(entry.Url).AbsolutePath).ToLowerInvariant();
                if (!AllowedPluginExtensions.Contains(extension)) extension = ".pclplugin";
                temp = Path.Combine(Path.GetTempPath(), "pcl-plugin-" + Guid.NewGuid().ToString("N") + extension);
                using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                long total = 0;
                using (var source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                {
                    var buffer = new byte[81920];
                    while (true)
                    {
                        var read = await source.ReadAsync(buffer).ConfigureAwait(false);
                        if (read <= 0) break;
                        total += read;
                        if (total > MaxPluginBytes)
                            return (false, "插件文件过大（上限 8 MB），安装已中止");
                        hasher.AppendData(buffer, 0, read);
                        await file.WriteAsync(buffer.AsMemory(0, read)).ConfigureAwait(false);
                    }
                }

                hash = Convert.ToHexString(hasher.GetHashAndReset());
                path = temp;
            }
            else
            {
                path = entry.Url;
                if (File.Exists(path))
                    using (var stream = File.OpenRead(path))
                        hash = Convert.ToHexString(SHA256.HashData(stream));
            }

            // 索引里给了校验和就核对，不一致直接拒绝安装
            if (!string.IsNullOrWhiteSpace(entry.Sha256))
            {
                if (hash is null) return (false, "无法计算校验和，安装已中止");
                if (!string.Equals(hash, entry.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                    return (false, $"校验和不匹配，已中止安装。\n期望 {entry.Sha256}\n实际 {hash}");
            }

            var (ok, message) = ModPlugin.Install(path);
            return (ok, message);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Plugin] 从源安装失败", ModBase.LogLevel.Debug);
            return (false, "安装失败：" + ex.Message);
        }
        finally
        {
            try
            {
                if (temp is not null && File.Exists(temp)) File.Delete(temp);
            }
            catch (Exception)
            {
                // 临时文件删除失败可忽略
            }
        }
    }
}
