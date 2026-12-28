using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

namespace PCL.Core.App.Essentials;

public sealed class UpdateReplaceResult
{
    public bool Success { get; init; }
    public string? BackupPath { get; init; }
    public Exception? Error { get; init; }

    public static UpdateReplaceResult Ok(string? backupPath) => new() { Success = true, BackupPath = backupPath };
    public static UpdateReplaceResult Fail(Exception error, string? backupPath = null) =>
        new() { Success = false, Error = error, BackupPath = backupPath };
}

public static class UpdateHelper
{
    private const int RetryCount = 15;
    private const int RetryDelayMilliseconds = 200;

    /// <summary>
    ///     更新启动器（替换文件）。兼容旧调用：成功返回 null，失败返回异常；替换失败时会尽力恢复备份。
    /// </summary>
    /// <param name="source">用于替换的来源文件路径</param>
    /// <param name="target">目标文件路径</param>
    public static Exception? Replace(string source, string target)
    {
        var result = ReplaceWithBackup(source, target);
        if (result.Success && result.BackupPath is not null)
            TryDelete(result.BackupPath);
        return result.Error;
    }

    /// <summary>
    ///     安全替换目标文件：先复制来源到同目录临时文件并校验哈希，再备份目标、执行替换并再次校验；
    ///     任一步骤失败都会清理临时文件并尝试用备份恢复目标。成功后保留备份路径供调用方做启动失败回滚。
    /// </summary>
    public static UpdateReplaceResult ReplaceWithBackup(string source, string target)
    {
        string? backup = null;
        var targetExisted = false;
        var targetModified = false;
        var backupReady = false;
        string staging;
        try
        {
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target))
                throw new ArgumentException("更新文件或目标文件路径为空。");
            source = Path.GetFullPath(source);
            target = Path.GetFullPath(target);
            if (!File.Exists(source))
                throw new FileNotFoundException("找不到更新来源文件。", source);
            var sourceLength = new FileInfo(source).Length;
            if (sourceLength <= 0) throw new IOException("更新来源文件为空。");
            var targetDir = Path.GetDirectoryName(target);
            if (string.IsNullOrEmpty(targetDir)) throw new IOException("无法确定目标文件所在目录。");
            Directory.CreateDirectory(targetDir);
            staging = target + ".update.tmp";
            backup = target + ".bak";
            targetExisted = File.Exists(target);

            TryDelete(staging);

            // 1. 先复制到目标同目录的临时文件，避免跨盘移动与来源被占用问题
            CopyWithRetry(source, staging, true);
            if (new FileInfo(staging).Length != sourceLength)
                throw new IOException("复制更新文件到临时位置后大小不一致。");
            var sourceHash = ComputeSha256(source);
            if (ComputeSha256(staging) != sourceHash)
                throw new IOException("复制更新文件到临时位置后哈希不一致。");

            // 2. 备份原文件（覆盖为最近一次备份），备份完成并校验后才允许用于回滚
            if (targetExisted)
            {
                CopyWithRetry(target, backup, true);
                if (!File.Exists(backup))
                    throw new IOException("备份原启动器文件失败。");
                if (ComputeSha256(backup) != ComputeSha256(target))
                    throw new IOException("备份原启动器文件后哈希不一致。");
                backupReady = true;
            }

            // 3. 替换
            if (targetExisted)
            {
                try
                {
                    ReplaceWithRetry(staging, target);
                }
                catch (Exception replaceEx) when (replaceEx is IOException or UnauthorizedAccessException)
                {
                    // 某些文件系统不支持 File.Replace 或存在短暂占用，退回删除后移动
                    DeleteWithRetry(target);
                    targetModified = true;
                    MoveWithRetry(staging, target);
                }
            }
            else
            {
                MoveWithRetry(staging, target);
                targetModified = true;
            }

            // 4. 校验目标文件与来源完全一致
            if (!File.Exists(target))
                throw new IOException("替换后目标启动器文件不存在。");
            if (new FileInfo(target).Length != sourceLength || ComputeSha256(target) != sourceHash)
                throw new IOException("替换后目标启动器文件哈希与更新包不一致。");

            TryDelete(staging);
            return UpdateReplaceResult.Ok(targetExisted ? backup : null);
        }
        catch (Exception ex)
        {
            TryDelete(target + ".update.tmp");
            Exception? rollbackError = null;
            var restored = false;
            if (backupReady && backup is not null && File.Exists(backup) && (targetModified || !File.Exists(target)))
            {
                rollbackError = RestoreBackup(target, backup);
                restored = rollbackError is null;
                if (restored) TryDelete(backup);
            }
            else if (backup is not null && !backupReady)
            {
                // 备份尚未完成，文件内容不可信，直接丢弃
                TryDelete(backup);
            }
            else if (backupReady && backup is not null && !targetModified)
            {
                TryDelete(backup);
            }

            string message;
            if (restored)
                message = ex.Message + "；已自动恢复旧版本文件。";
            else if (rollbackError is not null)
                message = ex.Message + "；恢复旧版本失败：" + rollbackError.Message +
                          (backup is not null ? $"。备份文件保留在：{backup}" : "");
            else if (targetExisted && !targetModified)
                message = ex.Message + "；原启动器文件未被修改。";
            else
                message = ex.Message;

            return UpdateReplaceResult.Fail(new IOException(message, ex), backup);
        }
    }

    /// <summary>
    ///     用备份文件恢复目标文件；成功返回 null，失败返回异常。恢复过程同样带重试与哈希校验。
    /// </summary>
    public static Exception? RestoreBackup(string target, string backup)
    {
        var temp = target + ".restore.tmp";
        try
        {
            if (!File.Exists(backup))
                throw new FileNotFoundException("找不到备份文件。", backup);
            target = Path.GetFullPath(target);
            backup = Path.GetFullPath(backup);
            var backupHash = ComputeSha256(backup);
            TryDelete(temp);
            CopyWithRetry(backup, temp, true);
            if (ComputeSha256(temp) != backupHash)
                throw new IOException("复制备份文件到临时位置后哈希不一致。");
            if (File.Exists(target))
            {
                try
                {
                    ReplaceWithRetry(temp, target);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    DeleteWithRetry(target);
                    MoveWithRetry(temp, target);
                }
            }
            else
            {
                MoveWithRetry(temp, target);
            }

            if (!File.Exists(target) || ComputeSha256(target) != backupHash)
                throw new IOException("恢复后的目标文件哈希与备份不一致。");
            return null;
        }
        catch (Exception ex)
        {
            TryDelete(temp);
            return ex;
        }
    }

    private static void CopyWithRetry(string source, string dest, bool overwrite)
    {
        Retry(() => File.Copy(source, dest, overwrite));
    }

    private static void DeleteWithRetry(string path)
    {
        Retry(() =>
        {
            if (File.Exists(path)) File.Delete(path);
        });
    }

    private static void MoveWithRetry(string source, string dest)
    {
        Retry(() => File.Move(source, dest));
    }

    private static void ReplaceWithRetry(string source, string dest)
    {
        Retry(() => File.Replace(source, dest, null, true));
    }

    private static void Retry(Action action)
    {
        Exception? last = null;
        for (var i = 0; i < RetryCount; i++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                last = ex;
                Thread.Sleep(RetryDelayMilliseconds);
            }
        }

        throw last ?? new IOException("文件操作失败。");
    }

    private static string ComputeSha256(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 64 * 1024,
            FileOptions.SequentialScan);
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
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
