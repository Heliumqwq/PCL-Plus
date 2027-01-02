# PCL+

**基于 PCL 社区版（PCL CE）的个人第三方改版 Minecraft 启动器**

[![License: MITNC-1.1](https://img.shields.io/badge/License-MITNC--1.1-red.svg)](LICENSE)

[官网](https://heliumqwq.github.io/PCL-Plus/) · [插件站](https://heliumqwq.github.io/PCL-Plus/plugins/) · [全部版本下载](https://github.com/Heliumqwq/PCL-Plus/releases) · [更新日志](CHANGELOG.md) · [全量差异清单](deliverables/PCL%2B%20全量差异清单.md) · [问题反馈](https://github.com/Heliumqwq/PCL-Plus/issues)

> 当前最新版本：**v1.22.2**（2027-01-02） · Windows 10 / 11 (x64) · 约 24.9 MB
>
> 仓库已收录 **109 个历史版本**（v1.2.1 – v1.22.2）；其中 v1.9.6 起每个版本同时提供完整源码快照。

---

## ⚠️ 重要声明（使用前请务必阅读）

> [!WARNING]
> **PCL+ 是非官方第三方修改版，不是 PCL 官方作品，也不是 PCL 的后续版本。**
>
> - 与 **PCL 原作者（龙腾猫跃）**、**PCL 官方**、**PCL 社区版（PCL CE）维护者**、**Mojang / Microsoft** 均无关，**未获得任何认可、授权或背书**。
> - 作者只是一名**学生**，可能因学业问题**暂停或放弃维护**，不保证及时更新，甚至可能长期停更。
> - 作者**不熟悉编程**，本项目代码主要由 **AI 生成**，bug 可能很多，而且可能很离谱；很多功能未达到预期就上线了。
> - 软件按「**现状**」提供，**不附带任何明示或暗示的担保**。万一因为 bug 误删了重要文件，**作者不会负责**。
> - **使用前请自行备份重要数据。** 如果你需要稳定维护的版本，请直接使用 [PCL CE 原版](https://github.com/PCL-Community/PCL-CE/releases/latest) 或其他成熟启动器。
> - 第一次运行可能被 Windows SmartScreen 拦截：项目**没有购买代码签名证书**，点「更多信息 → 仍要运行」即可，但这同时意味着你需要自行承担运行未经签名程序的风险。
> - 本项目**不收费、不放广告、不做统计上报**；请仅从本仓库的 [Releases](https://github.com/Heliumqwq/PCL-Plus/releases) 获取成品，其他渠道的转载或收费均与作者无关。

完整声明见 [DISCLAIMER.md](DISCLAIMER.md)。继续下载或使用即表示你已阅读、理解并同意其中全部内容；如不同意，请立即停止使用并删除本软件。

---

## 这是什么

其实很早我就想做一个 PCL 改版了，但我不懂编程，空有想法没有实践。后来 AI 写代码很强了，就把攒了很久的想法一次性都做了进去，加了一些原版没有的功能和 bug。

准确地说，它不是 PCL2 的改版，而是基于 **PCL 社区版（PCL CE）** 改的。PCL CE 本身已经把 PCL2 里一些毛病修过了，我在它上面又改了一层，加了些原版和 CE 都没有的功能，比如投影预览、皮肤衣柜、模组依赖导图，都是我自己用着需要才做的。

说到底，这就是一个我自己在用的启动器，更像是「一个玩家改着玩的东西」，不是正经产品。如果你觉得 PCL CE 原版够用，那继续用原版就行，不用换。

**只有 Windows 版**（Windows 10 / 11 x64），没有云同步；账号和联机大厅都沿用 PCL CE 原有的，我没另外做一套。

---

## 功能亮点

> 完整的「功能 — 实现方式」清单见 [deliverables/PCL+ 全量差异清单.md](deliverables/PCL%2B%20全量差异清单.md)。以下条目包含原版已有功能的增强版与本改版新增功能。

### 启动器本体、界面与设置

- 改名 PCL+，停用遥测上报；支持远程更新源的一键更新：默认 GitHub Releases API，可配置为任意远程地址或自托管 JSON 清单，SHA-256 / 大小 / PE 头校验，失败自动回滚
- 稳定性与安全加固：NBT / 投影 / 存档 / 插件解析限流防溢出；AI / MCP / 诊断脱敏与并发修复；工具页 / 连点器 / 配方 / 迁移 / 衣柜缺陷修复
- 彩色主题：静态 / 动态彩色主题与彩虹主题，色相跨度、彩度、流动速度可调，全部免费
- 界面布局预设：工具页左栏 7 大分类，简洁 / 标准 / 完整 / 创作者 / 模组玩家五种预设
- 无边框全屏（默认关闭）、输入法卡顿优化（默认关闭，游戏内 F6 手动切换）
- 关闭 Minecraft 增强：多开时每个窗口独立关闭按钮，左键正常退出、右键强制结束
- 启动器设置备份与还原，还原前自动留一份 `.bak`
- 节日彩蛋：12 月 24 / 25 日圣诞帽、10 月 20 日彩蛋、元旦 / 愚人节 / 儿童节 / 万圣节启动祝福；设置页百宝箱里的「千万别点」、关于页连点彩蛋、Ctrl+Shift+E 隐藏彩蛋与今日人品 1 / 67 / 99 特殊文案
- 插件站：静态页面托管在 GitHub Pages（`docs/plugins/`），提供可直接下载的示例插件与插件源索引；站内所有插件均为第三方作品、未经审核，启动器导入前仍会弹出第三方插件警告

### 登录、皮肤与外观

- 正版 / 第三方 / 离线登录切换，离线登录页新增「第三方登录」直达入口
- 3D 皮肤预览重写：正交相机、16× 预放大、第二层皮肤、披风、Alex 细臂、旧版 64×32 皮肤
- 皮肤衣柜：多套皮肤和披风本地保存、重命名、一键切换、拖放导入 PNG
- 离线账号披风：预设生成和自定义上传（已并入皮肤衣柜）
- 皮肤编辑：64×64 画布、画笔 / 橡皮 / 油漆桶 / 吸管、24 色调色板、实时 3D 预览
- 皮肤渲染 / 头像导出 / 皮肤检查（在创作者工具里）

### 下载与内容工具

- 资源多选批量下载，自动选目录，下载源测速和一键切换
- 投影预览：`.litematic` / `.schem` 的 2D 逐层和 3D 叠加预览，蓝图兼容性检查
- 种子查找：生物群系底图、史莱姆区块、结构与要塞定位
- 存档预览：主世界、下界、末地三维地表预览
- 日志相关：日志监视（实时跟随）、WARN / ERROR 过滤、内置翻译与释义、启动时间线
- 配方查询：离线解析模组与客户端 jar 的合成 / 熔炼等配方与标签
- Java 管理：Temurin 版本查询、镜像下载、SHA-256 校验、设为默认
- 启动器迁移：探测 Prism / MultiMC / HMCL，一键安全复制到当前 versions 目录
- 诊断包：收集日志和崩溃报告，自动脱敏后打包导出
- 网页工具导航、文字生成、开发者 NBT 树 / 文本配置编辑
- 鼠标连点器：频率 1–50 次每秒，F8 全局热键，仅发送鼠标事件

### 实例、模组与资源管理

- 实例工具家族：备份还原、存档备份、克隆、体积分析、完整性检查、配置对比
- 模组家族：依赖树、思维导图（可拖动 / 缩放 / 搜索）、依赖缺失检查、批量更新、Markdown 清单
- 崩溃报告摘要和 20 类成因诊断，一键体检和修复，综合体检报告
- 资源包 / 数据包家族：格式修正、结构校验、优先级合并、贴图冲突检测、打包 / 解包
- 截图家族：缩略图墙、按月份归档、截图打包、截图设为启动器背景
- 服务器与开服家族：延迟测试、局域网端口检测、开服文件生成、MOTD 生成器
- 运行监控：CPU、内存、线程、句柄、运行时长、WARN / ERROR 统计
- 基岩版启动：检测已安装的正式版和预览版，一键启动

### AI、扩展与外部集成

- AI 助手：接本机 Ollama 或任意 OpenAI 兼容接口，自动附带脱敏日志做排障问答
- MCP 服务：仅监听 `127.0.0.1` 的只读服务，向外部 AI 客户端提供启动器状态和日志
- 插件系统：`.pclplugin`、JSON 单插件、zip 多插件包，**纯声明式，不执行代码**

---

## 下载

请前往 **[GitHub Releases](https://github.com/Heliumqwq/PCL-Plus/releases)** 下载：

- 最新版：[v1.22.2](https://github.com/Heliumqwq/PCL-Plus/releases/tag/v1.22.2)
- 历史版本：共 **109 个** Release（v1.2.1 – v1.22.2），每个版本都保留独立成品，不覆盖历史版本
- 源码快照：v1.9.6 起，每个 Release 同时附带 `PCL+ <版本>-source.zip`；v1.9.6 之前的版本仅保留了可执行文件，未保存对应源码快照
- 夸克网盘（备用）：https://pan.quark.cn/s/0a4efb1a3b76?pwd=LVux 提取码 `LVux`（`PCL+ 1.13.0.exe`，下载慢时可用）
- 全部文件的 SHA-256 见 [SHA256SUMS.txt](SHA256SUMS.txt)

**v1.22.2 成品校验：**

- 文件：`PCL+ 1.22.2.exe`（GitHub 上的资产文件名会显示为 `PCL+.1.22.2.exe`，内容相同；约 24.9 MB）
- SHA-256：`b0289a136fed6b9e520f5222f3e10a82c75c1168484165176eb9e85597672ee7`

> 首次运行可能被 SmartScreen 拦一下，点「更多信息 → 仍要运行」即可。没有代码签名证书，个人项目也买不起，属于正常现象。
>
> 再次提醒：作者是学生，AI 生成的代码，bug 可能很多很离谱，万一误删重要文件不负责。用之前请自己备份，要稳定版本请用原版。

---

## 已知问题

- 只有 Windows，没有别的版本，也不打算做
- PCL CE 更新之后，这边得重新合一遍改动，中间可能有一两周没跟上
- 有些改得比较糙的地方还没细测，遇到奇怪的 bug 可以直接提 [Issue](https://github.com/Heliumqwq/PCL-Plus/issues)
- AI 生成的代码可能有很离谱的 bug，用之前务必自己备份重要数据
- 不能保证及时更新，可能因为学业问题暂停或放弃维护

---

## 仓库结构

| 路径 | 内容 |
|---|---|
| `PCL-Plus/` | 最新版（v1.22.2）完整源代码（WPF / .NET 10，来自 PCL CE 基线） |
| `docs/index.html` | 官网页面源码（已启用 GitHub Pages） |
| `CHANGELOG.md` | v1.2.1 – v1.22.2 全部 109 个版本的更新日志 |
| `DISCLAIMER.md` | 完整免责声明 |
| `NOTICE.md` | 上游署名、第三方组件与许可说明 |
| `LICENSE` | MIT + No Capture License（MITNC-1.1，适用于 PCL+ 新增原创代码与文档） |
| `LICENSE-APACHE-2.0` | Apache License 2.0（适用于上游 PCL CE 的 `PCL.Core` 等目录） |
| `PCL-Plus/Plain Craft Launcher 2/LICENCE` | 《PCL 分发有限许可》与《PCL 存储库合理使用指南》 |
| `deliverables/` | v1.22.1 / v1.22.2 变更说明与截至 v1.22.2 的全量差异清单 |
| `sources/README.md` | 各版本源码快照与成品 SHA-256 清单 |
| `examples/` | 示例插件、示例插件包与示例插件源 `index.json` |
| `SHA256SUMS.txt` | 全部成品与源码快照的 SHA-256 校验值 |

---

## 从源码构建

环境：Windows 10 / 11 x64、[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)。

```powershell
# 首次构建先还原依赖
dotnet restore "PCL-Plus/Plain Craft Launcher 2/Plain Craft Launcher 2.csproj"

# 编译
dotnet build "PCL-Plus/Plain Craft Launcher 2/Plain Craft Launcher 2.csproj" -c Release -p:Platform=x64

# 单文件发布（框架依赖，需要 .NET 10 Desktop Runtime）
dotnet publish "PCL-Plus/Plain Craft Launcher 2/Plain Craft Launcher 2.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:Platform=x64
```

> 项目约定：每个新功能 / 修复单独发布独立版本号，成品保留在 `dist/`，并同步保存完整源码快照到 `sources/` 与更新 SHA-256 清单。
>
> 注意：默认更新源为 GitHub Releases API（`https://api.github.com/repos/Heliumqwq/PCL-Plus/releases/latest`），可在设置 → 更新中改为自托管 JSON 清单；不再使用本机回环地址。

---

## 许可证与上游署名

PCL+ 是基于 **PCL 社区版（PCL CE）** 的第三方修改版，**不是** PCL 官方发行版。上游项目：

- PCL 原作者：龙腾猫跃 — [Meloong-Git/PCL](https://github.com/Meloong-Git/PCL)
- PCL 社区版：PCL Community — [PCL-Community/PCL-CE](https://github.com/PCL-Community/PCL-CE)

许可说明（分层许可）：

- **PCL+ 新增原创内容**（作者自行编写或生成的新增代码修改、文档、官网、脚本等）：采用最新的 [MIT + No Capture License（MITNC-1.1，即爆火的 MIT + NO CLAUDE 协议的升级版）](LICENSE)，Copyright © 2026 Heliumqwq。该协议属于 **source-available（非 OSI 开源协议）**，在保留 MIT 式广泛授权（可使用、修改、分发、商用）的同时，对在公开数据上训练通用 AI 模型却限制公众研究或只向少数对象开放前沿能力的实验室及其关联方保留全部权利，并保留文本与数据挖掘权利；复制、修改、分发时须保留版权声明、许可全文与排除条款。
- **上游 PCL CE 代码**（`PCL-Plus/PCL.Core` 等目录及上游原有文件）：保留 [Apache License 2.0](LICENSE-APACHE-2.0)（Copyright © PCL Community），原始许可文件亦保留在 `PCL-Plus/LICENSE`
- **`PCL-Plus/Plain Craft Launcher 2/`**：保留《[PCL 分发有限许可](PCL-Plus/Plain%20Craft%20Launcher%202/LICENCE)》与《PCL 存储库合理使用指南》
- 其他第三方组件与图标版权归各自作者所有，详见 `PCL-Plus/Plain Craft Launcher 2/metadata.json`
- 本仓库保留上游原有许可与署名；MITNC-1.1 仅适用于 PCL+ 作者有权许可的新增部分，不改变上游代码的版权归属与许可条件
- 若 MITNC-1.1 与上游许可证在具体文件上存在冲突，以上游许可证条款为准
- PCL+ 与龙腾猫跃、PCL 官方、PCL 社区版维护者、Mojang / Microsoft 均无关，未获任何认可或授权
- 请遵守上游许可，不将本改版冒充为 PCL 官方版本，不用于倒卖或收费分发

详见 [NOTICE.md](NOTICE.md)。

---

## 反馈与联系

- 问题反馈：[GitHub Issues](https://github.com/Heliumqwq/PCL-Plus/issues)
- 邮件（偶尔看）：1689862477@qq.com
- B站：[我的 B 站主页](https://m.bilibili.com/space/3691011524004238?from=search)

> 作者是学生，可能因学业暂停或放弃维护。代码由 AI 生成，bug 可能很多很离谱，误删重要文件不负责，用前请备份。要稳定版本请用原版。没有统计，没有广告，就是个自用改版。
