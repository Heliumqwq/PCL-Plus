using System;
using System.IO;
using System.Linq;

namespace PCL;

/// <summary>
///     截图设为启动器背景：把任意游戏截图复制到启动器背景目录 <c>PCL\Pictures</c>（不移动、不删除原截图），
///     文件名加 "Shot_" 前缀并在冲突时自动追加序号，避免覆盖其他背景素材。
///     背景图片池由现有 <see cref="PageSetupUI.BackgroundRefresh" /> 管理；此类只负责安全的文件复制。
/// </summary>
public static class ModScreenshotBackground
{
    private static readonly string[] AllowedExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".webp", ".tiff"];

    public static (bool Success, string Message, string? TargetPath) CopyToPictures(string screenshotPath, string baseDirectory)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(screenshotPath) || !File.Exists(screenshotPath))
                return (false, "找不到截图文件。", null);
            var extension = Path.GetExtension(screenshotPath).ToLowerInvariant();
            if (!AllowedExtensions.Contains(extension))
                return (false, "不支持的图片格式（仅支持 PNG / JPG / BMP / WEBP / TIFF）。", null);
            var info = new FileInfo(screenshotPath);
            if (info.Length <= 0)
                return (false, "截图文件为空。", null);
            if (info.Length > 64L * 1024 * 1024)
                return (false, "截图文件过大（超过 64 MB），不适合作为启动器背景。", null);

            var pictures = Path.Combine(baseDirectory, "PCL", "Pictures");
            Directory.CreateDirectory(pictures);
            var stem = SanitizeFileName(Path.GetFileNameWithoutExtension(screenshotPath));
            var target = Path.Combine(pictures, $"Shot_{stem}{extension}");
            var suffix = 2;
            while (File.Exists(target))
            {
                target = Path.Combine(pictures, $"Shot_{stem}_{suffix++}{extension}");
                if (suffix > 999) return (false, "同名背景过多，无法生成新文件名。", null);
            }

            File.Copy(screenshotPath, target, false);
            return (true, "已复制到 PCL\\Pictures。", target);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[ScreenshotBackground] 复制截图到背景目录失败", ModBase.LogLevel.Debug);
            return (false, "设为背景失败：" + ex.Message, null);
        }
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        var result = new string(chars).Trim();
        if (result.Length > 48) result = result[..48];
        // Windows 会忽略文件名末尾的点和空格，统一去掉，避免生成难以删除或重复的文件名
        result = result.TrimEnd('.', ' ');
        return result.Length == 0 ? "Background" : result;
    }
}
