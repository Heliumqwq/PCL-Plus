using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PCL;

/// <summary>
///     模组依赖思维导图：分析当前实例 mods 目录，并以原生 WPF 矢量控件绘制依赖树，列出冲突与缺失。
///     使用 PCL 主题画刷与原生文本渲染，任意 DPI 下保持清晰，风格与启动器卡片一致。
/// </summary>
public partial class PageToolsModMap
{
    private ModGraphResult? _result;
    private bool _analyzing;
    private bool _init;
    private int _version;
    private double _mapScale = 1d;

    public PageToolsModMap()
    {
        InitializeComponent();
        _init = true;
        CanvasMindMap.MouseLeftButtonDown += CanvasMindMap_MouseLeftButtonDown;
        CanvasMindMap.MouseMove += CanvasMindMap_MouseMove;
        CanvasMindMap.MouseLeftButtonUp += CanvasMindMap_MouseLeftButtonUp;
        CanvasMindMap.LostMouseCapture += CanvasMindMap_LostMouseCapture;
        PageEnter += () => _Analyze();
    }

    private void _Analyze()
    {
        if (_analyzing) return;
        var instance = ModInstanceList.McMcInstanceSelected;
        if (instance is null)
        {
            LabInstance.Text = "当前未选择实例，请先在启动页选择要分析的实例。";
            LabMapEmpty.Text = "没有可分析的实例。";
            LabMapEmpty.Visibility = Visibility.Visible;
            CanvasMindMap.Children.Clear();
            return;
        }

        var folder = instance.PathIndie + @"mods\";
        LabInstance.Text = $"当前实例：{instance.Name}　mods 目录：{folder}";
        if (!System.IO.Directory.Exists(folder))
        {
            LabSummary.Text = "该实例没有 mods 目录，无法分析模组依赖。";
            LabIssues.Text = "";
            LabMods.Text = "";
            CanvasMindMap.Children.Clear();
            LabMapEmpty.Text = "该实例没有 mods 目录。";
            LabMapEmpty.Visibility = Visibility.Visible;
            return;
        }

        _analyzing = true;
        BtnAnalyze.IsEnabled = false;
        LabSummary.Text = "正在解析模组元数据并生成思维导图……（模组较多时需要几秒）";
        LabMapEmpty.Text = "正在生成思维导图……";
        LabMapEmpty.Visibility = Visibility.Visible;
        var includeOptional = CheckOptional.Checked == true;
        var version = ++_version;
        Task.Run(() =>
        {
            try
            {
                var result = ModModGraph.Analyze(folder, includeOptional);
                ModBase.RunInUi(() =>
                {
                    if (version != _version) return;
                    _Apply(result);
                });
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[ModMap] 分析模组依赖失败", ModBase.LogLevel.Debug);
                ModBase.RunInUi(() =>
                {
                    if (version != _version) return;
                    _analyzing = false;
                    BtnAnalyze.IsEnabled = true;
                    LabMapEmpty.Text = "分析失败：" + ex.Message;
                    LabMapEmpty.Visibility = Visibility.Visible;
                    LabSummary.Text = "分析失败，请查看日志。";
                });
            }
        });
    }

    private void _Apply(ModGraphResult result)
    {
        _result = result;
        _analyzing = false;
        BtnAnalyze.IsEnabled = true;

        LabSummary.Text =
            $"模组 {result.ModCount} 个（jar 文件 {result.JarCount} 个）　依赖边 {result.EdgeCount} 条　导图节点 {result.InstanceCount} 个\n" +
            $"缺少前置 {result.MissingCount} 个　冲突 / 重复 {result.ConflictCount} 项　检查提示 {result.Issues.Count} 条";
        LabMapEmpty.Visibility = Visibility.Collapsed;
        _BuildMindMap(result);

        if (result.Issues.Count == 0)
        {
            LabIssues.Text = "未发现依赖缺失、重复 ModID 或已知模组冲突。";
        }
        else
        {
            var builder = new StringBuilder();
            foreach (var issue in result.Issues)
            {
                builder.AppendLine($"[{issue.Severity}] {issue.Kind}：{issue.Message}");
                if (issue.Mods.Count > 0)
                    builder.AppendLine($"    涉及文件：{string.Join("；", issue.Mods)}");
            }

            LabIssues.Text = builder.ToString().TrimEnd();
        }

        var mods = result.Mods
            .OrderByDescending(m => m.HasConflict || m.HasMissingDep || m.IsDuplicate)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).Take(160).ToList();
        var modLines = new List<string>();
        foreach (var m in mods)
        {
            var flags = "";
            if (m.IsDuplicate) flags += " [重复]";
            if (m.HasConflict) flags += " [冲突]";
            if (m.HasMissingDep) flags += " [缺前置]";
            modLines.Add($"· {m.Name} ({m.Id}) v{(string.IsNullOrEmpty(m.Version) ? "?" : m.Version)} [{m.Loader}]{flags}  ← {m.FileName}");
        }

        if (result.Mods.Count > mods.Count)
            modLines.Add($"……其余 {result.Mods.Count - mods.Count} 个模组未在此列出（复制检查报告可获取全部未列出项之外的统计）。");
        LabMods.Text = modLines.Count > 0 ? string.Join("\n", modLines) : "没有识别到模组。";
    }

    private string _BuildReport()
    {
        if (_result is null) return "尚未分析。";
        var r = _result;
        var sb = new StringBuilder();
        sb.AppendLine("PCL+ 模组依赖检查报告");
        sb.AppendLine($"生成时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"mods 目录：{r.ModsFolder}");
        sb.AppendLine($"jar 文件 {r.JarCount} 个，识别模组 {r.ModCount} 个，依赖边 {r.EdgeCount} 条，缺失前置 {r.MissingCount} 个，冲突/重复 {r.ConflictCount} 项");
        sb.AppendLine();
        sb.AppendLine("== 检查结果 ==");
        if (r.Issues.Count == 0) sb.AppendLine("未发现依赖缺失、重复 ModID 或已知模组冲突。");
        foreach (var issue in r.Issues)
        {
            sb.AppendLine($"[{issue.Severity}] {issue.Kind}：{issue.Message}");
            if (issue.Mods.Count > 0) sb.AppendLine($"    涉及文件：{string.Join("；", issue.Mods)}");
        }

        sb.AppendLine();
        sb.AppendLine("== 模组清单 ==");
        foreach (var m in r.Mods)
        {
            var flags = "";
            if (m.IsDuplicate) flags += " [重复]";
            if (m.HasConflict) flags += " [冲突]";
            if (m.HasMissingDep) flags += " [缺前置]";
            sb.AppendLine($"- {m.Name} ({m.Id}) v{(string.IsNullOrEmpty(m.Version) ? "?" : m.Version)} [{m.Loader}]{flags} <- {m.FileName}");
            if (m.Required.Count > 0) sb.AppendLine($"    必需：{string.Join(", ", m.Required)}");
            if (m.Optional.Count > 0) sb.AppendLine($"    可选：{string.Join(", ", m.Optional)}");
        }

        return sb.ToString();
    }

    private void BtnAnalyze_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _Analyze();
    }

    private void CheckOptional_Change(object sender, bool user)
    {
        if (_init) _Analyze();
    }

    private void BtnCopyIssues_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            Clipboard.SetText(_BuildReport());
            HintService.Hint("已复制模组依赖检查报告。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[ModMap] 复制报告失败", ModBase.LogLevel.Debug);
        }
    }

    #region 矢量思维导图

    private sealed class MapEdge
    {
        public required System.Windows.Shapes.Path Path { get; init; }
        public required Border From { get; init; }
        public required Border To { get; init; }
    }

    private const double CenterWidth = 184;
    private const double CenterHeight = 58;

    private readonly Dictionary<ModTreeItem, Border> _nodeBorders = new();
    private readonly Dictionary<Border, List<Border>> _nodeBadges = new();
    private readonly List<MapEdge> _mapEdges = new();

    private Border? _dragBorder;
    private Point _dragStart;
    private double _dragOriginLeft;
    private double _dragOriginTop;
    private bool _dragMoved;
    private bool _panning;
    private Point _panStart;
    private double _panOriginH;
    private double _panOriginV;

    private static SolidColorBrush _FreezeBrush(uint argb)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)((argb >> 24) & 0xFF), (byte)((argb >> 16) & 0xFF),
            (byte)((argb >> 8) & 0xFF), (byte)(argb & 0xFF)));
        brush.Freeze();
        return brush;
    }

    private static PathGeometry _BuildEdgeGeometry(Point p0, Point p3)
    {
        var growRight = p3.X >= p0.X;
        var offset = Math.Max(40, Math.Abs(p3.X - p0.X) * 0.45);
        var c1 = new Point(growRight ? p0.X + offset : p0.X - offset, p0.Y);
        var c2 = new Point(growRight ? p3.X - offset : p3.X + offset, p3.Y);
        var figure = new PathFigure { StartPoint = p0, IsClosed = false, IsFilled = false };
        figure.Segments.Add(new BezierSegment(c1, c2, p3, true));
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return geometry;
    }

    private static System.Windows.Shapes.Path _CreateEdgePath(uint branchColor, double thickness, bool dashed,
        bool missing)
    {
        var path = new System.Windows.Shapes.Path
        {
            StrokeThickness = thickness,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            IsHitTestVisible = false
        };
        if (missing)
        {
            path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "ColorBrushError");
            path.Opacity = 0.8;
        }
        else if (dashed)
        {
            path.Stroke = _FreezeBrush(0xCC8C95A8);
        }
        else
        {
            path.Stroke = _FreezeBrush((branchColor & 0x00FFFFFFu) | 0xCC000000u);
        }

        if (dashed || missing) path.StrokeDashArray = new DoubleCollection { 4, 3 };
        return path;
    }

    private static double _ElementWidth(FrameworkElement element) =>
        double.IsNaN(element.Width) ? element.ActualWidth : element.Width;

    private static double _ElementHeight(FrameworkElement element) =>
        double.IsNaN(element.Height) ? element.ActualHeight : element.Height;

    private static (Point Start, Point End) _EdgePoints(Border from, Border to)
    {
        var fx = Canvas.GetLeft(from);
        var fy = Canvas.GetTop(from);
        var tx = Canvas.GetLeft(to);
        var ty = Canvas.GetTop(to);
        if (double.IsNaN(fx)) fx = 0d;
        if (double.IsNaN(fy)) fy = 0d;
        if (double.IsNaN(tx)) tx = 0d;
        if (double.IsNaN(ty)) ty = 0d;
        var fw = _ElementWidth(from);
        var fh = _ElementHeight(from);
        var tw = _ElementWidth(to);
        var th = _ElementHeight(to);
        // 根据两端节点当前相对位置动态选取连接边：右侧节点连左缘，左侧节点连右缘，保证拖动后连线仍准确衔接
        if (tx + tw / 2d >= fx + fw / 2d)
            return (new Point(fx + fw, fy + fh / 2d), new Point(tx, ty + th / 2d));
        return (new Point(fx, fy + fh / 2d), new Point(tx + tw, ty + th / 2d));
    }

    private static void _UpdateEdge(MapEdge edge)
    {
        var (start, end) = _EdgePoints(edge.From, edge.To);
        edge.Path.Data = _BuildEdgeGeometry(start, end);
    }

    private void _AddEdge(Border from, Border to, uint branchColor, double thickness, bool dashed, bool missing)
    {
        var path = _CreateEdgePath(branchColor, thickness, dashed, missing);
        var edge = new MapEdge { Path = path, From = from, To = to };
        _mapEdges.Add(edge);
        _UpdateEdge(edge);
        // 插入到最底层，保证连线始终绘制在节点卡片下方
        CanvasMindMap.Children.Insert(0, path);
    }

    private void _RefreshEdges()
    {
        foreach (var edge in _mapEdges) _UpdateEdge(edge);
    }

    private static Border _CreateBadge(string text, string brushKey)
    {
        var badge = new Border
        {
            Width = 15,
            Height = 15,
            CornerRadius = new CornerRadius(8),
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        badge.SetResourceReference(Border.BackgroundProperty, brushKey);
        return badge;
    }

    private Border _AddNode(Canvas canvas, ModTreeItem item, bool isRoot, double ox, double oy)
    {
        var x = item.X + ox;
        var y = item.Y + oy;
        var accent = item.BranchColor;
        var border = new Border
        {
            Width = ModModGraph.BoxW,
            Height = ModModGraph.BoxH,
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(isRoot ? 1.8 : 1.2),
            SnapsToDevicePixels = true,
            Cursor = Cursors.SizeAll,
            Tag = item.Name
        };
        border.SetResourceReference(Border.BackgroundProperty, isRoot ? "ColorBrush7" : "ColorBrushBg1");
        if (item.IsMissing)
            border.SetResourceReference(Border.BorderBrushProperty, "ColorBrushError");
        else if (item.HasConflict || item.IsDuplicate)
            border.SetResourceReference(Border.BorderBrushProperty, "ColorBrushWarn");
        else
            border.BorderBrush = _FreezeBrush((accent & 0x00FFFFFFu) | (isRoot ? 0xFF000000u : 0xB8000000u));
        border.MouseLeftButtonDown += Node_MouseLeftButtonDown;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var bar = new Border
        {
            Width = 4,
            Height = 16,
            CornerRadius = new CornerRadius(2),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        if (item.IsMissing)
            bar.SetResourceReference(Border.BackgroundProperty, "ColorBrushError");
        else if (item.IsOptionalEdge)
            bar.SetResourceReference(Border.BackgroundProperty, "ColorBrushGray2");
        else
            bar.Background = _FreezeBrush(accent);
        Grid.SetColumn(bar, 0);
        grid.Children.Add(bar);

        var label = item.Name + (item.IsMissing ? "（缺失）" : "");
        var nameText = new TextBlock
        {
            Text = label,
            FontSize = 12.5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 4, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            IsHitTestVisible = false
        };
        if (isRoot) nameText.FontWeight = FontWeights.Bold;
        if (item.IsMissing)
            nameText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushError");
        else
            nameText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1");
        Grid.SetColumn(nameText, 1);
        grid.Children.Add(nameText);

        var side = item.IsMissing
            ? ""
            : item.IsOptionalEdge
                ? "可选"
                : string.IsNullOrEmpty(item.Version)
                    ? ""
                    : "v" + item.Version;
        if (side.Length > 0)
        {
            var sideText = new TextBlock
            {
                Text = side,
                FontSize = 10.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
                MaxWidth = 56,
                TextTrimming = TextTrimming.CharacterEllipsis,
                IsHitTestVisible = false
            };
            sideText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2");
            Grid.SetColumn(sideText, 2);
            grid.Children.Add(sideText);
        }

        border.Child = grid;
        var tip = new StringBuilder();
        tip.AppendLine(item.Name + (item.IsMissing ? "（未安装）" : ""));
        tip.AppendLine($"ID：{item.Id}");
        if (!string.IsNullOrEmpty(item.Version)) tip.AppendLine($"版本：{item.Version}" + (string.IsNullOrEmpty(item.Loader) ? "" : $"　加载器：{item.Loader}"));
        if (!string.IsNullOrEmpty(item.FileName)) tip.AppendLine($"文件：{item.FileName}");
        if (item.IsMissing) tip.Append("状态：缺少的必需前置模组");
        else if (item.IsDuplicate) tip.Append("状态：存在重复 ModID");
        else if (item.HasConflict) tip.Append("状态：存在已知冲突");
        else if (item.HasMissingDep) tip.Append("状态：该模组还有缺失的前置");
        else if (item.IsOptionalEdge) tip.Append("状态：可选依赖");
        border.ToolTip = tip.ToString().TrimEnd();

        Canvas.SetLeft(border, x);
        Canvas.SetTop(border, y);
        canvas.Children.Add(border);

        var badges = new List<Border>();
        if (item.HasConflict || item.IsDuplicate)
        {
            var badge = _CreateBadge("!", "ColorBrushWarn");
            Canvas.SetLeft(badge, x + ModModGraph.BoxW - 8);
            Canvas.SetTop(badge, y - 6);
            canvas.Children.Add(badge);
            badges.Add(badge);
        }
        else if (item.HasMissingDep && !item.IsMissing)
        {
            var badge = _CreateBadge("!", "ColorBrushError");
            Canvas.SetLeft(badge, x + ModModGraph.BoxW - 8);
            Canvas.SetTop(badge, y - 6);
            canvas.Children.Add(badge);
            badges.Add(badge);
        }

        _nodeBorders[item] = border;
        _nodeBadges[border] = badges;
        return border;
    }

    private void _AddBranchEdges(ModTreeItem parent)
    {
        if (!_nodeBorders.TryGetValue(parent, out var parentBorder)) return;
        foreach (var child in parent.Children)
        {
            if (_nodeBorders.TryGetValue(child, out var childBorder))
                _AddEdge(parentBorder, childBorder, child.BranchColor, 1.6, child.IsOptionalEdge, child.IsMissing);
            _AddBranchEdges(child);
        }
    }

    private Border _AddNodes(Canvas canvas, ModTreeItem item, bool isRoot, double ox, double oy)
    {
        var border = _AddNode(canvas, item, isRoot, ox, oy);
        foreach (var child in item.Children) _AddNodes(canvas, child, false, ox, oy);
        return border;
    }

    private Border _CreateCenterCard(ModGraphResult result)
    {
        // 中心节点：使用 PCL 主题画刷与圆角卡片风格
        var center = new Border
        {
            Width = CenterWidth,
            Height = CenterHeight,
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1.5),
            Cursor = Cursors.SizeAll,
            ToolTip = $"模组 {result.ModCount} 个 · 依赖边 {result.EdgeCount} 条\n缺失前置 {result.MissingCount} 个 · 冲突 / 重复 {result.ConflictCount} 项"
        };
        center.SetResourceReference(Border.BackgroundProperty, "ColorBrush7");
        center.SetResourceReference(Border.BorderBrushProperty, "ColorBrush3");
        center.MouseLeftButtonDown += Node_MouseLeftButtonDown;
        var centerPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
        var centerTitle = new TextBlock { Text = "模组依赖总览", FontSize = 14, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
        centerTitle.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1");
        var centerSub = new TextBlock { Text = $"{result.ModCount} 个模组 · {result.EdgeCount} 条依赖", FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
        centerSub.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2");
        centerPanel.Children.Add(centerTitle);
        centerPanel.Children.Add(centerSub);
        center.Child = centerPanel;
        _nodeBadges[center] = new List<Border>();
        return center;
    }

    private void _BuildMindMap(ModGraphResult result)
    {
        _EndMapInteraction();
        CanvasMindMap.Children.Clear();
        _nodeBorders.Clear();
        _nodeBadges.Clear();
        _mapEdges.Clear();
        _mapScale = 1d;
        CanvasMindMap.LayoutTransform = null;
        var canvasWidth = Math.Max(760, Math.Ceiling(result.CanvasWidth + 32));
        var canvasHeight = Math.Max(340, Math.Ceiling(result.CanvasHeight + 20));
        CanvasMindMap.Width = canvasWidth;
        CanvasMindMap.Height = canvasHeight;
        var ox = (canvasWidth - result.CanvasWidth) / 2.0;
        var oy = Math.Max(0, (canvasHeight - result.CanvasHeight) / 2.0);
        var displayCenterX = result.CenterX + ox;
        var displayCenterY = result.CenterY + oy;

        var center = _CreateCenterCard(result);
        Canvas.SetLeft(center, displayCenterX - CenterWidth / 2d);
        Canvas.SetTop(center, displayCenterY - CenterHeight / 2d);

        // 先创建全部模组节点（含角标），登记节点映射，供连线与拖动引用
        foreach (var root in result.Roots) _AddNodes(CanvasMindMap, root, true, ox, oy);

        // 再创建连线并插入到最底层：保证连线位于节点下方，节点拖动时按新位置实时重算
        foreach (var root in result.Roots)
        {
            if (!_nodeBorders.TryGetValue(root, out var rootBorder)) continue;
            _AddEdge(center, rootBorder, root.BranchColor, 2.2, false, false);
            _AddBranchEdges(root);
        }

        // 中心卡片最后加入，覆盖在线条之上
        CanvasMindMap.Children.Add(center);

        // 初始把视口滚动到中心节点附近
        var scrollX = Math.Max(0, displayCenterX - 420);
        var scrollY = Math.Max(0, displayCenterY - 280);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            ScrollMap.UpdateLayout();
            ScrollMap.ScrollToHorizontalOffset(scrollX);
            ScrollMap.ScrollToVerticalOffset(scrollY);
        }));
    }

    #region 鼠标拖动交互

    private Border? _FindNodeAncestor(DependencyObject? source)
    {
        var current = source;
        while (current is not null && !ReferenceEquals(current, CanvasMindMap))
        {
            if (current is Border border && _nodeBadges.ContainsKey(border)) return border;
            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return null;
    }

    private void Node_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || sender is not Border border) return;
        if (_panning || _dragBorder is not null) return;
        _dragBorder = border;
        _dragStart = e.GetPosition(CanvasMindMap);
        _dragOriginLeft = Canvas.GetLeft(border);
        _dragOriginTop = Canvas.GetTop(border);
        if (double.IsNaN(_dragOriginLeft)) _dragOriginLeft = 0d;
        if (double.IsNaN(_dragOriginTop)) _dragOriginTop = 0d;
        _dragMoved = false;
        CanvasMindMap.Cursor = Cursors.SizeAll;
        CanvasMindMap.CaptureMouse();
        e.Handled = true; // 阻止事件继续冒泡，避免拖动节点时误触发空白平移或节点点击
    }

    private void CanvasMindMap_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || _dragBorder is not null) return;
        if (_FindNodeAncestor(e.OriginalSource as DependencyObject) is not null) return;
        if (CanvasMindMap.Children.Count == 0) return;
        // 空白区域：拖动平移视图，不修改任何节点位置或依赖关系
        _panning = true;
        _panStart = e.GetPosition(ScrollMap);
        _panOriginH = ScrollMap.HorizontalOffset;
        _panOriginV = ScrollMap.VerticalOffset;
        CanvasMindMap.Cursor = Cursors.SizeAll;
        CanvasMindMap.CaptureMouse();
        e.Handled = true;
    }

    private void CanvasMindMap_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragBorder is not null)
        {
            var pos = e.GetPosition(CanvasMindMap);
            var dx = pos.X - _dragStart.X;
            var dy = pos.Y - _dragStart.Y;
            // 小位移阈值：避免点击抖动误当作拖动
            if (!_dragMoved && Math.Abs(dx) + Math.Abs(dy) < 3d) return;
            _dragMoved = true;
            var w = _ElementWidth(_dragBorder);
            var h = _ElementHeight(_dragBorder);
            var maxX = Math.Max(0d, CanvasMindMap.Width - w);
            var maxY = Math.Max(0d, CanvasMindMap.Height - h);
            var left = Math.Clamp(_dragOriginLeft + dx, 0d, maxX);
            var top = Math.Clamp(_dragOriginTop + dy, 0d, maxY);
            Canvas.SetLeft(_dragBorder, left);
            Canvas.SetTop(_dragBorder, top);
            _MoveBadges(_dragBorder);
            _RefreshEdges();
            e.Handled = true;
            return;
        }

        if (_panning)
        {
            var pos = e.GetPosition(ScrollMap);
            var dx = pos.X - _panStart.X;
            var dy = pos.Y - _panStart.Y;
            ScrollMap.ScrollToHorizontalOffset(_panOriginH - dx);
            ScrollMap.ScrollToVerticalOffset(_panOriginV - dy);
            e.Handled = true;
        }
    }

    private void CanvasMindMap_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (_dragBorder is null && !_panning) return;
        _EndMapInteraction();
        e.Handled = true;
    }

    private void CanvasMindMap_LostMouseCapture(object sender, MouseEventArgs e) => _EndMapInteraction();

    private void _EndMapInteraction()
    {
        _dragBorder = null;
        _dragMoved = false;
        _panning = false;
        if (CanvasMindMap is not null) CanvasMindMap.Cursor = null;
        if (CanvasMindMap is { IsMouseCaptured: true }) CanvasMindMap.ReleaseMouseCapture();
    }

    private void _MoveBadges(Border border)
    {
        if (!_nodeBadges.TryGetValue(border, out var badges) || badges.Count == 0) return;
        var left = Canvas.GetLeft(border);
        var top = Canvas.GetTop(border);
        var width = _ElementWidth(border);
        foreach (var badge in badges)
        {
            Canvas.SetLeft(badge, left + width - 8d);
            Canvas.SetTop(badge, top - 6d);
        }
    }

    #endregion

    #endregion

    /// <summary>鼠标位于依赖图区域时，滚轮缩放导图内容并阻止页面滚动。</summary>
    private void MapArea_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (CanvasMindMap.Children.Count == 0 || e.Delta == 0) return;
        var factor = e.Delta > 0 ? 1.15 : 1.0 / 1.15;
        _mapScale = Math.Clamp(_mapScale * factor, 0.4, 2.5);
        CanvasMindMap.LayoutTransform = Math.Abs(_mapScale - 1d) < 0.001
            ? null
            : new ScaleTransform(_mapScale, _mapScale);
        e.Handled = true;
    }

    private void BtnSearch_Click(object sender, MouseButtonEventArgs e)
    {
        if (_result is null)
        {
            LabSearch.Text = "请先生成导图。";
            return;
        }

        // 重绘导图以恢复全部节点样式
        _BuildMindMap(_result);
        var keyword = (TextSearch.Text ?? "").Trim();
        if (keyword.Length == 0)
        {
            LabSearch.Text = "";
            return;
        }

        var hits = new List<Border>();
        foreach (var node in CanvasMindMap.Children.OfType<Border>())
        {
            if (node.Tag is not string name) continue;
            if (!name.Contains(keyword, StringComparison.OrdinalIgnoreCase)) continue;
            node.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 80, 80));
            node.BorderThickness = new Thickness(2.6);
            hits.Add(node);
        }

        LabSearch.Text = hits.Count == 0 ? "未找到匹配节点" : $"找到 {hits.Count} 个节点";
        if (hits.Count == 0) return;
        var first = hits[0];
        var x = Canvas.GetLeft(first) + first.Width / 2;
        var y = Canvas.GetTop(first) + first.Height / 2;
        ScrollMap.ScrollToHorizontalOffset(Math.Max(0, x - 420));
        ScrollMap.ScrollToVerticalOffset(Math.Max(0, y - 280));
    }
}