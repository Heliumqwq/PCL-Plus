using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace PCL;

/// <summary>皮肤编辑画布上的部件参考区域（用于叠加网格提示）。</summary>
public sealed record SkinGuide(string Name, int X, int Y, int W, int H);

/// <summary>
///     64×64 皮肤 2D 像素画布（参考方块盒子皮肤编辑器）：
///     支持画笔、橡皮、油漆桶、吸管、撤销 / 重做与 PNG 读写；核心逻辑不依赖 WPF，便于离线测试。
/// </summary>
public sealed class SkinCanvas
{
    public const int Size = 64;
    private const int MaxHistory = 60;

    private byte[] _pixels = new byte[Size * Size * 4];
    private readonly Stack<byte[]> _undo = new();
    private readonly Stack<byte[]> _redo = new();

    public bool IsDirty { get; private set; }
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>皮肤各部件在 64×64 贴图中的区域（仅作绘制参考）。</summary>
    public static readonly SkinGuide[] Guides =
    [
        new("头部", 0, 0, 32, 16),
        new("右腿", 0, 16, 16, 16),
        new("身体", 16, 16, 24, 16),
        new("右臂", 40, 16, 16, 16),
        new("左腿", 16, 48, 16, 16),
        new("左臂", 32, 48, 16, 16)
    ];

    public SkinCanvas()
    {
    }

    public SkinCanvas(byte[] rgba)
    {
        LoadPixels(rgba);
    }

    public static SkinCanvas CreateFilled(byte r, byte g, byte b, byte a = 255)
    {
        var canvas = new SkinCanvas();
        canvas.FillAll(r, g, b, a);
        canvas.MarkSaved();
        return canvas;
    }

    public byte[] GetPixelsCopy() => (byte[])_pixels.Clone();

    public void LoadPixels(byte[] rgba, bool clearHistory = true)
    {
        if (rgba is null || rgba.Length != Size * Size * 4)
            throw new ArgumentException("像素数据必须为 64×64 RGBA（16384 字节）。", nameof(rgba));
        _pixels = (byte[])rgba.Clone();
        if (clearHistory)
        {
            _undo.Clear();
            _redo.Clear();
        }

        IsDirty = false;
    }

    public void MarkSaved() => IsDirty = false;

    public static int Index(int x, int y) => (y * Size + x) * 4;

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size;

    public (byte R, byte G, byte B, byte A) GetPixel(int x, int y)
    {
        if (!InBounds(x, y)) return (0, 0, 0, 0);
        var i = Index(x, y);
        return (_pixels[i], _pixels[i + 1], _pixels[i + 2], _pixels[i + 3]);
    }

    /// <summary>在开始一次绘制手势前保存快照（一次拖动只占一条撤销记录）。</summary>
    public void BeginStroke()
    {
        if (_undo.Count >= MaxHistory)
        {
            // Stack 只能从顶部弹出：保留最近 MaxHistory-1 条后压入本次快照
            var arr = _undo.ToArray(); // 顶部最新 → 底部最旧
            _undo.Clear();
            for (var i = MaxHistory - 2; i >= 0; i--)
                _undo.Push(arr[i]);
        }

        _undo.Push((byte[])_pixels.Clone());
        _redo.Clear();
    }

    public void SetPixel(int x, int y, byte r, byte g, byte b, byte a = 255)
    {
        if (!InBounds(x, y)) return;
        var i = Index(x, y);
        if (_pixels[i] == r && _pixels[i + 1] == g && _pixels[i + 2] == b && _pixels[i + 3] == a) return;
        _pixels[i] = r;
        _pixels[i + 1] = g;
        _pixels[i + 2] = b;
        _pixels[i + 3] = a;
        IsDirty = true;
    }

    public void SetPixel(int x, int y, Color color)
    {
        SetPixel(x, y, color.R, color.G, color.B, color.A);
    }

    public void Clear(byte r = 0, byte g = 0, byte b = 0, byte a = 0)
    {
        BeginStroke();
        FillAll(r, g, b, a);
        IsDirty = true;
    }

    public void FillAll(byte r, byte g, byte b, byte a = 255)
    {
        for (var i = 0; i < _pixels.Length; i += 4)
        {
            _pixels[i] = r;
            _pixels[i + 1] = g;
            _pixels[i + 2] = b;
            _pixels[i + 3] = a;
        }
    }

    /// <summary>油漆桶：把与起点颜色（含透明度）相同的连通区域替换为新颜色。</summary>
    public int FloodFill(int x, int y, byte r, byte g, byte b, byte a = 255)
    {
        if (!InBounds(x, y)) return 0;
        var start = GetPixel(x, y);
        if (start.R == r && start.G == g && start.B == b && start.A == a) return 0;

        var changed = 0;
        var stack = new Stack<(int X, int Y)>();
        var visited = new bool[Size * Size];
        stack.Push((x, y));
        while (stack.Count > 0)
        {
            var (cx, cy) = stack.Pop();
            if (!InBounds(cx, cy)) continue;
            var v = cy * Size + cx;
            if (visited[v]) continue;
            visited[v] = true;
            var cur = GetPixel(cx, cy);
            if (cur.R != start.R || cur.G != start.G || cur.B != start.B || cur.A != start.A) continue;
            var i = Index(cx, cy);
            _pixels[i] = r;
            _pixels[i + 1] = g;
            _pixels[i + 2] = b;
            _pixels[i + 3] = a;
            changed++;
            IsDirty = true;
            stack.Push((cx + 1, cy));
            stack.Push((cx - 1, cy));
            stack.Push((cx, cy + 1));
            stack.Push((cx, cy - 1));
        }

        return changed;
    }

    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        _redo.Push((byte[])_pixels.Clone());
        _pixels = _undo.Pop();
        IsDirty = true;
        return true;
    }

    public bool Redo()
    {
        if (_redo.Count == 0) return false;
        _undo.Push((byte[])_pixels.Clone());
        _pixels = _redo.Pop();
        IsDirty = true;
        return true;
    }

    /// <summary>导出为 64×64 32 位 ARGB PNG。</summary>
    public void SavePng(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using var bmp = new Bitmap(Size, Size, PixelFormat.Format32bppArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, Size, Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            var row = new byte[Size * 4];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var i = Index(x, y);
                    row[x * 4] = _pixels[i + 2]; // B
                    row[x * 4 + 1] = _pixels[i + 1]; // G
                    row[x * 4 + 2] = _pixels[i]; // R
                    row[x * 4 + 3] = _pixels[i + 3]; // A
                }

                Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, row.Length);
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        var temp = path + ".pcltmp";
        bmp.Save(temp, ImageFormat.Png);
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
        IsDirty = false;
    }

    /// <summary>读取皮肤为 64×64 RGBA；按图片实际内容解码（PNG / JPEG / BMP 等），支持 64×64、旧版 64×32，以及开启设置后的 128×128。</summary>
    public static byte[]? LoadPng(string path, out string? warning, bool allow128 = false)
    {
        warning = null;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            warning = "找不到皮肤文件。";
            return null;
        }

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var bmp = new Bitmap(stream);
            var formatNote = bmp.RawFormat.Guid == ImageFormat.Png.Guid
                ? null
                : $"图片实际格式为 {ModSkinImageCompat.GetFormatName(bmp)}，已按图片内容读取；保存或应用时会自动转换为 PNG。";
            var hd128 = bmp.Width == 128 && bmp.Height == 128;
            if (hd128 && !allow128)
            {
                warning = "皮肤尺寸应为 64×64 或旧版 64×32，当前 128×128。如需使用 128×128 皮肤，请在设置中开启「兼容 128×128 皮肤」。";
                return null;
            }

            if (!hd128 && (bmp.Width != 64 || (bmp.Height != 64 && bmp.Height != 32)))
            {
                warning = $"皮肤尺寸应为 64×64 或旧版 64×32，当前 {bmp.Width}×{bmp.Height}。";
                return null;
            }

            var targetWidth = hd128 ? 64 : bmp.Width;
            var targetHeight = hd128 ? 64 : bmp.Height;
            using var argb = new Bitmap(targetWidth, targetHeight, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(argb))
            {
                g.Clear(Color.Transparent);
                if (hd128)
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                }

                g.DrawImage(bmp, 0, 0, targetWidth, targetHeight);
            }

            var data = argb.LockBits(new Rectangle(0, 0, argb.Width, argb.Height), ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);
            var raw = new byte[argb.Width * argb.Height * 4];
            var row = new byte[argb.Width * 4];
            try
            {
                for (var y = 0; y < argb.Height; y++)
                {
                    Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                    for (var x = 0; x < argb.Width; x++)
                    {
                        raw[(y * argb.Width + x) * 4 + 0] = row[x * 4 + 2]; // R
                        raw[(y * argb.Width + x) * 4 + 1] = row[x * 4 + 1]; // G
                        raw[(y * argb.Width + x) * 4 + 2] = row[x * 4 + 0]; // B
                        raw[(y * argb.Width + x) * 4 + 3] = row[x * 4 + 3]; // A
                    }
                }
            }
            finally
            {
                argb.UnlockBits(data);
            }

            var notes = new List<string>();
            if (formatNote is not null) notes.Add(formatNote);
            if (hd128) notes.Add("已按 128×128 皮肤兼容设置最近邻缩放为 64×64。");
            if (bmp.Height == 32 && !hd128)
            {
                notes.Add("旧版 64×32 皮肤已近似扩展为 64×64，左右肢体细节可在画布上继续修整。");
                warning = notes.Count > 0 ? string.Join(" ", notes) : null;
                return ExpandLegacy64x32(raw);
            }

            warning = notes.Count > 0 ? string.Join(" ", notes) : null;
            return raw;
        }
        catch (Exception ex)
        {
            warning = "读取皮肤失败：" + ex.Message;
            return null;
        }
    }

    /// <summary>旧版 64×32 布局近似扩展：保留原贴图并复制右臂 / 右腿到新版左臂 / 左腿区域。</summary>
    public static byte[] ExpandLegacy64x32(byte[] legacy)
    {
        if (legacy is null || legacy.Length != 64 * 32 * 4)
            throw new ArgumentException("旧皮肤数据必须为 64×32 RGBA。", nameof(legacy));
        var result = new byte[Size * Size * 4];
        Buffer.BlockCopy(legacy, 0, result, 0, legacy.Length);

        void CopyRegion(int sx, int sy, int dx, int dy, int w, int h, bool mirrorX)
        {
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var srcX = sx + (mirrorX ? w - 1 - x : x);
                var si = ((sy + y) * 64 + srcX) * 4;
                var di = ((dy + y) * Size + dx + x) * 4;
                result[di] = legacy[si];
                result[di + 1] = legacy[si + 1];
                result[di + 2] = legacy[si + 2];
                result[di + 3] = legacy[si + 3];
            }
        }

        // 旧右臂 (40,16,16,16) → 新左臂 (32,48)；旧右腿 (0,16,16,16) → 新左腿 (16,48)
        CopyRegion(40, 16, 32, 48, 16, 16, mirrorX: true);
        CopyRegion(0, 16, 16, 48, 16, 16, mirrorX: true);
        return result;
    }
}
