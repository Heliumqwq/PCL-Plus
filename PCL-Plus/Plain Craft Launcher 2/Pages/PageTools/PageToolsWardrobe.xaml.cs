using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Media3D;
using PCL.Core.App;
using PCL.Core.Minecraft.Profile;
using PCL.Core.Minecraft.Profile.Models;
using PCL.Core.UI;
using Image = System.Drawing.Image;

namespace PCL;

/// <summary>皮肤衣柜：本地保存多套皮肤/披风搭配，3D 预览并一键应用到离线账号。</summary>
public partial class PageToolsWardrobe
{
    private string? _skinPath;
    private string? _capePath;
    private WardrobeOutfit? _selected;
    private CapeItem? _selectedCape;
    private Bitmap? _skinBitmap;
    private Bitmap? _capeBitmap;
    private double _angle;
    private bool _dragging;
    private double _lastX;
    private bool _loaded;
    private bool _suppressComboRender;

    public PageToolsWardrobe()
    {
        InitializeComponent();
        ComboModel.Items.Add(new MyComboBoxItem { Content = "Steve（标准体型）" });
        ComboModel.Items.Add(new MyComboBoxItem { Content = "Alex（纤细手臂）" });
        ComboModel.SelectedIndex = 0;
        ComboModel.SelectionChanged += (_, _) =>
        {
            if (_loaded && !_suppressComboRender) _RenderModel();
        };
        View3D.SizeChanged += (_, _) => _UpdateCamera();
        Loaded += (_, _) =>
        {
            _loaded = true;
            CheckSkinCompat128.Checked = Config.Preference.SkinCompat128;
            _UpdateCamera();
            ReloadAll();
            if (_skinPath is null) _LoadCurrentFiles();
        };
        Unloaded += (_, _) =>
        {
            if (View3D.IsMouseCaptured) View3D.ReleaseMouseCapture();
            _dragging = false;
            _skinBitmap?.Dispose();
            _capeBitmap?.Dispose();
            _skinBitmap = null;
            _capeBitmap = null;
        };
    }

    private McProfile? Profile => ProfileService.Current;
    private bool Slim => ComboModel.SelectedIndex == 1;

    private void CheckSkinCompat128_Change(object senderRaw, bool user)
    {
        var sender = (MyCheckBox)senderRaw;
        Config.Preference.SkinCompat128 = sender.Checked == true;
        if (_loaded && !string.IsNullOrWhiteSpace(_skinPath) && File.Exists(_skinPath)) _RenderModel();
    }

    private void ReloadAll()
    {
        try
        {
            var profile = Profile;
            LabProfile.Text = profile is null
                ? "当前账号：未选择（预览可用，应用需先选离线账号）"
                : profile.ProfileType == ProfileType.Offline
                    ? $"当前账号：{profile.UserName}（离线账号）"
                    : $"当前账号：{profile.UserName}（{profile.ProfileType}，仅离线账号可应用本地搭配）";
            _RenderCapePresets();
            _RenderCapeList();
            _RenderList();
            _RenderModel();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 刷新页面失败", ModBase.LogLevel.Debug);
            HintService.Hint("衣柜加载失败，详情请看启动器日志。", HintType.Error);
        }
    }

    private void _LoadCurrentFiles()
    {
        var profile = Profile;
        if (profile is null)
        {
            _skinPath = ModPlayerRender.DefaultSkinPath;
            _capePath = null;
            TextOutfitName.Text = "默认搭配";
            _UpdatePathLabels();
            _RenderModel();
            return;
        }
        _skinPath = Path.Combine(ModBase.exePath, "PCL", "CustomSkin", profile.Uuid + ".png");
        if (!File.Exists(_skinPath)) _skinPath = ModPlayerRender.DefaultSkinPath;
        var active = ModCapeLibrary.GetActive(profile);
        _capePath = active?.FilePath;
        _selectedCape = active;
        TextOutfitName.Text = "当前搭配";
        _UpdatePathLabels();
        _UpdateCapeStatus();
        _RenderModel();
    }

    private void _UpdatePathLabels()
    {
        LabSkinPath.Text = string.IsNullOrWhiteSpace(_skinPath) ? "未选择（预览使用默认 Steve）" : _skinPath;
        LabCapePath.Text = string.IsNullOrWhiteSpace(_capePath) ? "未选择（无披风）" : _capePath;
    }

    private void _RenderModel()
    {
        _skinBitmap?.Dispose();
        _capeBitmap?.Dispose();
        _skinBitmap = null;
        _capeBitmap = null;
        try
        {
            var skinLoaded = false;
            if (!string.IsNullOrWhiteSpace(_skinPath) && File.Exists(_skinPath))
            {
                // 单独校验并加载：单个文件损坏时回退默认皮肤/无披风，而不是让整个预览失败
                try
                {
                    var allow128 = Config.Preference.SkinCompat128;
                    if (ModWardrobe.ValidateSkin(_skinPath, allow128) is null)
                    {
                        _skinBitmap = ModSkinImageCompat.LoadSkinBitmap(_skinPath, allow128);
                        skinLoaded = true;
                    }
                }
                catch (Exception ex)
                {
                    ModBase.Log(ex, "[Wardrobe] 加载皮肤失败，回退默认 Steve：" + _skinPath, ModBase.LogLevel.Debug);
                    _skinBitmap?.Dispose();
                    _skinBitmap = null;
                    skinLoaded = false;
                }
            }

            var skinFallback = _skinBitmap is null;
            _skinBitmap ??= ModPlayerRender.LoadDefaultSkin();

            var capeLoaded = false;
            if (!string.IsNullOrWhiteSpace(_capePath) && File.Exists(_capePath))
            {
                try
                {
                    if (ModWardrobe.ValidateCape(_capePath) is null)
                    {
                        using var capeImage = Image.FromFile(_capePath);
                        _capeBitmap = new Bitmap(capeImage);
                        capeLoaded = true;
                    }
                }
                catch (Exception ex)
                {
                    ModBase.Log(ex, "[Wardrobe] 加载披风失败，按无披风处理：" + _capePath, ModBase.LogLevel.Debug);
                    _capeBitmap?.Dispose();
                    _capeBitmap = null;
                    capeLoaded = false;
                }
            }

            _UpdateCamera();
            PlayerVisual.Content = ModPlayerRender.Build(_skinBitmap, _capeBitmap, Slim);
            _UpdateRotation();
            LabPreviewInfo.Text =
                $"预览：{(skinFallback ? "默认 Steve" : "所选皮肤")} · {(capeLoaded ? "已加载披风" : "无披风")} · " +
                $"{(_loaded ? (Slim ? "Alex 体型（纤细手臂）" : "Steve 体型") : "")}";
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 构建 3D 预览失败", ModBase.LogLevel.Debug);
            HintService.Hint("3D 预览失败：" + ex.Message, HintType.Error);
        }
    }

    /// <summary>按预览区宽高比更新正交相机宽度：保证模型完整居中显示，不受窗口宽窄影响。</summary>
    private void _UpdateCamera()
    {
        if (View3D?.Camera is not OrthographicCamera cam) return;
        var width = View3D.ActualWidth;
        var height = View3D.ActualHeight;
        if (double.IsNaN(width) || double.IsNaN(height) || width <= 8d || height <= 8d)
        {
            width = 960d;
            height = 380d;
        }

        // 模型高度 32（y=0..32），正交可见高度取 38 留出上下边距；按宽高比换算可见宽度并保底
        const double visibleHeight = 38d;
        const double minVisibleWidth = 20d;
        var aspect = width / height;
        cam.Position = new Point3D(0, 16, 60);
        cam.LookDirection = new Vector3D(0, 0, -1);
        cam.UpDirection = new Vector3D(0, 1, 0);
        cam.Width = Math.Max(visibleHeight * aspect, minVisibleWidth);
        cam.NearPlaneDistance = 1d;
        cam.FarPlaneDistance = 200d;
    }

    private void _RenderList()
    {
        PanOutfits.Children.Clear();
        var outfits = ModWardrobe.LoadAll();
        if (outfits.Count == 0)
        {
            PanOutfits.Children.Add(new TextBlock { Text = "还没有保存的搭配。选择皮肤/披风后点击「保存为搭配」。", Opacity = 0.7 });
            return;
        }

        foreach (var outfit in outfits)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var info = new TextBlock
            {
                Text = $"{outfit.Name}　{(outfit.Slim ? "Alex" : "Steve")} · {(outfit.CapeExists ? "含披风" : "无披风")} · {outfit.Created:yyyy-MM-dd HH:mm}",
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = outfit.SkinFile
            };
            info.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1");

            var apply = _MakeButton("应用", MyButton.ColorState.Highlight);
            apply.Click += (_, _) =>
            {
                var result = ModWardrobe.ApplyToProfile(outfit, Profile);
                HintService.Hint(result.Message, result.Success ? HintType.Success : HintType.Error);
                if (result.Success)
                {
                    _LoadCurrentFiles();
                    _RefreshLoginPreview();
                }
            };
            var preview = _MakeButton("预览", MyButton.ColorState.Normal);
            preview.Click += (_, _) =>
            {
                _selected = outfit;
                _skinPath = outfit.SkinFile;
                _capePath = outfit.CapeFile;
                ComboModel.SelectedIndex = outfit.Slim ? 1 : 0;
                TextOutfitName.Text = outfit.Name;
                _UpdatePathLabels();
                _RenderModel();
            };
            var rename = _MakeButton("载入编辑", MyButton.ColorState.Normal);
            rename.Click += (_, _) =>
            {
                _selected = outfit;
                _skinPath = outfit.SkinFile;
                _capePath = outfit.CapeFile;
                TextOutfitName.Text = outfit.Name;
                ComboModel.SelectedIndex = outfit.Slim ? 1 : 0;
                _UpdatePathLabels();
                _RenderModel();
                HintService.Hint("已载入该搭配，可修改名称、体型或皮肤/披风后点击「更新选中搭配」。", HintType.Info);
            };
            var remove = _MakeButton("删除", MyButton.ColorState.Normal);
            remove.Click += (_, _) =>
            {
                if (ModMain.MyMsgBox($"确定删除搭配「{outfit.Name}」吗？此操作会删除衣柜中保存的皮肤与披风副本。",
                        "删除搭配", "删除", "取消") != 1) return;
                if (!ModWardrobe.Remove(outfit))
                {
                    HintService.Hint("删除失败。", HintType.Error);
                    return;
                }

                if (_selected?.Id == outfit.Id) _selected = null;
                ReloadAll();
            };
            row.Children.Add(apply);
            row.Children.Add(preview);
            row.Children.Add(rename);
            row.Children.Add(remove);
            row.Children.Add(info);
            PanOutfits.Children.Add(row);
        }
    }

    #region 披风库

    private void _RenderCapePresets()
    {
        PanCapePresets.Children.Clear();
        foreach (var preset in ModCapeLibrary.Presets)
        {
            var button = new MyButton
            {
                Height = 35, MinWidth = 140, Padding = new Thickness(13, 0, 13, 0),
                Text = preset.Name,
                Margin = new Thickness(0, 0, 15, 15),
                ToolTip = preset.Description,
                Tag = preset.Id.Trim()
            };
            button.Click += (_, _) =>
            {
                var item = ModCapeLibrary.GetAll().FirstOrDefault(x => x.Id == preset.Id.Trim());
                if (item is null) return;
                _SelectCape(item);
                HintService.Hint("已载入披风预览：" + item.Name + "，可保存为搭配或直接应用到账号。", HintType.Info);
            };
            PanCapePresets.Children.Add(button);
        }
    }

    private void _RenderCapeList()
    {
        PanCapeList.Children.Clear();
        var items = ModCapeLibrary.GetAll();
        if (items.Count == 0)
        {
            PanCapeList.Children.Add(new TextBlock { Text = "披风库为空，请先上传 PNG 材质。", Opacity = 0.7 });
            return;
        }

        foreach (var item in items)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var info = new TextBlock
            {
                Text = $"{item.Name}　{item.Description}",
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            info.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1");
            var preview = _MakeButton("预览", MyButton.ColorState.Normal);
            preview.Click += (_, _) => _SelectCape(item);
            var apply = _MakeButton("应用", MyButton.ColorState.Highlight);
            apply.Click += (_, _) =>
            {
                var result = ModCapeLibrary.Apply(Profile, item);
                HintService.Hint(result.Message, result.Success ? HintType.Success : HintType.Error);
                if (!result.Success) return;
                _SelectCape(item);
                _UpdateCapeStatus();
            };
            row.Children.Add(apply);
            row.Children.Add(preview);
            if (!item.BuiltIn)
            {
                var remove = _MakeButton("删除", MyButton.ColorState.Normal);
                remove.Click += (_, _) =>
                {
                    if (ModMain.MyMsgBox($"确定删除自定义披风「{item.Name}」吗？已应用到账号的副本不会被删除。",
                            "删除披风", "删除", "取消") != 1) return;
                    if (!ModCapeLibrary.RemoveCustom(item))
                    {
                        HintService.Hint("删除失败。", HintType.Error);
                        return;
                    }

                    if (_selectedCape?.Id == item.Id) _selectedCape = null;
                    _RenderCapeList();
                    _UpdateCapeStatus();
                };
                row.Children.Add(remove);
            }

            row.Children.Add(info);
            PanCapeList.Children.Add(row);
        }
    }

    private void _SelectCape(CapeItem item)
    {
        _selectedCape = item;
        _capePath = item.FilePath;
        _UpdatePathLabels();
        _UpdateCapeStatus();
        _RenderModel();
    }

    private void _UpdateCapeStatus()
    {
        var active = ModCapeLibrary.GetActive(Profile);
        if (active is not null)
            LabCapeStatus.Text = $"账号当前：{active.Name}（预览：{(_selectedCape?.Name ?? "无")}）";
        else
            LabCapeStatus.Text = _selectedCape is null ? "未设置" : $"预览：{_selectedCape.Name}（账号尚未应用）";
    }

    private void BtnUploadCape_Click(object sender, MouseButtonEventArgs e)
    {
        var file = SystemDialogs.SelectFile("PNG 图片|*.png", "选择披风材质（64×32 或 64×64）");
        if (string.IsNullOrWhiteSpace(file)) return;
        var result = ModCapeLibrary.AddCustom(file);
        HintService.Hint(result.Message, result.Success ? HintType.Success : HintType.Error);
        if (!result.Success) return;
        _RenderCapeList();
        if (result.TargetPath is not null)
        {
            var added = ModCapeLibrary.GetAll().FirstOrDefault(x =>
                string.Equals(x.FilePath, result.TargetPath, StringComparison.OrdinalIgnoreCase));
            if (added is not null) _SelectCape(added);
        }
    }

    private void BtnClearCape_Click(object sender, MouseButtonEventArgs e)
    {
        if (ModMain.MyMsgBox("确定清除当前离线账号的本地披风吗？此操作不会删除披风库中的文件。",
                "清除披风", "清除", "取消") != 1) return;
        var result = ModCapeLibrary.Apply(Profile, null);
        HintService.Hint(result.Message, result.Success ? HintType.Success : HintType.Error);
        if (!result.Success) return;
        _selectedCape = null;
        _capePath = null;
        _UpdatePathLabels();
        _UpdateCapeStatus();
        _RenderModel();
    }

    #endregion

    private static MyButton _MakeButton(string text, MyButton.ColorState color)
    {
        var button = new MyButton
        {
                Height = 35, MinWidth = 140, Padding = new Thickness(13, 0, 13, 0),
            Text = text, ColorType = color, Margin = new Thickness(0, 0, 10, 0)
        };
        return button;
    }

    private void BtnPickSkin_Click(object sender, MouseButtonEventArgs e)
    {
        var file = SystemDialogs.SelectFile("图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|PNG 图片|*.png|所有文件|*.*",
            "选择皮肤（64×32 / 64×64，开启兼容后支持 128×128）");
        if (string.IsNullOrWhiteSpace(file)) return;
        var error = ModWardrobe.ValidateSkin(file, Config.Preference.SkinCompat128);
        if (error is not null)
        {
            HintService.Hint(error, HintType.Error);
            return;
        }

        _skinPath = file;
        _ApplyDetectedModel(file);
        _UpdatePathLabels();
        _RenderModel();
    }

    /// <summary>读取皮肤并检测 Steve / Alex 体型，切换下拉框时不重复触发渲染。</summary>
    private void _ApplyDetectedModel(string skinPath)
    {
        try
        {
            using var copy = ModSkinImageCompat.LoadSkinBitmap(skinPath, Config.Preference.SkinCompat128);
            var index = ModPlayerRender.DetectSlim(copy) ? 1 : 0;
            if (ComboModel.SelectedIndex == index) return;
            _suppressComboRender = true;
            try
            {
                ComboModel.SelectedIndex = index;
            }
            finally
            {
                _suppressComboRender = false;
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 自动检测皮肤体型失败", ModBase.LogLevel.Debug);
        }
    }

    private void BtnPickCape_Click(object sender, MouseButtonEventArgs e)
    {
        var file = SystemDialogs.SelectFile("PNG 图片|*.png", "选择披风（64×32 或 64×64）");
        if (string.IsNullOrWhiteSpace(file)) return;
        var error = ModWardrobe.ValidateCape(file);
        if (error is not null)
        {
            HintService.Hint(error, HintType.Error);
            return;
        }

        _capePath = file;
        _selectedCape = null;
        _UpdatePathLabels();
        _UpdateCapeStatus();
        _RenderModel();
    }

    private void BtnRemoveCape_Click(object sender, MouseButtonEventArgs e)
    {
        _capePath = null;
        _selectedCape = null;
        _UpdatePathLabels();
        _UpdateCapeStatus();
        _RenderModel();
    }

    private void BtnSave_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_skinPath) || !File.Exists(_skinPath))
        {
            HintService.Hint("请先选择皮肤文件，或点击「载入账号当前形象」。", HintType.Error);
            return;
        }

        var result = ModWardrobe.Add(TextOutfitName.Text, _skinPath, _capePath, Slim, "", Config.Preference.SkinCompat128);
        HintService.Hint(result.Message, result.Success ? HintType.Success : HintType.Error);
        if (result.Success)
        {
            _selected = result.Outfit;
            _skinPath = result.Outfit!.SkinFile;
            _capePath = result.Outfit.CapeFile;
            _UpdatePathLabels();
            ReloadAll();
        }
    }

    private void BtnUpdateSelected_Click(object sender, MouseButtonEventArgs e)
    {
        if (_selected is null)
        {
            HintService.Hint("请先在下方搭配列表点击「载入编辑」选择一套搭配。", HintType.Info);
            return;
        }

        if (string.IsNullOrWhiteSpace(_skinPath) || !File.Exists(_skinPath))
        {
            HintService.Hint("当前皮肤文件不存在，无法更新。", HintType.Error);
            return;
        }

        var result = ModWardrobe.UpdateFiles(_selected, TextOutfitName.Text, _skinPath!, _capePath, Slim,
            Config.Preference.SkinCompat128);
        HintService.Hint(result.Message, result.Success ? HintType.Success : HintType.Error);
        if (result.Success)
        {
            _selected = result.Outfit;
            _skinPath = result.Outfit!.SkinFile;
            _capePath = result.Outfit.CapeFile;
            _UpdatePathLabels();
            ReloadAll();
        }
    }

    private void BtnApplyCurrent_Click(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_skinPath) || !File.Exists(_skinPath))
        {
            HintService.Hint("请先选择皮肤文件，或点击「载入账号当前形象」。", HintType.Error);
            return;
        }

        var temp = new WardrobeOutfit(_selected?.Id ?? "current",
            string.IsNullOrWhiteSpace(TextOutfitName.Text) ? "当前搭配" : TextOutfitName.Text,
            _skinPath!, _capePath, Slim, DateTime.Now, "");
        var result = ModWardrobe.ApplyToProfile(temp, Profile);
        HintService.Hint(result.Message, result.Success ? HintType.Success : HintType.Error);
        if (result.Success) _RefreshLoginPreview();
    }

    private void BtnLoadCurrent_Click(object sender, MouseButtonEventArgs e)
    {
        _LoadCurrentFiles();
        HintService.Hint("已载入当前离线账号的皮肤与披风。", HintType.Info);
    }

    private static void _RefreshLoginPreview()
    {
        try
        {
            PageLaunchLeft.skinLegacy.Start(isForceRestart: true);
            ModBase.RunInUi(() => ModMain.frmLoginProfileSkin?.Reload());
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wardrobe] 刷新登录页皮肤预览失败", ModBase.LogLevel.Debug);
        }
    }

    private void BtnRefresh_Click(object sender, MouseButtonEventArgs e)
    {
        ReloadAll();
        _LoadCurrentFiles();
        HintService.Hint("已刷新账号与衣柜列表。", HintType.Info);
    }

    private void PreviewBorder_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;
        var file = files[0];
        var error = ModWardrobe.ValidateSkin(file, Config.Preference.SkinCompat128);
        if (error is not null)
        {
            HintService.Hint(error, HintType.Error);
            return;
        }

        _skinPath = file;
        _ApplyDetectedModel(file);
        _UpdatePathLabels();
        _RenderModel();
        HintService.Hint("已拖入皮肤：" + Path.GetFileName(file), HintType.Success);
    }

    private void PreviewBorder_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void _UpdateRotation()
    {
        PlayerVisual.Transform = new RotateTransform3D(
            new AxisAngleRotation3D(new Vector3D(0, 1, 0), _angle), new Point3D(0, 16, 0));
    }

    private void BtnResetView_Click(object sender, MouseButtonEventArgs e)
    {
        _angle = 0;
        _UpdateCamera();
        _UpdateRotation();
    }

    private void View3D_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        _dragging = true;
        _lastX = e.GetPosition(View3D).X;
        View3D.CaptureMouse();
    }

    private void View3D_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        _dragging = false;
        if (View3D.IsMouseCaptured) View3D.ReleaseMouseCapture();
    }

    private void View3D_LostMouseCapture(object sender, MouseEventArgs e) => _dragging = false;

    private void View3D_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        var x = e.GetPosition(View3D).X;
        _angle += (x - _lastX) * 0.7;
        _lastX = x;
        _UpdateRotation();
    }
}
