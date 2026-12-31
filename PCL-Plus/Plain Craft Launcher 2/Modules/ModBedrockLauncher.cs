using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace PCL;

/// <summary>检测到的一个已安装基岩版包。</summary>
public sealed record BedrockInstall(
    string PackageName, string Version, string InstallLocation, string Status, bool IsPreview, string DisplayName, string AumId)
{
    public string PackageFamilyName => PackageName + "_8wekyb3d8bbwe";
}

/// <summary>
///     基岩版启动+（参考 PCL-Symbio-Edition 的基岩版支持思路）：
///     通过 Windows 应用包信息检测已安装的 Minecraft 基岩版正式版 / 预览版，
///     用 AppsFolder AUMID 调起游戏，并可打开对应的微软商店页面与存档目录。
///     核心逻辑不依赖 WPF，便于离线测试。
/// </summary>
public static class ModBedrockLauncher
{
    public const string ReleasePackage = "Microsoft.MinecraftUWP";
    public const string PreviewPackage = "Microsoft.MinecraftWindowsBeta";
    public const string ReleaseAumId = "Microsoft.MinecraftUWP_8wekyb3d8bbwe!App";
    public const string PreviewAumId = "Microsoft.MinecraftWindowsBeta_8wekyb3d8bbwe!App";
    public const string ReleaseStoreUri = "ms-windows-store://pdp/?ProductId=9NBLGGH2JHXJ";
    public const string PreviewStoreUri = "ms-windows-store://search/?query=Minecraft%20Preview";

    public static string BuildPowerShellCommand =>
        "[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; " +
        "Get-AppxPackage | Where-Object { $_.Name -eq 'Microsoft.MinecraftUWP' -or $_.Name -eq 'Microsoft.MinecraftWindowsBeta' } " +
        "| Select-Object Name,Version,InstallLocation,Status | ConvertTo-Json -Compress";

    public static bool IsBedrockPackage(string packageName) =>
        string.Equals(packageName, ReleasePackage, StringComparison.OrdinalIgnoreCase)
        || string.Equals(packageName, PreviewPackage, StringComparison.OrdinalIgnoreCase);

    public static string AumIdFor(string packageName) =>
        string.Equals(packageName, PreviewPackage, StringComparison.OrdinalIgnoreCase) ? PreviewAumId : ReleaseAumId;

    public static string DisplayNameFor(string packageName) =>
        string.Equals(packageName, PreviewPackage, StringComparison.OrdinalIgnoreCase) ? "基岩版（预览版）" : "基岩版（正式版）";

    /// <summary>由 explorer.exe 调起 AppsFolder 应用所需的参数。</summary>
    public static string BuildLaunchArguments(BedrockInstall install) => $"shell:AppsFolder\\{install.AumId}";

    public static string StoreUriFor(bool preview) => preview ? PreviewStoreUri : ReleaseStoreUri;

    /// <summary>基岩版存档目录（游戏内 worlds 文件夹）。</summary>
    public static string GetWorldsFolder(string packageName, string? localAppData = null)
    {
        var baseDir = string.IsNullOrWhiteSpace(localAppData)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : localAppData!;
        return Path.Combine(baseDir, "Packages", packageName + "_8wekyb3d8bbwe", "LocalState", "minecraftWorlds");
    }

    public static string GetGameExecutable(string installLocation) => Path.Combine(installLocation ?? "", "Minecraft.Windows.exe");

    /// <summary>解析 PowerShell ConvertTo-Json 输出（可能是单个对象、数组、空或垃圾内容）。</summary>
    public static List<BedrockInstall> ParsePackages(string? json)
    {
        var list = new List<BedrockInstall>();
        if (string.IsNullOrWhiteSpace(json)) return list;
        var text = json!.Trim().TrimStart('\uFEFF');
        if (text.Length == 0) return list;
        try
        {
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
                AddFromElement(doc.RootElement, list);
            else if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in doc.RootElement.EnumerateArray())
                    if (el.ValueKind == JsonValueKind.Object) AddFromElement(el, list);
            }
        }
        catch
        {
            // 非 JSON 输出（例如 PowerShell 报错）按未检测到处理
        }

        // 同一包优先保留第一条
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return list.Where(p => seen.Add(p.PackageName)).ToList();
    }

    private static void AddFromElement(JsonElement el, List<BedrockInstall> list)
    {
        var name = GetString(el, "Name");
        if (!IsBedrockPackage(name)) return;
        var version = GetString(el, "Version");
        var location = GetString(el, "InstallLocation");
        var status = GetString(el, "Status");
        var preview = string.Equals(name, PreviewPackage, StringComparison.OrdinalIgnoreCase);
        list.Add(new BedrockInstall(name, version, location, status, preview, DisplayNameFor(name), AumIdFor(name)));
    }

    private static string GetString(JsonElement el, string property)
    {
        foreach (var prop in el.EnumerateObject())
        {
            if (!prop.Name.Equals(property, StringComparison.OrdinalIgnoreCase)) continue;
            return prop.Value.ValueKind switch
            {
                JsonValueKind.String => prop.Value.GetString() ?? "",
                JsonValueKind.Number => prop.Value.GetRawText(),
                _ => ""
            };
        }

        return "";
    }

    /// <summary>调用 Windows PowerShell 查询已安装的基岩版（只读，超时自动终止进程）。</summary>
    public static List<BedrockInstall> QueryInstalled(out string error, int timeoutMs = 12000)
    {
        error = "";
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" +
                            BuildPowerShellCommand.Replace("\"", "\\\"") + "\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            using var process = new Process { StartInfo = psi };
            if (!process.Start())
            {
                error = "无法启动 PowerShell 进行检测。";
                return [];
            }

            var outTask = process.StandardOutput.ReadToEndAsync();
            var errTask = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(timeoutMs))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // 忽略终止失败
                }

                // 进程被终止后，等待异步输出读取任务结束，避免残留未观察的任务或释放竞争
                try
                {
                    Task.WaitAll([outTask, errTask], 1500);
                }
                catch
                {
                    // 忽略已取消/已释放的输出读取异常
                }

                error = "检测超时（PowerShell 未在限定时间内返回）。";
                return [];
            }

            var stdout = outTask.GetAwaiter().GetResult();
            var stderr = errTask.GetAwaiter().GetResult();
            var packages = ParsePackages(stdout);
            if (packages.Count == 0 && !string.IsNullOrWhiteSpace(stdout))
            {
                // 输出存在但不是可识别 JSON 时给出可读错误，便于排障
                var trimmed = stdout.Trim();
                if (!trimmed.StartsWith('{') && !trimmed.StartsWith('['))
                    error = "PowerShell 输出无法解析：" + (trimmed.Length > 160 ? trimmed[..160] : trimmed);
            }

            if (packages.Count == 0 && !string.IsNullOrWhiteSpace(stderr))
                error = "检测时 PowerShell 报告：" + stderr.Trim();
            return packages;
        }
        catch (Exception ex)
        {
            error = "检测基岩版失败：" + ex.Message;
            return [];
        }
    }
}
