using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PCL;

/// <summary>AI 助手配置（保存在本机 PCL\AI\config.json，不会写入日志）。</summary>
public sealed class AiConfig
{
    /// <summary>ollama 或 openai（OpenAI 兼容接口）。</summary>
    public string Provider { get; set; } = "ollama";
    public string BaseUrl { get; set; } = "http://127.0.0.1:11434";
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "qwen2.5:7b";
    public int MaxTokens { get; set; } = 1200;
    public double Temperature { get; set; } = 0.3;
    public bool AttachDiagnostics { get; set; } = true;
}

public sealed record AiMessage(string Role, string Content);

public sealed record AiReply(bool Success, string Content, string Error = "");

public sealed record AiRequest(string Url, string Body, bool IsOllama, string Model);

/// <summary>
///     AI 助手+（参考方块盒子的 AI 对话与本地模型思路）：
///     支持本地 Ollama 与任意 OpenAI 兼容接口，离线拼装脱敏后的实例日志 / 崩溃报告上下文。
///     核心逻辑不依赖 WPF，便于离线测试。
/// </summary>
public static class ModAiAssistant
{
    private static readonly Regex WinUserPathRegex = new(@"([A-Za-z]:[\\/]Users[\\/])[^\\/\s:""'<>|]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex LinuxHomeRegex = new(@"((?:^|[\s'""=])/(?:home|Users)/)[^/\s'""]+", RegexOptions.Compiled);
    private static readonly Regex EmailRegex = new(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.Compiled);
    private static readonly Regex Ipv4Regex = new(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled);
    private static readonly Regex GuidRegex = new(@"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b", RegexOptions.Compiled);
    private static readonly Regex BearerRegex = new(@"Bearer\s+[A-Za-z0-9._~+/=\-]+", RegexOptions.Compiled);
    private static readonly Regex SecretRegex = new(
        @"(?i)(accessToken|clientToken|session|password|api[_-]?key|token)(""?\s*[:=]\s*""?)([^""\s,;}]+)", RegexOptions.Compiled);

    public static string GetConfigPath(string baseDir) => Path.Combine(baseDir, "PCL", "AI", "config.json");
    public static string GetHistoryPath(string baseDir) => Path.Combine(baseDir, "PCL", "AI", "history.json");

    public static AiConfig LoadConfig(string path)
    {
        try
        {
            if (!File.Exists(path)) return new AiConfig();
            var cfg = JsonSerializer.Deserialize<AiConfig>(File.ReadAllText(path));
            return cfg ?? new AiConfig();
        }
        catch
        {
            return new AiConfig();
        }
    }

    public static bool SaveConfig(string path, AiConfig config)
    {
        try
        {
            AtomicWrite(path, JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void AtomicWrite(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var temp = path + ".pcltmp";
        try
        {
            File.WriteAllText(temp, content, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        catch
        {
            try
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
            catch
            {
                // 清理临时文件失败时忽略，保留原始异常
            }

            throw;
        }
    }

    public static List<AiMessage> LoadHistory(string path, int limit = 200)
    {
        try
        {
            if (!File.Exists(path)) return [];
            var list = JsonSerializer.Deserialize<List<AiMessage>>(File.ReadAllText(path)) ?? [];
            return list.Where(m => !string.IsNullOrWhiteSpace(m.Role)).TakeLast(Math.Max(1, limit)).ToList();
        }
        catch
        {
            return [];
        }
    }

    public static bool SaveHistory(string path, IEnumerable<AiMessage> messages, int limit = 200)
    {
        try
        {
            var list = messages.TakeLast(Math.Max(1, limit)).ToList();
            AtomicWrite(path, JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string DefaultSystemPrompt =>
        "你是 PCL+ 启动器内置的 Minecraft 助手。请使用简体中文、条理清晰、直奔主题地回答与 Minecraft、启动器、模组、性能与排障相关的问题。" +
        "如果提供了实例诊断上下文，请优先据此分析，不要编造日志中不存在的内容；不确定时明确说明。" +
        "命令、配置与路径请使用代码块，必要时给出逐步操作建议。不要索取或复述任何账号令牌、密码或 API Key。";

    public static string BuildUrl(AiConfig config, out bool isOllama)
    {
        var raw = (config.BaseUrl ?? "").Trim().TrimEnd('/');
        isOllama = string.Equals(config.Provider, "ollama", StringComparison.OrdinalIgnoreCase);
        if (isOllama)
        {
            if (raw.Length == 0) raw = "http://127.0.0.1:11434";
            if (raw.EndsWith("/api/chat", StringComparison.OrdinalIgnoreCase)) return raw;
            return raw + "/api/chat";
        }

        if (raw.Length == 0) raw = "https://api.openai.com/v1";
        if (raw.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) return raw;
        if (raw.EndsWith("/v1", StringComparison.OrdinalIgnoreCase) || raw.Contains("/v1/", StringComparison.OrdinalIgnoreCase))
            return raw + "/chat/completions";
        return raw + "/v1/chat/completions";
    }

    /// <summary>构造请求 URL 与 JSON 请求体。</summary>
    public static AiRequest BuildRequest(AiConfig config, IReadOnlyList<AiMessage> messages, string systemPrompt)
    {
        var url = BuildUrl(config, out var isOllama);
        var all = new List<AiMessage>();
        if (!string.IsNullOrWhiteSpace(systemPrompt)) all.Add(new AiMessage("system", systemPrompt));
        all.AddRange(messages);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("model", config.Model ?? "");
            writer.WritePropertyName("messages");
            writer.WriteStartArray();
            foreach (var m in all)
            {
                writer.WriteStartObject();
                writer.WriteString("role", m.Role);
                writer.WriteString("content", m.Content ?? "");
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            if (isOllama)
            {
                writer.WriteBoolean("stream", false);
                writer.WritePropertyName("options");
                writer.WriteStartObject();
                writer.WriteNumber("temperature", config.Temperature);
                writer.WriteNumber("num_predict", Math.Max(64, config.MaxTokens));
                writer.WriteEndObject();
            }
            else
            {
                writer.WriteNumber("temperature", config.Temperature);
                writer.WriteNumber("max_tokens", Math.Max(64, config.MaxTokens));
                writer.WriteBoolean("stream", false);
            }

            writer.WriteEndObject();
        }

        return new AiRequest(url, Encoding.UTF8.GetString(stream.ToArray()), isOllama, config.Model ?? "");
    }

    /// <summary>从服务端响应 JSON 中提取回复文本。</summary>
    public static string ExtractContent(bool isOllama, string responseJson, out string error)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(responseJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("error", out var err))
            {
                error = err.ValueKind switch
                {
                    JsonValueKind.String => err.GetString() ?? "",
                    JsonValueKind.Object when err.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String
                        => msg.GetString() ?? "",
                    JsonValueKind.Object => err.GetRawText(),
                    _ => err.ToString()
                };
                if (string.IsNullOrWhiteSpace(error)) error = "服务端返回错误";
                return "";
            }

            if (isOllama)
            {
                if (root.TryGetProperty("message", out var msg) && msg.TryGetProperty("content", out var content) &&
                    content.ValueKind == JsonValueKind.String)
                    return content.GetString() ?? "";
                if (root.TryGetProperty("response", out var resp) && resp.ValueKind == JsonValueKind.String)
                    return resp.GetString() ?? "";
                error = "Ollama 响应中没有 message.content 字段。";
                return "";
            }

            if (root.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0)
            {
                var first = choices[0];
                if (first.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var c) &&
                    c.ValueKind == JsonValueKind.String)
                    return c.GetString() ?? "";
                if (first.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    return text.GetString() ?? "";
            }

            error = "OpenAI 兼容响应中没有 choices[0].message.content 字段。";
            return "";
        }
        catch (Exception ex)
        {
            error = "解析响应失败：" + ex.Message;
            return "";
        }
    }

    /// <summary>发送一次对话请求（非流式），返回回复文本或错误信息。</summary>
    public static async Task<AiReply> SendAsync(HttpClient http, AiConfig config, IReadOnlyList<AiMessage> messages,
        string systemPrompt, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(config.Model))
            return new AiReply(false, "", "请先填写模型名称。");

        AiRequest req;
        try
        {
            req = BuildRequest(config, messages, systemPrompt);
        }
        catch (Exception ex)
        {
            return new AiReply(false, "", "构造请求失败：" + ex.Message);
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, req.Url);
            request.Content = new StringContent(req.Body, Encoding.UTF8, "application/json");
            if (!string.IsNullOrWhiteSpace(config.ApiKey))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.ApiKey.Trim());
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(120));
            using var response = await http.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var snippet = body.Length > 400 ? body[..400] + "…" : body;
                return new AiReply(false, "", $"服务返回 HTTP {(int)response.StatusCode}：{snippet}");
            }

            var content = ExtractContent(req.IsOllama, body, out var error);
            if (!string.IsNullOrEmpty(error)) return new AiReply(false, "", error);
            return new AiReply(true, content.Trim().Length == 0 ? "（模型返回了空内容）" : content.Trim());
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return new AiReply(false, "", "请求超时（120 秒）。本地模型首次加载可能较慢，可稍后重试。");
        }
        catch (OperationCanceledException)
        {
            return new AiReply(false, "", "已停止生成。");
        }
        catch (Exception ex)
        {
            return new AiReply(false, "", "请求失败：" + ex.Message);
        }
    }

    /// <summary>脱敏：用户目录、邮箱、IP、令牌、密码字段、UUID。</summary>
    public static string RedactForPrompt(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var s = WinUserPathRegex.Replace(text, "$1[USER]");
        s = LinuxHomeRegex.Replace(s, "$1[USER]");
        s = EmailRegex.Replace(s, "[EMAIL]");
        s = Ipv4Regex.Replace(s, m => m.Value is "127.0.0.1" or "0.0.0.0" ? m.Value : "[IP]");
        s = GuidRegex.Replace(s, "[UUID]");
        s = BearerRegex.Replace(s, "Bearer [SECRET]");
        s = SecretRegex.Replace(s, m => $"{m.Groups[1].Value}{m.Groups[2].Value}[SECRET]");
        return s;
    }

    /// <summary>构建当前实例的诊断上下文（已脱敏，只读）。</summary>
    public static string BuildContext(string? instanceName, string? indieDir)
    {
        var sb = new StringBuilder();
        sb.AppendLine("【实例诊断上下文（已脱敏）】");
        if (string.IsNullOrWhiteSpace(indieDir) || !Directory.Exists(indieDir))
        {
            sb.AppendLine("当前未选择实例或实例目录不存在。");
            return sb.ToString();
        }

        sb.AppendLine($"实例：{instanceName}");
        try
        {
            var modsDir = Path.Combine(indieDir, "mods");
            if (Directory.Exists(modsDir))
            {
                var mods = Directory.GetFiles(modsDir, "*.jar").Select(Path.GetFileName).Where(n => n is not null).ToList();
                sb.AppendLine($"模组数量：{mods.Count}");
                if (mods.Count > 0)
                    sb.AppendLine("模组文件（前 30 个）：" + string.Join("、", mods.Take(30)));
            }

            var logPath = Path.Combine(indieDir, "logs", "latest.log");
            if (File.Exists(logPath))
            {
                var tail = ReadTailText(logPath, 7000);
                sb.AppendLine("【logs/latest.log 末尾】");
                sb.AppendLine(tail);
            }
            else
            {
                sb.AppendLine("未找到 logs/latest.log。");
            }

            var crashDir = Path.Combine(indieDir, "crash-reports");
            if (Directory.Exists(crashDir))
            {
                var crash = Directory.GetFiles(crashDir, "*.txt")
                    .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                if (crash is not null)
                {
                    sb.AppendLine($"【最近崩溃报告 {Path.GetFileName(crash)}（节选）】");
                    sb.AppendLine(ReadHeadText(crash, 3500));
                }
            }

            var cfgDir = Path.Combine(indieDir, "config");
            if (Directory.Exists(cfgDir))
                sb.AppendLine($"config 目录文件数：{Directory.GetFiles(cfgDir, "*", SearchOption.TopDirectoryOnly).Length}");
        }
        catch (Exception ex)
        {
            sb.AppendLine("读取实例信息时出错：" + ex.Message);
        }

        return RedactForPrompt(sb.ToString());
    }

    private static string ReadTailText(string path, int maxChars)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var fileLength = fs.Length;
            var take = (int)Math.Min(fileLength, maxChars);
            fs.Seek(-take, SeekOrigin.End);
            var buf = new byte[take];
            var read = fs.Read(buf, 0, take);
            var start = 0;
            if (take < fileLength)
            {
                // 从文件中间截取时跳过开头不完整的 UTF-8 字符（最多 3 个续字节）
                while (start < read && start < 3 && (buf[start] & 0xC0) == 0x80) start++;
            }

            return Encoding.UTF8.GetString(buf, start, read - start);
        }
        catch (Exception ex)
        {
            return "（读取日志失败：" + ex.Message + "）";
        }
    }

    private static string ReadHeadText(string path, int maxChars)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buf = new byte[Math.Min(fs.Length, maxChars)];
            var read = fs.Read(buf, 0, buf.Length);
            return Encoding.UTF8.GetString(buf, 0, read);
        }
        catch (Exception ex)
        {
            return "（读取崩溃报告失败：" + ex.Message + "）";
        }
    }
}
