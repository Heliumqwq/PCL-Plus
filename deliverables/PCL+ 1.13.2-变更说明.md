# PCL+ 1.13.2 变更说明 —— 今日人品 67 彩蛋与宣传片锁定

生成时间：2026-12-31　版本：PCL+ 1.13.2（code 216）
基线：PCL CE 2.12.1，本改版在其之上叠加功能与修复。

---

## 一、今日人品 67 彩蛋

- 新增 [ModDailyLuck.cs](../PCL-Plus/Plain%20Craft%20Launcher%202/Modules/ModDailyLuck.cs)：纯 BCL 消息生成逻辑，不依赖 WPF，便于离线测试。
- 当今日人品值等于 `67` 时，`BuildMessage` 直接返回固定内容 `!?67676767676767?!`，不读取也不拼接普通好 / 差文案。
- 其余数值（0–66、68–100）保持原有行为：`>= 60` 使用 `Tools.Test.Luck.MessageGood`，`< 60` 使用 `Tools.Test.Luck.MessageBad`，并按原逻辑传入人品值与评分；`<= 30` 仍以警告样式显示。
- [PageToolsTest.xaml.cs](../PCL-Plus/Plain%20Craft%20Launcher%202/Pages/PageTools/PageToolsTest.xaml.cs) 的 `Jrrp()` 改为通过 `ModDailyLuck.BuildMessage` 生成提示内容，再交给 `ModMain.MyMsgBox` 显示。

## 二、宣传片永久锁定

自本次操作完成后，宣传片相关的全部配置、文案、素材及版本内容永久停止修改、调整、更新或迭代：

- 锁定范围：`D:\PCL+github` 下全部宣传片成品（官网风格版 / 纯音乐卡点版 / 配音版）、封面、字幕、B 站文案与简介；`D:\Temp\pclplus-video` 下全部渲染脚本、配置、音乐、中间产物与备份。
- 锁定方式：文件设置只读属性，并通过 ACL 拒绝当前用户与 `Everyone` 的写入 / 追加 / 删除 / 改属性 / 改权限；视频工程目录同样拒绝写入与删除子项。
- 校验清单：`D:\PCL+github\宣传片锁定清单.json` 记录全部锁定文件的 SHA-256、大小与锁定状态，配套校验脚本 `D:\PCL+github\verify-promo-lock.ps1` 可随时复核。
- 不再更新宣传片版本号、版本数量、文案、封面或视频文件；后续启动器版本迭代不影响已锁定的宣传片内容。

## 三、验证

- 新增离线测试 `D:\Temp\pcl-audit\test6`：9 项断言全部通过，覆盖 67 精确输出 `!?67676767676767?!`、不触发普通文案回调、长度 18、60 / 59 / 0 / 100 的原有分支以及 66 / 68 不受影响。
- 主工程 Release x64 编译 0 错误，单文件发布成功。
- 宣传片锁定校验：清单内文件全部只读、ACL 拒绝写入、哈希一致，脚本模拟写入全部失败。

## 四、产物与校验

- 成品：`dist/PCL+ 1.13.2.exe`（24,870,693 字节）
  - SHA-256：`83727819437d5ad525d62492d5b66f89dd2442f08d2eb92b48f6de596890d559`
- 源码快照：`sources/PCL+ 1.13.2-source.zip`（4,709,483 字节，1187 个文件）
  - SHA-256：`57c9f00f9eab0da70edd7ef47724fe88749b24e5b1432daf9b280474719ee90f`
- 版本号：1.13.1（code 215）→ 1.13.2（code 216），四语言更新公告已追加 1.13.2 条目。
