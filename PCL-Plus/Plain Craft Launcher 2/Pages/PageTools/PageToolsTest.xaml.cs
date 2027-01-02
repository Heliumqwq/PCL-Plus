using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using PCL.Core.App;
using PCL.Core.App.Tools;
using PCL.Core.IO;
using PCL.Core.IO.Net;
using PCL.Core.UI;
using PCL.Core.Utils.OS;
using PCL.Core.Utils.Secret;
using PCL.Core.Utils.Validate;
using PCL.Network;
using PCL.Network.Loaders;
using PCL.Core.App.Localization;
using System.Globalization;

namespace PCL;

public partial class PageToolsTest
{
    private Bitmap currentSkinBitmap;
    private Bitmap generatedHeadBitmap;

    private int headSize = 64;
    private string skinPath = "";

    public PageToolsTest()
    {
        InitializeComponent();
        BtnSelectSkin.Click += BtnSelectSkin_Click;
        CmbHeadSize.SelectionChanged += CmbHeadSize_SelectionChanged;
        ComboStackSize.Items.Add(new MyComboBoxItem { Content = "64（普通物品）" });
        ComboStackSize.Items.Add(new MyComboBoxItem { Content = "16（雪球 / 末影珍珠等）" });
        ComboStackSize.Items.Add(new MyComboBoxItem { Content = "1（不可堆叠物品）" });
        ComboStackSize.SelectedIndex = 0;
        ComboFuel.Items.Add(new MyComboBoxItem { Content = "煤炭 / 木炭（8 个）" });
        ComboFuel.Items.Add(new MyComboBoxItem { Content = "煤炭块（80 个）" });
        ComboFuel.Items.Add(new MyComboBoxItem { Content = "烈焰棒（12 个）" });
        ComboFuel.Items.Add(new MyComboBoxItem { Content = "岩浆桶（100 个）" });
        ComboFuel.Items.Add(new MyComboBoxItem { Content = "木板（1.5 个）" });
        ComboFuel.Items.Add(new MyComboBoxItem { Content = "木棍（0.5 个）" });
        ComboFuel.Items.Add(new MyComboBoxItem { Content = "干海带块（20 个）" });
        ComboFuel.Items.Add(new MyComboBoxItem { Content = "竹子（0.25 个）" });
        ComboFuel.SelectedIndex = 0;
        ComboPotionCategory.Items.Add(new MyComboBoxItem { Content = ModPotionRecipes.CategoryAll });
        foreach (var category in ModPotionRecipes.Categories)
            ComboPotionCategory.Items.Add(new MyComboBoxItem { Content = category });
        ComboPotionCategory.SelectedIndex = 0;
        ComboPotionCategory.SelectionChanged += (_, _) => _RefreshPotionRecipes();
        ComboBeaconLevel.Items.Add(new MyComboBoxItem { Content = "1 级（3×3）" });
        ComboBeaconLevel.Items.Add(new MyComboBoxItem { Content = "2 级（3×3 + 5×5）" });
        ComboBeaconLevel.Items.Add(new MyComboBoxItem { Content = "3 级（3×3 + 5×5 + 7×7）" });
        ComboBeaconLevel.Items.Add(new MyComboBoxItem { Content = "4 级（3×3 + 5×5 + 7×7 + 9×9）" });
        ComboBeaconLevel.SelectedIndex = 0;
        ComboPortalDirection.Items.Add(new MyComboBoxItem { Content = "主世界 → 下界" });
        ComboPortalDirection.Items.Add(new MyComboBoxItem { Content = "下界 → 主世界" });
        ComboPortalDirection.SelectedIndex = 0;
        foreach (var name in ModPracticalCalc.ComparatorContainerNames)
            ComboComparatorContainer.Items.Add(new MyComboBoxItem { Content = name });
        ComboComparatorContainer.SelectedIndex = 0;
        ComboComparatorStack.Items.Add(new MyComboBoxItem { Content = "64（普通物品）" });
        ComboComparatorStack.Items.Add(new MyComboBoxItem { Content = "16（雪球 / 末影珍珠等）" });
        ComboComparatorStack.Items.Add(new MyComboBoxItem { Content = "1（不可堆叠物品）" });
        ComboComparatorStack.SelectedIndex = 0;
        foreach (var ore in ModPracticalCalc.Ores)
            ComboOre.Items.Add(new MyComboBoxItem { Content = $"{ore.Name}（{ore.Dimension}）" });
        ComboOre.SelectedIndex = 0;
        foreach (var light in ModPracticalCalc.LightSources)
            ComboLightSource.Items.Add(new MyComboBoxItem { Content = $"{light.Name}（亮度 {light.Level}）" });
        ComboLightSource.SelectedIndex = 0;
        ComboLightRule.Items.Add(new MyComboBoxItem { Content = "1.18+ 防刷怪（需亮度 ≥ 1）" });
        ComboLightRule.Items.Add(new MyComboBoxItem { Content = "1.18 前防刷怪（需亮度 ≥ 8）" });
        ComboLightRule.SelectedIndex = 0;
        ComboUnbreaking.Items.Add(new MyComboBoxItem { Content = "无（0 级）" });
        ComboUnbreaking.Items.Add(new MyComboBoxItem { Content = "耐久 I" });
        ComboUnbreaking.Items.Add(new MyComboBoxItem { Content = "耐久 II" });
        ComboUnbreaking.Items.Add(new MyComboBoxItem { Content = "耐久 III" });
        ComboUnbreaking.SelectedIndex = 0;
        foreach (var explosive in ModPracticalCalc.Explosives)
            ComboExplosive.Items.Add(new MyComboBoxItem
            {
                Content = explosive.Power > 0
                    ? $"{explosive.Name}（威力 {explosive.Power:0.##}）"
                    : explosive.Name
            });
        ComboExplosive.SelectionChanged += (_, _) => _SyncExplosivePower();
        ComboExplosive.SelectedIndex = 0;
        ComboExplosionDifficulty.Items.Add(new MyComboBoxItem { Content = "和平（不造成伤害）" });
        ComboExplosionDifficulty.Items.Add(new MyComboBoxItem { Content = "简单（伤害 / 2 + 1）" });
        ComboExplosionDifficulty.Items.Add(new MyComboBoxItem { Content = "普通（原伤害）" });
        ComboExplosionDifficulty.Items.Add(new MyComboBoxItem { Content = "困难（伤害 × 1.5）" });
        ComboExplosionDifficulty.SelectedIndex = 2;
        ComboExplosionResistance.Items.Add(new MyComboBoxItem { Content = "0 级（无）" });
        ComboExplosionResistance.Items.Add(new MyComboBoxItem { Content = "I 级（减伤 20%）" });
        ComboExplosionResistance.Items.Add(new MyComboBoxItem { Content = "II 级（减伤 40%）" });
        ComboExplosionResistance.Items.Add(new MyComboBoxItem { Content = "III 级（减伤 60%）" });
        ComboExplosionResistance.Items.Add(new MyComboBoxItem { Content = "IV 级（减伤 80%）" });
        ComboExplosionResistance.Items.Add(new MyComboBoxItem { Content = "V 级（免疫）" });
        ComboExplosionResistance.SelectedIndex = 0;
        foreach (var material in ModPracticalCalc.ToolMaterials)
            ComboToolMaterial.Items.Add(new MyComboBoxItem { Content = material.Name });
        ComboToolMaterial.SelectionChanged += (_, _) => _SyncToolSpeed();
        ComboToolMaterial.SelectedIndex = 1;
        CheckBreakCorrectTool.Checked = true;
        CheckBreakOnGround.Checked = true;
        Loaded += (_, _) => MeLoaded();
        #if DEBUG
        BtnCrash.Visibility = Visibility.Visible;
        #endif
    }

    private void MeLoaded()
    {
        BtnDownloadStart.IsEnabled = false;

        TextDownloadFolder.Text = States.Tool.DownloadFolder;
        TextDownloadFolder.Validate();

        if (!string.IsNullOrEmpty(TextDownloadFolder.ValidateResult) || string.IsNullOrEmpty(TextDownloadFolder.Text))
            TextDownloadFolder.Text = ModBase.exePath + @"PCL\MyDownload\";

        TextDownloadFolder.Validate();
        TextDownloadName.Validate();
        TextDownloadUrl.Validate();
        StartButtonRefresh();
    }

    private void StartButtonRefresh()
    {
        BtnDownloadStart.IsEnabled = string.IsNullOrEmpty(TextDownloadFolder.ValidateResult) &&
                                     string.IsNullOrEmpty(TextDownloadUrl.ValidateResult) &&
                                     string.IsNullOrEmpty(TextDownloadName.ValidateResult);

        BtnDownloadOpen.IsEnabled = string.IsNullOrEmpty(TextDownloadFolder.ValidateResult);

        BtnAchievementPreview.IsEnabled = string.IsNullOrEmpty(AchievementBlockTextBox.ValidateResult) &&
                                          string.IsNullOrEmpty(AchievementTitleTextBox.ValidateResult) &&
                                          string.IsNullOrEmpty(AchievementString1TextBox.ValidateResult);

        BtnAchievementSave.IsEnabled = string.IsNullOrEmpty(AchievementBlockTextBox.ValidateResult) &&
                                       string.IsNullOrEmpty(AchievementTitleTextBox.ValidateResult) &&
                                       string.IsNullOrEmpty(AchievementString1TextBox.ValidateResult);
    }

    private void SaveCacheDownloadFolder(object sender, RoutedEventArgs e)
    {
        States.Tool.DownloadFolder = TextDownloadFolder.Text;
        TextDownloadName.Validate();
    }

    private static void DownloadState(ModLoader.LoaderCombo<int> loader)
    {
        try
        {
            switch (loader.State)
            {
                case ModBase.LoadState.Finished:
                {
                    HintService.Hint(Lang.Text("Tools.Test.CustomDownload.Finished", loader.name), HintType.Success);
                    Console.Beep();
                    break;
                }
                case ModBase.LoadState.Failed:
                {
                    ModBase.Log(
                        loader.Error,
                        $"{loader.name}失败",
                        ModBase.LogLevel.Msgbox,
                        userSummary: Lang.Text("Tools.Test.Error.OperationFailed"));
                    Console.Beep();
                    break;
                }
                case ModBase.LoadState.Aborted:
                {
                    HintService.Hint(Lang.Text("Tools.Test.CustomDownload.Aborted", loader.name));
                    break;
                }
            }
        }
        catch (Exception ex)
        {
        }
    }

    public static void StartCustomDownload(string url, string fileName, string folder = null, string userAgent = "")
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                folder = SystemDialogs.SelectSaveFile(Lang.Text("Tools.Test.CustomDownload.SelectLocation"), fileName);
                if (!folder.Contains(@"\")) return;
                if (folder.EndsWith(fileName)) folder = folder[..^fileName.Length];
            }

            folder = folder.Replace("/", @"\").TrimEnd(new[] { '\\' }) + @"\";
            try
            {
                Directory.CreateDirectory(folder);
                ModBase.CheckPermissionWithException(folder);
            }
            catch (Exception ex)
            {
                ModBase.Log(
                    ex,
                    $"访问文件夹失败（{folder}）",
                    ModBase.LogLevel.Hint,
                    userSummary: Lang.Text("Tools.Test.Error.OperationFailed"));
                return;
            }

            ModBase.Log("[Download] 自定义下载文件名：" + fileName);
            ModBase.Log("[Download] 自定义下载文件目标：" + folder);
            var uuid = ModBase.GetUuid();
            ModLoader.LoaderBase loaderdownload;
            if (new HttpValidator().Validate(url).IsValid)
                loaderdownload = new LoaderDownload(Lang.Text("Tools.Test.CustomDownload.LoaderName", fileName),
                    new List<DownloadFile> { new(new[] { url }, folder + fileName, null, true, userAgent) });
            else // UNC 路径
                loaderdownload = new LoaderDownloadUnc(Lang.Text("Tools.Test.CustomDownload.LoaderName", fileName),
                    new Tuple<string, string>(url, folder + fileName));
            var loaderCombo = new ModLoader.LoaderCombo<int>(Lang.Text("Tools.Test.CustomDownload.LoaderTitle", uuid), new[] { loaderdownload })
                { OnStateChanged = a => DownloadState((ModLoader.LoaderCombo<int>)a) };
            loaderCombo.Start();
            ModLoader.LoaderTaskbarAdd(loaderCombo);
            ModMain.frmMain.BtnExtraDownload.ShowRefresh();
            ModMain.frmMain.BtnExtraDownload.Ribble();
        }

        catch (Exception ex)
        {
            ModBase.Log(
                ex,
                "开始自定义下载失败",
                ModBase.LogLevel.Feedback,
                userSummary: Lang.Text("Tools.Test.Error.OperationFailed"));
        }
    }

    public static void Jrrp()
    {
        var random = new Random(GenerateDailySeed());
        var luckValue = random.Next(0, 101);
        var rating = GetRating(luckValue);
        var title = Lang.Text("Tools.Test.Luck.MsgboxTitle", Lang.Date(DateTime.Now, "d"));
        var message = ModDailyLuck.BuildMessage(luckValue, rating, (key, args) => Lang.Text(key, args));

        if (luckValue >= 60)
            ModMain.MyMsgBox(message, title);
        else
            ModMain.MyMsgBox(message, title, isWarn: luckValue <= 30);
    }

    public static void RubbishClear()
    {
        ModBase.RunInUi(() =>
        {
            if (ModMain.frmToolsTest is not null && ModMain.frmToolsTest.BtnClear is not null)
                ModMain.frmToolsTest.BtnClear.IsEnabled = false;
        });
        // 只有当没有运行中的Minecraft游戏且启动器不在加载状态时才能清理

        // 清理的文件数量
        // 所有 Minecraft 文件夹


        // 寻找所有 Minecraft 文件夹

        // 删除 Minecraft 的缓存
        // 删除日志和崩溃报告并计数

        // 删除 Natives 文件

        // 删除 PCL 的缓存

        ModBase.RunInNewThread(() =>
        {
            try
            {
                if (!ModWatcher.hasRunningMinecraft && ModLaunch.mcLaunchLoader.State != ModBase.LoadState.Loading)
                {
                    if (ModNet.HasDownloadingTask())
                    {
                        HintService.Hint(Lang.Text("Tools.Test.Clean.WaitForDownload"));
                        return;
                    }

                    if (!ModFolder.mcFolderList.Any()) ModFolder.mcFolderListLoader.Start();
                    if (States.Hint.CleanJunkFile <= 2)
                    {
                        if (ModMain.MyMsgBox(
                                Lang.Text("Tools.Test.Clean.ConfirmMessage"),
                                Lang.Text("Tools.Test.Clean.ConfirmTitle"),
                                Lang.Text("Common.Action.Confirm"),
                                Lang.Text("Common.Action.Cancel")
                            ) == 2) return;
                        States.Hint.CleanJunkFile += 1;
                    }

                    var num = 0;
                    var cleanMcFolderList = new List<DirectoryInfo>();
                    if (!ModFolder.mcFolderList.Any()) ModFolder.mcFolderListLoader.WaitForExit();
                    foreach (var mcFolder in ModFolder.mcFolderList)
                    {
                        cleanMcFolderList.Add(new DirectoryInfo(mcFolder.Location));
                        var dirInfo = new DirectoryInfo(mcFolder.Location + "versions");
                        if (dirInfo.Exists)
                            foreach (var item in dirInfo.EnumerateDirectories())
                                cleanMcFolderList.Add(item);
                    }

                    foreach (var dirInfo in cleanMcFolderList)
                    {
                        num += ModBase.DeleteDirectory(
                            dirInfo.FullName + (dirInfo.FullName.EndsWith(@"\") ? "" : @"\") + @"crash-reports\", true);
                        num += ModBase.DeleteDirectory(
                            dirInfo.FullName + (dirInfo.FullName.EndsWith(@"\") ? "" : @"\") + @"logs\", true);
                        foreach (var fileInfo in dirInfo.EnumerateFiles("*"))
                            if (fileInfo.Name.StartsWith("hs_err_pid") || fileInfo.Name.EndsWith(".log") ||
                                fileInfo.Name == "WailaErrorOutput.txt")
                            {
                                fileInfo.Delete();
                                num += 1;
                            }

                        foreach (var dirInfo2 in dirInfo.EnumerateDirectories())
                            if ((dirInfo2.Name ?? "") == (dirInfo2.Name + "-natives" ?? "") ||
                                dirInfo2.Name == "natives-windows-x86_64")
                                num += ModBase.DeleteDirectory(dirInfo2.FullName, true);
                    }

                    num += ModBase.DeleteDirectory(ModBase.pathTemp, true);
                    num += ModBase.DeleteDirectory(Path.Combine(SystemPaths.DriveLetter, "ProgramData", "PCL"), true);
                    if (num != 0)
                    {
                        ModMain.MyMsgBox(Lang.Text("Tools.Test.Clean.ClearedMessage", num),
                            Lang.Text("Tools.Test.Clean.Cleared"), Lang.Text("Common.Action.Confirm"), "", "", false, true, true);
                        Process.Start(new ProcessStartInfo(Basics.ExecutablePath));
                        FormMain.EndProgramForce();
                    }
                    else
                    {
                        HintService.Hint(Lang.Text("Tools.Test.Clean.NoFiles"));
                    }
                }
                else
                {
                    HintService.Hint(Lang.Text("Tools.Test.Clean.CloseGameFirst"));
                }
            }
            catch (Exception ex)
            {
                ModBase.Log(
                    ex,
                    "清理垃圾失败",
                    ModBase.LogLevel.Hint,
                    userSummary: Lang.Text("Tools.Test.Error.OperationFailed"));
            }
            finally
            {
                ModBase.RunInUiWait(() =>
                {
                    if (ModMain.frmToolsTest is not null && ModMain.frmToolsTest.BtnClear is not null)
                        ModMain.frmToolsTest.BtnClear.IsEnabled = true;
                });
            }
        }, "Rubbish Clear");
    }

    public static string GetRandomCave()
    {
        return Lang.Text("Tools.Test.CeNotice");
    }

    public static string GetRandomHint()
    {
        return Lang.Text("Tools.Test.CeNotice");
    }

    public static string GetRandomPresetHint()
    {
        return Lang.Text("Tools.Test.CeNotice");
    }

    private void TextDownloadUrl_TextChanged(object sender, TextChangedEventArgs e)
    {
        try
        {
            if (!string.IsNullOrEmpty(TextDownloadName.Text) || string.IsNullOrEmpty(TextDownloadUrl.Text)) return;
            TextDownloadName.Text = ModBase.GetFileNameFromPath(WebUtility.UrlDecode(TextDownloadUrl.Text));
            StartButtonRefresh();
        }
        catch
        {
        }
    }

    private void MyTextButton_Click(object sender, EventArgs e)
    {
        var text = SystemDialogs.SelectFolder();
        if (!string.IsNullOrEmpty(text)) TextDownloadFolder.Text = text;
    }

    private void BtnDownloadOpen_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var text = TextDownloadFolder.Text;
            Directory.CreateDirectory(text);
            Basics.OpenPath(text);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "打开下载文件夹失败");
        }
    }

    private void BtnDownloadStart_Click(object sender, MouseButtonEventArgs e)
    {
        StartCustomDownload(TextDownloadUrl.Text, TextDownloadName.Text, TextDownloadFolder.Text);
        TextDownloadUrl.Text = "";
        TextDownloadUrl.Validate();
        TextDownloadUrl.ForceShowAsSuccess();
        TextDownloadName.Text = "";
        TextDownloadName.Validate();
        TextDownloadName.ForceShowAsSuccess();
        StartButtonRefresh();
    }

    private void TextDownloadUrl_ValidateChanged(object sender, RoutedEventArgs e)
    {
        StartButtonRefresh();
    }

    private void TextDownloadFolder_ValidateChanged(object sender, EventArgs e)
    {
        StartButtonRefresh();
    }

    private void TextDownloadName_ValidateChanged(object sender, EventArgs e)
    {
        StartButtonRefresh();
    }

    private void BtnClear_Click(object sender, MouseButtonEventArgs e)
    {
        RubbishClear();
    }

    // 下载正版玩家皮肤
    private void BtnSkinSave_Click(object sender, MouseButtonEventArgs e)
    {
        var id = TextSkinID.Text;
        HintService.Hint(Lang.Text("Tools.Test.Skin.Fetching"));
        ModBase.RunInNewThread(() =>
        {
            try
            {
                if (id.Length < 3)
                {
                    HintService.Hint(Lang.Text("Tools.Test.Skin.InvalidId"));
                }
                else
                {
                    var result = (string)ProfileUi.McLoginMojangUuid(id, true);
                    result = ModSkin.McSkinGetAddress(result, "Mojang");
                    result = ModSkin.McSkinDownload(result);
                    ModBase.RunInUi(() =>
                    {
                        var path = SystemDialogs.SelectSaveFile(Lang.Text("Tools.Test.Skin.Save"), $"{id}.png", Lang.Text("Tools.Test.Skin.FileFilter"));
                        ModBase.CopyFile(result, path);
                        HintService.Hint(Lang.Text("Tools.Test.Skin.Saved", id), HintType.Success);
                    });
                }
            }
            catch (Exception ex)
            {
                if (ex.ToString().Contains("429"))
                {
                    HintService.Hint(Lang.Text("Tools.Test.Skin.TooFrequent"), HintType.Error);
                    ModBase.Log($"获取正版皮肤失败（{id}）：获取皮肤太过频繁，请 5 分钟后再试！");
                }
                else
                {
                    ModBase.Log(ex, $"获取正版皮肤失败（{id}）");
                }
            }
        });
    }

    // 今日人品
    private void BtnLuck_Click(object sender, MouseButtonEventArgs e)
    {
        Jrrp();
    }

    public static int GenerateDailySeed()
    {
        var datePart = DateTime.Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        return DJB2Hash(datePart + Identify.LauncherId);
    }

    private static int DJB2Hash(string str)
    {
        var hash = 5381L;
        var prime = 33L;
        foreach (var c in str)
        {
            long charValue = c;
            hash = (hash * prime + charValue) % 0x100000000L;
        }

        return (int)(hash & 0x7FFFFFFFL);
    }

    public static string GetRating(int luckValue)
    {
        var key = luckValue switch
        {
            100 => "Tools.Test.Luck.Rating100",
            >= 95 => "Tools.Test.Luck.Rating95",
            >= 90 => "Tools.Test.Luck.Rating90",
            >= 60 => "Tools.Test.Luck.Rating60",
            >= 40 => "Tools.Test.Luck.Rating40",
            >= 30 => "Tools.Test.Luck.Rating30",
            >= 10 => "Tools.Test.Luck.Rating10",
            _ => "Tools.Test.Luck.Rating0"
        };

        return Lang.Text(key);
    }

    private void BtnCreateShortcut_Click(object sender, MouseButtonEventArgs e)
    {
        var shortcutName = Lang.Text("Tools.Test.Shortcut.FileName", ".lnk");
        var desktopName = Lang.Text("Tools.Test.Shortcut.Desktop");
        var startName = Lang.Text("Tools.Test.Shortcut.StartMenu");
        var desktop = Paths.GetSpecialPath(Environment.SpecialFolder.Desktop, shortcutName);
        var start = Paths.GetSpecialPath(Environment.SpecialFolder.StartMenu, @"Programs\" + shortcutName);
        var choice =
            ModMain.MyMsgBox(
                Lang.Text("Tools.Test.Shortcut.ConfirmMessage", desktopName, desktop, startName, start),
                Lang.Text("Tools.Test.Shortcut.SelectLocation"), Lang.Text("Common.Action.Cancel"), desktopName, startName);
        if (choice == 1)
            return;
        var shortcutPath = choice == 2 ? desktop : start;
        var locationName = choice == 2 ? desktopName : startName;
        Files.CreateShortcut(shortcutPath, Basics.ExecutablePath);
        HintService.Hint(Lang.Text("Tools.Test.Shortcut.Created", locationName), HintType.Success);
    }

    // 启动计数显示
    private void BtnLaunchCount_Click(object sender, MouseButtonEventArgs e)
    {
        ModMain.MyMsgBox(Lang.Text("Tools.Test.LaunchCount.Message", States.System.LaunchCount), Lang.Text("Tools.Test.LaunchCount.Title"));
    }

    private async void BtnAchievementPreview_Click(object sender, MouseButtonEventArgs e)
    {
        var url = GetAchievementUrl();
        ModBase.Log("[Net] 获取网络结果" + url);
        await LoadImageAsync(url);
    }

    private async Task LoadImageAsync(string imageUrl)
    {
        var client = NetworkService.GetClient();
        try
        {
            var response = await client.GetAsync(imageUrl);
            if (response.IsSuccessStatusCode)
                using (var stream = await response.Content.ReadAsStreamAsync())
                {
                    var bitmapImage = new BitmapImage();
                    bitmapImage.BeginInit();
                    bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                    bitmapImage.StreamSource = stream;
                    bitmapImage.EndInit();
                    bitmapImage.Freeze();

                    Dispatcher.Invoke(() =>
                    {
                        AchievementImage.Source = bitmapImage;
                        AchievementImage.Visibility = Visibility.Visible;
                    });
                }
            else if (response.StatusCode == HttpStatusCode.NotFound)
                Dispatcher.Invoke(() =>
                {
                    ModBase.Log("获取成就图片失败（404）");
                    HintService.Hint(Lang.Text("Tools.Test.Achievement.FetchFailed"), HintType.Error);
                });

            else
                Dispatcher.Invoke(() => ModBase.Log("获取成就图片失败（" + (int)response.StatusCode + "）"));
        }

        catch (Exception ex)
        {
            Dispatcher.Invoke(() => ModBase.Log(ex, "获取成就图片失败"));
        }
    }

    private async void BtnAchievementSave_Click(object sender, MouseButtonEventArgs e)
    {
        var url = GetAchievementUrl();
        await DownloadImageToLocalAsync(url);
    }

    private async Task DownloadImageToLocalAsync(string imageUrl)
    {
        var savePath = ModBase.pathTemp + @"Download\" + ModBase.GetHash(imageUrl) + ".png";
        var client = NetworkService.GetClient();
        try
        {
            // 异步发送 GET 请求
            var response = await client.GetAsync(imageUrl);

            // 如果响应状态码是成功的，则继续
            if (response.IsSuccessStatusCode)
            {
                // 异步读取响应内容为字节流
                var imageBytes = await response.Content.ReadAsByteArrayAsync();

                // 将字节写入本地文件
                File.WriteAllBytes(savePath, imageBytes);

                var path =
                    SystemDialogs.SelectSaveFile(Lang.Text("Tools.Test.Achievement.Save"), AchievementTitleTextBox.Text + ".png", Lang.Text("Tools.Test.Achievement.FileFilter"));
                if (string.IsNullOrEmpty(path))
                {
                    ModBase.Log("用户取消了保存操作");
                    File.Delete(savePath);
                    return;
                }

                ModBase.CopyFile(savePath, path);
                File.Delete(savePath);
                HintService.Hint(Lang.Text("Tools.Test.Achievement.Saved"), HintType.Success);
            }
            // 下载成功，返回 True
            else if (response.StatusCode == HttpStatusCode.NotFound)
            {
                // 捕获 404 错误
                ModBase.Log("获取成就图片失败（404）");
                HintService.Hint(Lang.Text("Tools.Test.Achievement.FetchFailed"), HintType.Error);
            }
            else
            {
                // 处理其他非成功状态码
                ModBase.Log("获取成就图片失败（" + (int)response.StatusCode + "）");
            }
        }

        catch (Exception ex)
        {
            // 捕获所有其他异常（如网络连接问题）
            ModBase.Log(ex, "获取成就图片失败");
        }
    }

    private string GetAchievementUrl()
    {
        var block = AchievementBlockTextBox.Text.Trim();
        var title = AchievementTitleTextBox.Text.Replace(" ", "..");
        var str1 = AchievementString1TextBox.Text.Replace(" ", "..");
        var str2 = AchievementString2TextBox.Text.Replace(" ", "..");
        var url = $"https://minecraft-api.com/api/achivements/{block}/{title}/{str1}";
        if (!string.IsNullOrEmpty(str2)) url += $"/{str2}";
        return url;
    }

    private void BtnCrash_Click(object sender, MouseButtonEventArgs e)
    {
        throw new Exception(Lang.Text("Tools.Test.Crash.ManualCrash"));
    }

    private int GetHeadSize() => CmbHeadSize.SelectedIndex switch
    {
        0 => 64,
        1 => 96,
        2 => 128,
        _ => 64
    };

    private void BtnSelectSkin_Click(object sender, RoutedEventArgs e)
    {
        var filePath = SystemDialogs.SelectFile(Lang.Text("Tools.Test.Avatar.FileFilter"),
            Lang.Text("Tools.Test.Avatar.SelectSkinFile"));
        if (!string.IsNullOrEmpty(filePath)) LoadAndGenerateHead(filePath);
    }

    private void LoadAndGenerateHead(string skinPath)
    {
        try
        {
            using (var stream = new FileStream(skinPath, FileMode.Open, FileAccess.Read))
            {
                currentSkinBitmap = new Bitmap(stream);
            }

            this.skinPath = skinPath;

            if (currentSkinBitmap.Width != currentSkinBitmap.Height)
            {
                HintService.Hint(Lang.Text("Tools.Test.Avatar.InvalidSize"), HintType.Error);
                SkinPreviewBorder.Visibility = Visibility.Collapsed;
                return;
            }

            generatedHeadBitmap = GenerateHeadFromSkin(currentSkinBitmap);

            ImgFace.Source = BitmapToBitmapImage(generatedHeadBitmap);
            ImgHair.Source = null;

            SkinPreviewBorder.Visibility = Visibility.Visible;
            HintService.Hint(Lang.Text("Tools.Test.Avatar.Generated"), HintType.Success);
        }

        catch (Exception ex)
        {
            ModBase.Log(ex, "生成头像失败");
            HintService.Hint(Lang.Text("Tools.Test.Avatar.GenerateFailed", ex.Message), HintType.Error);
            SkinPreviewBorder.Visibility = Visibility.Collapsed;
        }
    }

    private Bitmap GenerateHeadFromSkin(Bitmap skinBitmap)
    {
        var scale = skinBitmap.Width / 64;
        headSize = GetHeadSize();
        var headBitmap = new Bitmap(headSize, headSize);

        using (var g = Graphics.FromImage(headBitmap))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            DrawFaceLayer(g, skinBitmap, scale);
            if (skinBitmap.Width >= 64) DrawHairLayer(headBitmap, skinBitmap, scale);
        }

        return headBitmap;
    }

    private void DrawFaceLayer(Graphics g, Bitmap skinBitmap, int scale)
    {
        var faceRect = new Rectangle(8 * scale, 8 * scale, 8 * scale, 8 * scale);
        var faceSize = headSize - headSize / 8;
        var faceScaled = new Bitmap(faceSize, faceSize);

        using (var gFace = Graphics.FromImage(faceScaled))
        {
            gFace.InterpolationMode = InterpolationMode.NearestNeighbor;
            gFace.PixelOffsetMode = PixelOffsetMode.Half;
            gFace.DrawImage(skinBitmap, new Rectangle(0, 0, faceSize, faceSize), faceRect, GraphicsUnit.Pixel);
        }

        var offset = headSize / 16;
        g.DrawImage(faceScaled, offset, offset, faceSize, faceSize);
    }

    private void DrawHairLayer(Bitmap headBitmap, Bitmap skinBitmap, int scale)
    {
        var hairRect = new Rectangle(40 * scale, 8 * scale, 8 * scale, 8 * scale);
        var hairScaled = new Bitmap(headSize, headSize);

        using (var gHair = Graphics.FromImage(hairScaled))
        {
            gHair.InterpolationMode = InterpolationMode.NearestNeighbor;
            gHair.PixelOffsetMode = PixelOffsetMode.Half;
            gHair.DrawImage(skinBitmap, new Rectangle(0, 0, headSize, headSize), hairRect, GraphicsUnit.Pixel);
        }

        for (int x = 0, loopTo = headSize - 1; x <= loopTo; x++)
        for (int y = 0, loopTo1 = headSize - 1; y <= loopTo1; y++)
        {
            var pixel = hairScaled.GetPixel(x, y);
            if (pixel.A > 0) headBitmap.SetPixel(x, y, pixel);
        }
    }

    private void BtnSaveHead_Click(object sender, MouseButtonEventArgs e)
    {
        if (generatedHeadBitmap is null)
        {
            HintService.Hint(Lang.Text("Tools.Test.Avatar.SelectFirst"), HintType.Error);
            return;
        }

        var savePath = SystemDialogs.SelectSaveFile(Lang.Text("Tools.Test.Avatar.Save"), "Head.png");

        if (string.IsNullOrEmpty(savePath))
            return;

        generatedHeadBitmap.Save(savePath, ImageFormat.Png);
        HintService.Hint(Lang.Text("Tools.Test.Avatar.Saved"), HintType.Success);
    }

    private void CmbHeadSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (currentSkinBitmap is not null && skinPath is not null) LoadAndGenerateHead(skinPath);
    }

    private BitmapImage BitmapToBitmapImage(Bitmap bitmap)
    {
        using (var memoryStream = new MemoryStream())
        {
            bitmap.Save(memoryStream, ImageFormat.Png);
            memoryStream.Position = 0L;

            var bitmapImage = new BitmapImage();
            bitmapImage.BeginInit();
            bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
            bitmapImage.StreamSource = memoryStream;
            bitmapImage.EndInit();
            bitmapImage.Freeze();

            return bitmapImage;
        }
    }

    private void TextDownloadFolder_OnValidatedTextChanged(object sender, RoutedEventArgs e)
    {
        SaveCacheDownloadFolder(sender, e);
        TextDownloadName_ValidateChanged(sender, e);
    }

    private void BtnCalcXp_Click(object sender, MouseButtonEventArgs e)
    {
        if (!int.TryParse((TextXpLevel.Text ?? "").Trim(), out var level) || level < 0 || level > 100000)
        {
            LabXpResult.Text = "输入无效：请输入 0 到 100000 之间的整数等级。";
            return;
        }

        var total = ModMcCalc.TotalXpForLevel(level);
        var next = ModMcCalc.XpToNextLevel(level);
        var nextTotal = ModMcCalc.TotalXpForLevel(level + 1);
        LabXpResult.Text = $"等级 {level}：累计经验 {total} 点，升到 {level + 1} 级还需 {next} 点（累计 {nextTotal} 点）\n" +
                           $"对应指令：/xp give @s {total}　或　/xp set @s {level} levels";
    }

    private void BtnLevelFromXp_Click(object sender, MouseButtonEventArgs e)
    {
        if (!long.TryParse((TextXpTotal.Text ?? "").Trim(), out var totalXp) || totalXp < 0)
        {
            LabXpResult.Text = "输入无效：请输入不小于 0 的整数经验点数。";
            return;
        }

        var level = ModMcCalc.LevelForTotalXp(totalXp);
        var baseXp = ModMcCalc.TotalXpForLevel(level);
        var next = ModMcCalc.XpToNextLevel(level);
        var into = totalXp - baseXp;
        LabXpResult.Text = $"累计经验 {totalXp} 点 → 等级 {level}（本级已获得 {into} / {next} 点，距下一级还需 {Math.Max(0, next - into)} 点）";
    }

    private void BtnCalcItems_Click(object sender, MouseButtonEventArgs e)
    {
        if (!long.TryParse((TextItemCount.Text ?? "").Trim(), out var count) || count < 0)
        {
            LabItemResult.Text = "输入无效：请输入不小于 0 的整数物品数量。";
            return;
        }

        var stackSize = ComboStackSize.SelectedIndex switch { 1 => 16, 2 => 1, _ => 64 };
        var r = ModMcCalc.ConvertItemCount(count, stackSize);
        LabItemResult.Text =
            $"共 {count} 个（堆叠上限 {stackSize}）：{r.Stacks} 组 + {r.Remainder} 个\n" +
            $"潜影盒（27 格）：{r.ShulkerBoxes} 盒 + 余 {r.ShulkerRemainder} 个\n" +
            $"大箱子（54 格）：{r.DoubleChests} 箱 + 余 {r.DoubleChestRemainder} 个";
    }

    private void BtnTicksToTime_Click(object sender, MouseButtonEventArgs e)
    {
        if (!long.TryParse((TextTicks.Text ?? "").Trim(), out var ticks) || ticks < 0)
        {
            LabTimeResult.Text = "输入无效：请输入不小于 0 的整数游戏刻。";
            return;
        }

        var seconds = ModMcCalc.TicksToSeconds(ticks);
        var minutes = seconds / 60.0;
        var days = ticks / 24000.0;
        LabTimeResult.Text = $"{ticks} 游戏刻 = {seconds:0.##} 秒（约 {minutes:0.##} 分钟，约 {days:0.##} 游戏日）";
    }

    private void BtnTimeToTicks_Click(object sender, MouseButtonEventArgs e)
    {
        var text = (TextSeconds.Text ?? "").Trim();
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) &&
            !double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out seconds))
        {
            LabTimeResult.Text = "输入无效：请输入不小于 0 的秒数。";
            return;
        }

        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0)
        {
            LabTimeResult.Text = "输入无效：请输入不小于 0 的有限秒数。";
            return;
        }

        var ticks = ModMcCalc.SecondsToTicks(seconds);
        LabTimeResult.Text = $"{seconds:0.##} 秒 = {ticks} 游戏刻（约 {ticks / 24000.0:0.##} 游戏日）";
    }

    private static readonly int[] FuelBurnTicks = { 1600, 16000, 2400, 20000, 300, 100, 4000, 50 };

    private void BtnCalcFuel_Click(object sender, MouseButtonEventArgs e)
    {
        if (!long.TryParse((TextFuelCount.Text ?? "").Trim(), out var count) || count < 0)
        {
            LabFuelResult.Text = "输入无效：请输入不小于 0 的整数燃料数量。";
            return;
        }

        var index = Math.Clamp(ComboFuel.SelectedIndex, 0, FuelBurnTicks.Length - 1);
        var burnTicks = FuelBurnTicks[index];
        var smelted = ModMcCalc.SmeltCount(count, burnTicks);
        var perFuel = burnTicks / 200.0;
        var r = ModMcCalc.ConvertItemCount(smelted, 64);
        LabFuelResult.Text =
            $"{count} 个燃料（单个可烧炼 {perFuel:0.##} 个）可烧炼 {smelted} 个物品（约 {r.Stacks} 组 + {r.Remainder} 个）";
    }

    private void BtnCalcBrewing_Click(object sender, MouseButtonEventArgs e)
    {
        if (!long.TryParse((TextPotionCount.Text ?? "").Trim(), out var potions) || potions < 0)
        {
            LabBrewingResult.Text = "输入无效：请输入不小于 0 的整数药水瓶数。";
            return;
        }

        var plan = ModMcCalc.PlanBrewing(potions);
        if (potions == 0)
        {
            LabBrewingResult.Text = "0 瓶药水：无需酿造，也不需要烈焰粉。";
            return;
        }

        LabBrewingResult.Text =
            $"{potions} 瓶药水：{plan.Batches} 批（每批最多 3 瓶），需烈焰粉 {plan.BlazePowder} 个，" +
            $"耗时 {plan.Ticks} 游戏刻 = {plan.Seconds:0.##} 秒（约 {plan.Seconds / 60.0:0.##} 分钟）";
    }

    private void BtnPotionSearch_Click(object sender, MouseButtonEventArgs e)
    {
        _RefreshPotionRecipes();
    }

    private void BtnPotionAll_Click(object sender, MouseButtonEventArgs e)
    {
        TextPotionSearch.Text = "";
        if (ComboPotionCategory.SelectedIndex != 0)
            ComboPotionCategory.SelectedIndex = 0;
        else
            _RefreshPotionRecipes();
    }

    private void _RefreshPotionRecipes()
    {
        var keyword = (TextPotionSearch.Text ?? "").Trim();
        var category = ComboPotionCategory.SelectedIndex <= 0
            ? ModPotionRecipes.CategoryAll
            : ModPotionRecipes.Categories[Math.Min(ComboPotionCategory.SelectedIndex - 1,
                ModPotionRecipes.Categories.Length - 1)];
        var recipes = ModPotionRecipes.Filter(keyword, category);
        LabPotionResult.Text = ModPotionRecipes.FormatList(recipes, keyword, category);
    }

    private void BtnLocateChunk_Click(object sender, MouseButtonEventArgs e)
    {
        if (!int.TryParse((TextChunkX.Text ?? "").Trim(), out var x) ||
            !int.TryParse((TextChunkZ.Text ?? "").Trim(), out var z))
        {
            LabChunkResult.Text = "输入无效：X 与 Z 必须是整数（可为负数）。";
            return;
        }

        var yText = (TextChunkY.Text ?? "").Trim();
        var y = 64;
        if (yText.Length > 0 && !int.TryParse(yText, out y))
        {
            LabChunkResult.Text = "输入无效：Y 必须是整数（可留空，默认按 64 计算三维距离）。";
            return;
        }

        LabChunkResult.Text = ModChunkLocator.Format(x, y, z);
    }

    private void BtnGameTime_Click(object sender, MouseButtonEventArgs e)
    {
        if (!long.TryParse((TextGameTicks.Text ?? "").Trim(), out var ticks) || ticks < 0)
        {
            LabGameTimeResult.Text = "输入无效：游戏刻必须是不小于 0 的整数（0–23999 为一整天）。";
            return;
        }

        if (!long.TryParse((TextGameDay.Text ?? "").Trim(), out var day) || day < 0)
        {
            LabGameTimeResult.Text = "输入无效：游戏天数必须是不小于 0 的整数。";
            return;
        }

        LabGameTimeResult.Text = ModGameTime.Format(ticks, day);
    }

    private void BtnCalcBeacon_Click(object sender, MouseButtonEventArgs e)
    {
        var level = ComboBeaconLevel.SelectedIndex + 1;
        LabBeaconResult.Text = ModPracticalCalc.FormatBeacon(level);
    }

    private void BtnCalcFurnace_Click(object sender, MouseButtonEventArgs e)
    {
        if (!int.TryParse((TextFurnaceCount.Text ?? "").Trim(), out var furnaces) || furnaces <= 0)
        {
            LabFurnaceResult.Text = "输入无效：熔炉数量必须是大于 0 的整数。";
            return;
        }

        if (!long.TryParse((TextFurnaceItems.Text ?? "").Trim(), out var items) || items < 0)
        {
            LabFurnaceResult.Text = "输入无效：物品数量必须是不小于 0 的整数。";
            return;
        }

        LabFurnaceResult.Text = ModPracticalCalc.FormatFurnace(furnaces, items);
    }

    private void BtnCalcPortal_Click(object sender, MouseButtonEventArgs e)
    {
        if (!int.TryParse((TextPortalX.Text ?? "").Trim(), out var x) ||
            !int.TryParse((TextPortalZ.Text ?? "").Trim(), out var z))
        {
            LabPortalResult.Text = "输入无效：X 与 Z 必须是整数（可为负数）。";
            return;
        }

        var fromOverworld = ComboPortalDirection.SelectedIndex <= 0;
        LabPortalResult.Text = ModPracticalCalc.FormatPortal(x, z, fromOverworld);
    }

    private void BtnCalcComparator_Click(object sender, MouseButtonEventArgs e)
    {
        if (!long.TryParse((TextComparatorItems.Text ?? "").Trim(), out var items) || items < 0)
        {
            LabComparatorResult.Text = "输入无效：物品总数必须是不小于 0 的整数。";
            return;
        }

        var maxStack = ComboComparatorStack.SelectedIndex switch { 1 => 16, 2 => 1, _ => 64 };
        var containerIndex = Math.Max(0, ComboComparatorContainer.SelectedIndex);
        LabComparatorResult.Text = ModPracticalCalc.FormatComparator(containerIndex, items, maxStack);
    }

    private void BtnCalcCircle_Click(object sender, MouseButtonEventArgs e)
    {
        if (!int.TryParse((TextCircleDiameter.Text ?? "").Trim(), out var diameter))
        {
            LabCircleResult.Text = "输入无效：圆的直径必须是 3 到 99 之间的整数。";
            return;
        }

        LabCircleResult.Text = ModPracticalCalc.FormatPixelCircle(diameter);
    }

    private void BtnCalcDistance_Click(object sender, MouseButtonEventArgs e)
    {
        if (!int.TryParse((TextDistX1.Text ?? "").Trim(), out var x1) ||
            !int.TryParse((TextDistZ1.Text ?? "").Trim(), out var z1) ||
            !int.TryParse((TextDistX2.Text ?? "").Trim(), out var x2) ||
            !int.TryParse((TextDistZ2.Text ?? "").Trim(), out var z2))
        {
            LabDistanceResult.Text = "输入无效：起点与终点的 X / Z 坐标都必须是整数（可为负数）。";
            return;
        }

        LabDistanceResult.Text = ModPracticalCalc.FormatDistance(x1, z1, x2, z2);
    }

    private void BtnQueryOre_Click(object sender, MouseButtonEventArgs e)
    {
        var index = Math.Max(0, ComboOre.SelectedIndex);
        LabOreResult.Text = ModPracticalCalc.FormatOre(index);
    }

    private void BtnCalcEnchantTable_Click(object sender, MouseButtonEventArgs e)
    {
        if (!int.TryParse((TextBookshelfCount.Text ?? "").Trim(), out var bookshelves))
        {
            LabEnchantTableResult.Text = "输入无效：已放置书架数量必须是 0 到 15 之间的整数。";
            return;
        }

        LabEnchantTableResult.Text = ModPracticalCalc.FormatEnchantTable(bookshelves);
    }

    private void BtnCalcLight_Click(object sender, MouseButtonEventArgs e)
    {
        var sourceIndex = Math.Max(0, ComboLightSource.SelectedIndex);
        var modern = ComboLightRule.SelectedIndex <= 0;
        LabLightResult.Text = ModPracticalCalc.FormatLight(sourceIndex, modern);
    }

    private void BtnCalcDurability_Click(object sender, MouseButtonEventArgs e)
    {
        if (!int.TryParse((TextMaxDurability.Text ?? "").Trim(), out var durability))
        {
            LabDurabilityResult.Text = "输入无效：最大耐久必须是 1 到 100000 之间的整数。";
            return;
        }

        if (!int.TryParse((TextMissingDurability.Text ?? "").Trim(), out var missing))
        {
            LabDurabilityResult.Text = "输入无效：已损失耐久必须是 0 到最大耐久之间的整数。";
            return;
        }

        var level = Math.Clamp(ComboUnbreaking.SelectedIndex, 0, 3);
        LabDurabilityResult.Text = ModPracticalCalc.FormatDurability(durability, level, missing);
    }

    private void BtnCalcRedstone_Click(object sender, MouseButtonEventArgs e)
    {
        if (!int.TryParse((TextRedstoneStart.Text ?? "").Trim(), out var start) ||
            !int.TryParse((TextRedstoneDust.Text ?? "").Trim(), out var dust))
        {
            LabRedstoneResult.Text = "输入无效：起始信号强度与红石粉格数都必须是整数。";
            return;
        }

        LabRedstoneResult.Text = ModPracticalCalc.FormatRedstone(start, dust);
    }

    private static bool TryParseNumber(string? text, out double value)
    {
        var s = (text ?? "").Trim();
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return true;
        return double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
    }

    private void BtnCalcArmor_Click(object sender, MouseButtonEventArgs e)
    {
        if (!TryParseNumber(TextArmorPoints.Text, out var armor) ||
            !TryParseNumber(TextArmorToughness.Text, out var toughness) ||
            !TryParseNumber(TextArmorDamage.Text, out var damage))
        {
            LabArmorResult.Text = "输入无效：护甲值、盔甲韧性与伤害值都必须是数值。";
            return;
        }

        LabArmorResult.Text = ModPracticalCalc.FormatArmor(armor, toughness, damage);
    }

    private void _SyncExplosivePower()
    {
        var index = ComboExplosive.SelectedIndex;
        if (index < 0 || index >= ModPracticalCalc.Explosives.Length || TextExplosivePower is null) return;
        var power = ModPracticalCalc.Explosives[index].Power;
        if (power > 0) TextExplosivePower.Text = power.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private void BtnCalcExplosion_Click(object sender, MouseButtonEventArgs e)
    {
        if (!TryParseNumber(TextExplosivePower.Text, out var power) ||
            !TryParseNumber(TextExplosionDistance.Text, out var distance) ||
            !TryParseNumber(TextExplosionExposure.Text, out var exposure) ||
            !TryParseNumber(TextExplosionArmor.Text, out var armor) ||
            !TryParseNumber(TextExplosionToughness.Text, out var toughness))
        {
            LabExplosionResult.Text = "输入无效：威力、距离、暴露度、护甲值与盔甲韧性都必须是数值。";
            return;
        }

        if (!int.TryParse((TextExplosionProtection.Text ?? "").Trim(), out var protection) ||
            !int.TryParse((TextExplosionBlastProtection.Text ?? "").Trim(), out var blastProtection))
        {
            LabExplosionResult.Text = "输入无效：保护总等级与爆炸保护总等级都必须是整数。";
            return;
        }

        var resistance = Math.Clamp(ComboExplosionResistance.SelectedIndex, 0, 5);
        var difficulty = Math.Clamp(ComboExplosionDifficulty.SelectedIndex, 0, 3);
        var explosiveIndex = Math.Max(0, ComboExplosive.SelectedIndex);
        LabExplosionResult.Text = ModPracticalCalc.FormatExplosion(explosiveIndex, power, distance, exposure, armor,
            toughness, protection, blastProtection, resistance, difficulty);
    }

    private void _SyncToolSpeed()
    {
        var index = ComboToolMaterial.SelectedIndex;
        if (index < 0 || index >= ModPracticalCalc.ToolMaterials.Length || TextBreakSpeed is null) return;
        var speed = ModPracticalCalc.ToolMaterials[index].Speed;
        if (speed > 0) TextBreakSpeed.Text = speed.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private void BtnCalcBreaking_Click(object sender, MouseButtonEventArgs e)
    {
        if (!TryParseNumber(TextBreakSpeed.Text, out var baseSpeed) ||
            !TryParseNumber(TextBreakHardness.Text, out var hardness))
        {
            LabBreakingResult.Text = "输入无效：工具基础速度与方块硬度都必须是数值。";
            return;
        }

        if (!int.TryParse((TextBreakEfficiency.Text ?? "").Trim(), out var efficiency) ||
            !int.TryParse((TextBreakHaste.Text ?? "").Trim(), out var haste) ||
            !int.TryParse((TextBreakFatigue.Text ?? "").Trim(), out var fatigue))
        {
            LabBreakingResult.Text = "输入无效：效率等级、急迫等级与挖掘疲劳等级都必须是整数。";
            return;
        }

        var toolIndex = Math.Max(0, ComboToolMaterial.SelectedIndex);
        LabBreakingResult.Text = ModPracticalCalc.FormatBreaking(toolIndex, baseSpeed, hardness, efficiency, haste,
            fatigue, CheckBreakOnGround.Checked == true, CheckBreakHeadUnderwater.Checked == true,
            CheckBreakAquaAffinity.Checked == true, CheckBreakCorrectTool.Checked == true);
    }
}
