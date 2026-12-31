# PCL+ 1.13.1 变更说明 —— 稳定性与边界修复

生成时间：2026-12-31　版本：PCL+ 1.13.1（code 215）
基线：PCL CE 2.12.1，本改版在其之上叠加功能与修复。

---

## 一、修复内容

| 模块 | 问题 | 修复 |
|---|---|---|
| `Modules/ModSeedMap.cs` | 非主世界查询史莱姆区块时维度判断写在最内层循环里，仍会空转遍历最多 200 圈；结构枚举的维度预检查对末地专属结构失效 | 史莱姆查询在非主世界立即返回；`GetStructures` 直接按位掩码判断维度，避免无效遍历 |
| `Modules/ModBedrockLauncher.cs` | PowerShell 检测超时终止进程后未等待异步输出读取任务结束，可能在释放进程时留下未观察任务异常 | 终止进程后限时等待 stdout / stderr 读取任务完成并忽略其异常 |
| `Modules/Minecraft/ModJavaInstaller.cs` | `java.exe -version` 超时终止进程后同样未等待异步输出任务 | 终止后限时等待输出读取任务结束，再抛出超时错误 |
| `Modules/ModRecipe.cs` | 读取 jar 内配方 / 标签 / 语言 JSON 时未限制条目大小，异常超大条目会占用大量内存 | 增加单条目 16 MB 上限，超限条目跳过并记录警告 |
| `Modules/ModReplayLibrary.cs` | 回放扫描对 Flashback 目录使用延迟枚举，目录遍历中途失败时异常会逃出扫描；zip 内元数据条目无大小限制 | 枚举阶段先物化为列表并在 try 内完成，失败跳过该目录；400 条上限在目录与文件两层生效；`metaData.json` / Flashback 元数据条目限制 4 MB，超限仅显示基础信息 |
| `Modules/ModNbtWriter.cs` | 写入或原子替换失败后残留 `.pcltmp` 临时文件 | 失败时清理临时文件后重新抛出，原文件保持不变 |
| `Modules/ModSchematicCompat.cs` | mods 目录枚举异常会中断兼容性分析；jar 内模组元数据读取无大小限制 | 枚举失败记录日志并返回已收集结果；元数据条目限制 4 MB |
| `Modules/ModModGraph.cs` | 解析 fabric / quilt / mods.toml / mcmod.info 时无大小限制 | 统一通过带 4 MB 上限的条目读取方法 |
| `Modules/ModScreenshotBackground.cs` | 截图文件名末尾的点与空格未清理，Windows 会忽略它们，可能产生异常文件名 | 截断后再去除末尾点与空格，清理后为空则回退 `Background` |

---

## 二、验证

- 新增离线测试项目 `D:\Temp\pcl-audit\test5`（28 项全部通过）：种子地图维度过滤与史莱姆查询、配方解析 / 合成树 / 超大条目跳过、NBT 写回往返与失败清理、回放解析 / 扫描 / 超大元数据处理、基岩版 JSON 解析、截图背景文件名清理与防覆盖。
- 主工程 Release x64 编译 0 错误；单文件发布成功。

---

## 三、产物与校验

- 成品：`dist/PCL+ 1.13.1.exe`（24,869,157 字节）
  - SHA-256：`f58c1cc74dc3f14255b3039e39948a7d7929a0fa04bb470d3dd2090b237d647e`
- 源码快照：`sources/PCL+ 1.13.1-source.zip`（4,708,171 字节，1186 个文件）
  - SHA-256：`df07fa1650182d3e64edefe2e3e888dde18364aa6ab47bad57be25849129ea8a`
- 版本号：1.13.0（code 214）→ 1.13.1（code 215），四语言更新公告已追加 1.13.1 条目。
