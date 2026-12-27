using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PCL.Core.App;
using PCL.Core.Minecraft;
using PCL.Core.Minecraft.Java;
using PCL.Core.UI;

namespace PCL;

/// <summary>
///     Java 管理：快捷安装（Adoptium Temurin，可带进度/取消/结果）+ 已有 Java 的检测、查看、设为默认与卸载。
/// </summary>
public partial class PageToolsJava
{
    private readonly (int Feature, string Label)[] _versionOptions =
    [
        (8, "Java 8（1.16.5 及更早版本）"),
        (11, "Java 11（部分旧整合包 / 启动器）"),
        (17, "Java 17（1.17 – 1.20.4）"),
        (21, "Java 21（1.20.5 – 1.21.x，常用）"),
        (25, "Java 25（最新 LTS，26.x 推荐）")
    ];

    private bool _init;
    private bool _detecting;
    private bool _installing;
    private bool _acceptProgress;
    private CancellationTokenSource? _installCts;
    private List<JavaEntry> _entries = [];

    public PageToolsJava()
    {
        InitializeComponent();

        foreach (var option in _versionOptions)
            ComboInstallVersion.Items.Add(new MyComboBoxItem { Content = option.Label });
        ComboInstallVersion.SelectedIndex = 3; // Java 21

        ComboInstallType.Items.Add(new MyComboBoxItem { Content = "JRE（仅运行时，体积小，游戏运行足够）" });
        ComboInstallType.Items.Add(new MyComboBoxItem { Content = "JDK（含编译器与调试工具，开发者推荐）" });
        ComboInstallType.SelectedIndex = 0;

        ComboDownloadSource.Items.Add(new MyComboBoxItem { Content = "自动（优先清华镜像，失败自动回退 GitHub 官方）" });
        ComboDownloadSource.Items.Add(new MyComboBoxItem { Content = "GitHub 官方（Adoptium 发布页）" });
        ComboDownloadSource.SelectedIndex = 0;

        _init = true;
        ComboInstallVersion.SelectionChanged += (_, _) =>
        {
            if (_init) UpdateInstallPlan();
        };
        ComboInstallType.SelectionChanged += (_, _) =>
        {
            if (_init) UpdateInstallPlan();
        };
        UpdateInstallPlan();

        PageEnter += () =>
        {
            UpdateInstallPlan();
            UpdateDefaultInfo();
            if (!_installing) _ = _DetectAsync(false);
        };
    }

    #region 快捷安装

    private void UpdateInstallPlan()
    {
        if (LabInstallPlan is null || LabArch is null) return;
        var index = Math.Clamp(ComboInstallVersion.SelectedIndex, 0, _versionOptions.Length - 1);
        var feature = _versionOptions[index].Feature;
        var isJdk = ComboInstallType.SelectedIndex == 1;
        LabArch.Text = $"{ModJavaInstaller.CurrentArchitecture}（自动）";
        LabInstallPlan.Text = $"将安装：{ModJavaInstaller.DisplayName(feature, isJdk)}　→　{ModJavaInstaller.TargetFolder(feature, isJdk)}";
    }

    private void UpdateBusyState()
    {
        ComboInstallVersion.IsEnabled = !_installing;
        ComboInstallType.IsEnabled = !_installing;
        CheckSetDefault.IsEnabled = !_installing;
        ComboDownloadSource.IsEnabled = !_installing;
        BtnInstall.IsEnabled = !_installing;
        BtnCancel.IsEnabled = _installing && _installCts is not null && !_installCts.IsCancellationRequested;
        BtnDetect.IsEnabled = !_installing && !_detecting;
        BtnAdd.IsEnabled = !_installing && !_detecting;
    }

    private void BtnInstall_Click(object sender, MouseButtonEventArgs e)
    {
        if (_installing) return;
        var index = Math.Clamp(ComboInstallVersion.SelectedIndex, 0, _versionOptions.Length - 1);
        var feature = _versionOptions[index].Feature;
        var isJdk = ComboInstallType.SelectedIndex == 1;
        var setDefault = CheckSetDefault.Checked == true;
        var downloadSource = ComboDownloadSource.SelectedIndex == 1 ? JavaDownloadSource.Official : JavaDownloadSource.Auto;
        _ = _RunInstallAsync(feature, isJdk, setDefault, downloadSource);
    }

    private async System.Threading.Tasks.Task _RunInstallAsync(int feature, bool isJdk, bool setDefault,
        JavaDownloadSource downloadSource)
    {
        _installing = true;
        _acceptProgress = true;
        _installCts = new CancellationTokenSource();
        UpdateBusyState();
        PanResult.Visibility = Visibility.Collapsed;
        BarInstall.Value = 0;
        LabInstallPercent.Text = "0%";
        LabInstallStage.Text = "准备安装…";
        LabInstallDetail.Text = ModJavaInstaller.DisplayName(feature, isJdk);

        var progress = new Progress<JavaInstallProgress>(p =>
        {
            if (!_acceptProgress) return;
            BarInstall.Value = p.Percent;
            LabInstallPercent.Text = $"{p.Percent:0}%";
            LabInstallStage.Text = p.Title;
            LabInstallDetail.Text = string.IsNullOrEmpty(p.Detail) ? "" : p.Detail;
            if (p.Stage == JavaInstallStage.Canceled)
            {
                LabInstallPercent.Text = "0%";
                LabInstallDetail.Text = "正在清理临时文件…";
            }
        });

        JavaInstallOutcome? outcome = null;
        try
        {
            outcome = await ModJavaInstaller.InstallAsync(feature, isJdk, setDefault, downloadSource, progress, _installCts.Token);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[JavaManager] 安装流程出现未处理异常", ModBase.LogLevel.Debug);
            outcome = new JavaInstallOutcome
            {
                Success = false,
                Message = "安装流程出现未预期错误：" + ex.Message,
                ErrorDetail = ex.ToString()
            };
        }
        finally
        {
            _acceptProgress = false;
            _installing = false;
            _installCts?.Dispose();
            _installCts = null;
            UpdateBusyState();
        }

        _ShowInstallResult(outcome, feature, isJdk);
        if (outcome.Success)
        {
            // 重新读取 Java 列表与默认配置，并刷新「已有 Java 管理」
            _entries = ModJava.Javas.GetSortedJavaList();
            RenderJavaList();
            LabDetect.Text = $"安装完成，Java 列表已刷新（{DateTime.Now:HH:mm:ss}）：共 {_entries.Count} 个 Java。";
        }
    }

    private void _ShowInstallResult(JavaInstallOutcome outcome, int feature, bool isJdk)
    {
        PanResult.Visibility = Visibility.Visible;
        if (outcome.Success)
        {
            BarInstall.Value = 100;
            LabInstallPercent.Text = "100%";
            LabInstallStage.Text = "安装完成";
            LabInstallDetail.Text = $"耗时 {outcome.ElapsedSeconds:0.0} 秒 · {outcome.JavaVersion}";
            LabInstallResult.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1");
            LabInstallResult.Text =
                $"安装成功：{ModJavaInstaller.DisplayName(feature, isJdk)}\n" +
                $"Java 版本：{outcome.Message}\n" +
                $"java.exe：{outcome.JavaExePath}\n" +
                $"安装目录：{outcome.InstallFolder}\n" +
                $"配置结果：已登记到 Java 列表并启用；" +
                (outcome.SetAsDefault ? "已设为全局默认 Java（可在下方「已有 Java 管理」确认或更换）。" : "未更改全局默认 Java（可在下方「已有 Java 管理」中设为默认）。");
            HintService.Hint($"Java {feature} {(isJdk ? "JDK" : "JRE")} 安装完成。", HintType.Success);
            return;
        }

        BarInstall.Value = 0;
        LabInstallPercent.Text = "0%";
        LabInstallDetail.Text = "";
        if (outcome.Canceled)
        {
            LabInstallStage.Text = "安装已取消";
            LabInstallResult.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1");
            LabInstallResult.Text = "安装已取消：临时下载与解压文件已清理，未修改 Java 列表与默认配置。\n可以重新选择版本后再次点击「开始安装」。";
            HintService.Hint("已取消 Java 安装。", HintType.Info);
            return;
        }

        LabInstallStage.Text = "安装失败";
        LabInstallResult.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushError");
        LabInstallResult.Text =
            $"安装失败：{outcome.Message}\n" +
            (string.IsNullOrEmpty(outcome.ErrorDetail) ? "" : $"技术细节：{outcome.ErrorDetail}\n") +
            "处理建议：检查网络连接或代理设置；确认 PCL\\Java 目录可写且磁盘空间充足；也可以切换 JRE / JDK 或版本后重试。未完成的文件已清理，原有 Java 配置不受影响。";
        HintService.Hint("Java 安装失败：" + outcome.Message, HintType.Error);
    }

    private void BtnCancel_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_installing || _installCts is null) return;
        if (!_installCts.IsCancellationRequested)
        {
            _acceptProgress = false;
            _installCts.Cancel();
            LabInstallStage.Text = "正在取消安装…";
            LabInstallDetail.Text = "等待当前步骤结束并清理临时文件，请稍候…";
            BtnCancel.IsEnabled = false;
        }
    }

    #endregion

    #region 已有 Java 管理

    private async System.Threading.Tasks.Task _DetectAsync(bool force)
    {
        if (_detecting || _installing) return;
        _detecting = true;
        UpdateBusyState();
        BarDetect.Visibility = Visibility.Visible;
        LabDetect.Text = "正在检测本机已安装的 Java（注册表、默认目录、PATH、Microsoft Store、where）…";
        try
        {
            _entries = await ModJavaInstaller.DetectAsync();
            RenderJavaList();
            var available = _entries.Count(e => e.Installation.IsStillAvailable);
            LabDetect.Text = $"检测完成（{DateTime.Now:HH:mm:ss}）：共 {_entries.Count} 个 Java，其中 java.exe 可用 {available} 个。" +
                             (force ? "已强制重新扫描本机。" : "");
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[JavaManager] 自动检测 Java 失败", ModBase.LogLevel.Debug);
            LabDetect.Text = "自动检测失败：" + ex.Message + "（可点击「自动检测 / 刷新」重试）";
        }
        finally
        {
            _detecting = false;
            BarDetect.Visibility = Visibility.Collapsed;
            UpdateBusyState();
        }
    }

    private async void BtnDetect_Click(object sender, MouseButtonEventArgs e)
    {
        await _DetectAsync(true);
    }

    private void RenderJavaList()
    {
        PanJavaList.Children.Clear();
        var defaultPath = Config.Launch.SelectedJava ?? "";

        // 自动选择条目
        var itemAuto = new MyListItem
        {
            Type = MyListItem.CheckType.RadioBox,
            Title = "自动选择（推荐）",
            Info = "不固定全局 Java，启动时按游戏版本自动挑选最合适的 Java"
        };
        itemAuto.Tags = new List<string> { "自动" };
        itemAuto.Check += (_, e) =>
        {
            if (!e.raiseByMouse) return; // 仅响应用户点击，避免程序设置选中状态时递归重建列表
            var result = ModJavaInstaller.SetDefault(null);
            HintService.Hint(result.Message, result.Success ? HintType.Success : HintType.Error);
            if (!result.Success)
            {
                e.handled = true;
                return;
            }

            UpdateDefaultInfo();
            Dispatcher.BeginInvoke(new Action(RenderJavaList), DispatcherPriority.Background);
        };
        PanJavaList.Children.Add(itemAuto);
        if (string.IsNullOrEmpty(defaultPath)) itemAuto.SetChecked(true, false, false);

        foreach (var entry in _entries)
        {
            var item = _BuildJavaItem(entry, defaultPath);
            PanJavaList.Children.Add(item);
            if (entry.Installation.JavaExePath.Equals(defaultPath, StringComparison.OrdinalIgnoreCase))
                item.SetChecked(true, false, false);
        }

        LabEmpty.Visibility = _entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var enabled = _entries.Count(e => e.IsEnabled && e.Installation.IsStillAvailable);
        var managed = _entries.Count(ModJavaInstaller.IsManagedInstallation);
        LabSummary.Text = _entries.Count == 0
            ? "当前 Java 列表为空。"
            : $"共 {_entries.Count} 个 Java：已启用且可用 {enabled} 个，由 PCL 快捷安装 {managed} 个。点击左侧单选圈设为全局默认，点击右侧按钮查看详情、打开目录或移除/卸载。";
        UpdateDefaultInfo();
    }

    private MyListItem _BuildJavaItem(JavaEntry entry, string defaultPath)
    {
        var inst = entry.Installation;
        var available = inst.IsStillAvailable;
        var typeDesc = inst.IsJre ? "JRE" : "JDK";
        var brand = inst.Brand switch
        {
            JavaBrandType.EclipseTemurin => "Temurin",
            JavaBrandType.Liberica => "Liberica",
            JavaBrandType.Corretto => "Corretto",
            _ => inst.Brand.ToString()
        };
        var source = entry.Source switch
        {
            JavaSource.AutoInstalled => "PCL 安装",
            JavaSource.ManualAdded => "手动添加",
            _ => "自动检测"
        };
        var isDefault = inst.JavaExePath.Equals(defaultPath, StringComparison.OrdinalIgnoreCase);
        var tags = new List<string>
        {
            inst.Is64Bit ? "64 位" : "32 位",
            brand,
            source
        };
        if (isDefault) tags.Add("当前默认");
        if (!entry.IsEnabled) tags.Add("已禁用");
        if (!available) tags.Add("文件已丢失");

        var item = new MyListItem
        {
            Type = MyListItem.CheckType.RadioBox,
            Title = $"{typeDesc} {inst.MajorVersion} · {inst.Version}{(available ? "" : "（文件已丢失）")}",
            Info = $"{inst.JavaFolder} · {(entry.IsEnabled ? "已启用" : "已禁用")} · {source}"
        };
        item.Tags = tags;
        if (!available)
        {
            item.LabTitle.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushError");
        }

        item.Check += (_, e) =>
        {
            if (!e.raiseByMouse) return;
            if (!available)
            {
                HintService.Hint("该 Java 的 java.exe 已丢失，无法设为默认；请重新检测或卸载该条目。", HintType.Error);
                e.handled = true;
                return;
            }

            var result = ModJavaInstaller.SetDefault(entry);
            HintService.Hint(result.Message, result.Success ? HintType.Success : HintType.Error);
            if (!result.Success)
            {
                e.handled = true;
                return;
            }

            UpdateDefaultInfo();
            Dispatcher.BeginInvoke(new Action(RenderJavaList), DispatcherPriority.Background);
        };

        var btnInfo = new MyIconButton { SvgIcon = "lucide/info", ToolTip = "查看版本与安装路径详情" };
        btnInfo.Click += (_, _) => _ShowJavaInfo(entry);
        var btnOpen = new MyIconButton { SvgIcon = "lucide/folder-open", ToolTip = "打开安装目录" };
        btnOpen.Click += (_, _) =>
        {
            if (!Directory.Exists(inst.JavaFolder))
            {
                HintService.Hint("安装目录不存在（Java 可能已被移动或卸载）。", HintType.Error);
                return;
            }

            ModBase.OpenExplorer(inst.JavaFolder);
        };
        var managed = ModJavaInstaller.IsManagedInstallation(entry);
        var btnUninstall = new MyIconButton
        {
            SvgIcon = "lucide/trash-2",
            ToolTip = managed ? "卸载 Java 并删除 PCL\\Java 中的安装文件" : "从列表移除（不删除磁盘上的 Java 文件）"
        };
        btnUninstall.Click += (_, _) => _UninstallJava(entry);
        item.Buttons = [btnInfo, btnOpen, btnUninstall];
        return item;
    }

    private void UpdateDefaultInfo()
    {
        if (LabDefaultInfo is null) return;
        var defaultPath = Config.Launch.SelectedJava ?? "";
        if (string.IsNullOrWhiteSpace(defaultPath))
        {
            LabDefaultInfo.Text =
                "全局默认：自动选择\n" +
                "未固定全局 Java。启动游戏时会按游戏版本自动挑选最合适的 Java（优先 JDK、64 位、较新小版本）；单个实例仍可在「实例设置 → 高级」中单独指定。";
            return;
        }

        var match = _entries.FirstOrDefault(e =>
            e.Installation.JavaExePath.Equals(defaultPath, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            LabDefaultInfo.Text =
                $"全局默认：{defaultPath}\n" +
                "该路径不在当前 Java 列表中（可能已被移动、删除或尚未检测到）。启动时若路径无效将回退为自动选择，请重新检测或选择其他 Java。";
            return;
        }

        var inst = match.Installation;
        var state = !inst.IsStillAvailable
            ? "文件已丢失，启动时将回退为自动选择"
            : match.IsEnabled ? "已启用，文件可用" : "已禁用（下次设为默认时会自动启用）";
        LabDefaultInfo.Text =
            $"全局默认：{(inst.IsJre ? "JRE" : "JDK")} {inst.MajorVersion} · {inst.Version}（{inst.Brand}，{(inst.Is64Bit ? "64 位" : "32 位")}）\n" +
            $"路径：{inst.JavaExePath}\n" +
            $"状态：{state}";
    }

    private void _ShowJavaInfo(JavaEntry entry)
    {
        var inst = entry.Installation;
        var source = entry.Source switch
        {
            JavaSource.AutoInstalled => "PCL 快捷安装（PCL\\Java）",
            JavaSource.ManualAdded => "手动添加",
            _ => "自动检测"
        };
        var text =
            $"类型：{(inst.IsJre ? "JRE（运行时环境）" : "JDK（开发工具包）")}\n" +
            $"版本：{inst.Version}（主版本 {inst.MajorVersion}）\n" +
            $"发行商：{inst.Brand}\n" +
            $"架构：{inst.Architecture}（{(inst.Is64Bit ? "64 位" : "32 位")}）\n" +
            $"来源：{source}\n" +
            $"启用状态：{(entry.IsEnabled ? "已启用" : "已禁用")}\n" +
            $"文件状态：{(inst.IsStillAvailable ? "java.exe 存在" : "java.exe 已丢失")}\n\n" +
            $"java.exe 路径：{inst.JavaExePath}\n" +
            $"安装目录（bin）：{inst.JavaFolder}\n" +
            (ModJavaInstaller.IsManagedInstallation(entry)
                ? $"卸载时会连同 {Directory.GetParent(inst.JavaFolder)?.FullName ?? inst.JavaFolder} 一并删除。"
                : "该 Java 非 PCL 快捷安装，卸载时只会从列表移除，不会删除磁盘文件。");
        ModMain.MyMsgBox(text, "Java 详细信息");
    }

    private async void _UninstallJava(JavaEntry entry)
    {
        var inst = entry.Installation;
        var managed = ModJavaInstaller.IsManagedInstallation(entry);
        var home = Directory.GetParent(inst.JavaFolder)?.FullName ?? inst.JavaFolder;
        var isDefault = inst.JavaExePath.Equals(Config.Launch.SelectedJava ?? "", StringComparison.OrdinalIgnoreCase);
        string message;
        if (managed)
        {
            message =
                $"将卸载 {(inst.IsJre ? "JRE" : "JDK")} {inst.MajorVersion}（{inst.Version}）：\n\n" +
                $"• 从启动器 Java 列表移除并保存配置\n" +
                $"• 删除安装目录：{home}\n" +
                (isDefault ? "• 它是当前全局默认 Java，卸载后将恢复为自动选择\n" : "") +
                "\n若游戏或其它程序正在使用该目录中的文件，删除可能失败；建议先关闭正在使用它的程序。确定卸载吗？";
        }
        else
        {
            message =
                $"将把 {(inst.IsJre ? "JRE" : "JDK")} {inst.MajorVersion}（{inst.Version}）从启动器 Java 列表移除。\n\n" +
                $"该 Java 来自「{(entry.Source == JavaSource.ManualAdded ? "手动添加" : "自动检测")}」，不是由 PCL 快捷安装的，因此只清除启动器内的登记，不会删除磁盘文件：\n{inst.JavaFolder}\n" +
                (isDefault ? "\n它是当前全局默认 Java，移除后将恢复为自动选择。" : "") +
                "\n\n确定继续吗？";
        }

        if (ModMain.MyMsgBox(message, managed ? "卸载 Java" : "从列表移除 Java", managed ? "卸载" : "移除", "取消") != 1)
            return;

        JavaUninstallOutcome outcome;
        try
        {
            outcome = await System.Threading.Tasks.Task.Run(() => ModJavaInstaller.Uninstall(entry, managed));
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[JavaManager] 卸载 Java 出现未处理异常", ModBase.LogLevel.Debug);
            outcome = new JavaUninstallOutcome(false, false, "卸载失败：" + ex.Message);
        }

        HintService.Hint(outcome.Message, outcome.Removed ? HintType.Success : HintType.Error);
        _entries = ModJava.Javas.GetSortedJavaList();
        RenderJavaList();
        LabDetect.Text = $"已更新 Java 列表（{DateTime.Now:HH:mm:ss}）：共 {_entries.Count} 个 Java。";
    }

    private async void BtnAdd_Click(object sender, MouseButtonEventArgs e)
    {
        if (_installing || _detecting) return;
        var path = SystemDialogs.SelectFile("Java 可执行文件|java.exe;javaw.exe|可执行文件|*.exe", "选择要添加的 java.exe");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            var result = await System.Threading.Tasks.Task.Run(() => ModJavaInstaller.AddExisting(path));
            HintService.Hint(result.Message, result.Entry is null ? HintType.Error : result.AlreadyExists ? HintType.Info : HintType.Success);
            if (result.Entry is null) return;
            _entries = ModJava.Javas.GetSortedJavaList();
            RenderJavaList();
            LabDetect.Text = $"已更新 Java 列表（{DateTime.Now:HH:mm:ss}）：共 {_entries.Count} 个 Java。";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[JavaManager] 添加已有 Java 失败", ModBase.LogLevel.Debug);
            HintService.Hint("添加失败：" + ex.Message, HintType.Error);
        }
    }

    #endregion
}
