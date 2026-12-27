using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PCL;

/// <summary>
///     存档三维预览：读取 region 文件生成地表高度图，支持主世界/下界/末地、旁观式飞行、俯瞰与旋转。
/// </summary>
public partial class PageToolsSaves
{
    private const int ViewW = 960;
    private const int ViewH = 520;

    private struct Quad
    {
        public Point P0, P1, P2, P3;
        public uint Color;
        public double Depth;
    }

    private bool _init;
    private SavePreviewMap? _map;
    private string? _worldPath;
    private string _instanceIndie = "";
    private readonly List<string> _worldPaths = [];
    private bool _hasData;
    private int _loadVersion;
    private int _currentDimension;

    // 视角
    private double _yaw = 45;
    private double _elev = 46;
    private double _zoom = 100;
    private double _camX;
    private double _camZ;
    private double _camYOffset;
    private double _baseY;

    // 交互
    private bool _suppress;
    private bool _refreshing;
    private bool _dragging;
    private bool _dragMoved;
    private Point _dragStart;
    private double _dragYaw;
    private double _dragElev;
    private long _lastDragRender;
    private readonly HashSet<Key> _keys = [];
    private readonly DispatcherTimer _flyTimer;

    private readonly Dictionary<uint, SolidColorBrush> _brushes = new();
    private readonly Dictionary<uint, Pen> _pens = new();
    private readonly List<Quad> _quads = [];

    public PageToolsSaves()
    {
        InitializeComponent();

        ComboDimension.Items.Add(new MyComboBoxItem { Content = "主世界" });
        ComboDimension.Items.Add(new MyComboBoxItem { Content = "下界" });
        ComboDimension.Items.Add(new MyComboBoxItem { Content = "末地" });
        ComboDimension.SelectedIndex = 0;

        _flyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _flyTimer.Tick += FlyTick;

        _init = true;
        ComboWorld.SelectionChanged += (_, _) =>
        {
            if (!_init || _refreshing || ComboWorld.SelectedIndex < 0 || ComboWorld.SelectedIndex >= _worldPaths.Count) return;
            _worldPath = _worldPaths[ComboWorld.SelectedIndex];
            _LoadCurrentDimension();
        };
        ComboDimension.SelectionChanged += (_, _) =>
        {
            if (!_init || _refreshing || _worldPath is null) return;
            _LoadCurrentDimension();
        };
        PanView.GotKeyboardFocus += (_, _) => _UpdateHint();
        PageEnter += () =>
        {
            _flyTimer.Start();
            _RefreshWorlds();
            if (_map is null && _worldPath is not null) _LoadCurrentDimension();
        };
        PageExit += () =>
        {
            _flyTimer.Stop();
            _keys.Clear();
        };
    }

    private void _UpdateHint()
    {
        LabHint.Text = PanView.IsKeyboardFocused
            ? "飞行控制已启用：WASD 平移 · 空格/Shift 升降 · Q/E 旋转 · Z/X 仰角 · V 俯瞰/三维 · 鼠标拖动旋转"
            : "点击画面启用键盘飞行（WASD 移动，空格/Shift 升降，Q/E 旋转，V 俯瞰）";
    }

    #region 载入

    private void _RefreshWorlds()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        var indie = instance?.PathIndie ?? "";
        if (indie != _instanceIndie)
        {
            _instanceIndie = indie;
            _worldPath = null;
            _map = null;
            _hasData = false;
            ImgView.Source = null;
        }

        _refreshing = true;
        _suppress = true;
        ComboWorld.Items.Clear();
        _worldPaths.Clear();
        if (instance is null)
        {
            _refreshing = false;
            _suppress = false;
            LabInstance.Text = "当前未选择实例，请先在启动页选择要预览的实例。";
            LabInfo.Text = "";
            LabStats.Text = "";
            return;
        }

        var worlds = SavePreviewMap.ListWorlds(indie);
        var selectedIndex = -1;
        foreach (var (name, path) in worlds)
        {
            _worldPaths.Add(path);
            ComboWorld.Items.Add(new MyComboBoxItem { Content = name });
            if (path == _worldPath) selectedIndex = _worldPaths.Count - 1;
        }

        if (selectedIndex < 0 && _worldPaths.Count > 0) selectedIndex = 0;
        if (selectedIndex >= 0)
        {
            ComboWorld.SelectedIndex = selectedIndex;
            _worldPath = _worldPaths[selectedIndex];
        }
        else
        {
            _worldPath = null;
        }

        _refreshing = false;
        _suppress = false;
        LabInstance.Text = $"当前实例：{instance.Name}　存档目录：{indie}saves";
        if (_worldPaths.Count == 0)
        {
            LabInfo.Text = "该实例的 saves 目录下没有找到存档（需要包含 level.dat）。";
            LabStats.Text = "";
            ImgView.Source = null;
            _hasData = false;
        }
    }

    private async void _LoadCurrentDimension()
    {
        if (_worldPath is null) return;
        var version = ++_loadVersion;
        var dimIndex = Math.Clamp(ComboDimension.SelectedIndex, 0, 2);
        _currentDimension = dimIndex;
        var world = _worldPath;
        LabInfo.Text = "正在读取存档区域文件……";
        LabHint.Text = "正在生成地形预览……";
        _hasData = false;
        try
        {
            var map = await Task.Run(() => SavePreviewMap.Load(world, (SeedDimension)dimIndex));
            if (version != _loadVersion) return;
            _map = map;
            _hasData = true;
            _ResetCamera();
            _RenderFull();
            _UpdateInfo();
        }
        catch (Exception ex)
        {
            if (version != _loadVersion) return;
            _map = null;
            _hasData = false;
            ImgView.Source = null;
            LabInfo.Text = "无法预览该维度：" + ex.Message;
            LabStats.Text = "";
            LabHint.Text = "点击「加载预览」重试，或切换到其他维度。";
            ModBase.Log(ex, "[SavePreview] 加载存档预览失败", ModBase.LogLevel.Debug);
        }
    }

    private void _ResetCamera()
    {
        if (_map is null) return;
        _yaw = 45;
        _elev = 46;
        _zoom = 100;
        _camX = _map.CenterX;
        _camZ = _map.CenterZ;
        _camYOffset = 0;
        _baseY = (_map.MinY + _map.MaxY) / 2.0;
        _suppress = true;
        SliderZoom.Value = 100;
        SliderElev.Value = 46;
        SliderHeight.Value = 100;
        _suppress = false;
    }

    private void _UpdateInfo()
    {
        if (_map is null) return;
        LabInfo.Text =
            $"存档：{_map.WorldName}　版本：{_map.VersionName}　种子：{_map.Seed}　出生点：{_map.SpawnX}, {_map.SpawnZ}　维度：{_map.DimensionName}\n" +
            $"已读取区块 {_map.LoadedChunks} 个，有效地表列 {_map.ValidColumns} 列，高度范围 Y {_map.MinY} ~ {_map.MaxY}（预览范围 {_map.Cols * _map.Step} × {_map.Rows * _map.Step} 方块）";
        var top = _map.TopCounts.Take(12).ToList();
        var lines = new List<string> { "地表方块统计（按列数，前 12 名）：" };
        for (var i = 0; i < top.Count; i++)
        {
            var percent = _map.ValidColumns > 0 ? top[i].Value * 100.0 / _map.ValidColumns : 0;
            lines.Add($"{i + 1,2}. {top[i].Key,-28} {top[i].Value,5} 列  {percent,5:0.0}%");
        }

        LabStats.Text = string.Join("\n", lines);
    }

    #endregion

    #region 投影与渲染

    private double _Scale => 2.8 * _zoom / 100.0;

    private Point _Project(double worldX, double worldZ, double worldY, out double depth)
    {
        var dx = worldX - _camX;
        var dz = worldZ - _camZ;
        var dy = worldY - (_baseY + _camYOffset);
        var yaw = _yaw * Math.PI / 180.0;
        var elev = _elev * Math.PI / 180.0;
        var cosYaw = Math.Cos(yaw);
        var sinYaw = Math.Sin(yaw);
        var rx = dx * cosYaw - dz * sinYaw;
        var rz = dx * sinYaw + dz * cosYaw;
        var cosElev = Math.Cos(elev);
        var sinElev = Math.Sin(elev);
        var sy = -rz * cosElev - dy * sinElev;
        depth = rz * sinElev - dy * cosElev;
        var scale = _Scale;
        return new Point(ViewW / 2.0 + rx * scale, ViewH / 2.0 + sy * scale);
    }

    private static uint _Shade(uint argb, double brightness)
    {
        var r = (byte)Math.Clamp((int)Math.Round(((argb >> 16) & 0xFF) * brightness), 0, 255);
        var g = (byte)Math.Clamp((int)Math.Round(((argb >> 8) & 0xFF) * brightness), 0, 255);
        var b = (byte)Math.Clamp((int)Math.Round((argb & 0xFF) * brightness), 0, 255);
        return 0xFF000000u | ((uint)r << 16) | ((uint)g << 8) | b;
    }

    private SolidColorBrush _GetBrush(uint color)
    {
        if (_brushes.TryGetValue(color, out var brush)) return brush;
        brush = new SolidColorBrush(Color.FromArgb(255, (byte)((color >> 16) & 0xFF), (byte)((color >> 8) & 0xFF), (byte)(color & 0xFF)));
        brush.Freeze();
        _brushes[color] = brush;
        return brush;
    }

    private Pen _GetPen(uint color)
    {
        if (_pens.TryGetValue(color, out var pen)) return pen;
        pen = new Pen(_GetBrush(color), 0.85);
        pen.Freeze();
        _pens[color] = pen;
        return pen;
    }

    private void _RenderFull()
    {
        if (_map is null || !_hasData) return;
        var map = _map;
        var step = map.Step;
        var scale = _Scale;
        _quads.Clear();

        // 预计算整张网格的屏幕投影，避免同一顶点重复三角函数运算
        var projW = map.Cols;
        var projH = map.Rows;
        var pts = new Point[projW * projH];
        var depths = new double[projW * projH];
        for (var r = 0; r < projH; r++)
        for (var c = 0; c < projW; c++)
        {
            var y = map.TopY[r, c];
            if (y == int.MinValue) y = map.MinY;
            var wx = map.OriginX + c * step;
            var wz = map.OriginZ + r * step;
            pts[r * projW + c] = _Project(wx, wz, y, out depths[r * projW + c]);
        }

        var margin = 40.0;
        for (var r = 0; r < map.Rows - 1; r++)
        for (var c = 0; c < map.Cols - 1; c++)
        {
            var id = map.TopBlock[r, c];
            if (id < 0 || id >= map.Names.Count) continue;
            var p0 = pts[r * projW + c];
            var p1 = pts[r * projW + c + 1];
            var p2 = pts[(r + 1) * projW + c + 1];
            var p3 = pts[(r + 1) * projW + c];

            // 视口裁剪
            var minX = Math.Min(Math.Min(p0.X, p1.X), Math.Min(p2.X, p3.X));
            var maxX = Math.Max(Math.Max(p0.X, p1.X), Math.Max(p2.X, p3.X));
            var minY = Math.Min(Math.Min(p0.Y, p1.Y), Math.Min(p2.Y, p3.Y));
            var maxY = Math.Max(Math.Max(p0.Y, p1.Y), Math.Max(p2.Y, p3.Y));
            if (maxX < -margin || minX > ViewW + margin || maxY < -margin || minY > ViewH + margin) continue;

            var h00 = map.TopY[r, c];
            var h10 = map.TopY[r, c + 1];
            var h01 = map.TopY[r + 1, c];
            if (h10 == int.MinValue) h10 = h00;
            if (h01 == int.MinValue) h01 = h00;
            var lift = ((h10 - h00) + (h01 - h00)) * 0.028;
            var brightness = Math.Clamp(0.92 + lift, 0.52, 1.22);
            var color = _Shade(SchematicVolume.GetColorArgb(map.Names[id]), brightness);
            var depth = (depths[r * projW + c] + depths[r * projW + c + 1] +
                         depths[(r + 1) * projW + c + 1] + depths[(r + 1) * projW + c]) * 0.25;
            _quads.Add(new Quad { P0 = p0, P1 = p1, P2 = p2, P3 = p3, Color = color, Depth = depth });
        }

        _quads.Sort((a, b) => b.Depth.CompareTo(a.Depth));

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            // 天空/虚空背景
            var bg = new LinearGradientBrush(
                Color.FromArgb(255, 24, 30, 44), Color.FromArgb(255, 12, 16, 24), 90);
            bg.Freeze();
            dc.DrawRectangle(bg, null, new Rect(0, 0, ViewW, ViewH));

            foreach (var quad in _quads)
            {
                var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
                using (var ctx = geometry.Open())
                {
                    ctx.BeginFigure(quad.P0, true, true);
                    ctx.LineTo(quad.P1, true, false);
                    ctx.LineTo(quad.P2, true, false);
                    ctx.LineTo(quad.P3, true, false);
                }

                geometry.Freeze();
                dc.DrawGeometry(_GetBrush(quad.Color), _GetPen(quad.Color), geometry);
            }

            // 中心准星，便于飞行定位
            var crossPen = new Pen(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), 1.2);
            dc.DrawLine(crossPen, new Point(ViewW / 2.0 - 8, ViewH / 2.0), new Point(ViewW / 2.0 + 8, ViewH / 2.0));
            dc.DrawLine(crossPen, new Point(ViewW / 2.0, ViewH / 2.0 - 8), new Point(ViewW / 2.0, ViewH / 2.0 + 8));
        }

        var rtb = new RenderTargetBitmap(ViewW, ViewH, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        ImgView.Source = rtb;
        _UpdateViewLabels();
    }

    private void _UpdateViewLabels()
    {
        var camY = _baseY + _camYOffset;
        LabViewInfo.Text = $"相机 X {_camX:0}  Y {camY:0}  Z {_camZ:0}  ·  朝向 {_yaw % 360:0}°  仰角 {_elev:0}°  缩放 {_zoom:0}%  ·  图元 {_quads.Count}";
        LabAngle.Text = $"朝向 {_yaw % 360:0}° / 仰角 {_elev:0}°";
    }

    #endregion

    #region 控件事件

    private void BtnRefresh_Click(object sender, MouseButtonEventArgs e)
    {
        _RefreshWorlds();
        if (_worldPath is not null) _LoadCurrentDimension();
    }

    private void BtnLoad_Click(object sender, MouseButtonEventArgs e)
    {
        if (_worldPath is null)
        {
            HintService.Hint("没有可预览的存档。", HintType.Error);
            return;
        }

        _LoadCurrentDimension();
    }

    private void BtnMode3D_Click(object sender, MouseButtonEventArgs e)
    {
        _elev = 46;
        _suppress = true;
        SliderElev.Value = 46;
        _suppress = false;
        if (_hasData) _RenderFull();
    }

    private void BtnModeTop_Click(object sender, MouseButtonEventArgs e)
    {
        _elev = 90;
        _yaw = 0;
        _suppress = true;
        SliderElev.Value = 90;
        _suppress = false;
        if (_hasData) _RenderFull();
    }

    private void BtnReset_Click(object sender, MouseButtonEventArgs e)
    {
        _ResetCamera();
        if (_hasData) _RenderFull();
    }

    private void SliderZoom_Change(object sender, bool user)
    {
        _zoom = Math.Clamp(SliderZoom.Value, 40, 200);
        if (!_suppress && _hasData) _RenderFull();
    }

    private void SliderElev_Change(object sender, bool user)
    {
        _elev = Math.Clamp(SliderElev.Value, 10, 90);
        if (!_suppress && _hasData) _RenderFull();
    }

    private void SliderHeight_Change(object sender, bool user)
    {
        _camYOffset = (Math.Clamp(SliderHeight.Value, 0, 200) - 100) * 0.8;
        if (!_suppress && _hasData) _RenderFull();
    }

    private Point _ToViewPoint(Point controlPoint)
    {
        var w = Math.Max(1, PanView.ActualWidth);
        var h = Math.Max(1, PanView.ActualHeight);
        return new Point(controlPoint.X / w * ViewW, controlPoint.Y / h * ViewH);
    }

    private void PanView_MouseDown(object sender, MouseButtonEventArgs e)
    {
        PanView.Focus();
        Keyboard.Focus(PanView);
        _UpdateHint();
        if (!_hasData) return;
        _dragging = true;
        _dragMoved = false;
        _dragStart = _ToViewPoint(e.GetPosition(PanView));
        _dragYaw = _yaw;
        _dragElev = _elev;
        PanView.CaptureMouse();
    }

    private void PanView_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging || !_hasData) return;
        var p = _ToViewPoint(e.GetPosition(PanView));
        var dx = p.X - _dragStart.X;
        var dy = p.Y - _dragStart.Y;
        if (Math.Abs(dx) + Math.Abs(dy) > 3) _dragMoved = true;
        if (!_dragMoved) return;
        _yaw = _dragYaw + dx * 0.35;
        _elev = Math.Clamp(_dragElev + dy * 0.22, 10, 90);
        _suppress = true;
        SliderElev.Value = (int)Math.Round(_elev);
        _suppress = false;
        var now = Environment.TickCount64;
        if (now - _lastDragRender >= 55)
        {
            _lastDragRender = now;
            _RenderFull();
        }
    }

    private void PanView_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        PanView.ReleaseMouseCapture();
        if (_hasData) _RenderFull();
    }

    private void PanView_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_hasData) return;
        var target = (int)Math.Clamp(_zoom + (e.Delta > 0 ? 10 : -10), 40, 200);
        SliderZoom.Value = target; // 触发 SliderZoom_Change 渲染
        e.Handled = true;
    }

    #endregion

    #region 旁观式飞行

    private void PanView_KeyDown(object sender, KeyEventArgs e)
    {
        if (!_hasData) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        switch (key)
        {
            case Key.W:
            case Key.A:
            case Key.S:
            case Key.D:
            case Key.Space:
            case Key.LeftShift:
            case Key.RightShift:
            case Key.LeftCtrl:
            case Key.RightCtrl:
            case Key.Q:
            case Key.E:
            case Key.Z:
            case Key.X:
                _keys.Add(key);
                e.Handled = true;
                break;
            case Key.V:
                _elev = _elev >= 80 ? 46 : 90;
                if (_elev == 90) _yaw = 0;
                _suppress = true;
                SliderElev.Value = (int)Math.Round(_elev);
                _suppress = false;
                _RenderFull();
                e.Handled = true;
                break;
        }
    }

    private void PanView_KeyUp(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        _keys.Remove(key);
    }

    private void PanView_LostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        _keys.Clear();
        _UpdateHint();
    }

    private void FlyTick(object? sender, EventArgs e)
    {
        if (!_hasData || _map is null || _keys.Count == 0 || !PanView.IsKeyboardFocused) return;
        var dt = 0.033;
        var boost = _keys.Contains(Key.LeftCtrl) || _keys.Contains(Key.RightCtrl) ? 3.0 : 1.0;
        var speed = 26.0 * boost * dt;
        var yaw = _yaw * Math.PI / 180.0;
        var forwardX = -Math.Sin(yaw);
        var forwardZ = -Math.Cos(yaw);
        var rightX = Math.Cos(yaw);
        var rightZ = -Math.Sin(yaw);
        var moveX = 0.0;
        var moveZ = 0.0;
        if (_keys.Contains(Key.W))
        {
            moveX += forwardX * speed;
            moveZ += forwardZ * speed;
        }

        if (_keys.Contains(Key.S))
        {
            moveX -= forwardX * speed;
            moveZ -= forwardZ * speed;
        }

        if (_keys.Contains(Key.D))
        {
            moveX += rightX * speed;
            moveZ += rightZ * speed;
        }

        if (_keys.Contains(Key.A))
        {
            moveX -= rightX * speed;
            moveZ -= rightZ * speed;
        }

        var changed = false;
        if (Math.Abs(moveX) > 0.0001 || Math.Abs(moveZ) > 0.0001)
        {
            _camX += moveX;
            _camZ += moveZ;
            changed = true;
        }

        if (_keys.Contains(Key.Space))
        {
            _camYOffset = Math.Min(240, _camYOffset + speed * 0.8);
            changed = true;
        }

        if (_keys.Contains(Key.LeftShift) || _keys.Contains(Key.RightShift))
        {
            _camYOffset = Math.Max(-120, _camYOffset - speed * 0.8);
            changed = true;
        }

        var rotateSpeed = 80.0 * boost * dt;
        if (_keys.Contains(Key.Q))
        {
            _yaw -= rotateSpeed;
            changed = true;
        }

        if (_keys.Contains(Key.E))
        {
            _yaw += rotateSpeed;
            changed = true;
        }

        if (_keys.Contains(Key.Z))
        {
            _elev = Math.Max(10, _elev - 40 * dt);
            changed = true;
        }

        if (_keys.Contains(Key.X))
        {
            _elev = Math.Min(90, _elev + 40 * dt);
            changed = true;
        }

        if (!changed) return;
        _suppress = true;
        SliderHeight.Value = Math.Clamp((int)Math.Round(_camYOffset / 0.8 + 100), 0, 200);
        SliderElev.Value = Math.Clamp((int)Math.Round(_elev), 10, 90);
        _suppress = false;
        _RenderFull();
    }

    #endregion
}
