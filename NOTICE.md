# NOTICE — 上游署名与许可说明

PCL+ 是基于 **PCL 社区版（PCL CE）** 的个人第三方修改版，不是 PCL 官方作品，与 PCL 原作者、PCL 官方、PCL CE 维护者、Mojang / Microsoft 均无关，未获任何认可或授权。

## 上游项目

| 项目 | 说明 | 链接 |
|---|---|---|
| Plain Craft Launcher (PCL) | 原作者：龙腾猫跃（Meloong） | <https://github.com/Meloong-Git/PCL> |
| PCL Community Edition (PCL CE) | PCL 社区版，本改版的基础 | <https://github.com/PCL-Community/PCL-CE> |

本仓库中的 `PCL-Plus/` 目录基于 PCL CE 源码修改而来。上游项目原有的版权声明、许可文件与署名均予以保留：

- `PCL-Plus/Plain Craft Launcher 2/LICENCE`：《PCL 分发有限许可》与《PCL 存储库合理使用指南》
- `LICENSE`：Apache License 2.0（Copyright © PCL Community，适用于 `PCL.Core` 等目录）
- `PCL-Plus/README.md`、`PCL-Plus/README-EN.md`、`PCL-Plus/README-ZH_TW.md`：上游 PCL CE 说明文件
- `PCL-Plus/CONTRIBUTING.md`：上游贡献指南
- `PCL-Plus/Plain Craft Launcher 2/metadata.json`：第三方组件与版权清单

## PCL+ 的修改

PCL+ 的新增功能、修改与文档由 [@Heliumqwq](https://github.com/Heliumqwq) 维护，主要包括（完整清单见 [`deliverables/PCL+ 全量差异清单.md`](deliverables/PCL%2B%20全量差异清单.md)）：

- 界面、主题、布局预设与设置相关改动
- 皮肤预览、皮肤衣柜、皮肤编辑、披风等外观功能
- 投影预览、种子查找、存档预览、日志、配方查询、Java 管理、迁移、诊断包、鼠标连点器等工具
- 实例 / 模组 / 资源包 / 数据包 / 截图 / 服务器 / 运行监控 / 基岩版启动等管理与辅助功能
- AI 助手、MCP 服务与声明式插件系统

上述新增修改遵循上游原有许可与署名要求；PCL+ 不改变上游代码的版权归属，也不声称获得官方认可。

## 许可要点

1. `PCL.Core` 等目录使用 Apache License 2.0，详见根目录 `LICENSE`。
2. `Plain Craft Launcher 2/` 使用《PCL 分发有限许可》与《PCL 存储库合理使用指南》，详见 `PCL-Plus/Plain Craft Launcher 2/LICENCE`。
3. 第三方组件（图标、字体、库等）版权归各自作者所有，详见 `PCL-Plus/Plain Craft Launcher 2/metadata.json`。
4. 若本说明与上游许可证存在冲突，以上游许可证条款为准。
5. PCL+ 是第三方修改版，请勿将其冒充为 PCL 官方版本，不用于倒卖或收费分发。

## 免责声明

本软件按「现状」提供，不附带任何明示或暗示的担保；作者是学生，代码由 AI 生成，bug 可能很多且可能很离谱，误删重要文件不负责，使用前请自行备份。完整内容见 [`DISCLAIMER.md`](DISCLAIMER.md)。
