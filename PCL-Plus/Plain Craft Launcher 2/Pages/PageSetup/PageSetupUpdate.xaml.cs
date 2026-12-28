using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PCL.Core.App;

namespace PCL;

public partial class PageSetupUpdate
{
    private UpdateInfo? _latestInfo;
    private CancellationTokenSource? _cts;
    private bool _busy;
    private bool _exiting;

    public PageSetupUpdate()
    {
        InitializeComponent();
        Loaded += (_, _) => Init();
        Unloaded += (_, _) => _cts?.Cancel();
    }

    private void Init()
    {
        ModAnimation.AniControlEnabled += 1;
        var source = Config.Update.UpdateSourceUrl;
        TextUpdateSource.Text = string.IsNullOrWhiteSpace(source) ? ModSelfUpdate.DefaultSourceUrl : source;
        ComboSystemUpdateMode.SelectedIndex = Math.Clamp((int)Config.Update.UpdateMode, 0, 3);
        TextCurrentVersion.Text = "PCL+ " + VersionNameFormat(ModBase.versionBaseName);
        ModAnimation.AniControlEnabled -= 1;
        _ = CheckUpdateAsync();
    }

    private async Task CheckUpdateAsync()
    {
        if (_busy) return;
        var source = (TextUpdateSource.Text ?? "").Trim();
        if (!ModSelfUpdate.ValidateSourceUrl(source, out var urlError))
        {
            CardUpdate.Visibility = Visibility.Collapsed;
            CardCheck.Visibility = Visibility.Visible;
            TextCurrentDesc.Text = "更新源无效：" + urlError;
            BtnCheckAgain.IsEnabled = true;
            HintService.Hint(urlError, HintType.Error);
            return;
        }

        _busy = true;
        _latestInfo = null;
        BtnCheckAgain.IsEnabled = false;
        BtnUpdate.IsEnabled = false;
        CardUpdate.Visibility = Visibility.Collapsed;
        CardCheck.Visibility = Visibility.Visible;
        TextCurrentDesc.Text = "正在检查更新…";
        try
        {
            var result = await ModSelfUpdate.CheckAsync(source, ModBase.versionBaseName);
            if (result.UpdateAvailable && result.Info is not null)
            {
                _latestInfo = result.Info;
                TextUpdateName.Text = "PCL+ " + result.Info.Version;
                TextUpdateDesc.Text = "当前版本 " + ModBase.versionBaseName + " · 来源：" + FormatSourceHost(source);
                TextChangelog.Text = BuildSummary(result.Info.Notes);
                TextUpdateStatus.Text = result.Message;
                ProgressUpdate.Visibility = Visibility.Collapsed;
                ProgressUpdate.Value = 0;
                BtnUpdate.Text = "一键更新";
                BtnUpdate.IsEnabled = true;
                BtnCancel.Visibility = Visibility.Collapsed;
                CardUpdate.Visibility = Visibility.Visible;
                CardCheck.Visibility = Visibility.Collapsed;
                ModBase.Log("[Update] " + result.Message);
            }
            else
            {
                TextCurrentDesc.Text = result.Message;
                CardCheck.Visibility = Visibility.Visible;
                CardUpdate.Visibility = Visibility.Collapsed;
                ModBase.Log("[Update] " + result.Message);
            }
        }
        catch (SelfUpdateException ex)
        {
            TextCurrentDesc.Text = "检查更新失败：" + ex.Message;
            ModBase.Log(ex, "[Update] 检查更新失败", ModBase.LogLevel.Debug);
        }
        catch (Exception ex)
        {
            TextCurrentDesc.Text = "检查更新失败：" + ex.Message;
            ModBase.Log(ex, "[Update] 检查更新失败", ModBase.LogLevel.Debug);
        }
        finally
        {
            _busy = false;
            BtnCheckAgain.IsEnabled = true;
            BtnUpdate.IsEnabled = _latestInfo is not null;
        }
    }

    private static string FormatSourceHost(string source)
    {
        return Uri.TryCreate(source, UriKind.Absolute, out var uri) ? uri.Host : source;
    }

    private static string BuildSummary(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes)) return "更新源未提供更新说明。";
        var text = notes.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        return text.Length > 600 ? text[..600] + "…" : text;
    }

    private void OnProgress(SelfUpdateProgress progress)
    {
        ProgressUpdate.Visibility = Visibility.Visible;
        ProgressUpdate.Value = Math.Clamp(progress.Percent, 0d, 100d);
        TextUpdateStatus.Text = progress.Message;
    }

    private void SetUpdateControlsEnabled(bool enabled)
    {
        BtnSaveSource.IsEnabled = enabled;
        BtnResetSource.IsEnabled = enabled;
        BtnCheckAgain.IsEnabled = enabled;
        BtnUpdate.IsEnabled = enabled && _latestInfo is not null;
    }

    private async void BtnUpdate_Click(object sender, MouseButtonEventArgs e)
    {
        await RunOneClickUpdateAsync();
    }

    private async Task RunOneClickUpdateAsync()
    {
        if (_busy) return;
        var source = (TextUpdateSource.Text ?? "").Trim();
        if (!ModSelfUpdate.ValidateSourceUrl(source, out var urlError))
        {
            HintService.Hint(urlError, HintType.Error);
            TextUpdateStatus.Text = "更新源无效：" + urlError;
            return;
        }

        _busy = true;
        _exiting = false;
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        SetUpdateControlsEnabled(false);
        BtnCancel.Visibility = Visibility.Visible;
        BtnCancel.IsEnabled = true;
        ProgressUpdate.Visibility = Visibility.Visible;
        ProgressUpdate.Value = 0;
        TextUpdateStatus.Text = "正在准备一键更新…";
        IProgress<SelfUpdateProgress> progress = new Progress<SelfUpdateProgress>(OnProgress);
        try
        {
            var info = _latestInfo;
            if (info is null)
            {
                progress.Report(new SelfUpdateProgress(SelfUpdateStage.Checking, 0, "正在检查更新…"));
                var check = await ModSelfUpdate.CheckAsync(source, ModBase.versionBaseName, null, ct);
                if (!check.UpdateAvailable || check.Info is null)
                {
                    TextUpdateStatus.Text = check.Message;
                    HintService.Hint(check.Message, HintType.Info);
                    return;
                }

                info = check.Info;
                _latestInfo = info;
                TextUpdateName.Text = "PCL+ " + info.Version;
                TextChangelog.Text = BuildSummary(info.Notes);
            }

            TextUpdateDesc.Text = "当前版本 " + ModBase.versionBaseName + " · 来源：" + FormatSourceHost(source);
            var updateDir = Path.Combine(ModBase.exePath, "PCL", "Update");
            var existing = Path.Combine(updateDir, $"PCL+ {info.Version}.exe");
            string downloaded;
            if (ModSelfUpdate.VerifyFile(existing, info.Sha256, info.Size, out _))
            {
                downloaded = existing;
                progress.Report(new SelfUpdateProgress(SelfUpdateStage.Verifying, 100,
                    "已找到校验通过的更新包，跳过重复下载。", new FileInfo(existing).Length, info.Size));
            }
            else
            {
                downloaded = await ModSelfUpdate.DownloadAsync(info, updateDir, progress, null, ct);
            }

            ct.ThrowIfCancellationRequested();
            progress.Report(new SelfUpdateProgress(SelfUpdateStage.Installing, 100,
                "正在启动更新程序，随后重启并应用更新…"));
            ModSelfUpdate.ApplyAndRestart(downloaded, Basics.ExecutablePath, info.Sha256, info.Size);
            _exiting = true;
            ModBase.Log($"[Update] 已启动更新程序，准备重启：{ModBase.versionBaseName} → {info.Version}");
            TextUpdateStatus.Text = "更新程序已启动，正在重启以完成更新…";
            HintService.Hint("更新程序已启动，启动器即将重启完成更新。", HintType.Success);
            ModMain.frmMain.EndProgram(false, true);
        }
        catch (OperationCanceledException)
        {
            ProgressUpdate.Visibility = Visibility.Collapsed;
            TextUpdateStatus.Text = "已取消更新。";
            HintService.Hint("已取消更新。", HintType.Info);
        }
        catch (SelfUpdateException ex)
        {
            ProgressUpdate.Visibility = Visibility.Collapsed;
            TextUpdateStatus.Text = "更新失败：" + ex.Message;
            HintService.Hint("更新失败：" + ex.Message, HintType.Error);
            ModBase.Log(ex, "[Update] 一键更新失败", ModBase.LogLevel.Debug);
        }
        catch (Exception ex)
        {
            ProgressUpdate.Visibility = Visibility.Collapsed;
            TextUpdateStatus.Text = "更新失败：" + ex.Message;
            HintService.Hint("更新失败：" + ex.Message, HintType.Error);
            ModBase.Log(ex, "[Update] 一键更新失败", ModBase.LogLevel.Debug);
        }
        finally
        {
            _busy = false;
            _cts?.Dispose();
            _cts = null;
            if (!_exiting)
            {
                SetUpdateControlsEnabled(true);
                BtnCancel.Visibility = Visibility.Collapsed;
                BtnCancel.IsEnabled = true;
            }
        }
    }

    private void BtnCancel_Click(object sender, MouseButtonEventArgs e)
    {
        if (_cts is null) return;
        BtnCancel.IsEnabled = false;
        TextUpdateStatus.Text = "正在取消…";
        _cts.Cancel();
    }

    private void BtnSaveSource_Click(object sender, MouseButtonEventArgs e)
    {
        var url = (TextUpdateSource.Text ?? "").Trim();
        if (!ModSelfUpdate.ValidateSourceUrl(url, out var error))
        {
            HintService.Hint(error, HintType.Error);
            return;
        }

        Config.Update.UpdateSourceUrl = url;
        TextUpdateSource.Text = url;
        HintService.Hint("更新源已保存，正在重新检查更新。", HintType.Success);
        _ = CheckUpdateAsync();
    }

    private void BtnResetSource_Click(object sender, MouseButtonEventArgs e)
    {
        Config.Update.UpdateSourceUrl = ModSelfUpdate.DefaultSourceUrl;
        TextUpdateSource.Text = ModSelfUpdate.DefaultSourceUrl;
        HintService.Hint("已恢复默认更新源，正在重新检查更新。", HintType.Success);
        _ = CheckUpdateAsync();
    }

    private void BtnChangelogDetail_Click(object sender, EventArgs e)
    {
        if (_latestInfo is null)
            ModMain.MyMsgBox("请先检查更新。", "更新日志");
        else if (string.IsNullOrWhiteSpace(_latestInfo.Notes))
            ModMain.MyMsgBox("更新源未提供更新说明。", "更新日志");
        else
            ModMain.MyMsgBoxMarkdown(_latestInfo.Notes, "更新日志");
    }

    private void BtnChangelog_Click(object sender, MouseButtonEventArgs e)
    {
        var url = _latestInfo?.PageUrl;
        if (string.IsNullOrWhiteSpace(url)) url = ModSelfUpdate.DefaultReleasesPageUrl;
        try
        {
            ModBase.OpenWebsite(url);
        }
        catch (Exception ex)
        {
            HintService.Hint("无法打开浏览器：" + ex.Message, HintType.Error);
        }
    }

    private void ComboSystemUpdateMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ModAnimation.AniControlEnabled == 0 && ComboSystemUpdateMode.SelectedIndex >= 0)
            Config.Update.UpdateMode = (LauncherAutoUpdateBehavior)ComboSystemUpdateMode.SelectedIndex;
    }

    private void BtnCheckAgain_OnClick(object sender, MouseButtonEventArgs e)
    {
        _ = CheckUpdateAsync();
    }

    public string VersionNameFormat(string str)
    {
        str = str.Replace("v", "");
        if (!str.Contains("-"))
            return str;
        var add = str.AfterLast("-");
        str = str.BeforeLast("-");
        return $"{str} {add.Replace(".", " ").Replace("beta", "Beta").Replace("rc", "RC")}";
    }
}
