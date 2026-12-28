using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PCL;

/// <summary>AI 助手+：Ollama / OpenAI 兼容接口对话，附带当前实例脱敏日志与崩溃上下文。</summary>
public partial class PageToolsAi
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private readonly List<AiMessage> _history = [];
    private CancellationTokenSource? _cts;
    private bool _sending;
    private bool _loaded;
    private bool _suppressProviderChange;

    public PageToolsAi()
    {
        InitializeComponent();
        ComboProvider.Items.Add(new MyComboBoxItem { Content = "Ollama（本机运行，无需 API Key）" });
        ComboProvider.Items.Add(new MyComboBoxItem { Content = "OpenAI 兼容接口（DeepSeek / OpenRouter / 自定义）" });
        ComboProvider.SelectedIndex = 0;
        ComboProvider.SelectionChanged += (_, _) => _OnProviderChanged();

        Loaded += (_, _) =>
        {
            if (!_loaded)
            {
                _loaded = true;
                _LoadConfig();
                _LoadHistory();
                _RenderChat();
            }

            _UpdateContextLabel();
        };
    }

    private static string ConfigPath => ModAiAssistant.GetConfigPath(ModBase.exePath);
    private static string HistoryPath => ModAiAssistant.GetHistoryPath(ModBase.exePath);

    private string _ProviderKey => ComboProvider.SelectedIndex == 1 ? "openai" : "ollama";

    private void _OnProviderChanged()
    {
        if (!_loaded || _suppressProviderChange) return;
        var url = (TextBaseUrl.Text ?? "").Trim();
        var ollamaDefault = url.Length == 0 || url.StartsWith("http://127.0.0.1:11434", StringComparison.OrdinalIgnoreCase)
                            || url.StartsWith("http://localhost:11434", StringComparison.OrdinalIgnoreCase);
        var openAiDefault = url.Length == 0 || url.Contains("api.openai.com", StringComparison.OrdinalIgnoreCase);
        if (_ProviderKey == "openai")
        {
            if (ollamaDefault) TextBaseUrl.Text = "https://api.openai.com/v1";
            if (TextModel.Text == "qwen2.5:7b") TextModel.Text = "gpt-4o-mini";
        }
        else
        {
            if (openAiDefault) TextBaseUrl.Text = "http://127.0.0.1:11434";
            if (TextModel.Text == "gpt-4o-mini") TextModel.Text = "qwen2.5:7b";
        }
    }

    private void _ApplyConfigToUi(AiConfig cfg)
    {
        _suppressProviderChange = true;
        try
        {
            ComboProvider.SelectedIndex = string.Equals(cfg.Provider, "openai", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            TextBaseUrl.Text = cfg.BaseUrl ?? "";
            TextApiKey.Text = cfg.ApiKey ?? "";
            TextModel.Text = cfg.Model ?? "";
            CheckAttach.Checked = cfg.AttachDiagnostics;
        }
        finally
        {
            _suppressProviderChange = false;
        }
    }

    private AiConfig _ReadConfigFromUi()
    {
        return new AiConfig
        {
            Provider = _ProviderKey,
            BaseUrl = (TextBaseUrl.Text ?? "").Trim(),
            ApiKey = (TextApiKey.Text ?? "").Trim(),
            Model = (TextModel.Text ?? "").Trim(),
            AttachDiagnostics = CheckAttach.Checked == true,
            MaxTokens = 1200,
            Temperature = 0.3
        };
    }

    private void _LoadConfig()
    {
        try
        {
            var cfg = ModAiAssistant.LoadConfig(ConfigPath);
            _ApplyConfigToUi(cfg);
            LabConfigStatus.Text = "已载入本机配置。可直接提问，或先点「测试连接」。";
        }
        catch (Exception ex)
        {
            LabConfigStatus.Text = "载入配置失败：" + ex.Message;
        }
    }

    private void _LoadHistory()
    {
        _history.Clear();
        _history.AddRange(ModAiAssistant.LoadHistory(HistoryPath));
    }

    private void _PersistHistory()
    {
        ModAiAssistant.SaveHistory(HistoryPath, _history);
    }

    private void _UpdateContextLabel()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            LabContext.Text = "当前未选择实例：只会在勾选时附带「未选择实例」提示，不会读取任何文件。";
            return;
        }

        LabContext.Text = $"当前实例：{instance.Name}\n勾选「附带脱敏诊断」时，发送前会读取该实例的 logs/latest.log 末尾、最近一份崩溃报告与 mods 文件清单，并自动替换用户名、邮箱、IP、令牌与 UUID。";
    }

    private void _RenderChat()
    {
        PanChat.Children.Clear();
        if (_history.Count == 0)
        {
            PanChat.Children.Add(new TextBlock
            {
                Text = "还没有对话。可以在上方配置 Ollama 或 OpenAI 兼容接口后直接提问，例如「帮我看看最新日志里有什么报错」。",
                Opacity = 0.65,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(4)
            });
            return;
        }

        foreach (var msg in _history)
        {
            var isUser = string.Equals(msg.Role, "user", StringComparison.OrdinalIgnoreCase);
            var card = new Border
            {
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(isUser ? 90 : 0, 0, isUser ? 0 : 90, 8),
                Background = new SolidColorBrush(isUser
                    ? Color.FromArgb(28, 0x3A, 0x7B, 0xD5)
                    : Color.FromArgb(22, 0x80, 0x80, 0x80)),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(isUser
                    ? Color.FromArgb(70, 0x3A, 0x7B, 0xD5)
                    : Color.FromArgb(50, 0x80, 0x80, 0x80))
            };
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = isUser ? "你" : "AI",
                FontSize = 11.5,
                Opacity = 0.65,
                Margin = new Thickness(0, 0, 0, 3)
            });
            stack.Children.Add(new TextBlock
            {
                Text = msg.Content,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19
            });
            card.Child = stack;
            PanChat.Children.Add(card);
        }

        ScrollChat.ScrollToEnd();
    }

    private void _SetBusy(bool busy)
    {
        _sending = busy;
        BtnSend.IsEnabled = !busy;
        BtnStop.IsEnabled = busy;
        BtnTest.IsEnabled = !busy;
        BtnClear.IsEnabled = !busy;
        BtnSaveConfig.IsEnabled = !busy;
        ComboProvider.IsEnabled = !busy;
        TextModel.IsEnabled = !busy;
        TextBaseUrl.IsEnabled = !busy;
        TextApiKey.IsEnabled = !busy;
        CheckAttach.IsEnabled = !busy;
    }

    private void BtnSaveConfig_Click(object sender, MouseButtonEventArgs e)
    {
        var cfg = _ReadConfigFromUi();
        if (ModAiAssistant.SaveConfig(ConfigPath, cfg))
        {
            LabConfigStatus.Text = "配置已保存到本机 PCL\\AI\\config.json（API Key 仅保存在该文件，不写入日志）。";
            HintService.Hint("AI 配置已保存。", HintType.Success);
        }
        else
        {
            LabConfigStatus.Text = "保存配置失败，请检查 PCL 目录写入权限。";
            HintService.Hint("保存配置失败。", HintType.Error);
        }
    }

    private async void BtnTest_Click(object sender, MouseButtonEventArgs e)
    {
        if (_sending) return;
        var cfg = _ReadConfigFromUi();
        if (string.IsNullOrWhiteSpace(cfg.Model))
        {
            HintService.Hint("请先填写模型名称。", HintType.Info);
            return;
        }

        _SetBusy(true);
        LabConfigStatus.Text = "正在测试连接……";
        try
        {
            using var cts = new CancellationTokenSource();
            _cts = cts;
            var reply = await Task.Run(() => ModAiAssistant.SendAsync(Http, cfg,
                [new AiMessage("user", "请只回复 OK")], "你是一个连接测试助手。", cts.Token), cts.Token);
            LabConfigStatus.Text = reply.Success
                ? $"连接成功：{cfg.Provider} · {cfg.Model} 返回「{reply.Content}」"
                : "连接失败：" + reply.Error;
            HintService.Hint(reply.Success ? "AI 连接测试成功。" : "AI 连接测试失败，详情见页面状态。",
                reply.Success ? HintType.Success : HintType.Error);
        }
        catch (Exception ex)
        {
            LabConfigStatus.Text = "连接测试失败：" + ex.Message;
        }
        finally
        {
            _cts = null;
            _SetBusy(false);
        }
    }

    private void BtnRefreshContext_Click(object sender, MouseButtonEventArgs e)
    {
        _UpdateContextLabel();
        var instance = ModInstanceList.McMcInstanceSelected;
        var ctx = ModAiAssistant.BuildContext(instance?.Name, instance?.PathIndie);
        LabConfigStatus.Text = $"已读取当前实例脱敏诊断（{ctx.Length} 字符）。" +
                               (instance is null ? "当前未选择实例。" : "下次发送时会自动附带。");
        HintService.Hint("实例诊断已刷新（发送时才会提供给模型）。", HintType.Info);
    }

    private async void BtnSend_Click(object sender, MouseButtonEventArgs e)
    {
        if (_sending) return;
        var text = (TextInput.Text ?? "").Trim();
        if (text.Length == 0)
        {
            HintService.Hint("请输入要发送的问题。", HintType.Info);
            return;
        }

        var cfg = _ReadConfigFromUi();
        if (string.IsNullOrWhiteSpace(cfg.Model))
        {
            HintService.Hint("请先填写模型名称。", HintType.Info);
            return;
        }

        // 保存当前配置，避免下次载入回到旧设置
        ModAiAssistant.SaveConfig(ConfigPath, cfg);

        _history.Add(new AiMessage("user", text));
        _PersistHistory();
        TextInput.Text = "";
        _RenderChat();
        _SetBusy(true);
        LabConfigStatus.Text = "正在读取诊断上下文并请求模型……";

        try
        {
            var systemPrompt = ModAiAssistant.DefaultSystemPrompt;
            if (cfg.AttachDiagnostics)
            {
                var instance = ModInstanceList.McMcInstanceSelected;
                var name = instance?.Name;
                var indie = instance?.PathIndie;
                var context = await Task.Run(() => ModAiAssistant.BuildContext(name, indie));
                systemPrompt += "\n\n" + context;
            }

            // 只带最近 12 条历史，避免上下文过长
            var recent = _history.TakeLast(12).ToList();
            var cts = new CancellationTokenSource();
            _cts = cts;
            LabConfigStatus.Text = "正在等待模型回复……";
            var reply = await Task.Run(() => ModAiAssistant.SendAsync(Http, cfg, recent, systemPrompt, cts.Token), cts.Token);

            if (reply.Success)
            {
                _history.Add(new AiMessage("assistant", reply.Content));
                _PersistHistory();
                _RenderChat();
                LabConfigStatus.Text = $"已收到回复（{cfg.Model}，共 {reply.Content.Length} 字符）。";
            }
            else if (cts.IsCancellationRequested)
            {
                _RenderChat();
                LabConfigStatus.Text = "已停止生成。";
            }
            else
            {
                _RenderChat();
                LabConfigStatus.Text = "请求失败：" + reply.Error;
                HintService.Hint("请求失败，详情见页面状态。", HintType.Error);
            }
        }
        catch (OperationCanceledException)
        {
            _RenderChat();
            LabConfigStatus.Text = "已停止生成。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[AI] 发送请求异常", ModBase.LogLevel.Debug);
            LabConfigStatus.Text = "请求异常：" + ex.Message;
            HintService.Hint("请求异常：" + ex.Message, HintType.Error);
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            _SetBusy(false);
        }
    }

    private void BtnStop_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_sending) return;
        _cts?.Cancel();
        LabConfigStatus.Text = "正在停止生成……";
    }

    private void BtnCopyReply_Click(object sender, MouseButtonEventArgs e)
    {
        var last = _history.LastOrDefault(m => string.Equals(m.Role, "assistant", StringComparison.OrdinalIgnoreCase));
        if (last is null)
        {
            HintService.Hint("还没有可复制的 AI 回复。", HintType.Info);
            return;
        }

        try
        {
            Clipboard.SetText(last.Content);
            HintService.Hint("已复制最后一条回复。", HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnClear_Click(object sender, MouseButtonEventArgs e)
    {
        if (_sending) return;
        _history.Clear();
        _PersistHistory();
        _RenderChat();
        LabConfigStatus.Text = "对话已清空。";
    }
}
