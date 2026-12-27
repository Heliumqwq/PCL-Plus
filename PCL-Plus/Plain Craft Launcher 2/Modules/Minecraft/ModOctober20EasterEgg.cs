using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PCL;

/// <summary>
///     10 月 20 日彩蛋：当天禁用 Minecraft 本体下载，
///     整合包安装仅允许获取除 MC 本体之外的文件，版本页仅显示红色主题空状态卡片。
/// </summary>
public static class ModOctober20EasterEgg
{
    public const string Message = "今天是10月20日......";

    public static bool IsActive
    {
        get
        {
            var now = DateTime.Now;
            return now.Month == 10 && now.Day == 20;
        }
    }

    /// <summary>创建红色主题的空状态卡片，卡片内仅显示红色文案。</summary>
    public static MyCard CreateEmptyCard()
    {
        var card = new MyCard
        {
            Margin = new Thickness(0, 0, 0, 15),
            UseAnimation = false,
            BackgroundBrush = new SolidColorBrush(Color.FromArgb(255, 92, 22, 26))
        };
        card.Children.Add(new TextBlock
        {
            Text = Message,
            Foreground = new SolidColorBrush(Color.FromArgb(255, 255, 96, 96)),
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(20, 28, 20, 28)
        });
        return card;
    }

    /// <summary>返回替代 MC 本体安装加载器的空操作加载器，仅提示彩蛋文案，不下载任何文件。</summary>
    public static List<ModLoader.LoaderBase> CreateBlockedLoaders()
    {
        return
        [
            new ModLoader.LoaderTask<int, int>("10 月 20 日", _ =>
            {
                HintService.Hint(Message, HintType.Info);
            })
            {
                show = false,
                block = false
            }
        ];
    }
}
