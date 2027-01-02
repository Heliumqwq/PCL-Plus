using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using ShapesRectangle = System.Windows.Shapes.Rectangle;
using GdiPixelFormat = System.Drawing.Imaging.PixelFormat;
using GdiRectangle = System.Drawing.Rectangle;
using PCL.Core.App;
using PCL.Core.Minecraft.Profile;
using PCL.Core.Minecraft.Profile.Models;
using Image = System.Windows.Controls.Image;

namespace PCL;

/// <summary>皮肤编辑：64×64 像素画布绘制、撤销重做、参考区域、实时 3D 预览与衣柜/账号保存。</summary>
public partial class PageToolsSkinEditor
{
    private const double CanvasSize = 512d;
    private const double PixelScale = CanvasSize / SkinCanvas.Size;

    private static readonly string[] ToolNames = ["画笔（左键绘制 / 右键擦除）", "橡皮（左键擦除）", "油漆桶（填充同色连通区）", "吸管（拾取像素颜色）"];

    private static readonly string[] Palette =
    [
        "#000000", "#3E3E3E", "#7F7F7F", "#BFBFBF", "#FFFFFF", "#F2D7B6",
        "#E0B48A", "#B8865B", "#7A4B2A", "#4A2C17", "#FF5555", "#FF8C42",
        "#FFD93D", "#B7E04A", "#4CD964", "#2FAF7A", "#33C1C9", "#3A7BD5",
        "#4B4BFF", "#7B4BFF", "#B24BFF", "#FF4BC1", "#FF6B81", "#8B0000"
    ];

    private readonly SkinCanvas _canvas = new();
    private readonly WriteableBitmap _bitmap;
    private readonly byte[] _bgra = new byte[SkinCanvas.Size * SkinCanvas.Size * 4];
    private Bitmap? _previewBitmap;

    private bool _loaded;
    private bool _painting;
    private bool _eraseStroke;
    private (int X, int Y)? _lastPixel;
    private double _angle;
    private bool _draggingView;
    private double _lastViewX;

    public PageToolsSkinEditor()
    {
        InitializeComponent();
        _bitmap = new WriteableBitmap(SkinCanvas.Size, SkinCanvas.Size, 96, 96, PixelFormats.Bgra32, null);
        ImgCanvas.Source = _bitmap;

        foreach (var name in ToolNames)
            ComboTool.Items.Add(new MyComboBoxItem { Content = name });
        ComboTool.SelectedIndex = 0;

        ComboModel.Items.Add(new MyComboBoxItem { Content = "Steve（标准体型）" });
        ComboModel.Items.Add(new MyComboBoxItem { Content = "Alex（纤细手臂）" });
        ComboModel.SelectedIndex = 0;
        ComboModel.SelectionChanged += (_, _) =>
        {
            if (_loaded) RefreshPreview();
        };

        _BuildPalette();
        _BuildGuides();
        _UpdateSwatch();

        View3D.SizeChanged += (_, _) => _UpdateCamera();
        Loaded += (_, _) =>
        {
            _loaded = true;
            CheckSkinCompat128.Checked = Config.Preference.SkinCompat128;
            _UpdateCamera();
            if (!_canvas.CanUndo && _canvas.GetPixel(0, 0) == (0, 0, 0, 0) && _canvas.GetPixel(8, 8) == (0, 0, 0, 0))
                _LoadDefault();
            RefreshAll();
            _RefreshProfile();
        };
        Unloaded += (_, _) =>
        {
            if (CanvasHost.IsMouseCaptured) CanvasHost.ReleaseMouseCapture();
            if (View3D.IsMouseCaptured) View3D.ReleaseMouseCapture();
            _painting = false;
            _draggingView = false;
            _previewBitmap?.Dispose();
            _previewBitmap = null;
        };
    }

    private McProfile? Profile => ProfileService.Current;
    private bool Slim => ComboModel.SelectedIndex == 1;
    private int Tool => ComboTool.SelectedIndex;

    private void CheckSkinCompat128_Change(object senderRaw, bool user)
    {
        var sender = (MyCheckBox)senderRaw;
        Config.Preference.SkinCompat128 = sender.Checked == true;
    }

    private void _RefreshProfile()
    {
        var profile = Profile;
        LabProfile.Text = profile is null
            ? "当前账号：未选择（仍可编辑与保存到衣柜，应用需先在启动页选择离线账号）"
            : profile.ProfileType == ProfileType.Offline
                ? $"当前账号：{profile.UserName}（离线账号，可应用编辑结果）"
                : $"当前账号：{profile.UserName}（{profile.ProfileType}，仅离线账号可应用本地皮肤）";
    }

    private void _BuildPalette()
    {
        PanPalette.Children.Clear();
        foreach (var hex in Palette)
        {
            if (!TryParseHex(hex, out var r, out var g, out var b)) continue;
            var border = new Border
            {
                Width = 24,
                Height = 24,
                Margin = new Thickness(0, 0, 6, 6),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Cursor = Cursors.Hand,
                ToolTip = hex
            };
            border.MouseLeftButtonDown += (_, e) =>
            {
                TextColor.Text = hex;
                e.Handled = true;
            };
            PanPalette.Children.Add(border);
        }
    }

    private void _BuildGuides()
    {
        GuideCanvas.Children.Clear();
        foreach (var guide in SkinCanvas.Guides)
        {
            var rect = new ShapesRectangle
            {
                Width = guide.W * PixelScale,
                Height = guide.H * PixelScale,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(70, 255, 255, 255)),
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 3, 3 },
                IsHitTestVisible = false
            };
            Canvas.SetLeft(rect, guide.X * PixelScale);
            Canvas.SetTop(rect, guide.Y * PixelScale);
            GuideCanvas.Children.Add(rect);

            var label = new TextBlock
            {
                Text = guide.Name,
                FontSize = 11,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(210, 255, 255, 255)),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(120, 0, 0, 0)),
                Padding = new Thickness(3, 0, 3, 0),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(label, guide.X * PixelScale + 3);
            Canvas.SetTop(label, guide.Y * PixelScale + 2);
            GuideCanvas.Children.Add(label);
        }
    }

    private void TextColor_TextChanged(object sender, TextChangedEventArgs e)
    {
        _UpdateSwatch();
    }

    private bool _TryGetBrushColor(out byte r, out byte g, out byte b)
    {
        if (TryParseHex(TextColor.Text, out r, out g, out b)) return true;
        r = g = b = 0;
        return false;
    }

    private void _UpdateSwatch()
    {
        if (SwatchColor is null) return;
        SwatchColor.Background = _TryGetBrushColor(out var r, out var g, out var b)
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b))
            : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0, 0, 0, 0));
    }

    public static bool TryParseHex(string? text, out byte r, out byte g, out byte b)
    {
        r = g = b = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length == 3)
            s = $"{s[0]}{s[0]}{s[1]}{s[1]}{s[2]}{s[2]}";
        if (s.Length != 6) return false;
        if (!byte.TryParse(s[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)) return false;
        if (!byte.TryParse(s[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)) return false;
        if (!byte.TryParse(s[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b)) return false;
        return true;
    }

    private void _LoadDefault()
    {
        try
        {
            var pixels = SkinCanvas.LoadPng(ModPlayerRender.DefaultSkinPath, out _);
            if (pixels is not null)
            {
                _canvas.LoadPixels(pixels);
                _canvas.MarkSaved();
                LabStatus.Text = "已载入默认 Steve 皮肤，可直接绘制。";
            }
            else
            {
                _canvas.LoadPixels(SkinCanvas.CreateFilled(0x3A, 0x7B, 0xD5).GetPixelsCopy());
                LabStatus.Text = "未找到内置 Steve 皮肤，已创建纯色画布。";
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[SkinEditor] 载入默认皮肤失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "载入默认皮肤失败：" + ex.Message;
        }
    }

    // ================= 画布刷新 =================

    private void RefreshAll()
    {
        _RefreshBitmap();
        RefreshPreview();
        _RefreshUi();
    }

    private void _RefreshBitmap()
    {
        var rgba = _canvas.GetPixelsCopy();
        for (var i = 0; i < rgba.Length; i += 4)
        {
            _bgra[i] = rgba[i + 2];
            _bgra[i + 1] = rgba[i + 1];
            _bgra[i + 2] = rgba[i];
            _bgra[i + 3] = rgba[i + 3];
        }

        _bitmap.WritePixels(new Int32Rect(0, 0, SkinCanvas.Size, SkinCanvas.Size), _bgra, SkinCanvas.Size * 4, 0);
    }

    private void _RefreshUi()
    {
        BtnUndo.IsEnabled = _canvas.CanUndo;
        BtnRedo.IsEnabled = _canvas.CanRedo;
        LabDirty.Text = _canvas.IsDirty ? "状态：有未保存的改动（保存到衣柜或另存 PNG 后清除）" : "状态：无未保存改动";
    }

    private Bitmap _BuildPreviewBitmap()
    {
        var rgba = _canvas.GetPixelsCopy();
        var bmp = new Bitmap(SkinCanvas.Size, SkinCanvas.Size, GdiPixelFormat.Format32bppArgb);
        var data = bmp.LockBits(new GdiRectangle(0, 0, SkinCanvas.Size, SkinCanvas.Size), ImageLockMode.WriteOnly,
            GdiPixelFormat.Format32bppArgb);
        try
        {
            var row = new byte[SkinCanvas.Size * 4];
            for (var y = 0; y < SkinCanvas.Size; y++)
            {
                for (var x = 0; x < SkinCanvas.Size; x++)
                {
                    var i = (y * SkinCanvas.Size + x) * 4;
                    row[x * 4] = rgba[i + 2];
                    row[x * 4 + 1] = rgba[i + 1];
                    row[x * 4 + 2] = rgba[i];
                    row[x * 4 + 3] = rgba[i + 3];
                }

                Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, row.Length);
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        return bmp;
    }

    private void RefreshPreview()
    {
        if (!_loaded || View3D is null) return;
        try
        {
            _UpdateCamera();
            _previewBitmap?.Dispose();
            _previewBitmap = _BuildPreviewBitmap();
            PlayerVisual.Content = ModPlayerRender.Build(_previewBitmap, null, Slim);
            _UpdateRotation();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[SkinEditor] 3D 预览失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "3D 预览失败：" + ex.Message;
        }
    }

    private void _UpdateCamera()
    {
        if (View3D?.Camera is not OrthographicCamera cam) return;
        var width = View3D.ActualWidth;
        var height = View3D.ActualHeight;
        if (double.IsNaN(width) || double.IsNaN(height) || width <= 8d || height <= 8d)
        {
            width = 960d;
            height = 360d;
        }

        const double visibleHeight = 38d;
        const double minVisibleWidth = 20d;
        cam.Position = new Point3D(0, 16, 60);
        cam.LookDirection = new Vector3D(0, 0, -1);
        cam.UpDirection = new Vector3D(0, 1, 0);
        cam.Width = Math.Max(visibleHeight * (width / height), minVisibleWidth);
        cam.NearPlaneDistance = 1d;
        cam.FarPlaneDistance = 200d;
    }

    private void _UpdateRotation()
    {
        PlayerVisual.Transform = new RotateTransform3D(
            new AxisAngleRotation3D(new Vector3D(0, 1, 0), _angle), new Point3D(0, 16, 0));
    }

    // ================= 画布交互 =================

    private (int X, int Y)? _GetPixelFromMouse(MouseEventArgs e)
    {
        var pos = e.GetPosition(CanvasHost);
        if (pos.X < 0 || pos.Y < 0 || pos.X >= CanvasSize || pos.Y >= CanvasSize) return null;
        var x = (int)Math.Floor(pos.X / PixelScale);
        var y = (int)Math.Floor(pos.Y / PixelScale);
        return _canvas.InBounds(x, y) ? (x, y) : null;
    }

    private void _PaintAt(int x, int y, bool erase)
    {
        if (erase)
        {
            _canvas.SetPixel(x, y, 0, 0, 0, 0);
            return;
        }

        if (!_TryGetBrushColor(out var r, out var g, out var b))
        {
            r = g = 0;
            b = 0;
        }

        _canvas.SetPixel(x, y, r, g, b, 255);
    }

    private void _PaintLine((int X, int Y) from, (int X, int Y) to, bool erase)
    {
        var dx = Math.Abs(to.X - from.X);
        var dy = Math.Abs(to.Y - from.Y);
        var sx = from.X < to.X ? 1 : -1;
        var sy = from.Y < to.Y ? 1 : -1;
        var err = dx - dy;
        int cx = from.X, cy = from.Y;
        while (true)
        {
            _PaintAt(cx, cy, erase);
            if (cx == to.X && cy == to.Y) break;
            var e2 = 2 * err;
            if (e2 > -dy)
            {
                err -= dy;
                cx += sx;
            }

            if (e2 < dx)
            {
                err += dx;
                cy += sy;
            }
        }
    }

    private void Canvas_MouseDown(object sender, MouseButtonEventArgs e)
    {
        var pixel = _GetPixelFromMouse(e);
        if (pixel is null) return;
        var (x, y) = pixel.Value;
        var isRight = e.ChangedButton == MouseButton.Right;

        if (isRight || (e.ChangedButton == MouseButton.Left && Tool == 1))
        {
            _canvas.BeginStroke();
            _painting = true;
            _eraseStroke = true;
            _lastPixel = (x, y);
            _PaintAt(x, y, true);
            CanvasHost.CaptureMouse();
            _RefreshBitmap();
            _RefreshUi();
            e.Handled = true;
            return;
        }

        if (!isRight && e.ChangedButton == MouseButton.Left)
        {
            switch (Tool)
            {
                case 3: // 吸管
                {
                    var c = _canvas.GetPixel(x, y);
                    TextColor.Text = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
                    LabStatus.Text = $"已拾取 ({x},{y}) 颜色 #{c.R:X2}{c.G:X2}{c.B:X2}（Alpha {c.A}）。";
                    return;
                }
                case 2: // 油漆桶
                {
                    if (!_TryGetBrushColor(out var r, out var g, out var b))
                    {
                        HintService.Hint("颜色格式应为 #RRGGBB。", HintType.Error);
                        return;
                    }

                    _canvas.BeginStroke();
                    var changed = _canvas.FloodFill(x, y, r, g, b, 255);
                    if (changed == 0) _canvas.Undo();
                    LabStatus.Text = changed > 0 ? $"已填充 {changed} 个像素。" : "该区域已是当前颜色，无需填充。";
                    _RefreshBitmap();
                    RefreshPreview();
                    _RefreshUi();
                    return;
                }
                default: // 画笔
                {
                    if (!_TryGetBrushColor(out _, out _, out _))
                    {
                        HintService.Hint("颜色格式应为 #RRGGBB。", HintType.Error);
                        return;
                    }

                    _canvas.BeginStroke();
                    _painting = true;
                    _eraseStroke = false;
                    _lastPixel = (x, y);
                    _PaintAt(x, y, false);
                    CanvasHost.CaptureMouse();
                    _RefreshBitmap();
                    _RefreshUi();
                    e.Handled = true;
                    return;
                }
            }
        }
    }

    private void Canvas_MouseMove(object sender, MouseEventArgs e)
    {
        var pixel = _GetPixelFromMouse(e);
        if (pixel is null)
        {
            LabHover.Text = "坐标：-　颜色：-";
            return;
        }

        var (x, y) = pixel.Value;
        var c = _canvas.GetPixel(x, y);
        LabHover.Text = $"坐标：({x}, {y})　颜色：#{c.R:X2}{c.G:X2}{c.B:X2}　Alpha：{c.A}";

        if (!_painting) return;
        if (_lastPixel is { } last)
            _PaintLine(last, (x, y), _eraseStroke);
        else
            _PaintAt(x, y, _eraseStroke);
        _lastPixel = (x, y);
        _RefreshBitmap();
    }

    private void Canvas_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_painting) return;
        _painting = false;
        _lastPixel = null;
        if (CanvasHost.IsMouseCaptured) CanvasHost.ReleaseMouseCapture();
        RefreshPreview();
        _RefreshUi();
        e.Handled = true;
    }

    private void Canvas_MouseLeave(object sender, MouseEventArgs e)
    {
        if (!_painting) LabHover.Text = "坐标：-　颜色：-";
    }

    private void Canvas_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (!_painting) return;
        _painting = false;
        _lastPixel = null;
        RefreshPreview();
        _RefreshUi();
    }

    // ================= 按钮操作 =================

    private void BtnLoad_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择皮肤图片（64×64 / 64×32，开启兼容后支持 128×128）",
                Filter = "图片文件 (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|PNG 皮肤 (*.png)|*.png|所有文件 (*.*)|*.*"
            };
            if (dialog.ShowDialog() != true) return;
            var pixels = SkinCanvas.LoadPng(dialog.FileName, out var warning, Config.Preference.SkinCompat128);
            if (pixels is null)
            {
                HintService.Hint(warning ?? "无法读取该皮肤。", HintType.Error);
                LabStatus.Text = warning ?? "无法读取该皮肤。";
                return;
            }

            _canvas.LoadPixels(pixels);
            _canvas.MarkSaved();
            RefreshAll();
            LabStatus.Text = $"已载入：{dialog.FileName}" + (warning is null ? "" : $"\n提示：{warning}");
            if (warning is not null) HintService.Hint(warning, HintType.Info);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[SkinEditor] 载入皮肤失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "载入失败：" + ex.Message;
            HintService.Hint("载入失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnDefault_Click(object sender, MouseButtonEventArgs e)
    {
        _LoadDefault();
        RefreshAll();
    }

    private void BtnUndo_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_canvas.Undo())
        {
            HintService.Hint("没有可撤销的操作。", HintType.Info);
            return;
        }

        RefreshAll();
    }

    private void BtnRedo_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_canvas.Redo())
        {
            HintService.Hint("没有可重做的操作。", HintType.Info);
            return;
        }

        RefreshAll();
    }

    private void BtnClear_Click(object sender, MouseButtonEventArgs e)
    {
        _canvas.BeginStroke();
        _canvas.FillAll(0, 0, 0, 0);
        RefreshAll();
        LabStatus.Text = "画布已清空为透明（可撤销）。";
    }

    private void BtnSavePng_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "导出皮肤 PNG",
                Filter = "PNG 图像 (*.png)|*.png",
                FileName = "skin.png"
            };
            if (dialog.ShowDialog() != true) return;
            _canvas.SavePng(dialog.FileName);
            _RefreshUi();
            LabStatus.Text = "已另存为：" + dialog.FileName;
            HintService.Hint("皮肤 PNG 已保存。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[SkinEditor] 另存 PNG 失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "另存失败：" + ex.Message;
            HintService.Hint("另存失败：" + ex.Message, HintType.Error);
        }
    }

    private WardrobeResult? _SaveToWardrobe(out string tempPath)
    {
        tempPath = "";
        try
        {
            tempPath = Path.Combine(Path.GetTempPath(), "pcl_skinedit_" + Guid.NewGuid().ToString("N") + ".png");
            _canvas.SavePng(tempPath);
            var name = string.IsNullOrWhiteSpace(TextOutfitName.Text) ? "我的像素皮肤" : TextOutfitName.Text.Trim();
            var result = ModWardrobe.Add(name, tempPath, null, Slim);
            if (result.Success) _RefreshUi();
            return result;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[SkinEditor] 保存到衣柜失败", ModBase.LogLevel.Debug);
            return new WardrobeResult(false, "保存失败：" + ex.Message, null);
        }
        finally
        {
            try
            {
                if (tempPath.Length > 0 && File.Exists(tempPath)) File.Delete(tempPath);
            }
            catch
            {
                // 临时文件清理失败不影响结果
            }
        }
    }

    private void BtnSaveWardrobe_Click(object sender, MouseButtonEventArgs e)
    {
        var result = _SaveToWardrobe(out _);
        if (result is null) return;
        LabStatus.Text = result.Message + (result.Outfit is null ? "" : $"\n搭配文件：{result.Outfit.SkinFile}");
        HintService.Hint(result.Message, result.Success ? HintType.Success : HintType.Error);
    }

    private void BtnApply_Click(object sender, MouseButtonEventArgs e)
    {
        var profile = Profile;
        if (profile is null || profile.ProfileType != ProfileType.Offline)
        {
            HintService.Hint("请先在启动页选择一个离线账号，再应用编辑后的皮肤。", HintType.Error);
            return;
        }

        var result = _SaveToWardrobe(out _);
        if (result is null) return;
        if (!result.Success || result.Outfit is null)
        {
            HintService.Hint(result.Message, HintType.Error);
            return;
        }

        var apply = ModWardrobe.ApplyToProfile(result.Outfit, profile);
        LabStatus.Text = $"{result.Message}\n{apply.Message}";
        HintService.Hint(apply.Message, apply.Success ? HintType.Success : HintType.Error);
    }

    // ================= 3D 旋转 =================

    private void View3D_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        _draggingView = true;
        _lastViewX = e.GetPosition(View3D).X;
        View3D.CaptureMouse();
    }

    private void View3D_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        _draggingView = false;
        if (View3D.IsMouseCaptured) View3D.ReleaseMouseCapture();
    }

    private void View3D_LostMouseCapture(object sender, MouseEventArgs e) => _draggingView = false;

    private void View3D_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_draggingView) return;
        var x = e.GetPosition(View3D).X;
        _angle += (x - _lastViewX) * 0.7;
        _lastViewX = x;
        _UpdateRotation();
    }
}
