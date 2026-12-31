# PCL+ 1.15.0 变更说明 —— 版本打包+（独立单 EXE）

生成时间：2026-12-31　版本：PCL+ 1.15.0（code 218）
基线：PCL CE 2.12.1，本改版在其之上叠加功能与修复。

---

## 一、功能概览

在工具页「游戏与实例」分类新增「版本打包+」页面，可将当前选中的游戏实例按需打包为独立单 EXE，双击即可运行，无需安装 .NET 或其他运行库。

### 1. 自定义打包内容

支持自由勾选，不强制打包全部文件：

| 组件 | 内容 |
|---|---|
| 游戏本体 | 版本 JSON / JAR、`inheritsFrom` 继承链版本文件、依赖库（含 Windows 本地库 classifier）、资源索引与 `objects` 资源、本地库 DLL |
| Mod 文件 | 实例 `mods` 文件夹 |
| 材质包 | 实例 `resourcepacks` 文件夹 |
| 光影包 | 实例 `shaderpacks` 文件夹 |
| 配置文件 | 实例 `config` 文件夹与 `options.txt`、`optionsshaders.txt`、`servers.dat` 等 |
| 存档 | 实例 `saves` 文件夹 |
| Java 运行时 | 自动检测本机 Java 目录并打包，确保干净 Windows 可直接启动游戏 |

### 2. 自动依赖关联与路径映射

- 解析版本 JSON 及 `inheritsFrom` 继承链，合并 `libraries`、`arguments`（按 Windows x64 规则过滤）与 `minecraftArguments`。
- 按 Maven 坐标或 `downloads.artifact.path` 定位依赖库，自动收集 `natives-windows` 等分类器并提取其中 `.dll` 到负载 `natives/`。
- 解析资源索引并将引用的 `assets/objects` 一并打包，运行时通过 `${natives_directory}`、`${classpath}`、`${game_directory}`、`${assets_root}` 等占位符映射为解压后的真实路径。
- 缺失依赖 / 资源会记录警告并写入打包日志，不中断整个打包。

### 3. 单 EXE 自解压运行

- 打包产物 = 当前 PCL+ 单文件启动器（自包含 .NET 运行时）+ ZIP 负载 + 尾部（`PCLPACK1` 标记 + 负载长度 + SHA-256）。
- 启动时 `Program.Main` 最先检测尾部标记并进入版本包模式：弹出简洁进度窗口 → 校验 SHA-256 → 解压到 `%LOCALAPPDATA%\PCLPlus\Packs\<哈希>`（已有缓存则跳过）→ 读取清单并用内置或系统 Java 直接启动游戏；解压路径做越界防护。
- 资源目录（mods / resourcepacks / shaderpacks / config / saves / libraries / assets / natives）按原 `.minecraft` 结构还原，游戏按原路径加载，组件正常生效。

### 4. 交互、进度、预估与日志

- 打包前展示：已选组件、文件数量、原始大小、预估单 EXE 大小、按组件明细与依赖检查提示。
- 打包中显示实时阶段与进度（写入 / 校验 / 完成），支持取消；失败与取消均清理临时文件。
- 每次打包在输出 EXE 同目录生成 `.exe.log` 日志，记录组件、文件数、体积、警告、跳过文件、输出大小与 SHA-256；页面提供「打开输出目录」与「查看打包日志」。
- 归入现有「游戏与实例」分类与布局预设（标准 / 模组整合包 / 完整），保持原有交互与布局逻辑一致。

## 二、验证

- 新增离线测试 `D:\Temp\pcl-audit\test7`：**61 项断言全部通过**，覆盖：
  - 组件勾选筛选（本体 / Mod / 材质 / 光影 / 配置 / 存档 / Java 互不串扰）；
  - 继承与依赖解析、Maven 路径、Windows 分类器、macOS 库过滤、规则过滤、资源对象收集；
  - 单 EXE 生成、尾部标记读取、负载 SHA-256 校验、篡改检测；
  - 解压后目录与文件内容逐项核对、natives 提取、清单读取、启动参数占位符全部替换；
  - 体积预估、Java 目录查找、异常输入处理、进度回调与日志内容。
- 主工程 Release x64 编译 0 错误，单文件发布成功。
- 宣传片锁定状态保持不变，本轮未触碰任何宣传片文件。

## 三、产物与校验

- 成品：`dist/PCL+ 1.15.0.exe`（24,943,909 字节）
  - SHA-256：`2951c0ed7e356335af720adb92d3f359c172460d3435725ca2ce2fa93fe77755`
- 源码快照：`sources/PCL+ 1.15.0-source.zip`（4,732,635 字节，1191 个文件）
  - SHA-256：`cfb6197ee9f4202a150d6b389b00d8232911a942c1cefcfb5628d1d6618ae36e`
- 版本号：1.14.0（code 217）→ 1.15.0（code 218），四语言更新公告已追加 1.15.0 条目。
