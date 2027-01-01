using System.Windows;
using System.IO;
using System.Windows.Controls;
using PCL.Core.App;

using PCL.Core.App.Localization;
namespace PCL;

public partial class PageToolsLeft
{
    private bool isLoad;
    private bool isPageSwitched; // 如果在 Loaded 前切换到其他页面，会导致触发 Loaded 时再次切换一次

    /// <summary>工具项与其所属分类标题的对应关系，用于按布局预设显示 / 隐藏。</summary>
    private readonly List<(int Type, MyListItem Item, TextBlock Header)> _entries = [];

    /// <summary>由插件动态添加的功能入口。</summary>
    private readonly List<MyListItem> _pluginItems = [];

    public PageToolsLeft()
    {
        InitializeComponent();
        AnimatedControl = PanItem;
        _BuildEntries();
        RefreshPluginFunctions();
        Loaded += PageLinkLeft_Loaded;
        Unloaded += PageOtherLeft_Unloaded;
    }

    /// <summary>重新读取已启用插件声明的功能，并在工具左栏末尾生成入口。</summary>
    public void RefreshPluginFunctions()
    {
        try
        {
            foreach (var oldItem in _pluginItems)
                PanItem.Children.Remove(oldItem);
            _pluginItems.Clear();

            var functions = ModPlugin.CollectFunctions();
            TextPluginFunctionCategory.Visibility = functions.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var (plugin, function) in functions)
            {
                var item = new MyListItem
                {
                    IsScaleAnimationEnabled = false,
                    Type = MyListItem.CheckType.RadioBox,
                    MinPaddingRight = 35,
                    Height = 36,
                    VerticalAlignment = VerticalAlignment.Top,
                    Title = function.Name,
                    LogoScale = 0.9,
                    ToolTip = $"{function.Name}（来自第三方插件 {plugin.Name}）"
                };
                var iconPath = string.IsNullOrWhiteSpace(function.Icon) ? null : plugin.ExtractTexture(function.Icon);
                var extension = string.IsNullOrWhiteSpace(iconPath) ? "" : Path.GetExtension(iconPath).ToLowerInvariant();
                if (!string.IsNullOrWhiteSpace(iconPath) && extension is ".png" or ".jpg" or ".jpeg" or ".webp")
                    item.Logo = iconPath;
                else
                    item.SvgIcon = "lucide/puzzle";

                item.Check += (_, _) => _OpenPluginFunction(plugin, function);
                PanItem.Children.Add(item);
                _pluginItems.Add(item);
            }

            if (_pluginItems.Count > 0)
                PanItem.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "刷新插件功能入口失败", ModBase.LogLevel.Debug);
        }
    }

    private void _OpenPluginFunction(ModPlugin plugin, PluginFunction function)
    {
        try
        {
            ModMain.frmToolsPluginFunction ??= new PageToolsPluginFunction();
            ModMain.frmToolsPluginFunction.ShowFunction(plugin, function);
            ModAnimation.AniControlEnabled += 1;
            isPageSwitched = true;
            try
            {
                PageChangeRun(ModMain.frmToolsPluginFunction);
                pageID = FormMain.PageSubType.ToolsPluginFunction;
            }
            finally
            {
                ModAnimation.AniControlEnabled -= 1;
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "切换插件功能页失败", ModBase.LogLevel.Debug);
            HintService.Hint("打开插件功能失败：" + ex.Message, HintType.Error);
        }
    }

    private void _BuildEntries()
    {
        void Add(int type, MyListItem item, TextBlock header) => _entries.Add((type, item, header));

        Add(ModLayoutPresets.ItemGameLink, ItemGameLink, TextGameLinkCategory);
        Add(ModLayoutPresets.ItemInstance, ItemInstanceTools, TextInstanceCategory);
        Add(ModLayoutPresets.ItemSaves, ItemSaves, TextInstanceCategory);
        Add(ModLayoutPresets.ItemJava, ItemJava, TextInstanceCategory);
        Add(ModLayoutPresets.ItemImport, ItemImport, TextInstanceCategory);
        Add(ModLayoutPresets.ItemMonitor, ItemMonitor, TextInstanceCategory);
        Add(ModLayoutPresets.ItemBedrock, ItemBedrock, TextInstanceCategory);
        Add(ModLayoutPresets.ItemPack, ItemPack, TextInstanceCategory);
        Add(ModLayoutPresets.ItemSeed, ItemSeed, TextBuildCategory);
        Add(ModLayoutPresets.ItemSchematic, ItemSchematic, TextBuildCategory);
        Add(ModLayoutPresets.ItemRecipe, ItemRecipe, TextBuildCategory);
        Add(ModLayoutPresets.ItemCreator, ItemCreator, TextCreateCategory);
        Add(ModLayoutPresets.ItemTextGen, ItemTextGen, TextCreateCategory);
        Add(ModLayoutPresets.ItemSkinEditor, ItemSkinEditor, TextCreateCategory);
        Add(ModLayoutPresets.ItemWardrobe, ItemWardrobe, TextCreateCategory);
        Add(ModLayoutPresets.ItemModMap, ItemModMap, TextModLogCategory);
        Add(ModLayoutPresets.ItemLog, ItemGameLog, TextModLogCategory);
        Add(ModLayoutPresets.ItemDev, ItemDevEditor, TextModLogCategory);
        Add(ModLayoutPresets.ItemReplay, ItemReplay, TextModLogCategory);
        Add(ModLayoutPresets.ItemDiag, ItemDiag, TextModLogCategory);
        Add(ModLayoutPresets.ItemAi, ItemAi, TextExtCategory);
        Add(ModLayoutPresets.ItemMcp, ItemMcp, TextExtCategory);
        Add(ModLayoutPresets.ItemPlugin, ItemPlugins, TextExtCategory);
        Add(ModLayoutPresets.ItemWeb, ItemWebTools, TextExtCategory);
        Add(ModLayoutPresets.ItemTest, ItemTest, TextOtherCategory);
        Add(ModLayoutPresets.ItemClicker, ItemClicker, TextOtherCategory);
    }

    /// <summary>
    ///     按当前布局预设与「功能隐藏」设置刷新工具左栏的可见项与分类标题。
    ///     没有任何可见项时整块隐藏，避免出现空分类。
    /// </summary>
    public void ApplyLayout()
    {
        try
        {
            var presetKey = Config.Preference.LayoutPreset;
            var forceShow = PageSetupUI.HiddenForceShow;
            var hide = Config.Preference.Hide;
            var visibleHeaders = new HashSet<TextBlock>();

            foreach (var (type, item, header) in _entries)
            {
                var visible = forceShow || ModLayoutPresets.IsItemVisible(presetKey, type);
                if (!forceShow && type == ModLayoutPresets.ItemGameLink && hide.ToolsGameLink) visible = false;
                if (!forceShow && type == ModLayoutPresets.ItemTest && hide.ToolsTest) visible = false;
                item.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                if (visible) visibleHeaders.Add(header);
            }

            foreach (var (_, _, header) in _entries)
                header.Visibility = visibleHeaders.Contains(header) ? Visibility.Visible : Visibility.Collapsed;

            var hasPluginItems = _pluginItems.Count > 0;
            foreach (var item in _pluginItems)
                item.Visibility = Visibility.Visible;
            TextPluginFunctionCategory.Visibility = hasPluginItems ? Visibility.Visible : Visibility.Collapsed;
            PanItem.Visibility = visibleHeaders.Count > 0 || hasPluginItems ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "刷新工具页布局失败", ModBase.LogLevel.Debug);
        }
    }

    /// <summary>按当前布局返回第一个可见工具项的编号；没有可见项时返回 null。</summary>
    public int? FirstVisibleType()
    {
        var presetKey = Config.Preference.LayoutPreset;
        var forceShow = PageSetupUI.HiddenForceShow;
        var hide = Config.Preference.Hide;
        foreach (var (type, _, _) in _entries)
        {
            var visible = forceShow || ModLayoutPresets.IsItemVisible(presetKey, type);
            if (!forceShow && type == ModLayoutPresets.ItemGameLink && hide.ToolsGameLink) visible = false;
            if (!forceShow && type == ModLayoutPresets.ItemTest && hide.ToolsTest) visible = false;
            if (visible) return type;
        }

        return null;
    }

    private void PageLinkLeft_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyLayout();
        var isHiddenPage = false;
        var hide = Config.Preference.Hide;
        var forceShow = PageSetupUI.HiddenForceShow;
        var presetKey = Config.Preference.LayoutPreset;

        // 当前页面可能因「功能隐藏」或「布局预设」被隐藏，此时需要切换到第一个可见页面
        var current = _entries.FirstOrDefault(x => x.Type == (int)pageID);
        if (current.Item is not null)
        {
            var visible = forceShow || ModLayoutPresets.IsItemVisible(presetKey, current.Type);
            if (!forceShow && current.Type == ModLayoutPresets.ItemGameLink && hide.ToolsGameLink) visible = false;
            if (!forceShow && current.Type == ModLayoutPresets.ItemTest && hide.ToolsTest) visible = false;
            isHiddenPage = !visible;
        }
        else if (ItemGameLink.Checked && hide.ToolsGameLink)
        {
            isHiddenPage = true;
        }
        else if (ItemTest.Checked && hide.ToolsTest)
        {
            isHiddenPage = true;
        }

        if (forceShow)
            isHiddenPage = false;
        // 若页面错误，或尚未加载，则继续
        if (isLoad && !isHiddenPage)
            return;
        isLoad = true;
        // 刷新子页面隐藏情况
        PageSetupUI.HiddenRefresh();
        // 选择第一个未被禁用的子页面
        if (isPageSwitched)
            return;
        var first = FirstVisibleType();
        if (first is null) return;
        foreach (var (type, item, _) in _entries)
        {
            if (type != first.Value) continue;
            item.SetChecked(true, false, false);
            break;
        }
    }

    private void PageOtherLeft_Unloaded(object sender, RoutedEventArgs e)
    {
        isPageSwitched = false;
    }

    public void Refresh(object sender, EventArgs e)
    {
        var button = (MyIconButton)sender;
        if (button.Tag is null)
            return;
        double id = ModBase.Val(button.Tag);
        switch (id)
        {
            case (double)FormMain.PageSubType.ToolsGameLink:
            {
                if (ModMain.frmToolsGameLink is null)
                    ModMain.frmToolsGameLink = new PageToolsGameLink();
                ModMain.frmToolsGameLink.Reload();
                ItemGameLink.Checked = true;
                break;
            }
        }
    }

    #region 页面切换

    /// <summary>
    ///     当前页面的编号。
    /// </summary>
    public FormMain.PageSubType pageID = FormMain.PageSubType.ToolsGameLink;

    /// <summary>
    ///     勾选事件改变页面。
    /// </summary>
    private void PageCheck(object senderRaw, ModBase.RouteEventArgs e)
    {
        var sender = (MyListItem)senderRaw;
        // 尚未初始化控件属性时，sender.Tag 为 Nothing，会导致切换到页面 0
        // 若使用 IsLoaded，则会导致模拟点击不被执行（模拟点击切换页面时，控件的 IsLoaded 为 False）
        if (sender.Tag is not null)
            PageChange((FormMain.PageSubType)ModBase.Val(sender.Tag));
    }

    public object PageGet(FormMain.PageSubType? id = null)
    {
        var targetID = id ?? pageID;
        switch (id)
        {
            case FormMain.PageSubType.ToolsGameLink:
            {
                if (ModMain.frmToolsGameLink is null)
                    ModMain.frmToolsGameLink = new PageToolsGameLink();
                return ModMain.frmToolsGameLink;
            }
            case FormMain.PageSubType.ToolsTest:
            {
                if (ModMain.frmToolsTest is null)
                    ModMain.frmToolsTest = new PageToolsTest();
                return ModMain.frmToolsTest;
            }
            case FormMain.PageSubType.ToolsCreator:
            {
                if (ModMain.frmToolsCreator is null)
                    ModMain.frmToolsCreator = new PageToolsCreator();
                return ModMain.frmToolsCreator;
            }
            case FormMain.PageSubType.ToolsInstance:
            {
                if (ModMain.frmToolsInstance is null)
                    ModMain.frmToolsInstance = new PageToolsInstance();
                return ModMain.frmToolsInstance;
            }
            case FormMain.PageSubType.ToolsWeb:
            {
                if (ModMain.frmToolsWeb is null)
                    ModMain.frmToolsWeb = new PageToolsWeb();
                return ModMain.frmToolsWeb;
            }
            case FormMain.PageSubType.ToolsPlugin:
            {
                if (ModMain.frmToolsPlugin is null)
                    ModMain.frmToolsPlugin = new PageToolsPlugin();
                return ModMain.frmToolsPlugin;
            }
            case FormMain.PageSubType.ToolsSchematic:
            {
                if (ModMain.frmToolsSchematic is null)
                    ModMain.frmToolsSchematic = new PageToolsSchematic();
                return ModMain.frmToolsSchematic;
            }
            case FormMain.PageSubType.ToolsSeed:
            {
                if (ModMain.frmToolsSeed is null)
                    ModMain.frmToolsSeed = new PageToolsSeed();
                return ModMain.frmToolsSeed;
            }
            case FormMain.PageSubType.ToolsSaves:
            {
                if (ModMain.frmToolsSaves is null)
                    ModMain.frmToolsSaves = new PageToolsSaves();
                return ModMain.frmToolsSaves;
            }
            case FormMain.PageSubType.ToolsModMap:
            {
                if (ModMain.frmToolsModMap is null)
                    ModMain.frmToolsModMap = new PageToolsModMap();
                return ModMain.frmToolsModMap;
            }
            case FormMain.PageSubType.ToolsLog:
            {
                if (ModMain.frmToolsLog is null)
                    ModMain.frmToolsLog = new PageToolsLog();
                return ModMain.frmToolsLog;
            }
            case FormMain.PageSubType.ToolsDev:
            {
                if (ModMain.frmToolsDev is null)
                    ModMain.frmToolsDev = new PageToolsDev();
                return ModMain.frmToolsDev;
            }
            case FormMain.PageSubType.ToolsReplay:
            {
                if (ModMain.frmToolsReplay is null)
                    ModMain.frmToolsReplay = new PageToolsReplay();
                return ModMain.frmToolsReplay;
            }
            case FormMain.PageSubType.ToolsJava:
            {
                if (ModMain.frmToolsJava is null)
                    ModMain.frmToolsJava = new PageToolsJava();
                return ModMain.frmToolsJava;
            }
            case FormMain.PageSubType.ToolsTextGen:
            {
                if (ModMain.frmToolsTextGen is null)
                    ModMain.frmToolsTextGen = new PageToolsTextGen();
                return ModMain.frmToolsTextGen;
            }
            case FormMain.PageSubType.ToolsWardrobe:
            {
                if (ModMain.frmToolsWardrobe is null)
                    ModMain.frmToolsWardrobe = new PageToolsWardrobe();
                return ModMain.frmToolsWardrobe;
            }
            case FormMain.PageSubType.ToolsDiag:
            {
                if (ModMain.frmToolsDiag is null)
                    ModMain.frmToolsDiag = new PageToolsDiag();
                return ModMain.frmToolsDiag;
            }
            case FormMain.PageSubType.ToolsRecipe:
            {
                if (ModMain.frmToolsRecipe is null)
                    ModMain.frmToolsRecipe = new PageToolsRecipe();
                return ModMain.frmToolsRecipe;
            }
            case FormMain.PageSubType.ToolsImport:
            {
                if (ModMain.frmToolsImport is null)
                    ModMain.frmToolsImport = new PageToolsImport();
                return ModMain.frmToolsImport;
            }
            case FormMain.PageSubType.ToolsSkinEditor:
            {
                if (ModMain.frmToolsSkinEditor is null)
                    ModMain.frmToolsSkinEditor = new PageToolsSkinEditor();
                return ModMain.frmToolsSkinEditor;
            }
            case FormMain.PageSubType.ToolsAi:
            {
                if (ModMain.frmToolsAi is null)
                    ModMain.frmToolsAi = new PageToolsAi();
                return ModMain.frmToolsAi;
            }
            case FormMain.PageSubType.ToolsMcp:
            {
                if (ModMain.frmToolsMcp is null)
                    ModMain.frmToolsMcp = new PageToolsMcp();
                return ModMain.frmToolsMcp;
            }
            case FormMain.PageSubType.ToolsMonitor:
            {
                if (ModMain.frmToolsMonitor is null)
                    ModMain.frmToolsMonitor = new PageToolsMonitor();
                return ModMain.frmToolsMonitor;
            }
            case FormMain.PageSubType.ToolsBedrock:
            {
                if (ModMain.frmToolsBedrock is null)
                    ModMain.frmToolsBedrock = new PageToolsBedrock();
                return ModMain.frmToolsBedrock;
            }
            case FormMain.PageSubType.ToolsClicker:
            {
                if (ModMain.frmToolsClicker is null)
                    ModMain.frmToolsClicker = new PageToolsClicker();
                return ModMain.frmToolsClicker;
            }
            case FormMain.PageSubType.ToolsPack:
            {
                if (ModMain.frmToolsPack is null)
                    ModMain.frmToolsPack = new PageToolsPack();
                return ModMain.frmToolsPack;
            }
            case FormMain.PageSubType.ToolsPluginFunction:
            {
                if (ModMain.frmToolsPluginFunction is null)
                    ModMain.frmToolsPluginFunction = new PageToolsPluginFunction();
                return ModMain.frmToolsPluginFunction;
            }
            default:
            {
                throw new Exception("未知的更多子页面种类：" + (int)id);
            }
        }
    }

    /// <summary>
    ///     切换现有页面。
    /// </summary>
    public void PageChange(FormMain.PageSubType id)
    {
        if (pageID == id)
            return;
        ModAnimation.AniControlEnabled += 1;
        isPageSwitched = true;
        try
        {
            PageChangeRun((MyPageRight)PageGet(id));
            pageID = id;
        }
        catch (Exception ex)
        {
            ModBase.Log(
                ex,
                $"切换分页面失败（ID {(int)id}）",
                ModBase.LogLevel.Feedback,
                userSummary: Lang.Text("Tools.Error.OperationFailed"));
        }
        finally
        {
            ModAnimation.AniControlEnabled -= 1;
        }
    }

    private static void PageChangeRun(MyPageRight target)
    {
        ModAnimation.AniStop("FrmMain PageChangeRight"); // 停止主页面的右页面切换动画，防止它与本动画一起触发多次 PageOnEnter
        if (target.Parent is not null)
            target.SetValue(ContentPresenter.ContentProperty, null);
        ModMain.frmMain.pageRight = target;
        ((MyPageRight)ModMain.frmMain.PanMainRight.Child).PageOnExit();
        ModAnimation.AniStart(new[]
        {
            ModAnimation.AaCode(() =>
            {
                ((MyPageRight)ModMain.frmMain.PanMainRight.Child).PageOnForceExit();
                ModMain.frmMain.PanMainRight.Child = ModMain.frmMain.pageRight;
                ModMain.frmMain.pageRight.Opacity = 0d;
            }, 130),
            ModAnimation.AaCode(() =>
            {
                // 延迟触发页面通用动画，以使得在 Loaded 事件中加载的控件得以处理
                ModMain.frmMain.pageRight.Opacity = 1d;
                ModMain.frmMain.pageRight.PageOnEnter();
            }, 30, true)
        }, "PageLeft PageChange");
    }

    #endregion
}
