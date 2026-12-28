# PCL+ 变更说明（1.12.2 / 1.12.3 / 1.12.4）

生成时间：2026-12-28　适用版本：PCL+ 1.12.4
基线：PCL CE（PCL 社区版）2.12.1，本改版在其之上叠加功能与修复。

---

## 一、本次修复（三个独立版本）

### 1.12.2 —— NBT / 投影 / 存档 / 插件解析与安全加固

| 模块 | 修复内容 |
|---|---|
| `Modules/ModNbt.cs` | 限制递归深度（256）、ByteArray 64 MB、数组 4 MB、Compound 条目 100 万；数组长度负数或超限抛出异常；未知标签类型、截断字符串、列表元素类型异常不再静默继续，避免损坏数据导致死循环或内存耗尽 |
| `Modules/ModSchematic.cs` | Litematic 区域坐标与包围盒改用 `long` 计算，先校验 `spanX*spanY > MaxVolume/spanZ` 防整数溢出；单个区域尺寸超限直接拒绝；`.schem` 使用完成标记拒绝被截断的 BlockData |
| `Modules/ModSavePreview.cs` | 删除未用 `_ReadChunkPayload`；新增单区块压缩数据 16 MB、解压后 32 MB 上限；区块扇区偏移改用 `long` 防溢出；统一 `TryGetChunkPayload` / `DecompressChunk` 并限制解压体积 |
| `Modules/ModPlugin.cs` | 严格校验 http/https 链接；JSON 512 KB、清单 64 KB、图标 2 MB 限流读取；枚举插件目录跳过符号链接/隐藏/系统项并忽略不可访问目录；图标缓存键包含来源文件、大小、修改时间与条目名，避免缓存串用 |
| `Modules/ModPluginSource.cs` | 索引 2 MB、插件 8 MB 限流读取；扩展名白名单；插件源保存改为原子写；本地源跳过符号链接、远程地址严格解析（本地相对路径不再误生成 file URI）；下载使用流式限流与增量 SHA-256 |

**离线测试**：`test1` 15 项断言全部通过（NBT 深度/长度/类型异常、Litematic/Schem 截断与体积、存档区块解压限制、插件 URL/限流/缓存键、插件源下载与哈希等）。

### 1.12.3 —— AI 助手 / MCP 服务 / 诊断包稳定性与隐私

| 模块 | 修复内容 |
|---|---|
| `Modules/ModAiAssistant.cs` | 用户目录脱敏兼容正斜杠与 macOS `/Users`；配置/历史写入改为统一的临时文件原子写并在失败时清理；OpenAI 请求体只保留一个 `stream` 字段（Ollama 分支写 `stream:false`）；错误对象无 `message` 时仍提取类型信息；日志尾部截断时跳过开头不完整的 UTF-8 续字节 |
| `Modules/ModMcpServer.cs` | 脱敏补充正斜杠用户目录、Unix home、IPv4（保留 127.0.0.1 / 0.0.0.0）、UUID 与命令行令牌；工具结果 JSON 字符串使用 `JsonEncodedText` 安全转义；`launcher_status` 动态读取当前选中实例；启动失败清理监听器与取消源；每个客户端连接独立取消源与 15 秒超时 |
| `Pages/PageTools/PageToolsMcp.xaml.cs` | 状态临时提示 3.5 秒内不被每秒刷新覆盖；启动/停止/保存/失败统一提示；实例列表经 UI 线程快照后供 HTTP 线程读取；日志尾部跳过半行与不完整 UTF-8 并去除末尾空行；崩溃报告以共享读方式最多读取 6000 字符 |
| `Modules/ModDiagnostics.cs` | 脱敏规则与 AI 同步增强；日志读取使用 `FileShare.ReadWrite \| FileShare.Delete`，大文件按字节截取并跳过续字节；单个附加文件失败时跳过并记录警告，不再导致整个诊断包失败 |
| `Pages/PageTools/PageToolsAi.xaml.cs` | 用户点击停止后显示「已停止生成」，不弹错误提示 |

**离线测试**：`test2` 22 项断言全部通过（请求体字段、Ollama 选项、错误对象解析、脱敏、原子写、MCP 转义/动态实例/未授权/并发连接/停止、诊断日志共享读取与导出冒烟）。

### 1.12.4 —— 布局 / 连点器 / 配方 / 迁移 / 皮肤与衣柜

| 模块 | 修复内容 |
|---|---|
| `Pages/PageTools/PageToolsLeft.xaml.cs` | 切换布局预设后若当前工具页被隐藏，自动选中首个可见工具页，不再出现左栏无选中项 |
| `Modules/ModAutoClicker.cs` | 启动时快照按钮与间隔；`Stop` 避免自 Join 与过早释放等待事件，阻塞中的注入器不会导致崩溃；Wait 捕获 `ObjectDisposedException`；自身回调内停止不再卡死；可安全重新启动 |
| `Pages/PageTools/PageToolsClicker.xaml.cs` | 滑块未初始化保护；F8 热键仅注册一次且不重复挂钩；使用 `MOD_NOREPEAT` 忽略按住自动重复；注销时同步重置挂钩状态 |
| `Modules/ModSkinEditor.cs` | `SkinCanvas.Clear` 后标记 `IsDirty = true`，清空画布后可正常提示保存 |
| `Pages/PageTools/PageToolsRecipe.xaml.cs` | 配方缓存按实例隔离；切换实例时丢弃过期结果并自动重试；搜索/树形展开异常统一错误处理；重载与实例变化会重置缓存，避免旧实例配方串入新实例 |
| `Modules/ModLauncherImport.cs` | 支持直接选择 Prism Launcher / MultiMC 数据根目录（自动扫描其 `instances` 子目录）；实例目录名清理保留设备名（CON/PRN/AUX/NUL/COM1-9/LPT1-9）与结尾点/空格，截断后再清理 |
| `Modules/Minecraft/ModWardrobe.cs` | 索引保存成功后再清理旧皮肤/披风文件，文件清理失败只记日志；删除搭配时索引保存与文件清理分离，不再误报失败 |
| `Modules/Minecraft/ModCapeLibrary.cs` | 只加载位于披风库目录内的自定义披风；上传时先释放源图片句柄再复制；保存索引失败清理新文件；删除前校验库内路径；索引改为原子写 |
| `Pages/PageTools/PageToolsImport.xaml.cs` | 批量导入期间同时禁用「添加目录 / 重置目录」按钮，避免扫描期间修改来源列表 |

**离线测试**：`test3` 37 项断言全部通过（连点器阻塞/自停/重启/频率、迁移 Prism 与 MultiMC 根目录/保留名/末尾点/非法字符/版本重命名/跳过 libraries/重名后缀/空目录、披风库预设/库内限制/句柄释放/删除/格式与尺寸校验、衣柜新增/更新清理/离线应用/拒绝正版账号/删除）。

---

## 二、验证与产物

- 全项目 Release 构建：1.12.2 / 1.12.3 / 1.12.4 均 `BUILD_EXIT=0`（仅编译既有警告）。
- 单文件发布：均成功产出单 exe，未包含本机用户数据，未删除本机游戏数据。
- 产物与 SHA-256（详见 `sources/README.md`）：
  - `dist/PCL+ 1.12.2.exe` (24,808,741 bytes) — `f2f5cf5e3bd3089134807607810f0648574b8aecfb89a1361249517a9d317bb9`
  - `sources/PCL+ 1.12.2-source.zip` — `db74c76b63f15951c5ae66a608e301f799c91f28e317af66d0ce8bbed08d1d40`
  - `dist/PCL+ 1.12.3.exe` (24,816,421 bytes) — `141c71802d5c628125cc89f1e60c4498b5708938d4bbd102094e18feee5f088f`
  - `sources/PCL+ 1.12.3-source.zip` — `8b2d59bcb552b745032f129107795780a52007149545e48be10285363251a6a1`
  - `dist/PCL+ 1.12.4.exe` (24,824,101 bytes) — `10930e2f505a1a933630bfd8cf06548b169700dbaf3e08ced4b20eb96bafc390`
  - `sources/PCL+ 1.12.4-source.zip` — `1fab9010651d820d81d8e5bffc7f18029975e1256a9f06aea0b186b45492740f`
- 四语言版本说明（`Update.CommunityNotice.Body`）已为 1.12.2 / 1.12.3 / 1.12.4 追加。
- 未做 GUI 冒烟（避免干扰本机运行中的启动器与用户配置）；核心逻辑均通过离线测试覆盖。

---

## 三、说明

- 本轮修复均为防御性加固与状态一致性修复，不改变已有功能的正常使用方式。
- 完整差异与后续 1.13.0 一键更新功能见同目录 `PCL+ 全量差异清单.md` 与 `PCL+ 1.13.0-变更说明.md`。
