# PCL+ 全量差异清单（截至 1.23.2）

基线：PCL CE（PCL 社区版）2.12.1　当前版本：PCL+ 1.23.2
每条给出「功能 — 实现方式」；以下条目包含原版已有功能的增强版与本改版新增功能。

---

## 1. 启动器本体、界面与设置

- 改名 PCL+、窗口标题描边、独立关于页 — 修改 `metadata.json`、窗口标题与资源。
- 停用全部遥测上报，恢复社区版被限制的下载与安装功能 — 网络调用与设置项开关改造。
- 一键更新（1.13.0）：更新页支持真正的远程一键更新，点击后自动检查版本、下载、SHA-256/大小/PE 头校验、备份替换并重启生效；默认更新源为公开免费的 GitHub Releases API（`https://api.github.com/repos/Heliumqwq/PCL-Plus/releases/latest`），可在界面配置为任意远程地址或自托管 JSON 清单，拒绝本机回环地址；支持进度与取消、失败自动重试 3 次、替换后哈希复核、替换失败或新版本 5 秒内异常退出自动回滚并弹窗说明原因；原 127.0.0.1 更新源与付费 CDK 依赖已移除 — `Modules/Updates/ModSelfUpdate.cs`、`Modules/Updates/UpdatesPclPlusModel.cs`、`Pages/PageSetup/PageSetupUpdate.xaml(.cs)`、`PCL.Core/App/Config.cs`（`Update.UpdateSourceUrl`）、`PCL.Core/App/Essentials/UpdateHelper.cs`、`UpdateService.cs`。
- 彩色主题：静态 / 动态彩色主题与「彩虹（静态）」「彩虹（动态）」，色相跨度、彩度、流动速度可调且全部免费 — 主题配置项 + 画刷 / 动画渲染层（`PageSetupUI` 彩虹面板）。
- 界面布局预设：工具页左栏按用途分为 7 个分类，提供简洁 / 标准 / 完整 / 创作者 / 模组玩家五种预设 — `Modules/ModLayoutPresets.cs` + `PageToolsLeft.ApplyLayout()` + 设置页「界面布局预设」卡片 + `Config.Preference.LayoutPreset`。
- 无边框全屏（默认关闭，游戏窗口出现后铺满显示器）— 窗口样式与 `ModGameWindow`。
- 输入法卡顿优化（自动检测聊天框、可切换键盘或拦截输入、默认关闭、游戏内 F6 手动切换）— `Modules/ModImeGuard.cs` 窗口消息钩子。
- 关闭 Minecraft 增强：多开时每个窗口独立关闭按钮，左键请求游戏正常退出、右键强制结束该进程 — 窗口枚举 + `ModLaunch.mcLaunchProcess` 控制。
- 鼠标滚轮区域保护：鼠标位于模组依赖图或种子查找区域时滚轮只缩放内容、不带动页面 — `Controls/MyScrollViewer.cs` 新增 `IgnoreMouseWheel` 附加属性与 `PreviewMouseWheel` 处理。
- 界面规格统一：新增按钮统一样式（高 35、MinWidth=140、Padding=13,0），下拉框与单行输入框高度统一 28；更新页按钮恢复原版长宽（一键更新 / 取消 85×30、检查更新 80×30、查看发布页 100×30）— 全局样式与各页 XAML 规范化。
- 启动器设置备份与还原（`config.v1.yml` 打包、还原前自动留 `.bak`）— `PageSetupLauncherMisc`。
- 功能隐藏体系：设置中可隐藏主页面与子页面，并支持临时「全部显示」— `Config.Preference.Hide` + `PageSetupUI.HiddenRefresh()`（工具页改为调用 `ApplyLayout()` 统一处理）。

## 2. 节日彩蛋

- 圣诞帽展示（仅 12 月 24、25 日）— `Modules/ModChristmasHat.cs` 在「启动」分类皮肤头像上叠加像素圣诞帽，纯界面装饰，不改皮肤文件、缓存与游戏内外观。
- 更多彩蛋（1.21.6）：元旦 / 愚人节 / 儿童节 / 万圣节启动祝福、主窗口 `Ctrl+Shift+E` 随机隐藏彩蛋（12 条）、今日人品 1 与 99 特殊文案、关于页 PCL 标志连点新增 42 / 88 / 123 / 168 节点 — `Modules/ModMoreEasterEggs.cs`、`ModDailyLuck.cs`、`FormMain.xaml.cs`、`Pages/PageSetup/PageSetupAbout.xaml.cs`。
- 10 月 20 日彩蛋：当天禁用 MC 本体下载（整合包仍可获取本体以外文件），版本页改为红色空状态卡片「今天是10月20日......」— `Modules/Minecraft/ModOctober20EasterEgg.cs` + `PageDownloadClient`。
- 第二个彩蛋：「千万别点加入一个彩蛋」按钮，用默认浏览器打开指定 B 站链接 — `PageSetupLauncherMisc`。

## 3. 登录、皮肤与外观

- 正版 / 第三方 / 离线登录切换，离线登录页新增「第三方登录」直达入口 — `Modules/Minecraft/ProfileUi.cs` 登录页路由。
- 3D 皮肤预览全面修复：正交相机按宽高比自适应取景、纹理最近邻 16× 预放大保持锐利、修正各面 / 底面 UV 与身体四肢位置、第二层皮肤按规范膨胀为真实 3D 外层、披风 10×16 自肩部垂挂并微倾、Alex 细臂 UV 与体型自动检测、旧版 64×32 左右肢体镜像、默认 Steve（内置 `Images/Skins/Steve.png`）、单文件损坏时回退默认皮肤 / 无披风 — `Modules/Minecraft/ModPlayerRender.cs` 重写坐标与材质。
- 皮肤衣柜：多套皮肤与披风搭配本地保存、重命名、删除、一键切换、体型选择、拖放导入 PNG、3D 预览与资源释放 — `Modules/Minecraft/ModWardrobe.cs` + `Pages/PageTools/PageToolsWardrobe.xaml(.cs)`。
- 离线账号披风：官方风格预设生成、自定义披风上传与格式尺寸校验、按离线账号保存与清除 — `Modules/Minecraft/ModCapeLibrary.cs`（披风库已并入皮肤衣柜）。
- 皮肤：头像导出（含第二层叠加）与皮肤情况检查 — `Pages/PageLaunch/MySkin.xaml.cs`。
- 皮肤编辑（1.11.0）：64×64 像素画布绘制，左键画笔 / 右键橡皮 / 油漆桶 / 吸管、24 色调色板与自定义 HEX、一次拖动合并为一步撤销重做、部件参考框与坐标取色提示、实时 3D 预览（Steve / Alex，拖动旋转）、载入 64×64 或旧版 64×32 PNG、另存 PNG、保存到衣柜或应用到当前离线账号 — `Modules/ModSkinEditor.cs` + `Pages/PageTools/PageToolsSkinEditor.xaml(.cs)`。

## 4. 下载与内容工具

- 资源多选批量下载（按资源类型自动选择保存目录）、下载源测速与一键切换更快的镜像、CurseForge 指纹碰撞双重校验、Modrinth 按 SHA1 反查更新 — 下载列表多选队列、HTTP 延迟探测、哈希校验。
- 投影预览：`.litematic` / `.schem` 的 2D 逐层俯瞰与 3D 叠加预览（拖动旋转、滚轮缩放、层滑块、逐层显示）、方块总数 / 种类 / 统计列表、结构转投影（实验）— `Modules/ModSchematic.cs` 解析 NBT + WriteableBitmap 渲染 + `PageToolsSchematic`。
- 投影蓝图兼容性检查：对照当前实例 mods 的 fabric/quilt 模组 ID、Forge/NeoForge modId 与 assets/data 命名空间，列出已匹配 / 缺失命名空间、方块数与代表方块 — `Modules/ModSchematicCompat.cs`（扫描 jar 内 fabric.mod.json、mods.toml）。
- 种子查找：生物群系底图、史莱姆区块、结构与要塞定位、图层开关、缩放平移、Chunk Base 快捷跳转 — `Modules/ModSeedMap.cs`。
- 存档预览：主世界 / 下界 / 末地三维地表预览（读取 region 区块，section Y 按有符号解析避免负层排到顶层）、加载失败重试与维度切换 — `Modules/ModSavePreview.cs`。
- 游戏日志：最近 / 实时跟随 latest.log、WARN/ERROR 过滤与关键词、内置翻译与释义（社区常用叫法，无需 API Key）、启动耗时估算、启动时间线（2–600 秒停顿点及其前后日志）— `Pages/PageTools/PageToolsLog.xaml(.cs)` + `Modules/ModLogTranslator.cs`。
- 回放查看：ReplayMod / Flashback 回放列表、详情、导入与快捷观看 — `Modules/ModReplayLibrary.cs`。
- 开发者编辑：NBT 树与文本配置编辑，保存前自动备份并回读校验 — `Modules/ModNbt.cs`、`Modules/ModNbtWriter.cs` + `Pages/PageTools/PageToolsDev`。
- Java 管理：Temurin 版本查询与选择、清华镜像优先 / 官方回退下载、SHA-256 校验、解压与验证进度、可取消、设为默认与卸载；另有 Java 环境体检与残留 java 进程清理 — `Modules/Minecraft/ModJavaInstaller.cs` + `Pages/PageTools/PageToolsJava`。
- 文字生成：渐变色文字生成、多色标、格式开关（粗 / 斜 / 下划线 / 删除线 / 混淆）、字符间距、原生预览与一键复制，输出含原版十六进制、插件格式、经典 16 色与 JSON 文本组件 — `Modules/ModTextGenerator.cs`。
- 配方查询（1.10.1，1.14.0 扩充）：离线解析实例 mods 与客户端 jar 的合成 / 熔炼 / 高炉 / 烟熏 / 营火 / 切石 / 锻造配方、items 标签（含嵌套标签）与 zh_cn 名称，支持中文名或 ID 搜索、列出配方、展开合成树（按产出数量向上取整、跳过拆解型配方、循环与深度保护）、汇总基础材料；1.14.0 新增「查材料用途」按材料 ID / 中文名 / #标签反查消耗该材料的配方并继续展开合成树，以及「复制结果」一键复制合成树或配方列表 — `Modules/ModRecipe.cs` + `Pages/PageTools/PageToolsRecipe`。
- 启动器迁移（1.10.2）：自动探测 Prism / MultiMC / HMCL 与常见 `.minecraft` 目录，识别版本与 Fabric / Quilt / Forge / NeoForge / OptiFine 加载器并统计体积；一键安全复制到当前 versions 目录（自动重名后缀、版本 JSON 的 id 与 jar 名同步改名、跳过 libraries / assets / cache、失败清理半成品、源目录只读不动）— `Modules/ModLauncherImport.cs` + `Pages/PageTools/PageToolsImport`。
- 诊断包：收集启动器日志、实例日志与崩溃报告、模组与资源清单并自动脱敏（用户目录、启动器路径、用户名、邮箱、IPv4、令牌、UUID），导出 zip 到 `PCL\Diagnostics` — `Modules/ModDiagnostics.cs` + `Pages/PageTools/PageToolsDiag`。
- 网页工具导航：25 个常用 MC 站点分类整理、站内搜索与一键打开 — `Pages/PageTools/PageToolsWeb`。
- 鼠标连点器（1.12.1）：普通连点器，频率每秒 1–50 次可选、左键 / 右键可选、点击计数与运行时长、F8 全局热键开始 / 停止，仅发送鼠标事件 — `Modules/ModAutoClicker.cs` + `Pages/PageTools/PageToolsClicker`。

## 5. 实例、模组与资源管理

- 实例工具家族：实例备份与还原、存档备份、实例克隆（自动修正 jar/json 名称与 id）、体积分析、实例配置对比、完整性检查、重复文件哈希检测、配置文件浏览 / 搜索 / 语法检查 / 一致性检查、启动参数导出、存档体积与信息汇总 — `Pages/PageTools/PageToolsInstance`、`Pages/PageTools/PageToolsCreator`、`ModFolder` 等。
- 模组家族：依赖树、依赖缺失检查、依赖思维导图（可拖动节点、空白平移、滚轮缩放 0.4–2.5、搜索高亮、缺失 / 重复 / 冲突检测、Mermaid 导出）、模组图标墙、JAR 内容速览、模组文件名规范化、批量更新（旧版移入 `PCL\Backups\ModsOld`）、更新检查、补齐缺失前置（二次确认）、Markdown 清单导出 — `Modules/ModModGraph.cs`、`ModJarInJar`、`ModLocalComp` + `Pages/PageTools/PageToolsModMap`。
- 崩溃与体检家族：崩溃报告摘要、20 类崩溃成因诊断、日志体检、自定义检查规则、一键体检 / 一键修复、综合体检报告（Markdown）— `Modules/Minecraft/CrashAnalysis`、`Pages/PageTools/PageToolsTest`。
- 资源包 / 数据包家族：格式修正（适配 1.21.9 起的 min_format / max_format 与 26.x）、结构校验、优先级合并、解包、加载顺序解析、格式分布、贴图冲突、尺寸批量纠正、灰度与 2 倍放大、语言文件对比、材质预览、数据包打包、原版资源提取、资源包 / 数据包一键打包 — 本地 zip / JSON / NBT 读写，集中在 `Pages/PageTools/PageToolsCreator`。
- 截图家族：缩略图墙、按月份归档、截图打包、截图设为启动器背景（安全复制到 `PCL\Pictures`、避免重名覆盖、立即切换并加入背景池，原图保留）— `Modules/ModScreenshotBackground.cs` + `PageInstanceScreenshot`。
- 服务器与开服家族：延迟测试与排序、servers.dat 导出与 Markdown 表格、局域网地址与端口占用检测、开服文件生成（eula / server.properties / start.bat 与官方服务端 jar）、服务端配置编辑（端口 / 玩家数 / 视距 / 正版验证 / MOTD）、MOTD 生成器 — 网络与配置读写。
- 性能与启动：性能参数预设（G1 / ZGC / Aikar）、内存上限、启动耗时与 `.log.gz` 归档日志支持、下载源自动选择、日志清理留档、文件按「年-月」归档、重复文件备份、配置快照对比与配置基线 — 启动器加载器与实例工具扩展。
- 运行监控（1.11.3）：游戏由 PCL+ 启动运行时每秒采样进程，显示 CPU（按逻辑处理器归一化）、工作集 / 私有内存、线程与句柄数、运行时长与峰值，并统计 latest.log 最近 128 KB 的 WARN / ERROR 行数，可复制运行报告 — `Modules/ModInstanceMonitor.cs` + `Pages/PageTools/PageToolsMonitor`。
- 基岩版启动（1.11.4）：只读查询 Windows 应用包检测已安装的基岩版正式版 / 预览版，通过 `explorer.exe shell:AppsFolder\AUMID` 启动，可打开微软商店页面与基岩版存档目录（`LocalState\minecraftWorlds`）或复制启动命令 — `Modules/ModBedrockLauncher.cs` + `Pages/PageTools/PageToolsBedrock`。
- 新功能（1.21.4）：百宝箱新增酿造台换算（批次 / 烈焰粉 / 耗时）；配方查询 新增随机配方按钮 — `Modules/ModMcCalc.cs`、`Pages/PageTools/PageToolsTest`、`PageToolsRecipe`。
- 药水配方查找（1.21.7）：百宝箱新增「药水配方查找」分类，按基础药水 / 增益药水 / 负面药水 / 特殊 1.21 / 形态变化五类展示所有药水酿造配方，支持名称、英文 ID、原料、效果与说明搜索，显示基础药水、原料、效果、时长、红石延长 / 萤石粉强化、发酵蛛眼转化与说明，并可一键显示全部 — `Modules/ModPotionRecipes.cs`、`Pages/PageTools/PageToolsTest.xaml(.cs)`。
- 坐标与区块定位（1.21.8）：百宝箱新增「坐标与区块定位」分类，输入 X / Z / Y 坐标查看所在区块、区块内坐标、区域文件（.mca）、区块范围与中心、主世界 ↔ 下界对应坐标与距原点距离，负数坐标按 Minecraft 规则向下取整 — `Modules/ModChunkLocator.cs`、`Pages/PageTools/PageToolsTest.xaml(.cs)`。
- 游戏内时刻与月相（1.21.9）：百宝箱新增「游戏内时刻与月相」分类，输入游戏刻与游戏天数查看 24 小时制时刻、时段、8 天月相周期、距下一次日出 / 日落刻数与可睡觉时段 — `Modules/ModGameTime.cs`、`Pages/PageTools/PageToolsTest.xaml(.cs)`。
- 资源下载方式选择与前置解析（1.22.0）：模组点击弹出三选项（安装到指定版本 mod 文件夹 / 一键下载本体与全部递归前置 / 另存为文件）；游戏版本选择窗口将无 mod 加载器或不匹配的版本置灰禁用并显示提示「该版本没有mod加载器，不能安装mod」；一键下载递归解析前置及前置的前置并通过消息提示报告成功或失败原因；光影与材质包同样支持选择版本文件夹安装或另存为 — `Modules/ModResourceInstallFlow.cs`、`Pages/PageDownload/Comp/PageDownloadCompDetail.xaml.cs`、`Modules/Minecraft/ModCompDependency.cs`。
- 下载分类页面修复（1.22.1）：修正 `PageComp` 中「多选」「全选本页」「下载选中」按钮的点击事件签名（`EventArgs` → `MouseButtonEventArgs`），修复点击模组 / 整合包 / 数据包 / 资源包 / 光影 / 世界 / 收藏分类时 XAML 初始化失败并报错的问题 — `Pages/PageDownload/Comp/PageComp.xaml.cs`。
- 下载版本多选与世界 / 数据包选项（1.22.2）：资源下载的游戏版本选择支持多选，可同时下载到多个版本；下载方式选项去掉序号；世界可安装到指定版本 `saves`（自动解压）或另存为，数据包可选择指定版本下的存档安装到其 `datapacks` 或另存为 — `Modules/ModResourceInstallFlow.cs`、`Pages/PageDownload/Comp/PageDownloadCompDetail.xaml.cs`。
- 版本选择列表实例化（1.22.3）：下载资源的游戏版本多选列表改为实例选择列表样式，显示实例图标、名称、描述与版本 / 加载器标签，禁用版本置灰并显示「不可安装」标签与提示 — `Pages/PageDownload/Comp/PageDownloadCompDetail.xaml.cs`。
- 信标与熔炉阵列计算（1.22.4）：百宝箱新增「信标金字塔计算」（1–4 级所需矿物方块、各层尺寸与数量、作用半径）与「熔炉阵列效率计算」（每分钟 / 每小时产能、烧炼耗时、煤炭需求与输入漏斗数量）— `Modules/ModPracticalCalc.cs`、`Pages/PageTools/PageToolsTest.xaml(.cs)`。
- 传送门坐标与比较器信号（1.22.5）：百宝箱新增「下界传送门坐标换算」（主世界 ↔ 下界 1:8 换算、向下取整、搜索半径与建造建议）与「红石比较器信号计算」（按容器类型、堆叠上限与物品总数计算信号强度 0–15）— `Modules/ModPracticalCalc.cs`、`Pages/PageTools/PageToolsTest.xaml(.cs)`。
- 像素圆与两点距离方向（1.22.6）：百宝箱新增「像素圆生成」（3–99 直径的逐行宽度与总方块数）与「两点距离与方向」（ΔX / ΔZ、直线 / 曼哈顿距离、八方位、步行 / 疾跑耗时）— `Modules/ModPracticalCalc.cs`、`Pages/PageTools/PageToolsTest.xaml(.cs)`。
- 矿石分布与附魔台书架（1.22.7）：百宝箱新增「矿石分布查询」（11 种矿石的生成高度、高概率高度与挖掘建议）与「附魔台书架计算」（0–15 个书架距离 30 级附魔的差值与摆放要求）— `Modules/ModPracticalCalc.cs`、`Pages/PageTools/PageToolsTest.xaml(.cs)`。
- 火把亮度与装备耐久（1.22.8）：百宝箱新增「火把亮度与防刷怪间距」（光源亮度、最大安全距离与网格间距）与「装备耐久与经验修补计算」（平均可用次数、消耗概率与经验修补所需经验）— `Modules/ModPracticalCalc.cs`、`Pages/PageTools/PageToolsTest.xaml(.cs)`。
- 皮肤图片兼容与 128 开关（1.22.9）：修复皮肤编辑 / 衣柜预览把 JPEG 等内容误判为「不是 PNG」的问题，按图片内容读取并在保存 / 应用时规范化为 PNG；新增独立设置「兼容 128×128 皮肤」（默认关闭，开启后最近邻缩放为 64×64），设置、皮肤编辑与衣柜页面均可切换 — `Modules/Minecraft/ModSkinImageCompat.cs`、`ModSkinEditor.cs`、`ModWardrobe.cs`、`PageToolsSkinEditor`、`PageToolsWardrobe`、`PageSetupUI`、`Config.cs`。
- 红石信号与盔甲减伤（1.23.0）：百宝箱新增「红石信号与中继器计算」（末端信号强度、中继器数量）与「盔甲减伤计算」（有效护甲、减伤比例、实际伤害）— `Modules/ModPracticalCalc.cs`、`Pages/PageTools/PageToolsTest.xaml(.cs)`。
- 爆炸伤害计算（1.23.1）：百宝箱新增「爆炸伤害计算」，严格按 Java 版 Wiki 公式计算原始爆炸伤害、难度修正、盔甲（护甲 / 韧性）、附魔（保护 / 爆炸保护 EPF 封顶 20）与抗性提升，支持爆炸物预设 / 自定义威力、距离与暴露度（方块遮挡与角度）— `Modules/ModPracticalCalc.cs`、`Pages/PageTools/PageToolsTest.xaml(.cs)`。
- 方块挖掘时间计算（1.23.2）：百宝箱新增「方块挖掘时间计算」，严格按 Java 版 Wiki 挖掘公式：基础速度（空手 / 木 / 石 / 铁 / 钻石 / 下界合金 / 金 / 自定义）× (1 + 效率等级²) × (1 + 0.2 × 急迫等级) × 0.3^挖掘疲劳等级，不在地面 ÷5、头部在水下且无水下速掘 ÷5；每 tick 进度 = 速度 / 硬度 / (可正确采集 ? 30 : 100)，输出所需 tick 与秒数 — `Modules/ModPracticalCalc.cs`、`Pages/PageTools/PageToolsTest.xaml(.cs)`。
- 新功能（1.21.3）：种子查找器结构查找新增复制传送命令（按维度批量生成 /execute in ... run tp）；百宝箱新增熔炉燃料换算（常见燃料可烧炼物品总数与组数） — `Modules/ModMcCalc.cs`、`Pages/PageTools/PageToolsTest`、`PageToolsSeed`。
- 小工具补充（1.21.2）：种子查找器新增坐标距离计算（直线 / 曼哈顿 / ΔX / ΔZ 与复制）；版本打包 校验新增导出摘要 TXT — `Modules/ModSeedMap.cs`、`Pages/PageTools/PageToolsSeed`、`PageToolsPack`。
- 小工具补充（1.21.1）：百宝箱新增游戏刻时间换算（刻 ↔ 秒 / 分钟 / 游戏日）；版本打包 校验后新增「打开所在目录」 — `Modules/ModMcCalc.cs`、`Pages/PageTools/PageToolsTest`、`PageToolsPack`。版本号改为末位递增、满十进一。
- 实用换算与导出（1.21.0）：百宝箱新增物品数量换算（组 / 潜影盒 / 大箱子）；种子查找器结构查找新增导出 TXT；版本打包 预估显示 Java 检测路径 — `Modules/ModMcCalc.cs`、`Pages/PageTools/PageToolsTest`、`PageToolsSeed`、`PageToolsPack`。
- 快捷操作补充（1.20.0）：版本打包 新增组件快捷选择（全选 / 仅游戏本体 / 清空）；经验换算新增累计经验反推等级；配方查询 新增清空按钮 — `Pages/PageTools/PageToolsPack`、`PageToolsTest`、`PageToolsRecipe`。
- 小功能补充（1.19.0）：百宝箱新增「经验等级换算」（累计经验 / 升级所需经验 / 对应 /xp 指令）；种子查找器结构查找新增「复制查找结果」 — `Modules/ModMcCalc.cs`、`Pages/PageTools/PageToolsTest`、`PageToolsSeed`。
- 视觉统一（1.18.0）：版本打包 复选框与输入框改用 PCL 原生 MyCheckBox / MyTextBox，组件纵向排列；自定义页面按钮统一为原版规范（高 35、最小宽 140、内边距 13,0、间距一致），更新页卡片按钮与列宽同步调整 — `Pages/PageTools/PageToolsPack`、`PageToolsSeed`、`Pages/PageSetup/PageSetupUpdate`。
- 细节扩充（1.17.0）：种子查找器坐标换算新增「复制传送命令」（按目标维度生成 `/execute in ... run tp @s X ~ Z`）；配方查询 新增「导出 TXT」；版本打包 校验新增「复制校验摘要」 — `Modules/ModSeedMap.cs`、`Pages/PageTools/PageToolsSeed`、`PageToolsRecipe`、`PageToolsPack`。
- 版本打包 扩展（1.16.0）：新增「校验与解包已有版本包」，只读校验已有版本包 EXE 并展示版本 / 组件 / 主类 / 文件数 / SHA-256，支持解包还原为独立游戏目录 — `Modules/ModVersionPack.cs` + `Pages/PageTools/PageToolsPack`。
- 种子查找器扩展（1.16.0）：新增「坐标换算（主世界 ↔ 下界）」，按 1:8 换算 X / Z 坐标并支持复制结果 — `Modules/ModSeedMap.cs` + `Pages/PageTools/PageToolsSeed`。
- 版本打包（1.15.0）：把当前实例按勾选组件（游戏本体与继承依赖库 / 资源、Mod、材质包、光影包、配置文件、存档、Java 运行时）打包为独立单 EXE；打包前解析版本继承、Maven 依赖、资源索引与本地库并预估体积，打包中显示进度、支持取消并输出同目录 `.log` 日志；产物在启动器 EXE 尾部追加 ZIP 负载与 `PCLPACK1` 校验尾，双击后先校验 SHA-256、解压到本地缓存并直接启动游戏 — `Modules/ModVersionPack.cs`、`Modules/ModVersionPackRuntime.cs`、`Program.cs` + `Pages/PageTools/PageToolsPack`。

## 6. AI、扩展与外部集成

- AI 助手（1.11.1）：接入本机 Ollama 或任意 OpenAI 兼容接口，自动附带当前实例脱敏后的 latest.log 末尾、最近崩溃报告与模组清单进行排障问答；配置与对话历史仅存本机 `PCL\AI` — `Modules/ModAiAssistant.cs` + `Pages/PageTools/PageToolsAi`。
- MCP 服务（1.11.2）：仅监听 127.0.0.1 的 MCP（Streamable HTTP）服务，支持 initialize / tools/list / tools/call，向外部 AI 客户端只读提供启动器状态、实例列表、实例摘要、模组清单、latest.log 末尾与最新崩溃报告；可配置端口与 Bearer 令牌并一键复制客户端配置 — `Modules/ModMcpServer.cs` + `Pages/PageTools/PageToolsMcp`。
- 插件系统：`.pclplugin` / JSON 单插件与 zip 多插件包（递归扫描 `PCL\Plugins`）、图标提取、批量导入、分享包导出、`.disabled` 启停、冲突提示、静态索引源与更新、源可用性探测、SHA-256 校验、权限声明、多源优先级、`index.json` 导出；1.21.5 起支持 `functions` 新功能入口（打开网站 / 复制文本 / 打开启动器或游戏目录内文件夹，工具左栏「插件功能」分类）与 `textures` 贴图（功能图标或启动器背景），每次导入（文件、拖拽、文件夹批量、插件源安装 / 更新）均弹出第三方插件警告，点击确定后才导入并加载 — `Modules/ModPlugin.cs`、`Modules/ModPluginSource.cs`、`Pages/PageTools/PageToolsPlugin.xaml(.cs)`、`PageToolsPluginFunction.xaml(.cs)`、`PageToolsLeft.xaml(.cs)`，纯 JSON 声明式、不执行代码。
- 插件站（1.21.6）：GitHub Pages 静态插件站 `docs/plugins/index.html`，提供 5 个可直接下载的示例插件（工具箱 / 星夜主题 / 常用 MC 站点 / 崩溃排查助手 / 极光背景包）与兼容启动器插件源的 `index.json`（含 SHA-256）；站内与官网均明确提示所有插件为第三方作品、未经审核；官网导航 / Hero / 专区 / 页脚与启动器插件页新增入口 — `docs/plugins/`、`docs/index.html`、`Pages/PageTools/PageToolsPlugin.xaml(.cs)`。
- 界面与跳转修正（1.21.5）：所有功能名称移除「+」后缀；补充缺失的 `lucide/brush` 图标修复皮肤编辑入口；PCL+ 相关跳转改为 PCL+ 官方仓库 / Releases / Issues，非 PCL+ 链接保持不变 — `Pages/PageTools/*`、`Pages/PageSetup/PageSetupAbout.xaml.cs`、`PageSetupLeft.xaml.cs`、`PageSetupFeedback.xaml.cs`、`FormMain.xaml.cs`、`PCL.Core/UI/Assets/IconPacks/lucide/brush.svg`。

## 7. 稳定性与安全修复（1.12.2–1.13.2）

- NBT / 投影 / 存档 / 插件解析加固（1.12.2）：限制递归深度、数组与压缩数据体积，整数溢出改用 long，拒绝截断数据与未知标签类型，插件链接严格校验 http(s)，插件目录跳过符号链接并限流读取，图标缓存键包含来源大小与修改时间，插件源保存原子写 — `Modules/ModNbt.cs`、`ModSchematic.cs`、`ModSavePreview.cs`、`ModPlugin.cs`、`ModPluginSource.cs`。
- AI / MCP / 诊断修复（1.12.3）：OpenAI 请求体去重 `stream`，错误对象无 `message` 仍提取信息，脱敏覆盖正斜杠路径、macOS `/Users`、IPv4、UUID 与命令行令牌，配置/历史原子写并清理临时文件，MCP 每连接 15 秒超时、UI 线程实例快照、动态返回当前选中实例与临时状态提示保护，诊断日志支持共享读、跳过单文件失败并避免 UTF-8 截断乱码 — `Modules/ModAiAssistant.cs`、`ModMcpServer.cs`、`ModDiagnostics.cs`、`Pages/PageTools/PageToolsAi.xaml.cs`、`PageToolsMcp.xaml.cs`。
- 今日人品 67 彩蛋与宣传片永久锁定（1.13.2）：当今日人品值等于 67 时提示框输出固定内容 `!?67676767676767?!`，其余数值保持原有好 / 差文案与评分分支；宣传片全部配置、文案、素材与版本内容设置为只读并拒绝写入 / 删除，附哈希锁定清单与校验脚本 — `Modules/ModDailyLuck.cs`、`Pages/PageTools/PageToolsTest.xaml.cs`。
- 种子地图 / 基岩版 / 配方 / 回放 / NBT / 蓝图兼容性 / 截图背景边界修复（1.13.1）：非主世界查史莱姆立即返回、结构维度按位过滤；基岩版检测与 Java 版本验证超时终止进程后等待异步输出读取任务；配方、回放、模组依赖图与蓝图兼容性扫描的 jar / zip 元数据读取限制单条目大小（配方 16 MB，其余 4 MB）；回放扫描目录枚举失败不再中断整体扫描、结果上限在两层生效；NBT 写回失败清理 `.pcltmp` 临时文件并保留原文件；截图背景文件名清理末尾点与空格 — `Modules/ModSeedMap.cs`、`ModBedrockLauncher.cs`、`Minecraft/ModJavaInstaller.cs`、`ModRecipe.cs`、`ModReplayLibrary.cs`、`ModNbtWriter.cs`、`ModSchematicCompat.cs`、`ModModGraph.cs`、`ModScreenshotBackground.cs`。
- 工具页 / 连点器 / 配方 / 迁移 / 皮肤衣柜修复（1.12.4）：布局预设切换后隐藏页自动落到首个可见页；连点器停止不崩溃、自停不卡死、热键不重复挂钩并忽略自动重复；皮肤编辑器清空画布标记未保存；配方缓存按实例隔离、切实例丢弃旧结果并重试、搜索与树异常捕获、重载重置缓存；迁移支持 Prism/MultiMC 数据根目录并清理保留设备名与结尾点/空格；衣柜与披风库在索引保存成功后再清旧文件、仅加载库内披风、先释放源图句柄、索引原子写；批量导入期间锁定更改目录按钮 — `Pages/PageTools/PageToolsLeft.xaml.cs`、`PageToolsClicker.xaml.cs`、`PageToolsRecipe.xaml.cs`、`PageToolsImport.xaml.cs`、`Modules/ModAutoClicker.cs`、`ModSkinEditor.cs`、`ModLauncherImport.cs`、`Modules/Minecraft/ModWardrobe.cs`、`ModCapeLibrary.cs`。

## 8. 工程约定

- 每个功能独立版本号发布，成品保留在 `dist/PCL+ <版本>.exe`，并同步保存该版本完整源码快照 `sources/PCL+ <版本>-source.zip` 与 SHA-256 清单（`sources/README.md`）— 项目约定。
- 四语言（zh-CN / zh-TW / en-US / en-GB）版本说明统一维护在 `Update.CommunityNotice.Body`。
