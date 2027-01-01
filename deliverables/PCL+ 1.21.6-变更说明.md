# PCL+ 1.21.6 变更说明 —— 插件站与更多彩蛋

生成时间：2027-01-01　版本：PCL+ 1.21.6（code 230）
基线：PCL CE 2.12.1，本改版在其之上叠加功能与修复。

---

## 一、PCL+ 插件站（静态页面，免费、无需服务器）

- 新增插件站 `docs/plugins/index.html`，托管在 GitHub Pages：
  `https://heliumqwq.github.io/PCL-Plus/plugins/`
- 页面明确标注：**本站所有插件均为第三方作品，未经任何审核，可能含有恶意程序或危险内容**；导入时启动器仍会弹出第三方插件警告。
- 提供 5 个可直接下载的示例插件（均位于 `docs/plugins/files/`）：
  - `pclplus-toolkit.pclplugin`：工具左栏新功能入口 + 图标贴图；
  - `starry-theme.pclplugin`：深色 DeathBlue 主题 + 星夜背景贴图；
  - `web-links-plus.pclplugin`：往「网页工具」添加常用 MC 站点链接；
  - `crash-rules.pclplugin`：常见崩溃检查规则 + 崩溃排查提示功能页；
  - `aurora-backgrounds.pclplugin`：两张极光渐变背景贴图。
- 提供兼容启动器插件源的静态索引 `docs/plugins/index.json`（含 `sha256` 校验值），可在启动器「工具 → 插件 → 插件源」直接添加：
  `https://heliumqwq.github.io/PCL-Plus/plugins/index.json`
- 官网首页新增「插件站」导航链接、Hero 按钮、插件站专区（含风险提示）与页脚链接；启动器插件页新增「打开插件站」按钮与未审核提示。
- 不收费、不需要自有服务器：全部为 GitHub Pages 静态文件，不收集任何数据。

## 二、启动器新增更多彩蛋

- **节日启动祝福**：元旦（1 月 1 日）、愚人节（4 月 1 日）、儿童节（6 月 1 日）、万圣节（10 月 31 日）启动时显示对应祝福提示 — `Modules/ModMoreEasterEggs.cs` + `FormMain.xaml.cs`。
- **隐藏快捷键**：主窗口按 `Ctrl+Shift+E` 依次显示随机隐藏彩蛋消息（共 12 条）。
- **今日人品扩展**：除原有 67 固定文案外，1 与 99 也拥有专属特殊文案；0 / 100 等其余数值保持原有行为。
- **关于页连点彩蛋**：PCL 标志点击序列新增 42（终极答案）、88、123、168 节点提示。

## 三、验证

- 离线测试 `test6` 扩充到 **17 项全部通过**（新增今日人品 1 / 99 与节日彩蛋、隐藏消息循环测试）。
- `test1` 21 项、`test5` 48 项、`test7` 67 项、`test9` 62 项保持全部通过。
- 主工程 Release x64 编译 0 错误，单文件发布成功。
- 宣传片锁定状态保持不变，本轮未触碰任何宣传片文件。

## 四、产物与校验

- 成品：`dist/PCL+ 1.21.6.exe`（25,022,757 字节）
  - SHA-256：`9cc2db65ea5094979f17241529d8c0ee5d753888223a5c0041ec1fc6523c3c39`
- 源码快照：`sources/PCL+ 1.21.6-source.zip`（4,759,905 字节，1196 个文件）
  - SHA-256：`6b10fcbdaca2ffae42df6ed1a1e55087eed2c7a956acd44ac3638f8d30ea492e`
- 版本号：1.21.5（code 229）→ 1.21.6（code 230），四语言更新公告已追加 1.21.6 条目。
