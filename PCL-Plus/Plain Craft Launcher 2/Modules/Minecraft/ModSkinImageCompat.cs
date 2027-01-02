using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace PCL;

/// <summary>
///     皮肤图片兼容工具：按图片实际内容读取（不依赖扩展名或 PNG 文件头），
///     支持 PNG / JPEG / BMP / GIF 等 GDI+ 可解码格式，并在保存 / 应用时统一转换为真正的 PNG；
///     可选兼容 128×128 皮肤（最近邻缩放为 64×64）。
/// </summary>
public static class ModSkinImageCompat
{
    public const int StandardSize = 64;
    public const int HdSize = 128;
    public const long MaxSkinBytes = 1024 * 1024;

    /// <summary>读取图片判断是否为真正的 PNG（按文件头魔数）。</summary>
    public static bool IsPngFile(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            Span<byte> header = stackalloc byte[8];
            if (stream.Read(header) < 8) return false;
            return header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                   header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
        }
        catch
        {
            return false;
        }
    }

    public static string GetFormatName(Image image)
    {
        if (image.RawFormat.Guid == ImageFormat.Png.Guid) return "PNG";
        if (image.RawFormat.Guid == ImageFormat.Jpeg.Guid) return "JPEG";
        if (image.RawFormat.Guid == ImageFormat.Bmp.Guid) return "BMP";
        if (image.RawFormat.Guid == ImageFormat.Gif.Guid) return "GIF";
        if (image.RawFormat.Guid == ImageFormat.Tiff.Guid) return "TIFF";
        return "其他图片";
    }

    /// <summary>校验皮肤文件；不限制图片编码格式，仅校验可解码、尺寸与体积。</summary>
    public static string? ValidateSkin(string path, bool allow128 = false)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "找不到皮肤文件。";
        if (new FileInfo(path).Length > MaxSkinBytes) return "皮肤文件过大（上限 1 MB）。";
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var image = Image.FromStream(stream, false, true);
            if (image.Width == StandardSize && (image.Height == 64 || image.Height == 32)) return null;
            if (image.Width == HdSize && image.Height == HdSize)
            {
                if (allow128) return null;
                return "皮肤尺寸应为 64×64 或旧版 64×32，当前 128×128。如需使用 128×128 皮肤，请在设置中开启「兼容 128×128 皮肤」。";
            }

            return $"皮肤尺寸应为 64×64 或旧版 64×32，当前 {image.Width}×{image.Height}。";
        }
        catch (Exception ex)
        {
            return "读取皮肤失败：" + ex.Message;
        }
    }

    /// <summary>读取皮肤并规范为独立位图：64×32 保持旧版布局，64×64 保持原尺寸，128×128 在允许时最近邻缩放为 64×64。</summary>
    public static Bitmap LoadSkinBitmap(string path, bool allow128 = false)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var image = Image.FromStream(stream, false, true);
        if (image.Width == HdSize && image.Height == HdSize && allow128) return ResizeNearest(image, StandardSize, StandardSize);
        return CopyToArgb(image);
    }

    /// <summary>把任意受支持格式的皮肤保存为真正的 PNG；128×128 在允许时缩放为 64×64。</summary>
    public static void SaveNormalizedPng(string sourcePath, string targetPath, bool allow128 = false)
    {
        using var bitmap = LoadSkinBitmap(sourcePath, allow128);
        var dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var temp = targetPath + ".pcltmp";
        bitmap.Save(temp, ImageFormat.Png);
        if (File.Exists(targetPath)) File.Replace(temp, targetPath, null);
        else File.Move(temp, targetPath);
    }

    private static Bitmap ResizeNearest(Image source, int width, int height)
    {
        var result = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(result);
        g.Clear(Color.Transparent);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.SmoothingMode = SmoothingMode.None;
        g.DrawImage(source, new Rectangle(0, 0, width, height), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
        return result;
    }

    private static Bitmap CopyToArgb(Image source)
    {
        var result = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(result);
        g.Clear(Color.Transparent);
        g.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height), 0, 0, source.Width, source.Height,
            GraphicsUnit.Pixel);
        return result;
    }
}
