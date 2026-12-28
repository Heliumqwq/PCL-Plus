using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using PCL.Core.App.IoC;
using PCL.Core.Utils.Exts;

namespace PCL.Core.App.Essentials;

[LifecycleService(LifecycleState.BeforeLoading)]
public sealed class UpdateService : GeneralService
{
    private const int OldProcessWaitTimeoutMilliseconds = 60_000;
    private const int NewProcessProbeMilliseconds = 5_000;

    private static LifecycleContext? _context;
    private static LifecycleContext Context => _context!;

    private UpdateService() : base("update", "更新", false) { _context = ServiceContext; }

    public override void Start()
    {
        var args = Basics.CommandLineArguments;

        if (args is not ["update", _, _, _, _])
        {
            switch (args)
            {
                case ["update_finished", var toDelete]:
                {
                    try
                    {
                        if (File.Exists(toDelete)) File.Delete(toDelete);
                    }
                    catch (Exception ex)
                    {
                        Context.Warn("清理更新来源文件失败", ex);
                    }

                    // 新版本启动成功后清理旧版本备份
                    try
                    {
                        var backup = Basics.ExecutablePath + ".bak";
                        if (File.Exists(backup)) File.Delete(backup);
                    }
                    catch (Exception ex)
                    {
                        Context.Warn("清理更新备份文件失败", ex);
                    }

                    Context.Debug("更新完成，已清理更新来源与备份文件");
                    break;
                }
                case ["update_failed", var reason]:
                {
                    Context.Error(
                        $"更新失败: {reason}\n你可以手动将 exe 文件替换为 PCL 目录中的新版本" +
                        $"或再次尝试更新，若再次尝试仍然失败，请尽快反馈这个问题");
                    ShowErrorDialog(reason);
                    break;
                }
                default: Context.Debug("无更新任务"); break;
            }
            Context.DeclareStopped();
            return;
        }

        var oldProcessExited = false;
        var restartRequested = false;
        var target = "";
        try
        {
            Context.Info("开始更新");
            Lifecycle.PendingLogDirectory = Path.Combine(Basics.ExecutableDirectory, "Log");
            Lifecycle.PendingLogFileName = "LastPending_Update.log";

            var oldProcessId = args[1].Convert<int>();
            target = Path.GetFullPath(args[2]);
            var source = Path.GetFullPath(args[3]);
            restartRequested = args[4].Convert<bool>();
            Context.Debug($"旧版本进程 ID: {oldProcessId}，目标: {target}，来源: {source}，重启: {restartRequested}");

            oldProcessExited = WaitOldProcess(oldProcessId);
            if (!oldProcessExited)
                throw new TimeoutException(
                    $"等待旧版本进程退出超时（{OldProcessWaitTimeoutMilliseconds / 1000} 秒）。请关闭所有 PCL+ 窗口后重试更新。");

            Context.Debug("正在替换文件");
            var result = UpdateHelper.ReplaceWithBackup(source, target);
            if (!result.Success)
            {
                var reason = result.Error?.Message ?? "替换启动器文件失败。";
                Context.Error("替换文件出错", result.Error);
                if (restartRequested && File.Exists(target))
                    StartTarget(target, "update_failed", reason);
                else
                    ShowErrorDialog(reason);
                Context.RequestExit();
                return;
            }

            Context.Trace("替换完成");

            if (restartRequested)
            {
                Process? newProcess = null;
                try
                {
                    newProcess = StartTarget(target, "update_finished", source);
                }
                catch (Exception ex)
                {
                    Context.Error("启动新版本失败，准备回滚", ex);
                }

                var alive = false;
                int? exitCode = null;
                if (newProcess is not null)
                {
                    try
                    {
                        alive = !newProcess.WaitForExit(NewProcessProbeMilliseconds);
                        if (!alive)
                        {
                            exitCode = newProcess.ExitCode;
                            Context.Warn($"新版本在 {NewProcessProbeMilliseconds / 1000} 秒内退出，退出码：{exitCode}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Context.Warn("等待新版本启动状态失败", ex);
                    }
                }

                if (alive)
                {
                    Context.Info("更新成功，新版本已启动");
                    if (result.BackupPath is not null) TryDelete(result.BackupPath);
                }
                else
                {
                    var reason = exitCode is not null
                        ? $"新版本启动后 {NewProcessProbeMilliseconds / 1000} 秒内异常退出（退出码 {exitCode}），已自动回滚到旧版本。"
                        : "新版本启动失败，已自动回滚到旧版本。";
                    var rollbackError = result.BackupPath is not null && File.Exists(result.BackupPath)
                        ? UpdateHelper.RestoreBackup(target, result.BackupPath)
                        : new FileNotFoundException("找不到更新备份文件，无法自动回滚。", result.BackupPath ?? "");
                    if (rollbackError is null)
                    {
                        Context.Warn(reason);
                        if (result.BackupPath is not null) TryDelete(result.BackupPath);
                        if (File.Exists(target))
                            StartTarget(target, "update_failed", reason);
                        else
                            ShowErrorDialog(reason);
                    }
                    else
                    {
                        var fullReason = reason + " 回滚也失败了：" + rollbackError.Message +
                                         (result.BackupPath is not null ? $"。旧版本备份保留在：{result.BackupPath}" : "");
                        Context.Error(fullReason, rollbackError);
                        ShowErrorDialog(fullReason);
                    }
                }
            }
            else
            {
                Context.Debug("文件已替换，等待下次启动生效");
                if (result.BackupPath is not null) TryDelete(result.BackupPath);
            }
        }
        catch (Exception ex)
        {
            Context.Error("更新过程出错", ex);
            var reason = ex.Message;
            try
            {
                if (restartRequested && oldProcessExited && File.Exists(target))
                    StartTarget(target, "update_failed", "更新过程出错：" + reason);
                else
                    ShowErrorDialog("更新过程出错：" + reason);
            }
            catch (Exception restartEx)
            {
                Context.Error("重启旧版本失败", restartEx);
                ShowErrorDialog("更新过程出错：" + reason + "；重启旧版本也失败：" + restartEx.Message);
            }
        }

        Context.RequestExit();
    }

    private static bool WaitOldProcess(int oldProcessId)
    {
        try
        {
            using var oldProcess = Process.GetProcessById(oldProcessId);
            Context.Debug("正在等待旧版本进程退出");
            if (!oldProcess.WaitForExit(OldProcessWaitTimeoutMilliseconds))
                return false;
            Context.Trace("旧版本进程已退出");
            return true;
        }
        catch (ArgumentException)
        {
            // 进程已经不存在
            Context.Trace("旧版本进程已不存在");
            return true;
        }
        catch (Exception ex)
        {
            Context.Warn("等待旧版本进程退出时出错，将继续尝试替换", ex);
            return true;
        }
    }

    private static Process? StartTarget(string target, params string[] arguments)
    {
        var psi = new ProcessStartInfo(target)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(target) ?? Basics.ExecutableDirectory
        };
        foreach (var argument in arguments) psi.ArgumentList.Add(argument);
        return Process.Start(psi);
    }

    private static void ShowErrorDialog(string reason)
    {
        try
        {
            MessageBox.Show(
                "PCL+ 自动更新未能完成，旧版本已保留，你可以继续使用启动器。\n\n原因：" + reason +
                "\n\n可稍后在「设置 → 更新」中重试，或手动替换启动器文件。",
                "PCL+ 更新失败",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        catch
        {
            // 无桌面会话时忽略弹窗
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // 忽略清理失败
        }
    }
}
