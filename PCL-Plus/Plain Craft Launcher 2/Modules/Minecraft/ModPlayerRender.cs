using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using Rect = System.Windows.Rect;
using Color = System.Drawing.Color;

namespace PCL;

/// <summary>
///     原生 WPF 3D 玩家模型：按 Minecraft 64×32 / 64×64 皮肤布局把各部位 UV 映射到立方体。
///     每个面使用独立 GeometryModel3D + ImageBrush.Viewbox 裁剪对应像素区域，顶点 UV 固定 0..1；
///     纹理预放大为最近邻像素图再交给 WPF，消除 3D 双线性采样造成的模糊；
///     第二层皮肤作为按 Minecraft 规范膨胀（头部 0.5、其余 0.25）的独立透明立方体渲染，
///     披风作为独立平面贴图（10×16，自肩部 y=24 垂至 y=8，向后微倾）。
///     坐标约定：腿 y=0..12，身体/手臂 y=12..24，头 y=24..32，模型中心 y=16。
/// </summary>
public static class ModPlayerRender
{
    private sealed record SkinPart(Rect Top, Rect Bottom, Rect Right, Rect Front, Rect Left, Rect Back,
        Rect OverlayTop, Rect OverlayBottom, Rect OverlayRight, Rect OverlayFront, Rect OverlayLeft, Rect OverlayBack);

    // 标准（4 像素宽手臂）各面 UV。注意每个盒子顶部与底部各自独立：top 在前、bottom 紧随其后，
    // 之前误把 bottom 写成侧边区域（例如右臂 bottom 写成 (40,16)）会采样到透明区。
    private static readonly SkinPart[] WideParts =
    [
        // 头 8×8×8
        new(new Rect(8, 0, 8, 8), new Rect(16, 0, 8, 8), new Rect(0, 8, 8, 8), new Rect(8, 8, 8, 8),
            new Rect(16, 8, 8, 8), new Rect(24, 8, 8, 8),
            new Rect(40, 0, 8, 8), new Rect(48, 0, 8, 8), new Rect(32, 8, 8, 8), new Rect(40, 8, 8, 8),
            new Rect(48, 8, 8, 8), new Rect(56, 8, 8, 8)),
        // 身体 8×12×4
        new(new Rect(20, 16, 8, 4), new Rect(28, 16, 8, 4), new Rect(16, 20, 4, 12), new Rect(20, 20, 8, 12),
            new Rect(28, 20, 4, 12), new Rect(32, 20, 8, 12),
            new Rect(20, 32, 8, 4), new Rect(28, 32, 8, 4), new Rect(16, 36, 4, 12), new Rect(20, 36, 8, 12),
            new Rect(28, 36, 4, 12), new Rect(32, 36, 8, 12)),
        // 右臂 4×12×4
        new(new Rect(44, 16, 4, 4), new Rect(48, 16, 4, 4), new Rect(40, 20, 4, 12), new Rect(44, 20, 4, 12),
            new Rect(48, 20, 4, 12), new Rect(52, 20, 4, 12),
            new Rect(44, 32, 4, 4), new Rect(48, 32, 4, 4), new Rect(40, 36, 4, 12), new Rect(44, 36, 4, 12),
            new Rect(48, 36, 4, 12), new Rect(52, 36, 4, 12)),
        // 左臂 4×12×4
        new(new Rect(36, 48, 4, 4), new Rect(40, 48, 4, 4), new Rect(32, 52, 4, 12), new Rect(36, 52, 4, 12),
            new Rect(40, 52, 4, 12), new Rect(44, 52, 4, 12),
            new Rect(52, 48, 4, 4), new Rect(56, 48, 4, 4), new Rect(48, 52, 4, 12), new Rect(52, 52, 4, 12),
            new Rect(56, 52, 4, 12), new Rect(60, 52, 4, 12)),
        // 右腿 4×12×4
        new(new Rect(4, 16, 4, 4), new Rect(8, 16, 4, 4), new Rect(0, 20, 4, 12), new Rect(4, 20, 4, 12),
            new Rect(8, 20, 4, 12), new Rect(12, 20, 4, 12),
            new Rect(4, 32, 4, 4), new Rect(8, 32, 4, 4), new Rect(0, 36, 4, 12), new Rect(4, 36, 4, 12),
            new Rect(8, 36, 4, 12), new Rect(12, 36, 4, 12)),
        // 左腿 4×12×4（第二层位于 (0,48)-(16,64)，正面在 (4,52)）
        new(new Rect(20, 48, 4, 4), new Rect(24, 48, 4, 4), new Rect(16, 52, 4, 12), new Rect(20, 52, 4, 12),
            new Rect(24, 52, 4, 12), new Rect(28, 52, 4, 12),
            new Rect(4, 48, 4, 4), new Rect(8, 48, 4, 4), new Rect(0, 52, 4, 12), new Rect(4, 52, 4, 12),
            new Rect(8, 52, 4, 12), new Rect(12, 52, 4, 12))
    ];

    // 纤细手臂（Alex 布局）：手臂各面仅使用 3 像素宽区域（顶部/底部/前/后），侧边仍为 4 像素深。
    private static readonly SkinPart[] SlimParts =
    [
        WideParts[0], WideParts[1],
        new(new Rect(44, 16, 3, 4), new Rect(47, 16, 3, 4), new Rect(40, 20, 4, 12), new Rect(44, 20, 3, 12),
            new Rect(47, 20, 4, 12), new Rect(51, 20, 3, 12),
            new Rect(44, 32, 3, 4), new Rect(47, 32, 3, 4), new Rect(40, 36, 4, 12), new Rect(44, 36, 3, 12),
            new Rect(47, 36, 4, 12), new Rect(51, 36, 3, 12)),
        new(new Rect(36, 48, 3, 4), new Rect(39, 48, 3, 4), new Rect(32, 52, 4, 12), new Rect(36, 52, 3, 12),
            new Rect(39, 52, 4, 12), new Rect(43, 52, 3, 12),
            new Rect(52, 48, 3, 4), new Rect(55, 48, 3, 4), new Rect(48, 52, 4, 12), new Rect(52, 52, 3, 12),
            new Rect(55, 52, 4, 12), new Rect(59, 52, 3, 12)),
        WideParts[4], WideParts[5]
    ];

    /// <summary>纹理最近邻预放大倍数（64×64 → 512×512），让 WPF 3D 双线性采样后仍保持像素锐利。</summary>
    private const int TextureScale = 16;

    /// <summary>构建玩家模型；skin 必须是 64×32 或 64×64，cape 可为 null（64×32 / 64×64）。</summary>
    public static Model3DGroup Build(Bitmap skin, Bitmap? cape, bool slim)
    {
        ArgumentNullException.ThrowIfNull(skin);
        var isLegacy = skin.Height < 64;
        // 64×32 旧皮肤没有纤细手臂布局；此时忽略 Alex 选项，避免把 4 像素纹理压到 3 像素上。
        var useSlim = slim && !isLegacy;
        var parts = useSlim ? SlimParts : WideParts;
        var armHalf = useSlim ? 1.5d : 2d;

        var source = ToUpscaledSource(skin, TextureScale);
        var group = new Model3DGroup();

        // 模型坐标与 Minecraft 一致：腿 0..12，身体/手臂 12..24，头 24..32（中心 y=16）
        AddBox(group, source, skin, skin.Width, skin.Height, 0, 28, 0, 4, 4, 4, parts[0]);
        AddBox(group, source, skin, skin.Width, skin.Height, 0, 18, 0, 4, 6, 2, parts[1]);
        AddBox(group, source, skin, skin.Width, skin.Height, -6, 18, 0, armHalf, 6, 2, parts[2]);
        AddBox(group, source, skin, skin.Width, skin.Height, 6, 18, 0, armHalf, 6, 2,
            isLegacy ? parts[2] : parts[3], isLegacy);
        AddBox(group, source, skin, skin.Width, skin.Height, -2, 6, 0, 2, 6, 2, parts[4]);
        AddBox(group, source, skin, skin.Width, skin.Height, 2, 6, 0, 2, 6, 2,
            isLegacy ? parts[4] : parts[5], isLegacy);

        if (!isLegacy)
        {
            // 第二层（3D 皮肤层）：头部向外 0.5，其余部位向外 0.25，透明像素保留透明
            AddBox(group, source, skin, skin.Width, skin.Height, 0, 28, 0, 4, 4, 4, parts[0], false, 0.5d, true);
            AddBox(group, source, skin, skin.Width, skin.Height, 0, 18, 0, 4, 6, 2, parts[1], false, 0.25d, true);
            AddBox(group, source, skin, skin.Width, skin.Height, -6, 18, 0, armHalf, 6, 2, parts[2], false, 0.25d, true);
            AddBox(group, source, skin, skin.Width, skin.Height, 6, 18, 0, armHalf, 6, 2, parts[3], false, 0.25d, true);
            AddBox(group, source, skin, skin.Width, skin.Height, -2, 6, 0, 2, 6, 2, parts[4], false, 0.25d, true);
            AddBox(group, source, skin, skin.Width, skin.Height, 2, 6, 0, 2, 6, 2, parts[5], false, 0.25d, true);
        }

        if (cape is not null)
        {
            var capeMesh = new MeshGeometry3D();
            var capeSource = ToUpscaledSource(cape, TextureScale);
            // 披风 10×16：挂在肩部 y=24，向下垂至 y=8，向后倾斜约 10.8°（与游戏内默认垂坠角接近）
            const double capeBottom = 8d;
            const double capeTop = 24d;
            const double capeZ = -2.2d;
            var tilt = (capeTop - capeBottom) * Math.Sin(10.8d * Math.PI / 180d);
            AppendQuad(capeMesh,
            [
                new Point3D(5, capeBottom, capeZ - tilt), new Point3D(-5, capeBottom, capeZ - tilt),
                new Point3D(-5, capeTop, capeZ), new Point3D(5, capeTop, capeZ)
            ]);
            var capeRect = ResolveCapeRect(cape);
            var capeMaterial = new DiffuseMaterial(CreateBrush(capeSource, _Viewbox(capeRect, cape.Width, cape.Height)));
            group.Children.Add(new GeometryModel3D(capeMesh, capeMaterial) { BackMaterial = capeMaterial });
        }

        return group;
    }

    /// <summary>
    ///     判断披风纹理采用哪种布局：标准 Minecraft 披风为左上角 (0,0)-(10,16)；
    ///     本启动器早期内置预设绘制在 (8,4)-(56,28)。优先识别标准布局，其次回退内置预设布局。
    /// </summary>
    private static Rect ResolveCapeRect(Bitmap cape)
    {
        var standard = new Rect(0, 0, 10, 16);
        var legacyPreset = new Rect(8, 4, 48, 24);
        var standardCoverage = _OpaqueRatio(cape, standard);
        var legacyCoverage = _OpaqueRatio(cape, legacyPreset);
        return legacyCoverage >= 0.5d && standardCoverage < 0.5d ? legacyPreset : standard;
    }

    private static double _OpaqueRatio(Bitmap bitmap, Rect rect)
    {
        var x0 = Math.Max(0, (int)rect.X);
        var y0 = Math.Max(0, (int)rect.Y);
        var x1 = Math.Min(bitmap.Width, (int)(rect.X + rect.Width));
        var y1 = Math.Min(bitmap.Height, (int)(rect.Y + rect.Height));
        var total = 0;
        var opaque = 0;
        for (var y = y0; y < y1; y++)
        for (var x = x0; x < x1; x++)
        {
            total++;
            if (bitmap.GetPixel(x, y).A > 0) opaque++;
        }

        return total == 0 ? 0d : opaque / (double)total;
    }

    /// <summary>
    ///     自动检测皮肤体型：纤细（Alex）皮肤在手臂顶部与背面槽位存在 4 个固定空像素，
    ///     而标准 4 像素宽手臂在这些位置为不透明。适用于 64×64 皮肤。
    /// </summary>
    public static bool DetectSlim(Bitmap skin)
    {
        if (skin.Width != 64 || skin.Height != 64) return false;
        return skin.GetPixel(50, 16).A == 0 &&
               skin.GetPixel(54, 20).A == 0 &&
               skin.GetPixel(42, 48).A == 0 &&
               skin.GetPixel(46, 52).A == 0;
    }

    /// <summary>项目内置的官方 Steve 默认皮肤（64×64）。</summary>
    public static string DefaultSkinPath => Path.Combine(ModBase.pathImage, "Skins", "Steve.png");

    /// <summary>加载内置官方 Steve 皮肤；资源缺失时回退到程序生成的 Steve 风格皮肤。</summary>
    public static Bitmap LoadDefaultSkin()
    {
        try
        {
            if (File.Exists(DefaultSkinPath)) return new Bitmap(DefaultSkinPath);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Skin] 加载内置 Steve 皮肤失败，使用回退皮肤", ModBase.LogLevel.Debug);
        }

        return CreateDefaultSkin(false);
    }

    /// <summary>生成一张简易 Steve 风格默认皮肤（64×64，无第二层），用于内置资源缺失时的回退。</summary>
    public static Bitmap CreateDefaultSkin(bool slim)
    {
        var bitmap = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        g.Clear(Color.Transparent);
        using var skinBrush = new SolidBrush(Color.FromArgb(255, 198, 152, 112));
        using var hairBrush = new SolidBrush(Color.FromArgb(255, 78, 52, 34));
        using var shirtBrush = new SolidBrush(Color.FromArgb(255, 62, 120, 178));
        using var pantsBrush = new SolidBrush(Color.FromArgb(255, 58, 62, 92));
        var parts = WideParts;
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            var brush = i == 0 ? skinBrush : i == 1 ? shirtBrush : i >= 4 ? pantsBrush : shirtBrush;
            Rectangle R(Rect rect) => new((int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height);
            g.FillRectangle(brush, R(part.Top));
            g.FillRectangle(brush, R(part.Bottom));
            g.FillRectangle(brush, R(part.Left));
            g.FillRectangle(brush, R(part.Right));
            g.FillRectangle(brush, R(part.Front));
            g.FillRectangle(brush, R(part.Back));
        }

        // 头发、眼睛与嘴
        g.FillRectangle(hairBrush, new Rectangle(8, 0, 8, 8));
        g.FillRectangle(hairBrush, new Rectangle(0, 8, 8, 8));
        g.FillRectangle(hairBrush, new Rectangle(16, 8, 8, 8));
        g.FillRectangle(hairBrush, new Rectangle(24, 8, 8, 8));
        g.FillRectangle(hairBrush, new Rectangle(8, 8, 8, 2));
        using var eyeBrush = new SolidBrush(Color.FromArgb(255, 30, 30, 40));
        g.FillRectangle(eyeBrush, new Rectangle(11, 12, 2, 2));
        g.FillRectangle(eyeBrush, new Rectangle(15, 12, 2, 2));
        using var mouthBrush = new SolidBrush(Color.FromArgb(255, 150, 92, 68));
        g.FillRectangle(mouthBrush, new Rectangle(12, 16, 4, 1));
        return bitmap;
    }

    /// <summary>把 64×64 皮肤的第二层像素按 Alpha 混合进对应的基础层区域（保留供兼容调用；3D 预览已改为独立膨胀外层）。</summary>
    public static Bitmap ComposeSkinLayers(Bitmap skin)
    {
        var result = (Bitmap)skin.Clone();
        if (skin.Height < 64) return result;
        foreach (var part in WideParts)
        {
            var pairs = new[]
            {
                (part.Top, part.OverlayTop), (part.Bottom, part.OverlayBottom), (part.Right, part.OverlayRight),
                (part.Front, part.OverlayFront), (part.Left, part.OverlayLeft), (part.Back, part.OverlayBack)
            };
            foreach (var (baseRect, overlayRect) in pairs)
            {
                for (var y = 0; y < baseRect.Height; y++)
                for (var x = 0; x < baseRect.Width; x++)
                {
                    var ox = (int)overlayRect.X + Math.Min((int)overlayRect.Width - 1, x);
                    var oy = (int)overlayRect.Y + Math.Min((int)overlayRect.Height - 1, y);
                    if (ox < 0 || oy < 0 || ox >= skin.Width || oy >= skin.Height) continue;
                    var overlay = skin.GetPixel(ox, oy);
                    if (overlay.A == 0) continue;
                    var bx = (int)baseRect.X + x;
                    var by = (int)baseRect.Y + y;
                    if (bx >= result.Width || by >= result.Height) continue;
                    var baseColor = result.GetPixel(bx, by);
                    var a = overlay.A / 255d;
                    var outA = (int)Math.Round(overlay.A + baseColor.A * (1 - a));
                    result.SetPixel(bx, by, Color.FromArgb(Math.Clamp(outA, 0, 255),
                        (int)Math.Round(overlay.R * a + baseColor.R * (1 - a)),
                        (int)Math.Round(overlay.G * a + baseColor.G * (1 - a)),
                        (int)Math.Round(overlay.B * a + baseColor.B * (1 - a))));
                }
            }
        }

        return result;
    }

    public static BitmapSource ToBitmapSource(Bitmap bitmap)
    {
        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Png);
        ms.Position = 0;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = ms;
        image.EndInit();
        image.Freeze();
        return image;
    }

    /// <summary>把位图按整数倍最近邻放大后转为冻结的 BitmapSource，保留像素边缘（供 WPF 3D 纹理使用）。</summary>
    public static BitmapSource ToUpscaledSource(Bitmap bitmap, int scale)
    {
        var w = bitmap.Width;
        var h = bitmap.Height;
        var pixels = new byte[w * h * 4];
        var data = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            for (var y = 0; y < h; y++)
                Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * w * 4, w * 4);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        var tw = w * scale;
        var th = h * scale;
        var target = new byte[tw * th * 4];
        var row = new byte[tw * 4];
        for (var sy = 0; sy < h; sy++)
        {
            for (var sx = 0; sx < w; sx++)
            {
                var si = (sy * w + sx) * 4;
                for (var k = 0; k < scale; k++)
                {
                    var di = (sx * scale + k) * 4;
                    row[di] = pixels[si];
                    row[di + 1] = pixels[si + 1];
                    row[di + 2] = pixels[si + 2];
                    row[di + 3] = pixels[si + 3];
                }
            }

            for (var k = 0; k < scale; k++)
                Buffer.BlockCopy(row, 0, target, (sy * scale + k) * tw * 4, tw * 4);
        }

        var source = BitmapSource.Create(tw, th, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, target, tw * 4);
        source.Freeze();
        return source;
    }

    private static ImageBrush CreateBrush(BitmapSource source, Rect viewbox) => new(source)
    {
        ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
        Viewbox = viewbox,
        Stretch = Stretch.Fill,
        TileMode = TileMode.None
    };

    private static Rect _Viewbox(Rect pixelRect, double textureWidth, double textureHeight) =>
        new(pixelRect.X / textureWidth, pixelRect.Y / textureHeight,
            pixelRect.Width / textureWidth, pixelRect.Height / textureHeight);

    private static bool HasOpaque(Bitmap skin, Rect rect)
    {
        var x0 = Math.Max(0, (int)rect.X);
        var y0 = Math.Max(0, (int)rect.Y);
        var x1 = Math.Min(skin.Width, (int)(rect.X + rect.Width));
        var y1 = Math.Min(skin.Height, (int)(rect.Y + rect.Height));
        for (var y = y0; y < y1; y++)
        for (var x = x0; x < x1; x++)
            if (skin.GetPixel(x, y).A > 0) return true;
        return false;
    }

    private static void AddBox(Model3DGroup group, BitmapSource source, Bitmap skin, double w, double h,
        double cx, double cy, double cz, double hx, double hy, double hz, SkinPart part, bool mirrorU = false,
        double inflate = 0d, bool outer = false)
    {
        hx += inflate;
        hy += inflate;
        hz += inflate;
        void Face(Point3D[] vertices, Rect baseRect, Rect overlayRect)
        {
            var rect = outer ? overlayRect : baseRect;
            if (outer && !HasOpaque(skin, rect)) return;
            var mesh = new MeshGeometry3D();
            AppendQuad(mesh, vertices, mirrorU);
            var material = new DiffuseMaterial(CreateBrush(source, _Viewbox(rect, w, h)));
            group.Children.Add(new GeometryModel3D(mesh, material));
        }

        // 正面（+Z）：从 +Z 看向 -Z 时的左下、右下、右上、左上
        Face([new Point3D(cx - hx, cy - hy, cz + hz), new Point3D(cx + hx, cy - hy, cz + hz),
                new Point3D(cx + hx, cy + hy, cz + hz), new Point3D(cx - hx, cy + hy, cz + hz)],
            part.Front, part.OverlayFront);
        Face([new Point3D(cx + hx, cy - hy, cz - hz), new Point3D(cx - hx, cy - hy, cz - hz),
                new Point3D(cx - hx, cy + hy, cz - hz), new Point3D(cx + hx, cy + hy, cz - hz)],
            part.Back, part.OverlayBack);
        Face([new Point3D(cx + hx, cy - hy, cz + hz), new Point3D(cx + hx, cy - hy, cz - hz),
                new Point3D(cx + hx, cy + hy, cz - hz), new Point3D(cx + hx, cy + hy, cz + hz)],
            part.Right, part.OverlayRight);
        Face([new Point3D(cx - hx, cy - hy, cz - hz), new Point3D(cx - hx, cy - hy, cz + hz),
                new Point3D(cx - hx, cy + hy, cz + hz), new Point3D(cx - hx, cy + hy, cz - hz)],
            part.Left, part.OverlayLeft);
        Face([new Point3D(cx - hx, cy + hy, cz + hz), new Point3D(cx + hx, cy + hy, cz + hz),
                new Point3D(cx + hx, cy + hy, cz - hz), new Point3D(cx - hx, cy + hy, cz - hz)],
            part.Top, part.OverlayTop);
        Face([new Point3D(cx - hx, cy - hy, cz - hz), new Point3D(cx + hx, cy - hy, cz - hz),
                new Point3D(cx + hx, cy - hy, cz + hz), new Point3D(cx - hx, cy - hy, cz + hz)],
            part.Bottom, part.OverlayBottom);
    }

    private static void AppendQuad(MeshGeometry3D mesh, Point3D[] vertices, bool mirrorU = false)
    {
        var start = mesh.Positions.Count;
        // 顶点顺序：左下、右下、右上、左上；UV 固定 0..1，V 向下与图像一致。
        // legacy 64×32 皮肤的左臂/左腿复用右侧纹理，需要水平镜像。
        var uvs = mirrorU
            ? new (double U, double V)[] { (1, 1), (0, 1), (0, 0), (1, 0) }
            : new (double U, double V)[] { (0, 1), (1, 1), (1, 0), (0, 0) };
        foreach (var point in vertices) mesh.Positions.Add(point);
        foreach (var uv in uvs) mesh.TextureCoordinates.Add(new System.Windows.Point(uv.U, uv.V));
        mesh.TriangleIndices.Add(start);
        mesh.TriangleIndices.Add(start + 1);
        mesh.TriangleIndices.Add(start + 2);
        mesh.TriangleIndices.Add(start);
        mesh.TriangleIndices.Add(start + 2);
        mesh.TriangleIndices.Add(start + 3);
    }
}
