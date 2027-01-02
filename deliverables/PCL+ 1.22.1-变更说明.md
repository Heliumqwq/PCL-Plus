# PCL+ 1.22.1 变更说明 —— 修复下载分类页面报错

生成时间：2027-01-02　版本：PCL+ 1.22.1（code 235）
基线：PCL CE 2.12.1，本改版在其之上叠加功能与修复。

---

## 一、修复内容

- 问题现象：下载页除 Minecraft 本体下载外，点击模组、整合包、数据包、资源包、光影、世界与收藏等分类时弹出错误，页面无法打开。
- 根因：`PageDownload/Comp/PageComp.xaml` 中「多选」「全选本页」「下载选中」三个 `MyButton` 的 `Click` 处理器在 `PageComp.xaml.cs` 中使用了 `EventArgs`，而 `MyButton.Click` 委托要求 `MouseButtonEventArgs`，导致 XAML 初始化时抛出 `XamlParseException`，所有使用 `PageComp` 的下载分类页面均初始化失败。
- 修复：将 `BtnMultiSelect_Click`、`BtnSelectAll_Click`、`BtnBatchDownload_Click` 的参数类型改为 `MouseButtonEventArgs`，与 `MyButton.ClickEventHandler` 签名一致。

## 二、验证

- 根据用户提供的 1.22.0 运行日志定位到 `PageDownloadDataPack` / `PageDownloadResourcePack` 初始化异常栈，确认修复对应全部使用 `PageComp` 的下载分类。
- 主工程 Release x64 编译 0 错误，单文件发布成功。
- 离线测试 `test1` 21 项、`test5` 48 项、`test6` 17 项、`test7` 67 项、`test9` 106 项保持全部通过。
- 宣传片锁定状态保持不变，本轮未触碰任何宣传片文件。

## 三、产物与校验

- 成品：`dist/PCL+ 1.22.1.exe`（25,076,005 字节）
  - SHA-256：`01b855c0484588c4ea4fd9332ef943170b399f76ee9a280f1df7da1ecd782258`
- 源码快照：`sources/PCL+ 1.22.1-source.zip`（4,775,354 字节，1200 个文件）
  - SHA-256：`852ccf297d48bd705bf6b564bbbf437611a661a8cb8da9e29db225f8e3f82cb8`
- 版本号：1.22.0（code 234）→ 1.22.1（code 235），四语言更新公告已追加 1.22.1 条目。
