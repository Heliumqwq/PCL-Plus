using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PCL.Core.UI;

namespace PCL;

/// <summary>
///     种子查找器：生物群系底图、史莱姆区块、结构标记、平移缩放与最近结构查找。
/// </summary>
public partial class PageToolsSeed
{
    private const int MapW = 960;
    private const int MapH = 470;

    private bool _init;
    private bool _hasSeed;
    private long _seed;
    private SeedDimension _dim = SeedDimension.Overworld;
    private double _centerX;
    private double _centerZ;
    private bool _convertReady;
    private SeedDimension _convertTargetDim = SeedDimension.Nether;
    private int _convertX;
    private int _convertZ;
    private double _zoom = 100;

    private BitmapSource? _baseBitmap;
    private string _baseKey = "";

    private readonly List<(SeedStructure Structure, double Px, double Py)> _markers = [];
    private readonly List<string> _findIds = [];
    private readonly List<(string Name, int X, int Z)> _lastFindResults = [];
    private SeedDimension _lastFindDimension = SeedDimension.Overworld;
    private readonly Dictionary<string, FormattedText> _markTexts = new();
    private readonly Typeface _markTypeface = new(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal,
        FontWeights.Bold, FontStretches.Normal);

    private bool _dragging;
    private bool _dragMoved;
    private Point _dragStartMap;
    private double _dragCenterX;
    private double _dragCenterZ;
    private long _lastDragRenderTick;

    private double _hoverX;
    private double _hoverZ;
    private bool _hasHover;

    public PageToolsSeed()
    {
        InitializeComponent();

        ComboVersion.Items.Add(new MyComboBoxItem { Content = "Java 1.18+（含 1.18 - 26.x）" });
        ComboVersion.Items.Add(new MyComboBoxItem { Content = "Java 1.16.1 - 1.17.1" });
        ComboVersion.Items.Add(new MyComboBoxItem { Content = "Java 1.13 - 1.16.1" });
        ComboVersion.SelectedIndex = 0;

        ComboDimension.Items.Add(new MyComboBoxItem { Content = "主世界" });
        ComboDimension.Items.Add(new MyComboBoxItem { Content = "下界" });
        ComboDimension.Items.Add(new MyComboBoxItem { Content = "末地" });
        ComboDimension.SelectedIndex = 0;

        ComboConvertDir.Items.Add(new MyComboBoxItem { Content = "主世界 → 下界（÷8）" });
        ComboConvertDir.Items.Add(new MyComboBoxItem { Content = "下界 → 主世界（×8）" });
        ComboConvertDir.SelectedIndex = 0;

        _findIds.Add("spawn");
        ComboFind.Items.Add(new MyComboBoxItem { Content = "世界出生点" });
        _findIds.Add("slime");
        ComboFind.Items.Add(new MyComboBoxItem { Content = "史莱姆区块" });
        _findIds.Add("stronghold");
        ComboFind.Items.Add(new MyComboBoxItem { Content = "要塞" });
        foreach (var type in ModSeedMap.Structures)
        {
            _findIds.Add(type.Id);
            ComboFind.Items.Add(new MyComboBoxItem { Content = type.Name });
        }

        ComboFind.SelectedIndex = 7; // 默认查找村庄

        ComboVersion.SelectionChanged += (_, _) =>
        {
            if (_init) _Generate();
        };
        ComboDimension.SelectionChanged += (_, _) =>
        {
            if (!_init) return;
            _ApplyDimension();
            _RenderMap();
            _lastFindResults.Clear();
            LabFind.Text = "维度已切换，可重新点击「查找最近 5 个」。";
        };
        Loaded += (_, _) =>
        {
            if (_init) return;
            _init = true;
            _Generate();
        };
    }

    private long _EffectiveSeed => _seed + (ComboVersion.SelectedIndex switch
    {
        1 => unchecked((long)0x9E3779B97F4A7C15),
        2 => unchecked((long)0xD1B54A32D192ED03),
        _ => 0L
    });

    private static string _DimensionName(SeedDimension dim) => dim switch
    {
        SeedDimension.Nether => "下界",
        SeedDimension.End => "末地",
        _ => "主世界"
    };

    #region 生成与坐标

    private bool _TryReadSeed(out long seed, out string text)
    {
        text = TextSeed.Text;
        return ModSeedMap.TryParseSeed(text, out seed);
    }

    private void _ApplyDimension()
    {
        _dim = (SeedDimension)Math.Clamp(ComboDimension.SelectedIndex, 0, 2);
    }

    private bool _TryReadCenter()
    {
        if (int.TryParse(TextCenterX.Text.Trim(), out var x) && int.TryParse(TextCenterZ.Text.Trim(), out var z))
        {
            _centerX = x;
            _centerZ = z;
            return true;
        }

        HintService.Hint("中心坐标必须是整数。", HintType.Error);
        return false;
    }

    private void _Generate()
    {
        if (!_TryReadSeed(out var seed, out var raw))
        {
            HintService.Hint("请输入种子（数字或任意文本）。", HintType.Error);
            return;
        }

        _seed = seed;
        _hasSeed = true;
        _ApplyDimension();
        _TryReadCenter();
        _zoom = Math.Clamp(SliderZoom.Value, 25, 400);
        _UpdateScaleLabel();
        _RenderMap();
    }

    private void _UpdateScaleLabel()
    {
        var bpp = 100.0 / _zoom;
        LabScale.Text = $"约 {MapW * bpp:N0} × {MapH * bpp:N0} 方块可见（{_zoom:0}%）";
    }

    private void _UpdateCenterBoxes()
    {
        TextCenterX.Text = Math.Round(_centerX).ToString(CultureInfo.InvariantCulture);
        TextCenterZ.Text = Math.Round(_centerZ).ToString(CultureInfo.InvariantCulture);
    }

    private (double X, double Z) _MapToWorld(double mx, double my)
    {
        var bpp = 100.0 / _zoom;
        return (_centerX + (mx - MapW / 2.0) * bpp, _centerZ + (my - MapH / 2.0) * bpp);
    }

    private (double Px, double Py) _WorldToMap(double wx, double wz)
    {
        var bpp = 100.0 / _zoom;
        return ((wx - _centerX) / bpp + MapW / 2.0, (wz - _centerZ) / bpp + MapH / 2.0);
    }

    private static int FloorDiv(int a, int b)
    {
        var q = a / b;
        return a % b != 0 && (a ^ b) < 0 ? q - 1 : q;
    }

    private bool _IsCheckOn(string id) => id switch
    {
        "spawn" => CheckSpawn.Checked == true,
        "slime" => CheckSlime.Checked == true,
        "stronghold" => CheckStronghold.Checked == true,
        "village" => CheckVillage.Checked == true,
        "outpost" => CheckOutpost.Checked == true,
        "desert_temple" => CheckDesertTemple.Checked == true,
        "jungle_temple" => CheckJungleTemple.Checked == true,
        "witch_hut" => CheckWitchHut.Checked == true,
        "igloo" => CheckIgloo.Checked == true,
        "monument" => CheckMonument.Checked == true,
        "mansion" => CheckMansion.Checked == true,
        "ruined_portal" => CheckRuinedPortal.Checked == true,
        "ocean_ruins" => CheckOceanRuins.Checked == true,
        "shipwreck" => CheckShipwreck.Checked == true,
        "buried_treasure" => CheckBuriedTreasure.Checked == true,
        "nether_fortress" => CheckNetherFortress.Checked == true,
        "bastion" => CheckBastion.Checked == true,
        "end_city" => CheckEndCity.Checked == true,
        _ => false
    };

    #endregion

    #region 底图绘制

    private BitmapSource _GetBaseBitmap()
    {
        var key = $"{_seed}|{(int)_dim}|{_centerX:F2}|{_centerZ:F2}|{_zoom:F0}|{(CheckSlime.Checked == true ? 1 : 0)}";
        if (_baseBitmap is not null && key == _baseKey) return _baseBitmap;

        var bpp = 100.0 / _zoom;
        var pixels = new byte[MapW * MapH * 4];
        var halfW = MapW / 2.0;
        var halfH = MapH / 2.0;
        var seed = _seed;
        var dim = _dim;
        var cx = _centerX;
        var cz = _centerZ;

        // 2×2 像素采样：生物群系变化尺度远大于 2 像素，视觉上无损但快 4 倍
        for (var by = 0; by < MapH; by += 2)
        for (var bx = 0; bx < MapW; bx += 2)
        {
            var wx = cx + (bx + 1 - halfW) * bpp;
            var wz = cz + (by + 1 - halfH) * bpp;
            var biome = ModSeedMap.GetBiome(seed, dim, (int)Math.Floor(wx), (int)Math.Floor(wz));
            var color = biome.Color;
            byte r = (byte)((color >> 16) & 0xFF), g = (byte)((color >> 8) & 0xFF), b = (byte)(color & 0xFF);
            for (var dy = 0; dy < 2 && by + dy < MapH; dy++)
            for (var dx = 0; dx < 2 && bx + dx < MapW; dx++)
            {
                var index = ((by + dy) * MapW + bx + dx) * 4;
                pixels[index] = b;
                pixels[index + 1] = g;
                pixels[index + 2] = r;
                pixels[index + 3] = 255;
            }
        }

        // 史莱姆区块叠加（仅主世界）
        if (_dim == SeedDimension.Overworld && CheckSlime.Checked == true)
        {
            var minWx = cx - halfW * bpp;
            var maxWx = cx + halfW * bpp;
            var minWz = cz - halfH * bpp;
            var maxWz = cz + halfH * bpp;
            var minChunkX = FloorDiv((int)Math.Floor(minWx), 16);
            var maxChunkX = FloorDiv((int)Math.Ceiling(maxWx), 16);
            var minChunkZ = FloorDiv((int)Math.Floor(minWz), 16);
            var maxChunkZ = FloorDiv((int)Math.Ceiling(maxWz), 16);
            for (var chunkX = minChunkX; chunkX <= maxChunkX; chunkX++)
            for (var chunkZ = minChunkZ; chunkZ <= maxChunkZ; chunkZ++)
            {
                if (!ModSeedMap.IsSlimeChunk(seed, chunkX, chunkZ)) continue;
                var x0 = (int)Math.Floor((chunkX * 16.0 - cx) / bpp + halfW);
                var z0 = (int)Math.Floor((chunkZ * 16.0 - cz) / bpp + halfH);
                var x1 = (int)Math.Ceiling(((chunkX + 1) * 16.0 - cx) / bpp + halfW);
                var z1 = (int)Math.Ceiling(((chunkZ + 1) * 16.0 - cz) / bpp + halfH);
                x0 = Math.Max(0, x0);
                z0 = Math.Max(0, z0);
                x1 = Math.Min(MapW, x1);
                z1 = Math.Min(MapH, z1);
                for (var py = z0; py < z1; py++)
                for (var px = x0; px < x1; px++)
                {
                    var index = (py * MapW + px) * 4;
                    pixels[index] = (byte)(pixels[index] * 0.55 + 60 * 0.45);
                    pixels[index + 1] = (byte)(pixels[index + 1] * 0.55 + 220 * 0.45);
                    pixels[index + 2] = (byte)(pixels[index + 2] * 0.55 + 80 * 0.45);
                }
            }
        }

        var bitmap = BitmapSource.Create(MapW, MapH, 96, 96, PixelFormats.Bgra32, null, pixels, MapW * 4);
        bitmap.Freeze();
        _baseBitmap = bitmap;
        _baseKey = key;
        return bitmap;
    }

    private FormattedText _GetMarkText(string mark)
    {
        if (_markTexts.TryGetValue(mark, out var text)) return text;
        text = new FormattedText(mark, CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight, _markTypeface,
            9.5, Brushes.White, 1.0);
        _markTexts[mark] = text;
        return text;
    }

    private void _RenderMap()
    {
        if (!_hasSeed) return;
        try
        {
            var baseBitmap = _GetBaseBitmap();
            _markers.Clear();
            var effectiveSeed = _EffectiveSeed;
            var bpp = 100.0 / _zoom;
            var halfDiagonal = 0.5 * Math.Sqrt((double)MapW * MapW + (double)MapH * MapH) * bpp;

            void AddMarker(SeedStructure structure)
            {
                if (_markers.Count >= 900) return;
                var (px, py) = _WorldToMap(structure.X, structure.Z);
                if (px < -14 || px > MapW + 14 || py < -14 || py > MapH + 14) return;
                _markers.Add((structure, px, py));
            }

            if (CheckSpawn.Checked == true && _dim == SeedDimension.Overworld)
            {
                var (sx, sz) = ModSeedMap.GetSpawn(_seed);
                AddMarker(new SeedStructure("spawn", "世界出生点", "生", 0xFF2FA84F, sx, sz));
            }

            if (CheckStronghold.Checked == true && _dim == SeedDimension.Overworld)
                foreach (var p in ModSeedMap.GetStrongholds(effectiveSeed))
                    AddMarker(new SeedStructure("stronghold", "要塞", "要", 0xFF37C6B0, p.X, p.Z));

            foreach (var type in ModSeedMap.Structures)
            {
                if (!_IsCheckOn(type.Id)) continue;
                var list = ModSeedMap.GetStructures(effectiveSeed, type, _dim, (int)Math.Round(_centerX),
                    (int)Math.Round(_centerZ), (int)Math.Ceiling(halfDiagonal) + type.Region);
                foreach (var s in list) AddMarker(s);
            }

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawImage(baseBitmap, new Rect(0, 0, MapW, MapH));

                // 网格：每 256 / 512 格一条，坐标轴加粗
                var grid = bpp <= 2.2 ? 256 : bpp <= 4.5 ? 512 : 1024;
                var gridBrush = new SolidColorBrush(Color.FromArgb(52, 0, 0, 0));
                var axisBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255));
                var gridPen = new Pen(gridBrush, 1);
                var axisPen = new Pen(axisBrush, 1.5);
                var labelBrush = new SolidColorBrush(Color.FromArgb(210, 255, 255, 255));
                var labelBg = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0));

                var startX = FloorDiv((int)Math.Floor(_centerX - MapW / 2.0 * bpp), grid) * grid;
                for (var gx = startX; gx <= _centerX + MapW / 2.0 * bpp + grid; gx += grid)
                {
                    var (px, _) = _WorldToMap(gx, 0);
                    if (px < -1 || px > MapW + 1) continue;
                    dc.DrawLine(gx == 0 ? axisPen : gridPen, new Point(px, 0), new Point(px, MapH));
                    var label = new FormattedText(gx.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface("Consolas"), 10.5, labelBrush, 1.0);
                    dc.DrawRectangle(labelBg, null, new Rect(px + 2, 2, label.Width + 6, label.Height + 2));
                    dc.DrawText(label, new Point(px + 5, 3));
                }

                var startZ = FloorDiv((int)Math.Floor(_centerZ - MapH / 2.0 * bpp), grid) * grid;
                for (var gz = startZ; gz <= _centerZ + MapH / 2.0 * bpp + grid; gz += grid)
                {
                    var (_, py) = _WorldToMap(0, gz);
                    if (py < -1 || py > MapH + 1) continue;
                    dc.DrawLine(gz == 0 ? axisPen : gridPen, new Point(0, py), new Point(MapW, py));
                    var label = new FormattedText(gz.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface("Consolas"), 10.5, labelBrush, 1.0);
                    dc.DrawRectangle(labelBg, null, new Rect(2, py + 2, label.Width + 6, label.Height + 2));
                    dc.DrawText(label, new Point(5, py + 3));
                }

                // 结构标记
                var whitePen = new Pen(Brushes.White, 1.4);
                var shadowPen = new Pen(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), 2.6);
                foreach (var (structure, px, py) in _markers)
                {
                    var radius = structure.TypeId == "spawn" ? 11.0 : structure.TypeId == "stronghold" ? 10.0 : 9.0;
                    var center = new Point(px, py);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)), null, center, radius + 2.0, radius + 2.0);
                    var fill = new SolidColorBrush(Color.FromArgb(255, (byte)((structure.Color >> 16) & 0xFF),
                        (byte)((structure.Color >> 8) & 0xFF), (byte)(structure.Color & 0xFF)));
                    dc.DrawEllipse(fill, shadowPen, center, radius, radius);
                    dc.DrawEllipse(fill, whitePen, center, radius, radius);
                    var mark = _GetMarkText(structure.Mark);
                    dc.DrawText(mark, new Point(px - mark.Width / 2.0, py - mark.Height / 2.0 - 0.5));
                }
            }

            var rtb = new RenderTargetBitmap(MapW, MapH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            ImgMap.Source = rtb;

            var counts = _markers.GroupBy(m => m.Structure.Name).Select(g => $"{g.Key} {g.Count()}").ToList();
            var countText = counts.Count > 0 ? string.Join("，", counts) : "当前图层在该维度没有可显示的标记";
            LabMapInfo.Text =
                $"种子 {_seed}（{TextSeed.Text.Trim()}）　维度：{_DimensionName(_dim)}　中心：{Math.Round(_centerX)}, {Math.Round(_centerZ)}　缩放：{_zoom:0}%\n" +
                $"中心群系：{ModSeedMap.GetBiome(_seed, _dim, (int)Math.Floor(_centerX), (int)Math.Floor(_centerZ)).Name}　" +
                $"可见标记 {_markers.Count} 个：{countText}";
            LabMapHint.Text = "拖动平移 · 滚轮缩放 · 单击地图定位 · 悬停查看坐标、群系与标记";
            if (!_hasHover) LabHover.Text = "";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[SeedMap] 渲染失败", ModBase.LogLevel.Debug);
            LabMapInfo.Text = "渲染失败：" + ex.Message;
        }
    }

    #endregion

    #region 事件

    private void BtnGenerate_Click(object sender, MouseButtonEventArgs e)
    {
        _Generate();
    }

    private void SliderZoom_Change(object sender, bool user)
    {
        var value = Math.Clamp(SliderZoom.Value, 25, 400);
        if (value != SliderZoom.Value) SliderZoom.Value = value;
        _zoom = value;
        _UpdateScaleLabel();
        if (_init && _hasSeed) _RenderMap();
    }

    private void Feature_Change(object sender, bool user)
    {
        if (_init && _hasSeed) _RenderMap();
    }

    private void BtnLocate_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_TryReadSeed(out var seed, out _)) return;
        _seed = seed;
        _hasSeed = true;
        _ApplyDimension();
        if (!_TryReadCenter()) return;
        _RenderMap();
    }

    private void BtnSpawnCenter_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_TryReadSeed(out var seed, out _)) return;
        _seed = seed;
        _hasSeed = true;
        _ApplyDimension();
        var (sx, sz) = ModSeedMap.GetSpawn(seed);
        _centerX = sx;
        _centerZ = sz;
        _UpdateCenterBoxes();
        _RenderMap();
    }

    private void BtnChunkBase_Click(object sender, MouseButtonEventArgs e)
    {
        // 借鉴 HMCL 世界管理的一键跳转：把当前种子与中心坐标传给 Chunk Base，不替换或拦截原始地址
        var dimension = _dim switch
        {
            SeedDimension.Nether => "nether",
            SeedDimension.End => "end",
            _ => "overworld"
        };
        var url = $"https://www.chunkbase.com/apps/seed-map#seed={_seed}&dimension={dimension}&platform=java_1_21&x={Math.Round(_centerX)}&z={Math.Round(_centerZ)}";
        ModBase.OpenWebsite(url);
    }

    private void BtnCopyPos_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_hasHover)
        {
            HintService.Hint("请先把鼠标移到地图上。", HintType.Info);
            return;
        }

        var text = $"{(int)Math.Floor(_hoverX)} {(int)Math.Floor(_hoverZ)}";
        try
        {
            Clipboard.SetText(text);
            HintService.Hint($"已复制坐标：{text}", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[SeedMap] 复制坐标失败", ModBase.LogLevel.Debug);
        }
    }

    private Point _ToMapPoint(Point controlPoint)
    {
        var w = Math.Max(1, PanMap.ActualWidth);
        var h = Math.Max(1, PanMap.ActualHeight);
        return new Point(controlPoint.X / w * MapW, controlPoint.Y / h * MapH);
    }

    private void PanMap_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_hasSeed) return;
        _dragging = true;
        _dragMoved = false;
        _dragStartMap = _ToMapPoint(e.GetPosition(PanMap));
        _dragCenterX = _centerX;
        _dragCenterZ = _centerZ;
        PanMap.CaptureMouse();
    }

    private void PanMap_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_hasSeed) return;
        var mp = _ToMapPoint(e.GetPosition(PanMap));
        if (_dragging)
        {
            var bpp = 100.0 / _zoom;
            var dx = mp.X - _dragStartMap.X;
            var dy = mp.Y - _dragStartMap.Y;
            if (Math.Abs(dx) + Math.Abs(dy) > 4) _dragMoved = true;
            _centerX = _dragCenterX - dx * bpp;
            _centerZ = _dragCenterZ - dy * bpp;
            _UpdateCenterBoxes();
            var now = Environment.TickCount64;
            if (now - _lastDragRenderTick >= 90)
            {
                _lastDragRenderTick = now;
                _RenderMap();
            }

            return;
        }

        var (wx, wz) = _MapToWorld(mp.X, mp.Y);
        _hoverX = wx;
        _hoverZ = wz;
        _hasHover = true;
        var bx = (int)Math.Floor(wx);
        var bz = (int)Math.Floor(wz);
        var biome = ModSeedMap.GetBiome(_seed, _dim, bx, bz);
        var text = $"X {bx}  Z {bz}  ·  {biome.Name}";
        if (_dim == SeedDimension.Overworld && CheckSlime.Checked == true)
        {
            var chunkX = FloorDiv(bx, 16);
            var chunkZ = FloorDiv(bz, 16);
            if (ModSeedMap.IsSlimeChunk(_seed, chunkX, chunkZ))
                text += $"  ·  史莱姆区块 #{chunkX}, {chunkZ}";
        }

        // 最近标记（10 像素内）
        double best = 11 * 11;
        SeedStructure? nearest = null;
        foreach (var (structure, px, py) in _markers)
        {
            var d = (px - mp.X) * (px - mp.X) + (py - mp.Y) * (py - mp.Y);
            if (d >= best) continue;
            best = d;
            nearest = structure;
        }

        if (nearest is not null)
            text += $"  ·  [{nearest.Name}] X {nearest.X}  Z {nearest.Z}";
        LabHover.Text = text;
    }

    private void PanMap_MouseLeave(object sender, MouseEventArgs e)
    {
        _hasHover = false;
        LabHover.Text = "";
    }

    private void PanMap_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        PanMap.ReleaseMouseCapture();
        if (!_dragMoved)
        {
            var mp = _ToMapPoint(e.GetPosition(PanMap));
            var (wx, wz) = _MapToWorld(mp.X, mp.Y);
            _centerX = Math.Round(wx);
            _centerZ = Math.Round(wz);
            _UpdateCenterBoxes();
        }

        _RenderMap();
    }

    private void PanMap_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_hasSeed) return;
        var mp = _ToMapPoint(e.GetPosition(PanMap));
        var anchorX = _centerX + (mp.X - MapW / 2.0) * (100.0 / _zoom);
        var anchorZ = _centerZ + (mp.Y - MapH / 2.0) * (100.0 / _zoom);
        var target = (int)Math.Round(Math.Clamp(_zoom * (e.Delta > 0 ? 1.25 : 0.8), 25, 400));
        var newBpp = 100.0 / target;
        _centerX = anchorX - (mp.X - MapW / 2.0) * newBpp;
        _centerZ = anchorZ - (mp.Y - MapH / 2.0) * newBpp;
        _UpdateCenterBoxes();
        if (SliderZoom.Value == target)
        {
            _zoom = target;
            _UpdateScaleLabel();
            _RenderMap();
        }
        else
        {
            SliderZoom.Value = target; // 触发 SliderZoom_Change 完成缩放与渲染
        }

        e.Handled = true;
    }

    private void PanMap_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // 保持地图区域与底图 960:470 的宽高比一致，避免 Image 的 Stretch=Fill 把地图横向/纵向拉伸
        if (PanMap.ActualWidth < 50) return;
        var targetHeight = Math.Round(PanMap.ActualWidth * MapH / MapW);
        if (Math.Abs(PanMap.Height - targetHeight) > 0.5) PanMap.Height = targetHeight;
    }

    private void BtnFind_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_TryReadSeed(out var seed, out _))
        {
            HintService.Hint("请输入种子（数字或任意文本）。", HintType.Error);
            return;
        }

        _seed = seed;
        _hasSeed = true;
        _ApplyDimension();
        _TryReadCenter();
        var index = Math.Clamp(ComboFind.SelectedIndex, 0, _findIds.Count - 1);
        var id = _findIds[index];
        var targetName = ComboFind.Text;
        try
        {
            var findSeed = id is "slime" or "spawn" ? _seed : _EffectiveSeed;
            var results = ModSeedMap.FindNearest(findSeed, id, _dim, (int)Math.Round(_centerX), (int)Math.Round(_centerZ), 5);
            _lastFindResults.Clear();
            _lastFindDimension = _dim;
            if (results.Count == 0)
            {
                LabFind.Text = $"在{_DimensionName(_dim)}中没有找到「{targetName}」。该结构不生成于当前维度，或附近范围内不存在。";
                return;
            }

            foreach (var (s, _) in results)
                _lastFindResults.Add((s.Name, s.X, s.Z));

            var effectiveSeed = _EffectiveSeed;
            var lines = new List<string>
            {
                $"种子 {_seed} · {_DimensionName(_dim)} · 起点 X {Math.Round(_centerX)}  Z {Math.Round(_centerZ)} · 目标「{targetName}」"
            };
            for (var i = 0; i < results.Count; i++)
            {
                var (s, dist) = results[i];
                var extra = id == "slime" ? $"（区块 #{FloorDiv(s.X, 16)}, {FloorDiv(s.Z, 16)}）" : "";
                var netherHint = _dim == SeedDimension.Overworld
                    ? $"　下界对应 X {Math.Round(s.X / 8.0)}  Z {Math.Round(s.Z / 8.0)}"
                    : "";
                lines.Add($"{i + 1}. {s.Name}　X {s.X}　Z {s.Z}　距离 {dist:N0} 格{extra}{netherHint}");
            }

            LabFind.Text = string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[SeedMap] 查找最近结构失败", ModBase.LogLevel.Debug);
            LabFind.Text = "查找失败：" + ex.Message;
        }
    }

    private void BtnConvert_Click(object sender, MouseButtonEventArgs e)
    {
        _ConvertCoordinates();
    }

    private void BtnCopyConvert_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var text = (LabConvert.Text ?? "").Trim();
            if (text.Length == 0 || text.StartsWith("尚未", StringComparison.Ordinal) ||
                text.StartsWith("输入", StringComparison.Ordinal) || text.StartsWith("换算失败", StringComparison.Ordinal))
            {
                HintService.Hint("当前没有可复制的换算结果。", HintType.Info);
                return;
            }

            Clipboard.SetText(text);
            HintService.Hint("已复制坐标换算结果。", HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }

    private void _ConvertCoordinates()
    {
        if (!TryParseCoord(TextConvertX.Text, out var x) || !TryParseCoord(TextConvertZ.Text, out var z))
        {
            LabConvert.Text = "输入无效：X 与 Z 坐标必须是数字。";
            return;
        }

        var toNether = ComboConvertDir.SelectedIndex != 1;
        var from = toNether ? SeedDimension.Overworld : SeedDimension.Nether;
        var to = toNether ? SeedDimension.Nether : SeedDimension.Overworld;
        var (cx, cz) = ModSeedMap.ConvertCoordinates(x, z, from, to);
        var fromName = toNether ? "主世界" : "下界";
        var toName = toNether ? "下界" : "主世界";
        _convertReady = true;
        _convertTargetDim = to;
        _convertX = cx;
        _convertZ = cz;
        LabConvert.Text = $"{fromName} X {Math.Floor(x):0} Z {Math.Floor(z):0} → {toName} X {cx} Z {cz}";
    }

    private void BtnCopyFind_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var text = (LabFind.Text ?? "").Trim();
            if (text.Length == 0 || text.StartsWith("尚未", StringComparison.Ordinal) ||
                text.StartsWith("正在", StringComparison.Ordinal) || text.StartsWith("没有", StringComparison.Ordinal) ||
                text.StartsWith("查找失败", StringComparison.Ordinal))
            {
                HintService.Hint("当前没有可复制的查找结果，请先点击「查找最近 5 个」。", HintType.Info);
                return;
            }

            Clipboard.SetText(text);
            HintService.Hint("已复制结构查找结果。", HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnCopyFindTp_Click(object sender, MouseButtonEventArgs e)
    {
        if (_lastFindResults.Count == 0)
        {
            HintService.Hint("请先点击「查找最近 5 个」获取结构坐标。", HintType.Info);
            return;
        }

        try
        {
            var lines = _lastFindResults
                .Select(r => $"{r.Name}：{ModSeedMap.BuildTpCommand(r.X, r.Z, _lastFindDimension)}")
                .ToList();
            Clipboard.SetText(string.Join("\n", lines));
            HintService.Hint($"已复制 {lines.Count} 条结构传送命令。", HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnExportFind_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var text = (LabFind.Text ?? "").Trim();
            if (text.Length == 0 || text.StartsWith("尚未", StringComparison.Ordinal) ||
                text.StartsWith("正在", StringComparison.Ordinal) || text.StartsWith("没有", StringComparison.Ordinal) ||
                text.StartsWith("查找失败", StringComparison.Ordinal))
            {
                HintService.Hint("当前没有可导出的查找结果。", HintType.Info);
                return;
            }

            var path = SystemDialogs.SelectSaveFile("导出结构查找结果", "结构查找结果.txt",
                "文本文件 (*.txt)|*.txt", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            if (string.IsNullOrWhiteSpace(path)) return;
            if (!path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) path += ".txt";
            File.WriteAllText(path, text, new UTF8Encoding(true));
            HintService.Hint("已导出到：" + path, HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("导出失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnMeasureDistance_Click(object sender, MouseButtonEventArgs e)
    {
        if (!TryParseCoord(TextDistX1.Text, out var x1) || !TryParseCoord(TextDistZ1.Text, out var z1) ||
            !TryParseCoord(TextDistX2.Text, out var x2) || !TryParseCoord(TextDistZ2.Text, out var z2))
        {
            LabDistance.Text = "输入无效：四个坐标都必须是数字。";
            return;
        }

        var m = ModSeedMap.MeasureDistance(x1, z1, x2, z2);
        LabDistance.Text =
            $"起点 ({Math.Floor(x1):0}, {Math.Floor(z1):0}) → 终点 ({Math.Floor(x2):0}, {Math.Floor(z2):0})：" +
            $"直线 {m.Distance:0.##} 格，曼哈顿 {m.Manhattan:0.##} 格（ΔX {m.DeltaX:0.##}，ΔZ {m.DeltaZ:0.##}）";
    }

    private void BtnCopyDistance_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var text = (LabDistance.Text ?? "").Trim();
            if (text.Length == 0 || text.StartsWith("尚未", StringComparison.Ordinal) ||
                text.StartsWith("输入无效", StringComparison.Ordinal))
            {
                HintService.Hint("当前没有可复制的距离结果。", HintType.Info);
                return;
            }

            Clipboard.SetText(text);
            HintService.Hint("已复制距离计算结果。", HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnCopyTp_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_convertReady)
        {
            HintService.Hint("请先点击「换算坐标」。", HintType.Info);
            return;
        }

        try
        {
            var command = ModSeedMap.BuildTpCommand(_convertX, _convertZ, _convertTargetDim);
            Clipboard.SetText(command);
            HintService.Hint("已复制传送命令：" + command, HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }

    private static bool TryParseCoord(string? text, out double value)
    {
        text = (text ?? "").Trim();
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return true;
        return double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
    }

    #endregion
}
