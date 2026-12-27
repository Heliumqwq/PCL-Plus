using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PCL;

/// <summary>
///     投影 / 结构快捷预览：2D 俯瞰（逐层）与 3D 等距预览（可旋转）。
/// </summary>
public partial class PageToolsSchematic
{
    private const int CanvasWidth = 960;
    private const int CanvasHeight = 430;
    private const int MaxFaces = 140_000;

    private SchematicVolume? _volume;
    private bool _is3D;
    private int _layer;
    private double _zoom = 100;
    private double _yaw = 45;

    private bool _dragging;
    private Point _dragStart;
    private double _dragStartYaw;

    // 2D 悬停映射
    private bool _map2DValid;
    private double _map2DCell;
    private double _map2DOffsetX;
    private double _map2DOffsetY;

    private readonly Dictionary<uint, SolidColorBrush> _brushCache = new();
    private readonly Dictionary<uint, Pen> _penCache = new();

    public PageToolsSchematic()
    {
        InitializeComponent();
        _UpdateModeButtons();
        LabInfo.Text = "还没有选择文件。支持 .litematic 与 .schem，点击上方按钮选择。";
        LabStatus.Text = "";
    }

    #region 文件与控件

    private void BtnPickFile_Click(object sender, MouseButtonEventArgs e)
    {
        var path = PCL.Core.UI.SystemDialogs.SelectFile(
            "投影与结构|*.litematic;*.schem;*.schematic|Litematica 投影|*.litematic|Sponge 结构|*.schem;*.schematic",
            "选择投影或结构文件");
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            var volume = SchematicVolume.Load(path);
            _volume = volume;
            _layer = volume.SizeY - 1;
            _zoom = 100;
            _yaw = 45;

            SliderLayer.MaxValue = Math.Max(0, volume.SizeY - 1);
            SliderLayer.Value = _layer;
            SliderZoom.Value = 100;
            CheckOnlyLayer.Checked = false;
            LabCompat.Text = "";

            LabInfo.Text = $"{volume.Title}　[{volume.Format}]\n" +
                           $"尺寸 {volume.SizeX} × {volume.SizeY} × {volume.SizeZ}（X × Y × Z）\n" +
                           $"非空气方块 {volume.NonAirCount:N0} 个，方块种类 {volume.Palette.Count} 种" +
                           (volume.RegionCount > 1 ? $"，区域 {volume.RegionCount} 个" : "");
            _Render();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Schematic] 读取投影失败", ModBase.LogLevel.Debug);
            _volume = null;
            ImgPreview.Source = null;
            LabStatus.Text = "无法读取该文件：" + ex.Message;
        }
    }

    private void BtnMode2D_Click(object sender, MouseButtonEventArgs e)
    {
        _is3D = false;
        _UpdateModeButtons();
        _Render();
    }

    private void BtnMode3D_Click(object sender, MouseButtonEventArgs e)
    {
        _is3D = true;
        _UpdateModeButtons();
        _Render();
    }

    private void _UpdateModeButtons()
    {
        BtnMode2D.ColorType = _is3D ? MyButton.ColorState.Normal : MyButton.ColorState.Highlight;
        BtnMode3D.ColorType = _is3D ? MyButton.ColorState.Highlight : MyButton.ColorState.Normal;
        LabHint.Text = _is3D ? "拖动旋转视角，滚轮缩放" : "滚轮缩放，鼠标悬停查看方块";
    }

    private async void BtnCompat_Click(object sender, MouseButtonEventArgs e)
    {
        if (_volume is null)
        {
            HintService.Hint("请先选择投影 / 结构文件。", HintType.Info);
            return;
        }

        var volume = _volume;
        var instance = ModInstanceList.McMcInstanceSelected;
        var modsFolder = instance?.PathIndie + "mods";
        BtnCompat.IsEnabled = false;
        LabCompat.Text = "正在检查蓝图与当前实例模组的兼容性……";
        try
        {
            var result = await Task.Run(() => ModSchematicCompat.Analyze(volume, modsFolder));
            if (!ReferenceEquals(_volume, volume)) return;
            LabCompat.Text = result.Report;
            if (result.Missing.Count > 0)
                HintService.Hint($"发现 {result.Missing.Count} 个未匹配的模组命名空间，详见兼容性报告。", HintType.Warning);
            else
                HintService.Hint("蓝图兼容性检查完成。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Schematic] 蓝图兼容性检查失败", ModBase.LogLevel.Debug);
            LabCompat.Text = "兼容性检查失败：" + ex.Message;
        }
        finally
        {
            BtnCompat.IsEnabled = true;
        }
    }

    private void BtnRotate_Click(object sender, MouseButtonEventArgs e)
    {
        _yaw = (_yaw + 90) % 360;
        _Render();
    }

    private void BtnResetView_Click(object sender, MouseButtonEventArgs e)
    {
        _yaw = 45;
        _zoom = 100;
        SliderZoom.Value = 100;
        if (_volume is not null)
        {
            _layer = _volume.SizeY - 1;
            SliderLayer.Value = _layer;
        }

        _Render();
    }

    private void SliderLayer_Change(object sender, bool user)
    {
        if (_volume is null) return;
        _layer = Math.Clamp(SliderLayer.Value, 0, _volume.SizeY - 1);
        _Render();
    }

    private void SliderZoom_Change(object sender, bool user)
    {
        _zoom = Math.Clamp(SliderZoom.Value, 20, 300);
        _Render();
    }

    private void CheckOnlyLayer_Change(object sender, bool user)
    {
        _Render();
    }

    #endregion

    #region 渲染入口

    private void _Render()
    {
        if (_volume is null)
        {
            ImgPreview.Source = null;
            return;
        }

        try
        {
            LabLayer.Text = $"第 {_layer + 1} 层 / 共 {_volume.SizeY} 层";
            var bitmap = _is3D ? _Render3D(_volume) : _Render2D(_volume);
            ImgPreview.Source = bitmap;
            _UpdateStats();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Schematic] 渲染失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "渲染失败：" + ex.Message;
        }
    }

    private SolidColorBrush _Brush(uint argb)
    {
        if (_brushCache.TryGetValue(argb, out var brush)) return brush;
        brush = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8),
            (byte)argb));
        brush.Freeze();
        _brushCache[argb] = brush;
        return brush;
    }

    private Pen _Pen(uint argb)
    {
        if (_penCache.TryGetValue(argb, out var pen)) return pen;
        pen = new Pen(_Brush(argb), 0.7);
        pen.Freeze();
        _penCache[argb] = pen;
        return pen;
    }

    private static uint _Shade(uint argb, double factor)
    {
        var r = (uint)Math.Clamp((int)((argb >> 16 & 0xFF) * factor), 0, 255);
        var g = (uint)Math.Clamp((int)((argb >> 8 & 0xFF) * factor), 0, 255);
        var b = (uint)Math.Clamp((int)((argb & 0xFF) * factor), 0, 255);
        return argb & 0xFF000000u | r << 16 | g << 8 | b;
    }

    #endregion

    #region 2D 俯瞰

    private BitmapSource _Render2D(SchematicVolume volume)
    {
        var w = volume.SizeX;
        var h = volume.SizeZ;
        var chrome = _zoom / 100d;
        var cell = Math.Min((CanvasWidth - 24d) / w, (CanvasHeight - 24d) / h) * chrome;
        cell = Math.Max(0.2, cell);
        var offsetX = (CanvasWidth - w * cell) / 2;
        var offsetY = (CanvasHeight - h * cell) / 2;

        _map2DValid = true;
        _map2DCell = cell;
        _map2DOffsetX = offsetX;
        _map2DOffsetY = offsetY;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            for (var z = 0; z < h; z++)
            for (var x = 0; x < w; x++)
            {
                var index = volume.GetIndex(x, _layer, z);
                if (volume.IsAirIndex(index)) continue;
                var color = SchematicVolume.GetColorArgb(volume.Palette[index]);
                dc.DrawRectangle(_Brush(color), null,
                    new Rect(offsetX + x * cell, offsetY + z * cell, cell + 0.35, cell + 0.35));
            }
        }

        var bitmap = new RenderTargetBitmap(CanvasWidth, CanvasHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    #endregion

    #region 3D 预览

    private BitmapSource _Render3D(SchematicVolume volume)
    {
        var rad = _yaw * Math.PI / 180d;
        var cos = Math.Cos(rad);
        var sin = Math.Sin(rad);

        double ProjectX(double px, double pz) => px * cos - pz * sin;
        double ProjectY(double py, double px, double pz) => (px * sin + pz * cos) * 0.5 - py;

        // 当前层范围：默认显示到当前层，勾选后只显示当前层
        var onlyLayer = CheckOnlyLayer.Checked == true;
        var minY = onlyLayer ? _layer : 0;
        var maxY = _layer;
        if (maxY < 0) return new RenderTargetBitmap(CanvasWidth, CanvasHeight, 96, 96, PixelFormats.Pbgra32);

        bool Solid(int x, int y, int z)
        {
            if (y < minY || y > maxY) return false;
            return volume.IsSolid(x, y, z);
        }

        var bx0 = double.MaxValue;
        var bx1 = double.MinValue;
        var by0 = double.MaxValue;
        var by1 = double.MinValue;

        var faces = new List<(Point[] Points, double Depth, uint Color)>();

        // 判断某个面是否朝向相机：旋转后法线的 z 分量为正即可见
        var visPosX = sin > 0.001;
        var visNegX = sin < -0.001;
        var visPosZ = cos > 0.001;
        var visNegZ = cos < -0.001;

        for (var y = minY; y <= maxY; y++)
        for (var z = 0; z < volume.SizeZ; z++)
        for (var x = 0; x < volume.SizeX; x++)
        {
            var index = volume.GetIndex(x, y, z);
            if (volume.IsAirIndex(index)) continue;

            var top = !Solid(x, y + 1, z);
            var posX = visPosX && !Solid(x + 1, y, z);
            var negX = visNegX && !Solid(x - 1, y, z);
            var posZ = visPosZ && !Solid(x, y, z + 1);
            var negZ = visNegZ && !Solid(x, y, z - 1);
            if (!top && !posX && !negX && !posZ && !negZ) continue;
            if (faces.Count >= MaxFaces) continue;

            var baseColor = SchematicVolume.GetColorArgb(volume.Palette[index]);
            var depth = (x + 0.5) * sin + (z + 0.5) * cos;

            Point P(double px, double py, double pz)
            {
                var sx = ProjectX(px, pz);
                var sy = ProjectY(py, px, pz);
                if (sx < bx0) bx0 = sx;
                if (sx > bx1) bx1 = sx;
                if (sy < by0) by0 = sy;
                if (sy > by1) by1 = sy;
                return new Point(sx, sy);
            }

            if (top)
            {
                var pts = new[]
                {
                    P(x, y + 1, z), P(x + 1, y + 1, z), P(x + 1, y + 1, z + 1), P(x, y + 1, z + 1)
                };
                faces.Add((pts, depth, baseColor));
            }

            if (posX)
            {
                var pts = new[]
                {
                    P(x + 1, y, z), P(x + 1, y + 1, z), P(x + 1, y + 1, z + 1), P(x + 1, y, z + 1)
                };
                faces.Add((pts, depth - 0.01, _Shade(baseColor, 0.80)));
            }

            if (negX)
            {
                var pts = new[]
                {
                    P(x, y, z), P(x, y + 1, z), P(x, y + 1, z + 1), P(x, y, z + 1)
                };
                faces.Add((pts, depth - 0.01, _Shade(baseColor, 0.70)));
            }

            if (posZ)
            {
                var pts = new[]
                {
                    P(x, y, z + 1), P(x + 1, y, z + 1), P(x + 1, y + 1, z + 1), P(x, y + 1, z + 1)
                };
                faces.Add((pts, depth - 0.02, _Shade(baseColor, 0.66)));
            }

            if (negZ)
            {
                var pts = new[]
                {
                    P(x, y, z), P(x + 1, y, z), P(x + 1, y + 1, z), P(x, y + 1, z)
                };
                faces.Add((pts, depth - 0.02, _Shade(baseColor, 0.58)));
            }
        }

        var bitmap = new RenderTargetBitmap(CanvasWidth, CanvasHeight, 96, 96, PixelFormats.Pbgra32);
        if (faces.Count == 0)
        {
            LabStatus.Text = onlyLayer ? "当前层没有方块，试试关闭「仅显示当前层」或调整层滑块。" : "当前没有可显示的方块。";
            return bitmap;
        }

        var spanX = Math.Max(1e-6, bx1 - bx0);
        var spanY = Math.Max(1e-6, by1 - by0);
        var scale = Math.Min((CanvasWidth - 48d) / spanX, (CanvasHeight - 48d) / spanY) * (_zoom / 100d);
        scale = Math.Max(0.05, scale);
        var drawW = spanX * scale;
        var drawH = spanY * scale;
        var shiftX = (CanvasWidth - drawW) / 2 - bx0 * scale;
        var shiftY = (CanvasHeight - drawH) / 2 - by0 * scale;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            foreach (var (points, _, color) in faces.OrderBy(f => f.Depth))
            {
                var geometry = new StreamGeometry();
                using (var ctx = geometry.Open())
                {
                    ctx.BeginFigure(new Point(points[0].X * scale + shiftX, points[0].Y * scale + shiftY), true, true);
                    ctx.PolyLineTo(points.Skip(1)
                        .Select(p => new Point(p.X * scale + shiftX, p.Y * scale + shiftY)).ToList(), true, true);
                }

                geometry.Freeze();
                dc.DrawGeometry(_Brush(color), _Pen(color), geometry);
            }
        }

        bitmap.Render(visual);
        LabStatus.Text = faces.Count >= MaxFaces
            ? $"方块过多，3D 预览已截断到 {MaxFaces:N0} 个面。可降低层数后再看。"
            : "";
        return bitmap;
    }

    #endregion

    /// <summary>
    ///     刷新方块统计：总数、种类与按数量排序的列表。
    /// </summary>
    private void _UpdateStats()
    {
        if (_volume is null)
        {
            LabStats.Text = "";
            return;
        }

        var all = _volume.GetStatistics();
        var layer = _volume.GetStatistics(_layer);
        var builder = new System.Text.StringBuilder();
        builder.AppendLine($"方块总数：{_volume.NonAirCount:N0}　方块种类：{all.Count} 种");
        builder.AppendLine($"当前层（第 {_layer + 1} 层）：{_volume.GetLayerBlockCount(_layer):N0} 个方块　{layer.Count} 种");
        builder.AppendLine();
        builder.AppendLine("统计列表（按数量从多到少，前 15）：");
        var total = Math.Max(1, _volume.NonAirCount);
        var rank = 0;
        foreach (var (name, count) in all.Take(15))
        {
            rank++;
            var bar = new string('█', Math.Max(1, (int)Math.Round(count * 20d / total)));
            builder.AppendLine($"{rank,2}. {name,-38} {count,9:N0}  {count * 100d / total,5:F1}% {bar}");
        }

        if (all.Count > 15) builder.AppendLine($"……另有 {all.Count - 15} 种未列出");
        LabStats.Text = builder.ToString();
    }

    #region 鼠标交互

    private void PanPreview_MouseMove(object sender, MouseEventArgs e)
    {
        var pos = e.GetPosition(ImgPreview);
        if (_dragging && _volume is not null && _is3D)
        {
            _yaw = (_dragStartYaw + (pos.X - _dragStart.X) * 0.45) % 360;
            _Render();
            return;
        }

        if (_volume is null || _is3D || !_map2DValid) return;

        // 把图像坐标换算到 2D 网格坐标
        var cw = ImgPreview.ActualWidth;
        var ch = ImgPreview.ActualHeight;
        if (cw <= 0 || ch <= 0) return;
        var fit = Math.Min(cw / CanvasWidth, ch / CanvasHeight);
        var offX = (cw - CanvasWidth * fit) / 2;
        var offY = (ch - CanvasHeight * fit) / 2;
        var cx = (pos.X - offX) / fit;
        var cy = (pos.Y - offY) / fit;
        var x = (int)Math.Floor((cx - _map2DOffsetX) / _map2DCell);
        var z = (int)Math.Floor((cy - _map2DOffsetY) / _map2DCell);
        if (x < 0 || z < 0 || x >= _volume.SizeX || z >= _volume.SizeZ)
        {
            LabStatus.Text = "";
            return;
        }

        var name = _volume.GetBlockName(x, _layer, z);
        LabStatus.Text = $"光标：X {x}　Z {z}　层 {_layer}　方块 {name}";
    }

    private void PanPreview_MouseLeave(object sender, MouseEventArgs e)
    {
        if (_is3D) return;
        LabStatus.Text = "";
    }

    private void PanPreview_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_is3D || _volume is null) return;
        _dragging = true;
        _dragStart = e.GetPosition(ImgPreview);
        _dragStartYaw = _yaw;
        PanPreview.CaptureMouse();
    }

    private void PanPreview_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _dragging = false;
        PanPreview.ReleaseMouseCapture();
    }

    private void PanPreview_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_volume is null) return;
        var target = (int)Math.Clamp(_zoom + (e.Delta > 0 ? 15 : -15), 20, 300);
        SliderZoom.Value = target;
    }

    #endregion
}
