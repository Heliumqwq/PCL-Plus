using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using PCL.Core.Minecraft.Profile;

namespace PCL;

/// <summary>诊断包导出结果。</summary>
public sealed record DiagnosticResult(bool Success, string Message, string? ZipPath, int FileCount, long ZipBytes,
    IReadOnlyDictionary<string, int> Redactions, IReadOnlyList<string> Warnings, string SummaryText);

/// <summary>
///     脱敏诊断包导出：收集启动器日志、当前实例日志 / 崩溃报告 / 模组与资源清单，
///     对用户名、路径、邮箱、IP 与各类令牌做替换后再打包为 zip，便于安全地发到社区求助。
///     仅读取游戏与启动器文件，不修改任何既有文件；只写入输出目录下的新 zip。
/// </summary>
public static class ModDiagnostics
{
    private const int MaxTextBytes = 512 * 1024;
    private const int MaxCrashReports = 3;
    private const int MaxLauncherLogs = 5;

    private static readonly Regex WinUserPathRegex = new(@"([A-Za-z]:[\\/]Users[\\/])[^\\/\s:""'<>|]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex LinuxHomeRegex = new(@"((?:^|[\s'""=])/(?:home|Users)/)[^/\s'""]+", RegexOptions.Compiled);
    private static readonly Regex EmailRegex = new(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.Compiled);
    private static readonly Regex Ipv4Regex = new(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled);
    private static readonly Regex GuidRegex = new(@"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b", RegexOptions.Compiled);
    private static readonly Regex BearerRegex = new(@"Bearer\s+[A-Za-z0-9._~+/=\-]+", RegexOptions.Compiled);
    private static readonly Regex ArgTokenRegex = new(@"(?i)(--accessToken|--session|--clientToken)\s+\S+", RegexOptions.Compiled);
    private static readonly Regex KvSecretRegex = new(
        @"(?i)(""?(?:access[_-]?token|refresh[_-]?token|session[_-]?token|sessionid|authorization|password|passwd|secret|client[_-]?token|api[_-]?key|playertoken|profilename)""?\s*[:=]\s*""?)(?!Bearer\b)([^\s"",;}{]+)",
        RegexOptions.Compiled);

    public static DiagnosticResult Export(string? instanceIndie, bool includeOptions,
        IReadOnlyList<string>? accountNames = null, string? outputDirectory = null)
    {
        var redactions = new Dictionary<string, int> { ["用户名"] = 0, ["路径"] = 0, ["邮箱"] = 0, ["IP"] = 0, ["令牌/密钥"] = 0, ["UUID"] = 0 };
        var warnings = new List<string>();
        var written = new List<string>();
        var output = outputDirectory ?? ModBase.exePath + @"PCL\Diagnostics\";
        string? zipPath = null;
        try
        {
            Directory.CreateDirectory(output);
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            zipPath = Path.Combine(output, $"PCL+Diagnostic_{stamp}.zip");
            var suffix = 2;
            while (File.Exists(zipPath))
                zipPath = Path.Combine(output, $"PCL+Diagnostic_{stamp}_{suffix++}.zip");

            var names = new List<string>();
            if (accountNames is not null) names.AddRange(accountNames);
            else
            {
                try
                {
                    names.AddRange(ProfileService.Profiles.Select(p => p.UserName));
                }
                catch (Exception ex)
                {
                    ModBase.Log(ex, "[Diagnostics] 读取账号列表失败，跳过用户名脱敏", ModBase.LogLevel.Debug);
                }
            }

            names.Add(Environment.UserName);
            names = names.Where(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 2)
                .Select(n => n.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(n => n.Length).ToList();

            using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);

            void AddText(string entry, string text, bool redact = true)
            {
                var content = redact ? Redact(text, names, redactions) : text;
                var info = zip.CreateEntry(entry, CompressionLevel.Optimal);
                using var stream = info.Open();
                var bytes = new UTF8Encoding(false).GetBytes(content);
                stream.Write(bytes, 0, bytes.Length);
                written.Add(entry);
            }

            // 单个日志/报告被占用或不可读时跳过该文件并记录提示，不让整个诊断包导出失败
            void AddTailFile(string entry, string path)
            {
                try
                {
                    AddText(entry, ReadTail(path));
                }
                catch (Exception ex)
                {
                    warnings.Add($"跳过 {entry}：{ex.Message}");
                }
            }

            // 环境概要
            var env = new StringBuilder();
            env.AppendLine("PCL+ 诊断包");
            env.AppendLine("生成时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            env.AppendLine("启动器版本：" + (typeof(ModDiagnostics).Assembly.GetName().Version?.ToString() ?? "未知"));
            env.AppendLine("操作系统：" + Environment.OSVersion.VersionString);
            env.AppendLine("运行架构：" + System.Runtime.InteropServices.RuntimeInformation.OSArchitecture +
                            "，进程 " + (Environment.Is64BitProcess ? "64 位" : "32 位"));
            env.AppendLine("运行时：" + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
            env.AppendLine("逻辑处理器：" + Environment.ProcessorCount);
            env.AppendLine("实例目录：" + (string.IsNullOrWhiteSpace(instanceIndie) ? "（未选择实例）" : instanceIndie));
            AddText("environment.txt", env.ToString());

            // 启动器日志
            var launcherLogDir = ModBase.exePath + @"PCL\Log\";
            if (Directory.Exists(launcherLogDir))
            {
                var logs = new DirectoryInfo(launcherLogDir).GetFiles("*.log")
                    .OrderByDescending(f => f.LastWriteTime).Take(MaxLauncherLogs).ToList();
                foreach (var log in logs)
                    AddTailFile("launcher-logs/" + log.Name, log.FullName);
                if (logs.Count == 0) warnings.Add("PCL\\Log 目录下没有启动器日志。");
            }
            else warnings.Add("未找到启动器日志目录。");

            // 实例内容
            if (!string.IsNullOrWhiteSpace(instanceIndie))
            {
                var indie = instanceIndie!.TrimEnd('\\', '/');
                if (Directory.Exists(indie))
                {
                    // 最新游戏日志
                    var logDir = Path.Combine(indie, "logs");
                    if (Directory.Exists(logDir))
                    {
                        var latest = Path.Combine(logDir, "latest.log");
                        if (File.Exists(latest)) AddTailFile("instance/logs/latest.log", latest);
                        else
                        {
                            var newest = new DirectoryInfo(logDir).GetFiles("*.log")
                                .OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
                            if (newest is not null) AddTailFile("instance/logs/" + newest.Name, newest.FullName);
                            else warnings.Add("实例 logs 目录中没有可用日志。");
                        }
                    }
                    else warnings.Add("实例没有 logs 目录。");

                    var crashDir = Path.Combine(indie, "crash-reports");
                    if (Directory.Exists(crashDir))
                    {
                        var crashes = new DirectoryInfo(crashDir).GetFiles("*.txt")
                            .OrderByDescending(f => f.LastWriteTime).Take(MaxCrashReports).ToList();
                        foreach (var crash in crashes)
                            AddTailFile("instance/crash-reports/" + crash.Name, crash.FullName);
                    }

                    if (includeOptions)
                    {
                        var options = Path.Combine(indie, "options.txt");
                        if (File.Exists(options)) AddTailFile("instance/options.txt", options);
                        else warnings.Add("实例没有 options.txt。");
                    }

                    AddText("instance/mod-list.txt", ListNames(Path.Combine(indie, "mods"), "*", true));
                    AddText("instance/resourcepacks.txt", ListNames(Path.Combine(indie, "resourcepacks"), "*", false));
                    AddText("instance/shaderpacks.txt", ListNames(Path.Combine(indie, "shaderpacks"), "*", false));
                    AddText("instance/saves.txt", ListDirs(Path.Combine(indie, "saves")));
                    AddText("instance/config-files.txt", ListConfigFiles(Path.Combine(indie, "config")));
                }
                else warnings.Add("实例目录不存在，仅导出启动器日志。");
            }
            else warnings.Add("未选择实例，仅导出启动器与环境信息。");

            // 清单
            var manifest = new StringBuilder();
            manifest.AppendLine("{");
            manifest.AppendLine($"  \"generatedAt\": \"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\",");
            manifest.AppendLine($"  \"fileCount\": {written.Count + 1},");
            manifest.AppendLine("  \"entries\": [" + string.Join(", ", written.Select(e => "\"" + e.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"")) + "],");
            manifest.AppendLine("  \"redactionRules\": [\"Windows/Linux 用户目录\", \"启动器路径\", \"账号与系统用户名\", \"邮箱\", \"IPv4\", \"令牌/密钥字段\", \"UUID\"]");
            manifest.AppendLine("}");
            AddText("manifest.json", manifest.ToString(), false);

            zip.Dispose();

            var redactionSummary = string.Join("，", redactions.Where(kv => kv.Value > 0).Select(kv => $"{kv.Key} ×{kv.Value}")); 
            if (redactionSummary.Length == 0) redactionSummary = "无命中";
            var bytes = new FileInfo(zipPath).Length;
            var summary = new StringBuilder();
            summary.AppendLine($"诊断包已导出：{zipPath}");
            summary.AppendLine($"文件 {written.Count} 个，大小 {FormatSize(bytes)}");
            summary.AppendLine("已脱敏：" + redactionSummary);
            if (warnings.Count > 0)
            {
                summary.AppendLine("提示：");
                foreach (var warning in warnings) summary.AppendLine("· " + warning);
            }

            return new DiagnosticResult(true, "诊断包已导出。", zipPath, written.Count, bytes, redactions,
                warnings, summary.ToString().TrimEnd());
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Diagnostics] 导出诊断包失败", ModBase.LogLevel.Debug);
            try
            {
                if (zipPath is not null && File.Exists(zipPath)) File.Delete(zipPath);
            }
            catch
            {
                // 忽略清理失败
            }

            return new DiagnosticResult(false, "导出诊断包失败：" + ex.Message, null, 0, 0, redactions, warnings,
                "导出失败：" + ex.Message);
        }
    }

    /// <summary>读取文本文件末尾（超过上限只保留后段，避免超大日志撑爆内存与压缩包）。</summary>
    public static string ReadTail(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var length = stream.Length;
        if (length > MaxTextBytes)
        {
            stream.Seek(-MaxTextBytes, SeekOrigin.End);
            var buf = new byte[MaxTextBytes];
            var read = 0;
            while (read < buf.Length)
            {
                var n = stream.Read(buf, read, buf.Length - read);
                if (n <= 0) break;
                read += n;
            }

            var start = 0;
            while (start < read && start < 3 && (buf[start] & 0xC0) == 0x80) start++;
            return "（文件过大，仅保留末尾 " + MaxTextBytes / 1024 + " KB）\n" +
                   new UTF8Encoding(false, false).GetString(buf, start, read - start);
        }

        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        return reader.ReadToEnd();
    }

    /// <summary>对文本执行脱敏替换，并把各类命中计数累加到 redactions。</summary>
    public static string Redact(string text, IReadOnlyList<string> names, IDictionary<string, int> redactions)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var s = text;

        // 启动器所在路径（不区分大小写），替换为占位符
        var exePath = ModBase.exePath;
        if (!string.IsNullOrWhiteSpace(exePath) && exePath.TrimEnd('\\', '/').Length > 3)
        {
            var exeRegex = new Regex(Regex.Escape(exePath.TrimEnd('\\', '/')), RegexOptions.IgnoreCase);
            s = ReplaceCount(exeRegex, s, _ => "%PCL%", redactions, "路径");
        }

        s = ReplaceCount(WinUserPathRegex, s, m => m.Groups[1].Value + "[USER]", redactions, "路径");
        s = ReplaceCount(LinuxHomeRegex, s, m => m.Groups[1].Value + "[USER]", redactions, "路径");
        s = ReplaceCount(EmailRegex, s, _ => "[EMAIL]", redactions, "邮箱");

        foreach (var name in names)
        {
            if (string.IsNullOrWhiteSpace(name)) continue;
            var trimmed = name.Trim();
            // 避免把占位符本身（例如系统用户名 user）再次替换
            if (trimmed.Equals("user", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("player", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("secret", StringComparison.OrdinalIgnoreCase)) continue;
            var pattern = @"(?<![A-Za-z0-9_])" + Regex.Escape(trimmed) + @"(?![A-Za-z0-9_])";
            s = Regex.Replace(s, pattern, _ =>
            {
                redactions["用户名"]++;
                return "[USER]";
            }, RegexOptions.IgnoreCase);
        }

        s = ReplaceCount(BearerRegex, s, _ => "Bearer [SECRET]", redactions, "令牌/密钥");
        s = ReplaceCount(ArgTokenRegex, s, m => m.Groups[1].Value + " [SECRET]", redactions, "令牌/密钥");
        s = ReplaceCount(KvSecretRegex, s, m => m.Groups[1].Value + "[SECRET]", redactions, "令牌/密钥");
        s = ReplaceCount(Ipv4Regex, s, m =>
        {
            var v = m.Value;
            if (v is "127.0.0.1" or "0.0.0.0") return v;
            return "[IP]";
        }, redactions, "IP");
        s = ReplaceCount(GuidRegex, s, _ => "[UUID]", redactions, "UUID");
        return s;
    }

    private static string ReplaceCount(Regex regex, string input, MatchEvaluator evaluator, IDictionary<string, int> redactions,
        string category)
    {
        var count = 0;
        var result = regex.Replace(input, m =>
        {
            var replacement = evaluator(m);
            if (!string.Equals(replacement, m.Value, StringComparison.Ordinal)) count++;
            return replacement;
        });
        if (count > 0) redactions[category] = redactions.TryGetValue(category, out var old) ? old + count : count;
        return result;
    }

    private static string ListNames(string directory, string pattern, bool includeDisabled)
    {
        if (!Directory.Exists(directory)) return "（目录不存在）";
        try
        {
            var files = new DirectoryInfo(directory).GetFiles(pattern)
                .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Select(f => f.Name + (includeDisabled ? $"　{FormatSize(f.Length)}" : ""))
                .ToList();
            return files.Count == 0 ? "（空）" : $"共 {files.Count} 项：\n" + string.Join("\n", files);
        }
        catch (Exception ex)
        {
            return "读取失败：" + ex.Message;
        }
    }

    private static string ListDirs(string directory)
    {
        if (!Directory.Exists(directory)) return "（目录不存在）";
        try
        {
            var dirs = new DirectoryInfo(directory).GetDirectories()
                .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).Select(d => d.Name).ToList();
            return dirs.Count == 0 ? "（空）" : $"共 {dirs.Count} 个：\n" + string.Join("\n", dirs);
        }
        catch (Exception ex)
        {
            return "读取失败：" + ex.Message;
        }
    }

    private static string ListConfigFiles(string directory)
    {
        if (!Directory.Exists(directory)) return "（目录不存在）";
        try
        {
            var files = new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(directory, f.FullName))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Take(400).ToList();
            return files.Count == 0 ? "（空）" : $"共 {files.Count} 个（最多列出 400 个）：\n" + string.Join("\n", files);
        }
        catch (Exception ex)
        {
            return "读取失败：" + ex.Message;
        }
    }

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024d:0.0} KB";
        return $"{bytes / 1024d / 1024d:0.00} MB";
    }
}
