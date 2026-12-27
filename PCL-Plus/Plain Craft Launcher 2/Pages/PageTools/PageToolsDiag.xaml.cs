using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace PCL;

/// <summary>脱敏诊断包+：按当前实例收集日志/崩溃报告/清单并脱敏导出 zip。</summary>
public partial class PageToolsDiag
{
    private bool _exporting;
    private string _lastSummary = "";

    public PageToolsDiag()
    {
        InitializeComponent();
        PageEnter += _RefreshInstanceInfo;
    }

    private void _RefreshInstanceInfo()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        LabInstance.Text = instance is null
            ? "当前未选择实例：只会导出启动器日志、环境信息与清单。可在启动页选择实例后再进入本页。"
            : $"当前实例：{instance.Name}　实例目录：{instance.PathIndie}";
    }

    private static string _OutputFolder => ModBase.exePath + @"PCL\Diagnostics\";

    private async void BtnExport_Click(object sender, MouseButtonEventArgs e)
    {
        if (_exporting) return;
        _exporting = true;
        BtnExport.IsEnabled = false;
        var instance = ModInstanceList.McMcInstanceSelected;
        var indie = instance?.PathIndie;
        var includeOptions = CheckIncludeOptions.Checked == true;
        LabResult.Text = "正在收集日志与清单并脱敏打包……";
        try
        {
            var result = await Task.Run(() => ModDiagnostics.Export(indie, includeOptions));
            LabResult.Text = result.SummaryText;
            _lastSummary = result.SummaryText;
            HintService.Hint(result.Message, result.Success ? HintType.Success : HintType.Error);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Diag] 导出诊断包异常", ModBase.LogLevel.Debug);
            LabResult.Text = "导出失败：" + ex.Message;
            HintService.Hint("导出失败：" + ex.Message, HintType.Error);
        }
        finally
        {
            _exporting = false;
            BtnExport.IsEnabled = true;
        }
    }

    private void BtnOpenFolder_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_OutputFolder);
            ModBase.OpenExplorer(_OutputFolder);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Diag] 打开诊断包目录失败", ModBase.LogLevel.Debug);
            HintService.Hint("打开目录失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnCopySummary_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastSummary))
        {
            HintService.Hint("还没有可复制的摘要，请先导出诊断包。", HintType.Info);
            return;
        }

        try
        {
            Clipboard.SetText(_lastSummary);
            HintService.Hint("已复制诊断摘要。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Diag] 复制摘要失败", ModBase.LogLevel.Debug);
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }
}
