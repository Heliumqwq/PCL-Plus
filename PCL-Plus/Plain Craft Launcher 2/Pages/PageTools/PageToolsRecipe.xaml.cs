using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using PCL.Core.UI;

namespace PCL;

/// <summary>配方查询+：离线读取实例配方、中文搜索并展开合成树。</summary>
public partial class PageToolsRecipe
{
    private RecipeBook? _book;
    private Task<RecipeBook?>? _loadTask;
    private string _bookKey = "";
    private readonly List<string> _resultIds = [];
    private bool _loading;

    public PageToolsRecipe()
    {
        InitializeComponent();
        PageEnter += _OnPageEnter;
    }

    private static string _InstanceKey(McInstance? inst) =>
        inst is null ? "" : (inst.PathInstance ?? "") + "|" + (inst.PathIndie ?? "");

    private void _ResetBookCache()
    {
        _book = null;
        _loadTask = null;
        _resultIds.Clear();
        ComboResult.Items.Clear();
        LabTree.Text = "";
    }

    private void _OnPageEnter()
    {
        _RefreshInstanceInfo();
        var key = _InstanceKey(ModInstanceList.McMcInstanceSelected);
        if (!string.Equals(_bookKey, key, StringComparison.OrdinalIgnoreCase))
        {
            _ResetBookCache();
            _bookKey = key;
            LabRecipes.Text = "已切换实例，请点击「搜索配方」重新读取。";
        }

        if (_book is null && !_loading)
            _ = EnsureBookAsync();
    }

    private void _RefreshInstanceInfo()
    {
        var instance = ModInstanceList.McMcInstanceSelected;
        LabInstance.Text = instance is null
            ? "当前未选择实例：请先在启动页选择一个实例，再进入本页读取配方。"
            : $"当前实例：{instance.Name}　实例目录：{instance.PathIndie}";
    }

    private async Task<RecipeBook?> EnsureBookAsync()
    {
        if (_book is not null) return _book;
        if (_loadTask is not null) return await _loadTask;

        var instance = ModInstanceList.McMcInstanceSelected;
        var instanceKey = _InstanceKey(instance);
        if (!string.Equals(_bookKey, instanceKey, StringComparison.OrdinalIgnoreCase))
        {
            _ResetBookCache();
            _bookKey = instanceKey;
        }

        if (instance is null)
        {
            LabStatus.Text = "未选择实例，无法读取配方。";
            return null;
        }

        _loading = true;
        BtnSearch.IsEnabled = false;
        BtnTree.IsEnabled = false;
        BtnUsage.IsEnabled = false;
        BtnCopy.IsEnabled = false;
        BtnExport.IsEnabled = false;
        BtnReload.IsEnabled = false;
        BtnClear.IsEnabled = false;
        LabStatus.Text = "正在读取实例配方与物品名称……（首次读取客户端 jar 可能需要几秒）";

        var instanceDir = instance.PathInstance;
        var indieDir = instance.PathIndie;
        var mcRoot = ModFolder.mcFolderSelected;

        _loadTask = Task.Run(() =>
        {
            var jars = RecipeBook.CollectInstanceJars(instanceDir, indieDir, mcRoot);
            if (jars.Count == 0) return (RecipeBook?)null;
            return RecipeBook.Load(jars);
        });

        var retry = false;
        try
        {
            var book = await _loadTask;
            if (!string.Equals(instanceKey, _InstanceKey(ModInstanceList.McMcInstanceSelected), StringComparison.OrdinalIgnoreCase))
            {
                // 读取期间切换了实例：丢弃旧结果并为新实例重新加载
                _book = null;
                _loadTask = null;
                retry = true;
                return null;
            }

            _book = book;
            if (book is null)
            {
                _loadTask = null;
                LabStatus.Text = "没有找到可读取的 jar（实例目录与 mods 目录均为空）。";
            }
            else
            {
                var nameCount = book.Recipes.Count(r => !string.IsNullOrEmpty(book.DisplayName(r.Result)));
                LabStatus.Text =
                    $"已读取 {book.LoadedJars.Count} 个 jar：{book.Recipes.Count} 条配方，{book.Names.Count} 条中文名称（其中 {nameCount} 条配方有中文产物名）。" +
                    (book.Warnings.Count > 0 ? $"\n跳过 {book.Warnings.Count} 个无法读取的 jar：{string.Join("；", book.Warnings.Take(3))}" : "");
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Recipe] 读取配方失败", ModBase.LogLevel.Debug);
            LabStatus.Text = "读取配方失败：" + ex.Message;
            _loadTask = null;
        }
        finally
        {
            _loading = false;
            BtnSearch.IsEnabled = true;
            BtnTree.IsEnabled = true;
            BtnUsage.IsEnabled = true;
            BtnCopy.IsEnabled = true;
            BtnExport.IsEnabled = true;
            BtnReload.IsEnabled = true;
            BtnClear.IsEnabled = true;
            if (retry && IsLoaded) _ = EnsureBookAsync();
        }

        return _book;
    }

    private void _HandleRecipeError(Exception ex)
    {
        ModBase.Log(ex, "[Recipe] 操作失败", ModBase.LogLevel.Debug);
        LabStatus.Text = "操作失败：" + ex.Message;
    }

    private async void BtnSearch_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            await SearchAsync();
        }
        catch (Exception ex)
        {
            _HandleRecipeError(ex);
        }
    }

    private async void BtnTree_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            await BuildTreeAsync();
        }
        catch (Exception ex)
        {
            _HandleRecipeError(ex);
        }
    }

    private async void BtnRandom_Click(object sender, MouseButtonEventArgs e)
    {
        var book = await EnsureBookAsync();
        if (book is null) return;
        var candidates = book.Recipes.Where(r => !string.IsNullOrWhiteSpace(r.Result)).ToList();
        if (candidates.Count == 0)
        {
            HintService.Hint("当前实例没有可用的配方。", HintType.Info);
            return;
        }

        var pick = candidates[Random.Shared.Next(candidates.Count)];
        var name = book.DisplayName(pick.Result);
        TextQuery.Text = pick.Result;
        await SearchAsync();
        HintService.Hint("随机配方：" + (string.IsNullOrEmpty(name) ? pick.Result : name), HintType.Success);
    }

    private void BtnClear_Click(object sender, MouseButtonEventArgs e)
    {
        TextQuery.Text = "";
        ComboResult.Items.Clear();
        _resultIds.Clear();
        LabRecipes.Text = "";
        LabTree.Text = "";
        LabStatus.Text = "已清空查询条件与结果。";
    }

    private string GetCurrentResultText()
    {
        var tree = (LabTree.Text ?? "").Trim();
        var recipes = (LabRecipes.Text ?? "").Trim();
        var treeReady = tree.Length > 0 && !tree.StartsWith("已列出", StringComparison.Ordinal) &&
                        !tree.StartsWith("搜索后", StringComparison.Ordinal) &&
                        !tree.StartsWith("已列出配方", StringComparison.Ordinal);
        return treeReady ? tree : recipes;
    }

    private void BtnExport_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var text = GetCurrentResultText();
            if (string.IsNullOrWhiteSpace(text))
            {
                HintService.Hint("当前没有可导出的结果。", HintType.Info);
                return;
            }

            var path = SystemDialogs.SelectSaveFile("导出配方查询结果", "配方查询结果.txt",
                "文本文件 (*.txt)|*.txt", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            if (string.IsNullOrWhiteSpace(path)) return;
            if (!path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) path += ".txt";
            File.WriteAllText(path, text, new UTF8Encoding(true));
            HintService.Hint("已导出到：" + path, HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Recipe] 导出结果失败", ModBase.LogLevel.Debug);
            HintService.Hint("导出失败：" + ex.Message, HintType.Error);
        }
    }

    private async void BtnUsage_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            await SearchUsageAsync();
        }
        catch (Exception ex)
        {
            _HandleRecipeError(ex);
        }
    }

    private void BtnCopy_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            var tree = (LabTree.Text ?? "").Trim();
            var recipes = (LabRecipes.Text ?? "").Trim();
            var treeReady = tree.Length > 0 && !tree.StartsWith("已列出", StringComparison.Ordinal) &&
                            !tree.StartsWith("搜索后", StringComparison.Ordinal) &&
                            !tree.StartsWith("已列出配方", StringComparison.Ordinal);
            var text = treeReady ? tree : recipes;
            if (string.IsNullOrWhiteSpace(text))
            {
                HintService.Hint("当前没有可复制的结果。", HintType.Info);
                return;
            }

            Clipboard.SetText(text);
            HintService.Hint("已复制当前结果到剪贴板。", HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Recipe] 复制结果失败", ModBase.LogLevel.Debug);
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }

    private async Task SearchUsageAsync()
    {
        var query = (TextQuery.Text ?? "").Trim();
        if (query.Length == 0)
        {
            HintService.Hint("请输入材料名称或 ID，例如：橡木木板 / oak_planks / #minecraft:planks。", HintType.Info);
            return;
        }

        var book = await EnsureBookAsync();
        if (book is null) return;

        var recipes = book.SearchByIngredient(query, 80);
        _resultIds.Clear();
        ComboResult.Items.Clear();

        if (recipes.Count == 0)
        {
            LabRecipes.Text = $"没有找到会消耗「{query}」的配方。\n可尝试：材料 ID（如 oak_planks）、中文名（如 橡木木板）或标签（如 #minecraft:planks）。";
            LabTree.Text = "";
            return;
        }

        foreach (var id in recipes.Select(r => r.Result).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var name = book.DisplayName(id);
            _resultIds.Add(id);
            ComboResult.Items.Add(new MyComboBoxItem { Content = string.IsNullOrEmpty(name) ? id : $"{name} [{id}]" });
        }

        ComboResult.SelectedIndex = 0;
        LabRecipes.Text = "材料用途（以下配方会消耗该材料）：\n" + string.Join("\n", recipes.Select((r, i) =>
        {
            var name = book.DisplayName(r.Result);
            var title = string.IsNullOrEmpty(name) ? r.Result : $"{name} [{r.Result}]";
            var ings = r.Ingredients.Count == 0
                ? "    （材料无法解析）"
                : string.Join("\n", r.Ingredients.Select(ing => "    " + FormatIngredient(book, ing)));
            return $"[{i + 1}] {title} ×{r.Count}  （{r.Type}，来源 {r.Source}）\n{ings}";
        }));
        LabTree.Text = "已列出会消耗该材料的配方。可在「选择产物」中挑选产物，再点击「展开合成树」。";
    }

    private void BtnReload_Click(object sender, MouseButtonEventArgs e)
    {
        _ResetBookCache();
        _bookKey = _InstanceKey(ModInstanceList.McMcInstanceSelected);
        LabRecipes.Text = "已清除缓存，请点击「搜索配方」重新读取。";
        _RefreshInstanceInfo();
        _ = EnsureBookAsync();
    }

    private async Task SearchAsync()
    {
        var query = (TextQuery.Text ?? "").Trim();
        if (query.Length == 0)
        {
            HintService.Hint("请输入要查询的物品名称或 ID。", HintType.Info);
            return;
        }

        var book = await EnsureBookAsync();
        if (book is null) return;

        var recipes = book.Search(query, 80);
        _resultIds.Clear();
        ComboResult.Items.Clear();

        if (recipes.Count == 0)
        {
            LabRecipes.Text = $"没有找到与「{query}」匹配的配方。\n可尝试：钻石镐 / diamond / plank / 熔炉 / stick；带 #标签 可反查使用某标签的配方。";
            LabTree.Text = "";
            return;
        }

        // 产物去重作为合成树候选
        foreach (var id in recipes.Select(r => r.Result).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var name = book.DisplayName(id);
            _resultIds.Add(id);
            ComboResult.Items.Add(new MyComboBoxItem { Content = string.IsNullOrEmpty(name) ? id : $"{name} [{id}]" });
        }

        ComboResult.SelectedIndex = 0;

        LabRecipes.Text = string.Join("\n", recipes.Select((r, i) =>
        {
            var name = book.DisplayName(r.Result);
            var title = string.IsNullOrEmpty(name) ? r.Result : $"{name} [{r.Result}]";
            var ings = r.Ingredients.Count == 0
                ? "    （材料无法解析）"
                : string.Join("\n", r.Ingredients.Select(ing => "    " + FormatIngredient(book, ing)));
            return $"[{i + 1}] {title} ×{r.Count}  （{r.Type}，来源 {r.Source}）\n{ings}";
        }));
        LabTree.Text = "已列出配方。可在「选择产物」中挑选，再点击「展开合成树」，或点击「复制结果」。";
    }

    private static string FormatIngredient(RecipeBook book, RecipeIngredient ing)
    {
        var parts = ing.Options.Select(opt =>
        {
            if (opt.StartsWith("#"))
            {
                var items = book.ResolveTag(opt);
                var preview = items.Take(4).Select(x => book.DisplayName(x) is { Length: > 0 } n ? n : x);
                var more = items.Count > 4 ? $" 等 {items.Count} 种" : "";
                return $"{opt}（{string.Join(" / ", preview)}{more}）";
            }

            var name = book.DisplayName(opt);
            return string.IsNullOrEmpty(name) ? opt : $"{name} [{opt}]";
        });
        var text = string.Join(" / ", parts);
        return ing.Count > 1 ? $"{text} ×{ing.Count}" : text;
    }

    private async Task BuildTreeAsync()
    {
        var book = await EnsureBookAsync();
        if (book is null) return;

        string itemId;
        if (_resultIds.Count > 0 && ComboResult.SelectedIndex >= 0 && ComboResult.SelectedIndex < _resultIds.Count)
        {
            itemId = _resultIds[ComboResult.SelectedIndex];
        }
        else
        {
            var query = (TextQuery.Text ?? "").Trim();
            if (query.Length == 0)
            {
                HintService.Hint("请先搜索并选择产物，或直接输入物品 ID。", HintType.Info);
                return;
            }

            // 直接输入中文名时先查一次
            var matches = book.Search(query, 10);
            if (matches.Count > 0)
                itemId = matches[0].Result;
            else
                itemId = RecipeBook.NormalizeId(query);
        }

        var tree = book.BuildTree(itemId, 6);
        LabTree.Text = tree.Text;
        if (tree.Root?.Recipe is null && string.IsNullOrEmpty(book.DisplayName(itemId)) && book.GetRecipesFor(itemId).Count == 0)
            HintService.Hint("没有找到该物品的配方，已显示基础材料。", HintType.Info);
    }
}
