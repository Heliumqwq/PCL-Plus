using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rect = System.Windows.Rect;
using Image = System.Windows.Controls.Image;

namespace PCL;

/// <summary>
///     圣诞节（12 月 24 日、25 日）界面展示层装饰：为「启动」分类中的皮肤头像叠加圣诞帽。
///     该装饰仅属于 UI 层，不修改皮肤文件、头像缓存、配置数据，也不影响实际游戏内的皮肤外观、显示或使用逻辑；
///     非指定日期不显示，头像保持原有样式。
/// </summary>
public static class ModChristmasHat
{
    /// <summary>判断指定日期是否启用圣诞帽装饰（仅 12 月 24 日与 25 日）。</summary>
    public static bool IsActiveOn(DateTime date) => date.Month == 12 && date.Day is 24 or 25;

    /// <summary>当前本机日期是否启用圣诞帽装饰。</summary>
    public static bool IsActive => IsActiveOn(DateTime.Now);

    private static readonly object ImageLock = new();
    private static DrawingImage? _hatImage;

    /// <summary>像素风格圣诞帽矢量图（32×16 像素网格，最近邻缩放）。</summary>
    public static DrawingImage HatImage
    {
        get
        {
            lock (ImageLock)
            {
                return _hatImage ??= BuildHatImage();
            }
        }
    }

    /// <summary>创建叠加在头像上的圣诞帽装饰元素（不参与命中测试）。</summary>
    public static Image CreateOverlay()
    {
        var image = new Image
        {
            Source = HatImage,
            IsHitTestVisible = false,
            SnapsToDevicePixels = true
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        return image;
    }

    /// <summary>创建固定尺寸的圣诞帽装饰（用于 MySkin 大头像）。</summary>
    public static Image CreateOverlay(double width, double topMargin)
    {
        var image = CreateOverlay();
        image.Width = width;
        image.Height = width / 2d;
        image.Margin = new Thickness(0, topMargin, 0, 0);
        image.HorizontalAlignment = HorizontalAlignment.Center;
        image.VerticalAlignment = VerticalAlignment.Top;
        image.Stretch = Stretch.Uniform;
        return image;
    }

    private static DrawingImage BuildHatImage()
    {
        var group = new DrawingGroup();
        var red = FreezeBrush(Color.FromRgb(214, 40, 40));
        var darkRed = FreezeBrush(Color.FromRgb(158, 27, 27));
        var white = FreezeBrush(Color.FromRgb(255, 255, 255));
        var furShadow = FreezeBrush(Color.FromRgb(178, 186, 199));

        void Rect(int x, int y, int w, int h, Brush brush)
        {
            if (w <= 0 || h <= 0) return;
            var rect = new RectangleGeometry(new Rect(x, y, w, h));
            rect.Freeze();
            group.Children.Add(new GeometryDrawing(brush, null, rect));
        }

        // 向右下垂的红色锥形帽身（逐行绘制，保留像素风锯齿）
        (int Y, int Left, int Right)[] rows =
        [
            (2, 20, 26), (3, 18, 27), (4, 16, 27), (5, 14, 26),
            (6, 13, 25), (7, 12, 24), (8, 11, 24), (9, 10, 25), (10, 9, 25)
        ];
        foreach (var (y, left, right) in rows)
        {
            Rect(left, y, right - left - 2, 1, red);
            Rect(right - 2, y, 2, 1, darkRed);
        }

        // 白色绒边（下缘与两端加浅灰描边，浅色主题下也清晰）
        Rect(3, 11, 27, 1, white);
        Rect(2, 12, 29, 2, white);
        Rect(3, 14, 27, 1, furShadow);
        Rect(1, 12, 1, 2, furShadow);
        Rect(31, 12, 1, 2, furShadow);

        // 帽尖绒球
        Rect(27, 1, 3, 1, white);
        Rect(25, 2, 7, 4, white);
        Rect(26, 6, 5, 1, furShadow);
        Rect(30, 3, 2, 2, furShadow);

        group.Freeze();
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private static SolidColorBrush FreezeBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
