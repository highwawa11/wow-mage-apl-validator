# 奥法循环验证器 S3

> 把 Warcraft Logs 的战斗日志和 SimulationCraft 的 APL 逐条对账，直接告诉你哪一次施法偏了、偏在哪条判断上。

## 这是什么

输入一份 WCL 报告（或本地战斗日志），工具按 APL 的优先级顺序还原“这一时刻本该打什么”，再和日志里实际打的技能逐条比对，输出一致率、偏差明细和时间轴定位。

- **输入**：Warcraft Logs 报告地址 / 本地日志文件 + 对应的 APL 配置
- **输出**：每场战斗的一致率、逐条偏差明细（含分类统计）、可双击定位的时间轴、可导出的 HTML 报告
- **不做什么**：不做 DPS 模拟、不替代 SimulationCraft、不修改游戏客户端

## 功能

- 按 APL 判定每一次施法的期望技能，与实际施法逐条比对，标出首个不满足的条件
- 偏差按类型汇总占比，可对指定偏差项忽略，统计与时间轴随之更新
- 已选场次、偏差明细、时间轴三者联动：双击明细定位到对应施法行
- 支持多场战斗汇总查看，也支持单场逐行细看
- 报告可导出为单文件 HTML，便于发给别人复核

## 下载与安装

1. 打开 [Releases](../../releases/latest)，下载最新的 `奥法循环验证器_S3-*.zip`。
2. 解压到任意目录（建议非系统盘，例如 `D:\Tools\奥法循环验证器`），不要只把 exe 单独拖出来运行。
3. 双击 `奥法循环验证器_S3.exe` 启动。首次运行如被 SmartScreen 拦截，点“更多信息 → 仍要运行”。

**系统要求**：Windows 10/11 x64；.NET Framework 4.8（Windows 10 1809 及以上系统自带，无需单独安装）。

**关于杀软误报**：本程序为个人开源工具、exe 未做代码签名，360、火绒、Defender 可能提示风险。可核对 Release 页给出的 SHA256，或按下方“从源码构建”自行编译。

## 首次使用：填 WCL 凭据

读取 WCL 报告需要一份 API 凭据，程序不会内置任何密钥。

1. 登录 [warcraftlogs.com](https://www.warcraftlogs.com/)，在个人设置的 API Clients 里新建一个客户端，拿到 `client_id` 和 `client_secret`。
2. 把程序目录下的 `wcl_config.ini.example` 复制成 `wcl_config.ini`，填入这两个值；或在界面里点配置入口直接填。
3. 重新点一次「读取报告」即生效。

> 只想分析本地日志的话，完全不需要凭据。

**密钥等同于密码**：`wcl_config.ini` 已被 `.gitignore` 排除，请不要把它和 exe 一起发给别人。

## 从源码构建

**方式一：无需 .NET SDK（推荐给只想编译的人）**

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

使用本机 .NET Framework 4.8 与 Visual Studio 自带的 Roslyn 编译器，产物在 `bin\Release\`。只需系统自带的 .NET Framework，不要求安装 SDK。

**方式二：.NET SDK / Visual Studio**

```powershell
dotnet build -c Release
```

或在 Visual Studio 2022 里直接打开 `奥法循环验证器_S3.csproj`（目标框架 .NET Framework 4.8，WinForms）。

## 已知限制

- 仅支持 **高级战斗日志**（Advanced Combat Logging）格式；普通日志解析不出完整事件
- APL/SIMC 数据版本需与日志所对应的游戏版本一致，否则会出现成片“偏差”
- 仅支持 Windows；不支持 macOS / Linux
- 单次分析的时间范围过大时，界面加载会有明显等待

## 反馈与贡献

- 发现 bug 或有功能建议，请提 Issue，尽量附上**日志文件**、**截图**和**复现步骤**；涉及判定逻辑的，最好给出报告链接和具体时间点。
- 提交代码请开分支后发 Pull Request，说明改动目的即可。

## 许可证

本项目基于 [MIT](LICENSE) 许可证开源。

## 免责声明

本项目为个人非官方工具，与 Blizzard Entertainment 无任何关联，不包含、不分发任何游戏客户端文件，也不修改游戏内存或网络通信。使用本工具产生的任何后果由使用者自行承担，请遵守游戏的服务条款。

## 致谢

- [SimulationCraft](https://github.com/simulationcraft/simc)：APL 与模拟数据来源
- [Warcraft Logs](https://www.warcraftlogs.com/)：战斗日志与 API
