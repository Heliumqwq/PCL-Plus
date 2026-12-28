# PCL+ 1.13.0 变更说明 —— 启动器一键更新+

生成时间：2026-12-28　版本：PCL+ 1.13.0（code 214）
基线：PCL CE 2.12.1，本改版在其之上叠加功能与修复。

---

## 一、实现目标

在启动器内提供真正可用的「一键更新」：用户点击后自动完成

1. 版本检查（远端最新版本 vs 当前版本）
2. 获取更新包（远程下载，带进度与取消）
3. 完整性与来源校验（大小、SHA-256、PE 可执行文件头）
4. 安全替换（备份 → 同目录暂存 → 原子替换 → 替换后哈希复核）
5. 重启生效（新版本 exe 以 `update` 模式等待旧进程退出、替换并启动新版本）
6. 失败回滚与清晰错误提示（替换失败自动恢复旧文件；新版本 5 秒内异常退出自动回滚并弹窗）

更新源全部为公开、免费或可自托管方案：默认使用 GitHub Releases API，支持在界面配置为任意 http/https 远程地址或自托管 JSON 清单；已移除原先写死的 `127.0.0.1` 更新源与 Mirror 酱付费 CDK 依赖。

---

## 二、改动文件与职责

| 文件 | 改动 |
|---|---|
| `Plain Craft Launcher 2/Modules/Updates/ModSelfUpdate.cs`（新增） | 一键更新核心（纯 BCL，无 WPF 依赖，可离线测试）：更新源地址校验（拒绝回环/非 http(s)）；版本号解析与比较；GitHub Releases API 解析（`tag_name` / `body` / `assets[].digest`，缺失 digest 时自动查找 `SHA256SUMS` / checksum 资源）；通用 JSON 清单解析；带重试与大小上限的元数据请求；流式下载（进度、取消、3 次重试、`.part` 临时文件、大小与 Content-Length 校验）；SHA-256 常量时间比较与 MZ 头检查；`ApplyAndRestart` 拉起更新程序 |
| `Plain Craft Launcher 2/Modules/Updates/UpdatesPclPlusModel.cs`（新增） | 将 `ModSelfUpdate` 接入原有 `IUpdateSource` 流程（启动时自动检查更新、`DownloadLatestPCL` 等），读取配置 `Config.Update.UpdateSourceUrl`，缓存 1 分钟 |
| `Plain Craft Launcher 2/Modules/Updates/UpdateManager.cs` | `remoteServer` 改为仅使用 `UpdatesPclPlusModel`；删除 127.0.0.1 的三个 Minio 源与 MirrorChyan 源 |
| `Plain Craft Launcher 2/Pages/PageSetup/PageSetupUpdate.xaml` | 重做更新页：更新源地址输入框、保存 / 恢复默认按钮、启动时自动更新行为下拉框、新版本卡片、进度条与状态文本、一键更新 / 取消按钮、查看更新日志与发布页 |
| `Plain Craft Launcher 2/Pages/PageSetup/PageSetupUpdate.xaml.cs` | 一键更新交互流程：校验并保存更新源、检查更新、进度回显、取消、复用已通过校验的缓存更新包、调用 `ApplyAndRestart`、重启退出、异常提示；移除旧 CDK 与失效逻辑 |
| `PCL.Core/App/Config.cs` | 新增配置项 `Config.Update.UpdateSourceUrl`（`SystemUpdateSourceUrl`，默认 `https://api.github.com/repos/Heliumqwq/PCL-Plus/releases/latest`） |
| `PCL.Core/App/Essentials/UpdateHelper.cs` | 加固替换逻辑：重试（15 次 × 200 ms）、先复制到目标同目录 `.update.tmp` 并校验哈希、备份 `.bak` 并校验哈希、`File.Replace` 原子替换失败时回退为删除+移动、替换后再校验目标长度与 SHA-256；失败时仅在目标可能被改动且备份已完成校验时自动恢复，并清理临时/不完整备份；新增 `ReplaceWithBackup` 与 `RestoreBackup`，保留旧 `Replace` 兼容 |
| `PCL.Core/App/Essentials/UpdateService.cs` | 更新程序模式：等待旧进程最多 60 秒；替换成功后启动新版本并观察 5 秒，若新版本立即退出则自动回滚并重新拉起旧版本；`update_failed` 通过原生弹窗说明失败原因与旧版本保留情况；`update_finished` 安全清理更新来源与 `.bak`；替换/重启异常均捕获并给出明确提示 |
| `PCL-Plus/metadata.json`、`Plain Craft Launcher 2.csproj` | 版本 1.12.4 → 1.13.0，code 213 → 214 |
| 四语言 `Update.CommunityNotice.Body` | 追加 1.13.0 更新说明（zh-CN / zh-TW / en-US / en-GB） |

---

## 三、配置项与更新源格式

### 配置项

- `Config.Update.UpdateSourceUrl`（配置文件键 `SystemUpdateSourceUrl`，位于本地配置 `PCL` 配置中）
  - 默认：`https://api.github.com/repos/Heliumqwq/PCL-Plus/releases/latest`
  - 可在「设置 → 更新 → 更新源地址」修改，修改后点「保存更新源」立即重新检查；也可点「恢复默认」。
  - 校验规则：必须为完整的 `http://` 或 `https://` 远程地址；拒绝空地址、相对地址、`ftp/file` 等协议、`localhost`、`*.localhost`、`127.0.0.1`、`::1`、`0.0.0.0` 等本机回环/未指定地址。
- `Config.Update.UpdateMode`（原有配置项，界面保留）：启动时自动更新行为（自动下载并安装 / 自动下载并提示 / 仅提示 / 不自动检查），自动更新与一键更新共用同一更新源。
- 下载缓存：`PCL\Update\PCL+ <版本>.exe`（仅在大小、SHA-256 与 MZ 头全部通过后从 `.part` 重命名而来；再次点击更新时若缓存仍校验通过则直接复用）。
- 备份：替换时生成 `<当前启动器路径>.bak`，新版本启动成功（活过 5 秒）后清理；如替换失败或回滚失败会在错误信息中给出备份路径。

### 更新源格式（二选一，自动识别）

**A. GitHub Releases API**（默认，免费公开）

- 请求 `https://api.github.com/repos/Heliumqwq/PCL-Plus/releases/latest`
- 解析 `tag_name`（如 `v1.13.0`）、`name`、`body`（更新说明）、`html_url`、`assets[]`
- 选择 `.exe` 资源（排除 source/zip），优先匹配版本号；校验值优先级：
  1. 资源自带 `digest`（`sha256:<64位十六进制>`，GitHub 新发布默认提供）
  2. 同发布的校验文件资源（名称含 `sha256` / `checksum` 或以 `.sha256` 结尾），支持 `hash  filename`、`SHA256 (filename) = hash` 与裸 hash
  3. 都没有则明确报错并中止更新（不会安装未经校验的文件）
- 注意：GitHub 匿名 API 每 IP 每小时 60 次，超出返回 403 并给出清晰提示；高频用户可改用自托管清单。

**B. 自托管 JSON 清单**（任意可访问的静态服务器 / GitHub Pages / 对象存储等免费方案）

```json
{
  "version": "1.14.0",
  "url": "https://github.com/Heliumqwq/PCL-Plus/releases/download/v1.14.0/PCL%2B.1.14.0.exe",
  "sha256": "<64位十六进制 SHA-256>",
  "size": 24866597,
  "notes": "更新说明（可选）",
  "page": "https://github.com/Heliumqwq/PCL-Plus/releases/tag/v1.14.0"
}
```

- 必填：`version`、`url`、`sha256`（64 位十六进制）；`url` 可为相对清单地址的相对路径，最终必须是 http/https 远程地址（回环地址会被拒绝）。
- 可选：`size`（字节，若提供则校验下载大小）、`notes`/`changelog`（更新说明）、`title`/`name`、`page`/`html_url`、`file_name`。
- 也可用带 `v` 前缀的 `version`（如 `v1.14.0`）或 `tag` 字段。

---

## 四、稳定可靠与安全设计细节

- **检查阶段**：请求超时 25 秒；网络异常 / 超时 / HTTP 408、425、429、5xx 自动重试 3 次（600 ms、1200 ms 退避）；HTTP 403、404、非法 JSON 等不重试直接给出针对性的中文错误；元数据响应上限 512 KB 防止异常大响应。
- **下载阶段**：每个阶段独立超时（下载总限时 10 分钟，支持界面取消）；`.part` 临时文件；进度按 80 ms 节流上报百分比与已下载/总字节数；服务器返回 Content-Length 与清单 `size` 不一致直接判失败；收到字节数超过 `size` 立即中止；失败自动重试 3 次。
- **完整性校验**：SHA-256 使用 `CryptographicOperations.FixedTimeEquals` 比较；大小必须匹配；额外检查文件头 `MZ`，拒绝 HTML 错误页 / 压缩包等伪装文件；下载、缓存复用、拉起更新程序前均会校验。
- **来源校验**：更新源与下载地址均要求 http/https 且非回环/未指定地址；下载地址由来源清单 JSON 提供，相对地址只能解析到同一来源主机；统一携带 `User-Agent: PCL-Plus-Updater/1.0`。
- **安装替换**：由新版本 exe 的 `update` 模式执行，避免旧 exe 自替换冲突；等待旧进程退出最多 60 秒；替换文件先复制到目标同目录 `.update.tmp` 并校验哈希 → 备份目标到 `.bak` 并校验哈希 → `File.Replace` 原子替换（不支持时回退删除+移动）→ 复核目标长度与 SHA-256；任一步失败均清理临时文件、按需恢复备份并说明原因。
- **回滚**：新版本启动后观察 5 秒，若立即退出（崩溃 / 被杀 / 单实例异常等）自动用 `.bak` 恢复旧版本并重新拉起旧版本，通过 `update_failed` 弹窗说明退出码或原因；若回滚本身也失败，弹窗给出备份文件完整路径供手动恢复。
- **失败提示**：下载/校验/启动失败在更新页状态区与 Hint 提示中给出中文原因并写日志；替换阶段失败由重启后的旧版本弹窗说明；无静默失败。
- **收费依赖**：无。仅使用 GitHub 公共 API、任意自托管静态文件与 .NET BCL。

---

## 五、测试与验收结果

### 1. 离线自动化测试（`D:\Temp\pcl-audit\test4`）

结果：**53 项断言全部通过（passed=53 failed=0）**，覆盖：

- 更新源地址校验：默认 GitHub 地址、自托管地址、http 公共地址通过；空地址、非法 URL、`ftp://`、`file://`、`127.0.0.1`、`localhost`、`[::1]`、`0.0.0.0`、`*.localhost` 全部拒绝（14 项）
- 版本解析与比较：`v` 前缀、预发布后缀、非法版本、大小比较（6 项）
- GitHub Releases 格式解析：更新可用 / 已是最新 / 本地版本更新、资源选择、digest 校验（3 项）
- 自托管清单：相对下载地址解析、缺失 sha256 拒绝、回环下载地址拒绝（3 项）
- GitHub 校验回退：无 digest 时读取 `SHA256SUMS` 成功；既无 digest 也无校验文件时报错中止（2 项）
- 检查阶段重试与错误：503 重试 3 次后成功；404 不重试；非法 JSON 明确报错（3 项）
- 下载与校验：成功下载并校验、进度阶段事件、无 `.part` 残留、VerifyFile 正确/错误哈希/错误大小/文件缺失（8 项）
- 下载重试与拒绝：首个响应哈希错误重试成功；持续哈希错误重试 3 次后失败且无残留；非 PE 文件拒绝；取消抛取消异常（4 项）
- 拉起更新程序前校验：错误哈希、相同路径、缺失文件均拒绝（3 项）
- 真实默认更新源联网检查：访问 `https://api.github.com/repos/Heliumqwq/PCL-Plus/releases/latest` 并成功解析出合法 SHA-256 与远程下载地址（1 项）
- `UpdateHelper`：替换成功并生成备份、恢复备份、旧 API 兼容、来源缺失不改目标、目标被独占锁定时安全失败且无临时/备份残留、目标不存在时创建（7 项）

### 2. 发布成品端到端验证

将 `dist/PCL+ 1.13.0.exe` 以更新模式启动：

```
PCL+ 1.13.0.exe update 999999 "<target>" "<source>" false
```

结果：进程正常退出（exit 0），目标文件由旧内容替换为新内容，无 `.update.tmp` / `.bak` 残留，日志输出 `Exiting program with status: 0`。验证了发布成品内 `UpdateService` + `UpdateHelper` 的真实替换链路。

### 3. 构建与产物

- Release 构建：`BUILD_EXIT=0`
- 单文件发布：`PUBLISH_EXIT=0`
- 成品：`dist/PCL+ 1.13.0.exe`（24,866,597 bytes），SHA-256：`44c1a9ae235ecec50e431bcf4e1db5251afbd7afbe65e0dae6e86eddedccbc0a`
- 源码快照：`sources/PCL+ 1.13.0-source.zip`（4,705,702 bytes，1186 files），SHA-256：`db5da71801ae81c979fbdf0eec8cbc61071ce1b2a1f54d6dbf679adca21fcdd7`
- 四语言 1.13.0 版本说明已追加到 `Update.CommunityNotice.Body`

---

## 六、验收标准（逐项对照）

| 验收项 | 标准 | 结果 |
|---|---|---|
| 一键完成 | 点击「一键更新」后自动检查、下载、校验、替换、退出并由新版本启动 | 已实现；页面流程 + 发布成品替换链路验证通过 |
| 更新源可访问且可配置 | 默认地址可在公网访问；界面/配置可修改并保存；不写死 127.0.0.1 | 默认 GitHub Releases API 联网检查通过；配置项 `SystemUpdateSourceUrl`；已移除全部回环更新源 |
| 拒绝回环/占位地址 | 配置本机或非法协议地址时明确拒绝 | 单元测试 14 项通过 |
| 进度反馈 | 下载显示百分比与字节进度、阶段提示；支持取消 | 进度事件与取消测试通过；页面进度条/状态文本/取消按钮已接入 |
| 失败重试 | 网络/临时 HTTP/下载/哈希异常自动重试 3 次；4xx/非法数据不盲目重试 | 503 重试、哈希重试、404 不重试测试通过 |
| 完整性与来源校验 | SHA-256 必须提供并校验通过；校验大小与 PE 头；缺失校验值中止 | 相关 10+ 项测试通过 |
| 备份与回滚 | 替换前备份并校验；替换失败恢复旧文件；新版本 5 秒内退出自动回滚并提示 | `UpdateHelper` 替换/恢复/锁定保护测试通过；`UpdateService` 已实现观察与回滚 |
| 错误提示清晰 | 各阶段失败给出中文原因、日志记录；替换失败弹窗说明 | 已实现 |
| 免费无付费依赖 | 默认 GitHub 公共 API；支持任意自托管静态托管；无商业授权/按量计费 | 已实现 |
| 构建与发布 | 新版本独立构建、单文件发布、源码快照与哈希、四语言说明、交付文档 | 已完成（见上） |

---

## 七、使用与发布说明

- 发布新版本时，需在 GitHub 创建 Release（tag 形如 `v1.13.0`）并上传单文件 exe 资源（如 `PCL+.1.14.0.exe`）。GitHub 会自动生成 `digest`，本功能即可直接发现并更新；若资源没有 digest，请额外上传 `SHA256SUMS.txt`（内容如 `<sha256>  PCL+.1.14.0.exe`），否则出于安全考虑会拒绝安装。
- 当前 GitHub 仓库最新 Release 为 v1.12.1；本地 1.13.0 成品尚未推送发布，因此当前 1.13.0 检查默认源会显示「已是最新版本」，旧版本在发布 v1.13.0 Release 后即可通过默认源一键更新到 1.13.0。
- 自托管更新时，将清单 JSON 与 exe 放在同一静态站点并保证 URL 可从客户端访问；清单中的 `sha256` 必须与实际 exe 一致。
- 自动更新默认行为沿用原有 `Config.Update.UpdateMode` 配置（默认「自动下载并提示更新」），与一键更新共用同一来源与校验链路。
