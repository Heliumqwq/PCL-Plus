# PCL+ 1.16.0 变更说明 —— 实用工具扩充（版本包校验解包、坐标换算）

生成时间：2027-01-01　版本：PCL+ 1.16.0（code 219）
基线：PCL CE 2.12.1，本改版在其之上叠加功能与修复。

---

## 一、新增功能（全部复用现有页面与分类，不新增侧栏入口）

### 1. 版本打包+：校验与解包已有版本包

- 新增 [ModVersionPack.cs](../PCL-Plus/Plain%20Craft%20Launcher%202/Modules/ModVersionPack.cs) 能力：
  - `InspectPack(exePath)`：只读校验已有版本包 EXE 的 `PCLPACK1` 尾部与负载 SHA-256，读取清单并统计条目数、解压后大小与负载大小，将组件枚举转换为中文名称。
  - `ExtractExistingPackAsync(exePath, targetDir, progress, ct)`：校验后将负载解包到指定目录，还原为独立游戏文件夹（保留 versions / libraries / assets / mods / resourcepacks / shaderpacks / config 等结构）。
- [PageToolsPack.xaml](../PCL-Plus/Plain%20Craft%20Launcher%202/Pages/PageTools/PageToolsPack.xaml) / [PageToolsPack.xaml.cs](../PCL-Plus/Plain%20Craft%20Launcher%202/Pages/PageTools/PageToolsPack.xaml.cs) 新增「校验与解包已有版本包」卡片：选择版本包校验、展示版本 / 组件 / 主类 / 文件数 / 大小 / SHA-256、解包到目录并打开解压目录。

### 2. 种子查找器：坐标换算（主世界 ↔ 下界）

- 新增 `ModSeedMap.ConvertCoordinates(x, z, from, to)`：主世界 → 下界按 1:8 缩放、下界 → 主世界按 8 倍放大，坐标向下取整；同维度或涉及末地时保持原坐标。
- [PageToolsSeed.xaml](../PCL-Plus/Plain%20Craft%20Launcher%202/Pages/PageTools/PageToolsSeed.xaml) / [PageToolsSeed.xaml.cs](../PCL-Plus/Plain%20Craft%20Launcher%202/Pages/PageTools/PageToolsSeed.xaml.cs) 新增「坐标换算（主世界 ↔ 下界）」卡片：输入 X / Z、选择换算方向、一键换算并复制结果。

## 二、验证

- 离线测试 `test5` 扩充到 **41 项全部通过**（新增坐标换算 5 项：主世界→下界、下界→主世界、负数向下取整、同维度、末地不变）。
- 离线测试 `test7` 扩充到 **67 项全部通过**（新增版本包校验 6 项：有效包校验、组件中文映射、条目数与大小、主类、普通 EXE 拒绝、已有版本包解包）。
- 主工程 Release x64 编译 0 错误，单文件发布成功。
- 宣传片锁定状态保持不变，本轮未触碰任何宣传片文件。

## 三、产物与校验

- 成品：`dist/PCL+ 1.16.0.exe`（24,958,245 字节）
  - SHA-256：`da30a2c93db265d0f9d9ac5e125d446d10ffe94042bd747c654b0838d0aa2fa8`
- 源码快照：`sources/PCL+ 1.16.0-source.zip`（4,735,920 字节，1191 个文件）
  - SHA-256：`deba3aaa08951be89821f1dde0796598d6c643bfa7ccf2ff3fe84e51a3e82abe`
- 版本号：1.15.0（code 218）→ 1.16.0（code 219），四语言更新公告已追加 1.16.0 条目。
