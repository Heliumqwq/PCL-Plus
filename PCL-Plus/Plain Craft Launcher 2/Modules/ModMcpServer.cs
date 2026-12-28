using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PCL;

/// <summary>MCP 暴露的实例摘要。</summary>
public sealed record McpInstanceSummary(string Name, string Path, int ModCount, bool HasLog);

/// <summary>MCP 工具的数据提供者（由启动器与离线测试分别注入）。</summary>
public sealed class McpHandlers
{
    public string LauncherVersion { get; set; } = "";
    public string GameFolder { get; set; } = "";
    public string SelectedInstance { get; set; } = "";
    /// <summary>可选的动态选中实例读取器，避免服务运行期间切换实例后仍返回旧值。</summary>
    public Func<string>? SelectedInstanceGetter { get; set; }
    public Func<IReadOnlyList<McpInstanceSummary>> ListInstances { get; set; } = () => [];
    public Func<string?, string> GetInstanceInfo { get; set; } = _ => "";
    public Func<string?, string> ListMods { get; set; } = _ => "";
    public Func<string?, int, string> TailLog { get; set; } = (_, _) => "";
    public Func<string?, string> GetCrashReport { get; set; } = _ => "";
}

/// <summary>
///     本地 MCP 服务（参考 MCL / MCP 生态）：仅监听 127.0.0.1，提供 MCP Streamable HTTP 的
///     JSON-RPC 子集（initialize / tools/list / tools/call），只读暴露启动器与实例信息。
///     核心逻辑不依赖 WPF，便于离线测试。
/// </summary>
public static class McpProtocol
{
    public const string ServerName = "PCL+";
    public const string ProtocolVersion = "2024-11-05";

    private static readonly Regex WinUserPath = new(@"([A-Za-z]:[\\/]Users[\\/])[^\\/\s:""'<>|]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex UnixHome = new(@"((?:^|[\s'""=])/(?:home|Users)/)[^/\s'""]+", RegexOptions.Compiled);
    private static readonly Regex Email = new(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.Compiled);
    private static readonly Regex Ipv4 = new(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled);
    private static readonly Regex GuidRegex = new(@"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b", RegexOptions.Compiled);
    private static readonly Regex Bearer = new(@"Bearer\s+[A-Za-z0-9._~+/=\-]+", RegexOptions.Compiled);
    private static readonly Regex ArgToken = new(@"(?i)(--accessToken|--session|--clientToken)\s+\S+", RegexOptions.Compiled);
    private static readonly Regex Secret = new(
        @"(?i)(accessToken|clientToken|session|password|api[_-]?key|token)(""?\s*[:=]\s*""?)([^""\s,;}]+)", RegexOptions.Compiled);

    /// <summary>对返回给 MCP 客户端的文本做脱敏（用户目录、邮箱、IP、UUID、令牌）。</summary>
    public static string Redact(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var s = WinUserPath.Replace(text, "$1[USER]");
        s = UnixHome.Replace(s, "$1[USER]");
        s = Email.Replace(s, "[EMAIL]");
        s = Ipv4.Replace(s, m => m.Value is "127.0.0.1" or "0.0.0.0" ? m.Value : "[IP]");
        s = GuidRegex.Replace(s, "[UUID]");
        s = Bearer.Replace(s, "Bearer [SECRET]");
        s = ArgToken.Replace(s, m => m.Groups[1].Value + " [SECRET]");
        s = Secret.Replace(s, m => $"{m.Groups[1].Value}{m.Groups[2].Value}[SECRET]");
        return s;
    }

    public static string BuildToolsJson()
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream))
        {
            w.WriteStartArray();
            WriteTool(w, "launcher_status", "获取 PCL+ 启动器版本、游戏目录、当前选中实例与实例总数。", NoArgs());
            WriteTool(w, "list_instances", "列出当前游戏目录下的所有 Minecraft 实例（名称、路径、模组数量、是否有最新日志）。", NoArgs());
            WriteTool(w, "get_instance_info", "获取某个实例的摘要信息（路径、版本 JSON、模组/存档/资源包数量、日志是否存在）。不传 instance 时使用当前选中实例。",
                InstanceArg());
            WriteTool(w, "list_mods", "列出某个实例 mods 目录中的模组文件名与大小。不传 instance 时使用当前选中实例。", InstanceArg());
            WriteTool(w, "tail_log", "读取某个实例 logs/latest.log 的末尾若干行（默认 80 行，最多 300 行，自动脱敏令牌等信息）。",
                TailLogArgs());
            WriteTool(w, "get_crash_report", "读取某个实例 crash-reports 中最新的崩溃报告（前 6000 字符，自动脱敏）。", InstanceArg());
            w.WriteEndArray();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string NoArgs() => """{"type":"object","properties":{},"additionalProperties":false}""";

    private static string InstanceArg() =>
        """{"type":"object","properties":{"instance":{"type":"string","description":"实例名称，留空表示当前选中实例"}},"additionalProperties":false}""";

    private static string TailLogArgs() =>
        """{"type":"object","properties":{"instance":{"type":"string","description":"实例名称，留空表示当前选中实例"},"lines":{"type":"integer","description":"读取末尾行数，默认 80，范围 1-300","minimum":1,"maximum":300}},"additionalProperties":false}""";

    private static void WriteTool(Utf8JsonWriter w, string name, string description, string schemaJson)
    {
        w.WriteStartObject();
        w.WriteString("name", name);
        w.WriteString("description", description);
        w.WritePropertyName("inputSchema");
        w.WriteRawValue(schemaJson);
        w.WriteEndObject();
    }

    /// <summary>处理单条 JSON-RPC 请求，返回响应文本；通知返回 null。</summary>
    public static string? Process(string requestJson, McpHandlers h)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(requestJson);
        }
        catch
        {
            return ErrorResponse(null, -32700, "Parse error: 请求体不是合法 JSON");
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return ErrorResponse(null, -32600, "Invalid Request");

            JsonElement? id = root.TryGetProperty("id", out var idEl) ? idEl.Clone() : null;
            var method = root.TryGetProperty("method", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() ?? "" : "";
            if (method.Length == 0)
                return ErrorResponse(id, -32600, "Invalid Request: 缺少 method");

            if (method.StartsWith("notifications/", StringComparison.OrdinalIgnoreCase))
                return null;

            switch (method)
            {
                case "initialize":
                {
                    var protocol = ProtocolVersion;
                    if (root.TryGetProperty("params", out var p) && p.ValueKind == JsonValueKind.Object &&
                        p.TryGetProperty("protocolVersion", out var pv) && pv.ValueKind == JsonValueKind.String)
                        protocol = pv.GetString() ?? ProtocolVersion;
                    var initResult = "{\"protocolVersion\":\"" + Escape(protocol) +
                                     "\",\"capabilities\":{\"tools\":{\"listChanged\":false}},\"serverInfo\":{\"name\":\"PCL+\",\"version\":\"" +
                                     Escape(h.LauncherVersion) + "\"}}";
                    return ResultResponse(id, initResult);
                }
                case "ping":
                    return ResultResponse(id, "{}");
                case "tools/list":
                    return ResultResponse(id, "{\"tools\":" + BuildToolsJson() + "}");
                case "tools/call":
                {
                    if (!root.TryGetProperty("params", out var args) || args.ValueKind != JsonValueKind.Object ||
                        !args.TryGetProperty("name", out var nameEl) || nameEl.ValueKind != JsonValueKind.String)
                        return ErrorResponse(id, -32602, "Invalid params: 缺少工具名称");
                    var toolName = nameEl.GetString() ?? "";
                    JsonElement? toolArgs = args.TryGetProperty("arguments", out var ta) && ta.ValueKind == JsonValueKind.Object ? ta.Clone() : null;
                    var (text, isError) = CallTool(toolName, toolArgs, h);
                    var callResult = "{\"content\":[{\"type\":\"text\",\"text\":" + JsonSerializer.Serialize(text) +
                                     "}],\"isError\":" + (isError ? "true" : "false") + "}";
                    return ResultResponse(id, callResult);
                }
                default:
                    return ErrorResponse(id, -32601, "Method not found: " + method);
            }
        }
    }

    private static (string Text, bool IsError) CallTool(string name, JsonElement? args, McpHandlers h)
    {
        string? ArgString(string key)
        {
            if (args is not { } a) return null;
            if (!a.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.String) return null;
            var s = v.GetString()?.Trim();
            return string.IsNullOrEmpty(s) ? null : s;
        }

        try
        {
            switch (name)
            {
                case "launcher_status":
                {
                    var instances = h.ListInstances();
                    var selected = h.SelectedInstanceGetter?.Invoke() ?? h.SelectedInstance;
                    var payload = new
                    {
                        launcher = ServerName,
                        version = h.LauncherVersion,
                        game_folder = h.GameFolder,
                        selected_instance = string.IsNullOrEmpty(selected) ? null : selected,
                        instance_count = instances.Count
                    };
                    return (JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), false);
                }
                case "list_instances":
                {
                    var instances = h.ListInstances();
                    return (JsonSerializer.Serialize(instances, new JsonSerializerOptions { WriteIndented = true }), false);
                }
                case "get_instance_info":
                    return (Redact(h.GetInstanceInfo(ArgString("instance"))), false);
                case "list_mods":
                    return (Redact(h.ListMods(ArgString("instance"))), false);
                case "tail_log":
                {
                    var lines = 80;
                    if (args is { } a && a.TryGetProperty("lines", out var lv) && lv.ValueKind == JsonValueKind.Number && lv.TryGetInt32(out var n))
                        lines = Math.Clamp(n, 1, 300);
                    return (Redact(h.TailLog(ArgString("instance"), lines)), false);
                }
                case "get_crash_report":
                    return (Redact(h.GetCrashReport(ArgString("instance"))), false);
                default:
                    return ($"未知工具：{name}", true);
            }
        }
        catch (Exception ex)
        {
            return ("工具执行失败：" + ex.Message, true);
        }
    }

    private static string EncodeId(JsonElement? id)
    {
        if (id is null) return "null";
        return id.Value.ValueKind switch
        {
            JsonValueKind.Number => id.Value.GetRawText(),
            JsonValueKind.String => JsonSerializer.Serialize(id.Value.GetString()),
            _ => "null"
        };
    }

    private static string Escape(string s) => JsonEncodedText.Encode(s ?? "").ToString();

    private static string ResultResponse(JsonElement? id, string resultJson) =>
        "{\"jsonrpc\":\"2.0\",\"id\":" + EncodeId(id) + ",\"result\":" + resultJson + "}";

    private static string ErrorResponse(JsonElement? id, int code, string message)
    {
        var idPart = EncodeId(id);
        return "{\"jsonrpc\":\"2.0\",\"id\":" + idPart + ",\"error\":{\"code\":" + code + ",\"message\":" +
               JsonSerializer.Serialize(message) + "}}";
    }
}

/// <summary>最小 HTTP/1.1 服务器：仅绑定 127.0.0.1，仅服务 POST /mcp（支持可选 Bearer 令牌）。</summary>
public sealed class McpHttpServer : IDisposable
{
    private readonly int _requestedPort;
    private readonly string _token;
    private readonly McpHandlers _handlers;
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    public int Port { get; private set; }
    public bool IsRunning => _listener is not null && _cts is { IsCancellationRequested: false };
    public long RequestCount => Interlocked.Read(ref _requestCount);
    public string LastTool { get; private set; } = "";
    public string LastError { get; private set; } = "";
    private long _requestCount;

    public McpHttpServer(int port, string token, McpHandlers handlers)
    {
        _requestedPort = port;
        _token = token ?? "";
        _handlers = handlers;
    }

    public void Start()
    {
        if (IsRunning) return;
        var listener = new TcpListener(IPAddress.Loopback, _requestedPort);
        try
        {
            listener.Start(16);
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            _listener = listener;
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _loop = Task.Run(() => AcceptLoopAsync(listener, token));
        }
        catch
        {
            try
            {
                listener.Stop();
            }
            catch
            {
                // 忽略清理异常
            }

            _listener = null;
            _cts?.Dispose();
            _cts = null;
            throw;
        }
    }

    public void Stop()
    {
        try
        {
            _cts?.Cancel();
            _listener?.Stop();
        }
        catch
        {
            // 忽略停止异常
        }
        finally
        {
            _listener = null;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }

            _ = Task.Run(() => HandleClientAsync(client, token), token);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken token)
    {
        using (client)
        {
            using var clientCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            clientCts.CancelAfter(TimeSpan.FromSeconds(15));
            var ctoken = clientCts.Token;
            try
            {
                client.ReceiveTimeout = 10000;
                client.SendTimeout = 10000;
                using var stream = client.GetStream();
                var headerBytes = new MemoryStream();
                var buffer = new byte[1];
                while (headerBytes.Length < 32 * 1024)
                {
                    var n = await stream.ReadAsync(buffer.AsMemory(0, 1), ctoken).ConfigureAwait(false);
                    if (n == 0) return;
                    headerBytes.WriteByte(buffer[0]);
                    if (headerBytes.Length >= 4)
                    {
                        var arr = headerBytes.GetBuffer();
                        var len = (int)headerBytes.Length;
                        if (arr[len - 4] == '\r' && arr[len - 3] == '\n' && arr[len - 2] == '\r' && arr[len - 1] == '\n')
                            break;
                    }
                }

                var headerText = Encoding.ASCII.GetString(headerBytes.ToArray());
                var lines = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length == 0) return;
                var requestLine = lines[0].Split(' ');
                if (requestLine.Length < 2) return;
                var method = requestLine[0].ToUpperInvariant();
                var path = requestLine[1];
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var line in lines.Skip(1))
                {
                    var idx = line.IndexOf(':');
                    if (idx <= 0) continue;
                    headers[line[..idx].Trim()] = line[(idx + 1)..].Trim();
                }

                if (!headers.TryGetValue("Content-Length", out var lenText) || !int.TryParse(lenText, out var contentLength)
                    || contentLength < 0)
                {
                    contentLength = 0;
                }

                // 先读取请求体（上限 2 MB），避免提前关闭连接导致客户端写入失败
                var body = new byte[Math.Min(contentLength, 2 * 1024 * 1024)];
                var readTotal = 0;
                while (readTotal < body.Length)
                {
                    var n = await stream.ReadAsync(body.AsMemory(readTotal, body.Length - readTotal), ctoken).ConfigureAwait(false);
                    if (n == 0) break;
                    readTotal += n;
                }

                if (path != "/mcp")
                {
                    await WriteResponseAsync(stream, 404, "Not Found", "{\"error\":\"not found\"}", ctoken).ConfigureAwait(false);
                    return;
                }

                if (method == "OPTIONS")
                {
                    await WriteResponseAsync(stream, 204, "No Content", "", ctoken, extraHeaders: "Allow: POST, OPTIONS\r\n").ConfigureAwait(false);
                    return;
                }

                if (method != "POST")
                {
                    await WriteResponseAsync(stream, 405, "Method Not Allowed", "{\"error\":\"use POST /mcp\"}", ctoken, extraHeaders: "Allow: POST, OPTIONS\r\n").ConfigureAwait(false);
                    return;
                }

                if (_token.Length > 0)
                {
                    var auth = headers.TryGetValue("Authorization", out var a) ? a : "";
                    if (!string.Equals(auth, "Bearer " + _token, StringComparison.Ordinal))
                    {
                        await WriteResponseAsync(stream, 401, "Unauthorized", "{\"error\":\"unauthorized\"}", ctoken).ConfigureAwait(false);
                        return;
                    }
                }

                if (contentLength <= 0 || contentLength > 512 * 1024 || contentLength > body.Length)
                {
                    await WriteResponseAsync(stream, 400, "Bad Request", "{\"error\":\"invalid content length\"}", ctoken).ConfigureAwait(false);
                    return;
                }

                var requestJson = Encoding.UTF8.GetString(body, 0, readTotal);
                Interlocked.Increment(ref _requestCount);
                try
                {
                    using var probe = JsonDocument.Parse(requestJson);
                    if (probe.RootElement.TryGetProperty("params", out var p) && p.ValueKind == JsonValueKind.Object &&
                        p.TryGetProperty("name", out var tn) && tn.ValueKind == JsonValueKind.String)
                        LastTool = tn.GetString() ?? "";
                }
                catch
                {
                    // 解析失败由协议层返回错误
                }

                string? response;
                try
                {
                    response = McpProtocol.Process(requestJson, _handlers);
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    response = "{\"jsonrpc\":\"2.0\",\"id\":null,\"error\":{\"code\":-32603,\"message\":" +
                               JsonSerializer.Serialize("Internal error: " + ex.Message) + "}}";
                }

                if (response is null)
                    await WriteResponseAsync(stream, 202, "Accepted", "", ctoken).ConfigureAwait(false);
                else
                    await WriteResponseAsync(stream, 200, "OK", response, ctoken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
            }
        }
    }

    private static async Task WriteResponseAsync(NetworkStream stream, int code, string reason, string body, CancellationToken token,
        string extraHeaders = "")
    {
        var bodyBytes = Encoding.UTF8.GetBytes(body ?? "");
        var head = $"HTTP/1.1 {code} {reason}\r\n" +
                   "Content-Type: application/json; charset=utf-8\r\n" +
                   $"Content-Length: {bodyBytes.Length}\r\n" +
                   "Connection: close\r\n" +
                   extraHeaders +
                   "\r\n";
        var headBytes = Encoding.ASCII.GetBytes(head);
        await stream.WriteAsync(headBytes, token).ConfigureAwait(false);
        if (bodyBytes.Length > 0) await stream.WriteAsync(bodyBytes, token).ConfigureAwait(false);
        await stream.FlushAsync(token).ConfigureAwait(false);
    }

    public void Dispose()
    {
        Stop();
    }
}
