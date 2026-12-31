# 魔兽世界法师 APL 循环验证器（三系单仓库）

> 把 Warcraft Logs 的战斗日志和 SimulationCraft 的 APL 逐条对账：哪一次施法偏了、偏在哪条判断上，一眼看到。

本仓库同时容纳**奥术 / 火焰 / 冰霜**三套验证器。三者共用一个代码血统、同一套界面骨架，但各自是**独立可编译、独立发布**的程序——用哪一系就下载哪一个，不需要装三份。

## 目录结构

```
├─ arcane\   奥术（Arcane）验证器 · 奥法循环验证器_S3
├─ fire\     火焰（Fire）验证器   · 火法循环验证器_S3
├─ frost\    冰霜（Frost）验证器  · 冰法循环验证器_S3
├─ build-all.ps1        一次编译三系
├─ deploy.local.example.ps1   （复制为 deploy.local.ps1 后可自动把 exe 送到运行目录）
└─ wow-mage-apl-validator.sln  VS 里同时打开三个工程
```

每个子目录都是自包含的：源码、`*.csproj`、`build.ps1`、报告模板、内置 APL（仅火法）全在里面，单独拷出去也能编。

## 三系的差异

| | arcane | fire | frost |
|---|---|---|---|
| 源文件 | 5 个 | 6 个（`Engine.cs` 单独拆出引擎） | 5 个 |
| 内嵌资源 | 报告模板 | 报告模板 + **内置 APL `12.2火v1.simc`** | 报告模板 |
| exe | `奥法循环验证器_S3.exe` | `火法循环验证器_S3.exe` | `冰法循环验证器_S3.exe` |

## 构建

**一次编三系（无需 .NET SDK）**

```powershell
powershell -ExecutionPolicy Bypass -File build-all.ps1
```

只用系统自带的 .NET Framework 4.8 + Visual Studio 的 Roslyn 编译器，产物在 `arcane\bin\Release\` 等目录。

**只编一系**

```powershell
cd arcane
powershell -ExecutionPolicy Bypass -File build.ps1
```

**用 .NET SDK 或 Visual Studio**

```powershell
dotnet build wow-mage-apl-validator.sln -c Release
```

或用 VS 2022 打开 `wow-mage-apl-validator.sln`（三个工程目标框架均为 .NET Framework 4.8）。

**构建后自动部署到运行目录**（可选，仅本机用）

把 `deploy.local.example.ps1` 复制成 `deploy.local.ps1`，填好三个运行目录（该文件已被 `.gitignore` 排除，不会上传），之后 `build-all.ps1` 会把编好的 exe 顺手复制过去。仓库与运行目录分离，是为了让仓库里只放源码，exe、缓存、WCL 凭据都留在本机运行目录。

## 使用

1. 从 Releases 下载对应专精的 zip（`wow-arcane-apl-validator-v1.0.0-win64.zip` 之类），解压到任意目录。
2. 双击 exe 启动。首次运行如被 SmartScreen 拦截，点“更多信息 → 仍要运行”。
3. 读取 WCL 报告需要凭据：把 `wcl_config.ini.example` 复制成 `wcl_config.ini`，填入自己的 `client_id` / `client_secret`（到 [warcraftlogs.com](https://www.warcraftlogs.com/) 个人设置的 API Clients 里创建）。只分析本地日志不需要凭据。

**系统要求**：Windows 10/11 x64；.NET Framework 4.8（Windows 10 1809 及以上自带）。

**关于杀软误报**：个人开源工具、exe 未做代码签名，360、火绒、Defender 可能提示风险。可核对 Release 页给出的 SHA256，或自行编译。

## 功能与限制

- 按 APL 判定每一次施法的期望技能，与实际施法逐条比对，标出首个不满足的条件
- 偏差按类型汇总占比，可忽略某项后统计与时间轴同步更新
- 已选场次、偏差明细、时间轴三者联动，双击定位到对应施法行
- 报告可导出为单文件 HTML
- 不做 DPS 模拟、不替代 SimulationCraft、不修改游戏客户端
- 仅支持高级战斗日志；APL 数据版本需与日志对应的游戏版本一致

## 密钥与隐私

`wcl_config.ini`、`wcl_cache`、`s3_cache`、导出的 HTML/zip 全部在 `.gitignore` 中，不会进版本库。程序不内置任何密钥，也不上传日志内容。

## 许可证

[MIT](LICENSE)。

## 免责声明

本项目为个人非官方工具，与 Blizzard Entertainment 无任何关联，不包含、不分发任何游戏客户端文件，也不修改游戏内存或网络通信。使用后果由使用者自行承担，请遵守游戏服务条款。

## 致谢

- [SimulationCraft](https://github.com/simulationcraft/simc)：APL 与模拟数据来源
- [Warcraft Logs](https://www.warcraftlogs.com/)：战斗日志与 API
