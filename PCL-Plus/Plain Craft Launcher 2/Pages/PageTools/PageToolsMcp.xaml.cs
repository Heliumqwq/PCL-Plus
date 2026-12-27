using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace PCL;

/// <summary>本地 MCP 服务+：仅本机回环监听，向外部 AI 客户端只读暴露实例、模组与日志。</summary>
public partial class PageToolsMcp
{
    private static McpHttpServer? _server;
    private static string _serverSignature = "";
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _loaded;

    private sealed class McpConfig
    {
        public int Port { get; set; } = 39217;
        public string Token { get; set; } = "";
    }

    private static string ConfigPath => Path.Combine(ModBase.exePath, "PCL", "MCP", "config.json");

    public PageToolsMcp()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => _UpdateStatus();
        Loaded += (_, _) =>
        {
            if (!_loaded)
            {
                _loaded = true;
                _LoadConfig();
            }

            _UpdatePreview();
            _UpdateStatus();
            _timer.Start();
        };
        Unloaded += (_, _) => _timer.Stop();
        TextPort.TextChanged += (_, _) => _UpdatePreview();
        TextToken.TextChanged += (_, _) => _UpdatePreview();
    }

    private void _LoadConfig()
    {
        try
        {
            var cfg = new McpConfig();
            if (File.Exists(ConfigPath))
            {
                var loaded = JsonSerializer.Deserialize<McpConfig>(File.ReadAllText(ConfigPath));
                if (loaded is not null) cfg = loaded;
            }

            if (string.IsNullOrWhiteSpace(cfg.Token)) cfg.Token = _NewToken();
            if (cfg.Port is < 1024 or > 65535) cfg.Port = 39217;
            TextPort.Text = cfg.Port.ToString();
            TextToken.Text = cfg.Token;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[MCP] 读取配置失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "读取配置失败，已使用默认端口与随机令牌：" + ex.Message;
            TextPort.Text = "39217";
            TextToken.Text = _NewToken();
        }
    }

    private static string _NewToken()
    {
        var bytes = new byte[16];
        System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private bool _ReadUi(out int port, out string token, out string error)
    {
        error = "";
        token = (TextToken.Text ?? "").Trim();
        if (!int.TryParse((TextPort.Text ?? "").Trim(), out port) || port is < 1024 or > 65535)
        {
            error = "端口应为 1024–65535 之间的整数。";
            return false;
        }

        if (token.Any(char.IsWhiteSpace))
        {
            error = "访问令牌不能包含空格。";
            return false;
        }

        return true;
    }

    private void _UpdatePreview()
    {
        var portText = (TextPort.Text ?? "").Trim();
        if (!int.TryParse(portText, out var port) || port is < 1024 or > 65535) portText = "端口";
        var token = (TextToken.Text ?? "").Trim();
        var headerLine = token.Length > 0
            ? $",\n      \"headers\": {{ \"Authorization\": \"Bearer {token}\" }}"
            : "";
        LabConfig.Text =
            "{\n" +
            "  \"mcpServers\": {\n" +
            "    \"pcl-plus\": {\n" +
            "      \"type\": \"http\",\n" +
            $"      \"url\": \"http://127.0.0.1:{portText}/mcp\"{headerLine}\n" +
            "    }\n" +
            "  }\n" +
            "}";
    }

    private void _UpdateStatus()
    {
        if (_server is { IsRunning: true })
        {
            LabStatus.Text = $"服务运行中：http://127.0.0.1:{_server.Port}/mcp\n" +
                             $"已处理请求：{_server.RequestCount} 次　最近工具：{(_server.LastTool.Length > 0 ? _server.LastTool : "无")}\n" +
                             $"当前选中实例：{ModInstanceList.McMcInstanceSelected?.Name ?? "未选择"}　游戏目录：{ModFolder.mcFolderSelected}";
            BtnStart.IsEnabled = false;
            BtnStop.IsEnabled = true;
        }
        else
        {
            LabStatus.Text = "服务未启动。设置端口与令牌后点击「启动服务」。";
            BtnStart.IsEnabled = true;
            BtnStop.IsEnabled = false;
        }
    }

    private bool _SaveConfig(out int port, out string token)
    {
        token = (TextToken.Text ?? "").Trim();
        if (!_ReadUi(out port, out token, out var error))
        {
            HintService.Hint(error, HintType.Error);
            return false;
        }

        try
        {
            var dir = Path.GetDirectoryName(ConfigPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var temp = ConfigPath + ".pcltmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(new McpConfig { Port = port, Token = token },
                new JsonSerializerOptions { WriteIndented = true }));
            if (File.Exists(ConfigPath)) File.Replace(temp, ConfigPath, null);
            else File.Move(temp, ConfigPath);
            return true;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[MCP] 保存配置失败", ModBase.LogLevel.Debug);
            HintService.Hint("保存 MCP 配置失败：" + ex.Message, HintType.Error);
            return false;
        }
    }

    private void BtnSave_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_SaveConfig(out var port, out _)) return;
        HintService.Hint("MCP 设置已保存。运行中的服务需停止后重新启动才会应用新设置。", HintType.Success);
        LabStatus.Text = _server is { IsRunning: true }
            ? $"设置已保存（端口 {port}）。当前运行中的服务仍使用旧设置，请停止后重新启动。"
            : $"设置已保存（端口 {port}）。";
    }

    private void BtnNewToken_Click(object sender, MouseButtonEventArgs e)
    {
        TextToken.Text = _NewToken();
        HintService.Hint("已生成新的随机访问令牌。", HintType.Success);
    }

    private void BtnCopy_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            _UpdatePreview();
            Clipboard.SetText(LabConfig.Text);
            HintService.Hint("已复制 MCP 客户端配置。", HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnStart_Click(object sender, MouseButtonEventArgs e)
    {
        if (_server is { IsRunning: true })
        {
            HintService.Hint("MCP 服务已经在运行。", HintType.Info);
            return;
        }

        if (!_SaveConfig(out var port, out var token)) return;
        try
        {
            var handlers = BuildHandlers();
            var server = new McpHttpServer(port, token, handlers);
            server.Start();
            _server = server;
            _serverSignature = $"{port}|{token}";
            HintService.Hint($"MCP 服务已启动：http://127.0.0.1:{port}/mcp", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[MCP] 启动服务失败", ModBase.LogLevel.Debug);
            _server = null;
            LabStatus.Text = "启动失败：" + ex.Message + "\n请检查端口是否被占用，或换一个端口重试。";
            HintService.Hint("MCP 服务启动失败：" + ex.Message, HintType.Error);
            return;
        }

        _UpdateStatus();
    }

    private void BtnStop_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            _server?.Stop();
            _server?.Dispose();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[MCP] 停止服务异常", ModBase.LogLevel.Debug);
        }

        _server = null;
        _serverSignature = "";
        _UpdateStatus();
        HintService.Hint("MCP 服务已停止。", HintType.Info);
    }

    // ================= 数据提供 =================

    private static IEnumerable<McInstance> _AllInstances()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var card in ModInstanceList.mcInstanceList.Values)
        {
            if (card is null) continue;
            foreach (var inst in card)
            {
                if (inst is null || string.IsNullOrEmpty(inst.PathInstance)) continue;
                if (seen.Add(inst.PathInstance)) yield return inst;
            }
        }
    }

    private static McInstance? _ResolveInstance(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return ModInstanceList.McMcInstanceSelected;
        return _AllInstances().FirstOrDefault(i => string.Equals(i.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static string _ModsFolder(McInstance inst) => Path.Combine(inst.PathIndie, "mods");

    private static string _TailFile(string path, int lines)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        const int maxBytes = 256 * 1024;
        var take = (int)Math.Min(fs.Length, maxBytes);
        fs.Seek(-take, SeekOrigin.End);
        var buf = new byte[take];
        var read = fs.Read(buf, 0, take);
        var text = Encoding.UTF8.GetString(buf, 0, read);
        var all = text.Split('\n');
        return string.Join("\n", all.TakeLast(Math.Clamp(lines, 1, 300))).TrimEnd('\r');
    }

    private static McpHandlers BuildHandlers()
    {
        return new McpHandlers
        {
            LauncherVersion = ModBase.versionBaseName,
            GameFolder = ModFolder.mcFolderSelected ?? "",
            SelectedInstance = ModInstanceList.McMcInstanceSelected?.Name ?? "",
            ListInstances = () => _AllInstances().Select(i =>
            {
                var log = Path.Combine(i.PathIndie, "logs", "latest.log");
                var modsDir = _ModsFolder(i);
                var modCount = Directory.Exists(modsDir) ? Directory.GetFiles(modsDir, "*.jar").Length : 0;
                return new McpInstanceSummary(i.Name, i.PathInstance, modCount, File.Exists(log));
            }).ToList(),
            GetInstanceInfo = name =>
            {
                var inst = _ResolveInstance(name);
                if (inst is null)
                    return string.IsNullOrWhiteSpace(name)
                        ? "当前没有选中实例，请通过 instance 参数指定实例名称（可先用 list_instances 查看）。"
                        : $"找不到实例「{name}」。可先用 list_instances 查看可用实例名称。";
                var sb = new StringBuilder();
                sb.AppendLine($"实例：{inst.Name}");
                sb.AppendLine($"实例目录：{inst.PathInstance}");
                sb.AppendLine($"游戏目录：{inst.PathIndie}");
                var json = Path.Combine(inst.PathInstance, inst.Name + ".json");
                sb.AppendLine(File.Exists(json) ? $"版本 JSON：{Path.GetFileName(json)}（存在）" : "版本 JSON：缺失");
                var modsDir = _ModsFolder(inst);
                var mods = Directory.Exists(modsDir) ? Directory.GetFiles(modsDir, "*.jar").Length : 0;
                var disabled = Directory.Exists(modsDir) ? Directory.GetFiles(modsDir, "*.jar.disabled").Length : 0;
                sb.AppendLine($"模组：{mods} 个启用" + (disabled > 0 ? $"，{disabled} 个已禁用" : ""));
                var saves = Path.Combine(inst.PathIndie, "saves");
                sb.AppendLine($"存档：{(Directory.Exists(saves) ? Directory.GetDirectories(saves).Length : 0)} 个");
                var packs = Path.Combine(inst.PathIndie, "resourcepacks");
                sb.AppendLine($"资源包：{(Directory.Exists(packs) ? Directory.GetFiles(packs, "*.zip").Length + Directory.GetDirectories(packs).Length : 0)} 个");
                var logPath = Path.Combine(inst.PathIndie, "logs", "latest.log");
                sb.AppendLine($"latest.log：{(File.Exists(logPath) ? "存在" : "不存在")}");
                var crashDir = Path.Combine(inst.PathIndie, "crash-reports");
                var crashes = Directory.Exists(crashDir) ? Directory.GetFiles(crashDir, "*.txt").Length : 0;
                sb.AppendLine($"崩溃报告：{crashes} 份");
                return sb.ToString();
            },
            ListMods = name =>
            {
                var inst = _ResolveInstance(name);
                if (inst is null) return "找不到实例，请先通过 list_instances 查看实例名称。";
                var modsDir = _ModsFolder(inst);
                if (!Directory.Exists(modsDir)) return $"实例「{inst.Name}」没有 mods 目录。";
                var files = Directory.GetFiles(modsDir).Where(f => f.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)
                                                                   || f.EndsWith(".jar.disabled", StringComparison.OrdinalIgnoreCase)
                                                                   || f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
                if (files.Count == 0) return $"实例「{inst.Name}」的 mods 目录为空。";
                return $"实例「{inst.Name}」共 {files.Count} 个模组文件：\n" + string.Join("\n", files.Select(f =>
                {
                    var size = new FileInfo(f).Length / 1024d / 1024d;
                    return $"- {Path.GetFileName(f)} ({size:0.##} MB)";
                }));
            },
            TailLog = (name, lines) =>
            {
                var inst = _ResolveInstance(name);
                if (inst is null) return "找不到实例，请先通过 list_instances 查看实例名称。";
                var logPath = Path.Combine(inst.PathIndie, "logs", "latest.log");
                if (!File.Exists(logPath)) return $"实例「{inst.Name}」没有 logs/latest.log。";
                return $"实例「{inst.Name}」logs/latest.log 最后 {lines} 行：\n" + _TailFile(logPath, lines);
            },
            GetCrashReport = name =>
            {
                var inst = _ResolveInstance(name);
                if (inst is null) return "找不到实例，请先通过 list_instances 查看实例名称。";
                var crashDir = Path.Combine(inst.PathIndie, "crash-reports");
                if (!Directory.Exists(crashDir)) return $"实例「{inst.Name}」没有 crash-reports 目录。";
                var latest = Directory.GetFiles(crashDir, "*.txt").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                if (latest is null) return $"实例「{inst.Name}」没有崩溃报告。";
                var text = File.ReadAllText(latest, Encoding.UTF8);
                if (text.Length > 6000) text = text[..6000] + "\n…（已截断）";
                return $"实例「{inst.Name}」最新崩溃报告 {Path.GetFileName(latest)}：\n{text}";
            }
        };
    }
}
