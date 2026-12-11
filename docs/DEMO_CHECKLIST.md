# 演示准备清单（CMD3833）

配合 `docs/PRESENTATION.md` 末尾的 *Live demo script* 使用。

## 演示前一天

- [ ] 在 `main` 分支打开项目，菜单 **Dead Frequency → Build → Client** 和 **Dedicated Server** 各构建一次，生成 `Builds/Client` 和 `Builds/Server`。
- [ ] **Window → General → Test Runner → EditMode → Run All**，确认全部通过。可以截图放进 PPT 的 Testing 页。
- [ ] 录**备用视频**（见下文），存到 U 盘和云盘各一份。
- [ ] 把整个 `Builds` 文件夹复制到 U 盘，万一机房电脑不能装 Unity 也能直接运行。

## 一键启动（`tools/DemoRun.ps1`）

在项目根目录打开 PowerShell 运行：

| 用途 | 命令 |
|---|---|
| 现场演示：专用服务器 + 两个客户端，你手动操作 | `powershell -ExecutionPolicy Bypass -File tools\DemoRun.ps1` |
| 专用服务器 + 两个机器人客户端，2 分钟一局 | `powershell -ExecutionPolicy Bypass -File tools\DemoRun.ps1 -Bots -MatchSeconds 120` |
| 录备用视频：机器人自动送货、发信号、撤离，打到胜利 | `powershell -ExecutionPolicy Bypass -File tools\DemoRun.ps1 -Mode Objectives` |
| 关闭所有游戏窗口和服务器 | `powershell -ExecutionPolicy Bypass -File tools\DemoRun.ps1 -Stop` |

- 服务器在后台运行，另开一个 PowerShell 窗口（标题 *Dead Frequency server*）实时显示服务器的 `[Server]` 日志，每 15 秒一行状态，演示时可以指给老师看。服务器关闭后这个窗口会自动关掉。
- 端口默认 7777，被占用时加 `-Port 7790`。

## 录备用视频

1. 打开 OBS，来源选**显示器采集**，分辨率 1920×1080、30 fps。
2. 先录现场演示的流程：运行第一条命令，按 `PRESENTATION.md` 的 6 个步骤操作，包括 F1 网络面板、F2 关闭预测对比、断线后重连。
3. 再运行 `-Mode Objectives` 录一局完整的胜利，大约 1–2 分钟。
4. 剪成 3 分钟以内，配字幕说明每一步展示的是什么网络功能。

## 机房电脑检查（提前 15 分钟到）

- [ ] **Windows 防火墙**：第一次运行会弹窗，勾选"专用网络"并允许。没有管理员权限就只在一台电脑上演示（服务器和客户端都在本机，地址 127.0.0.1，不经过防火墙）。
- [ ] **SmartScreen**：如果提示"Windows 已保护你的电脑"，点"更多信息 → 仍要运行"（程序没有数字签名，属于正常现象）。
- [ ] **两台电脑联机**：必须在同一个网络。在服务器那台用 `ipconfig` 查 IPv4 地址，客户端在主菜单的 SERVER IP 填这个地址。校园 Wi-Fi 常常禁止设备互连，失败就改成单机演示。
- [ ] **投影分辨率**：游戏窗口是 1280×720，投影不清楚时可以把 `DemoRun.ps1` 里的分辨率改大。
- [ ] **声音**：确认投影/音箱有声音输出，背景音乐会随战斗强度变化，可以顺带提一句。

## 现场出问题时

| 现象 | 处理 |
|---|---|
| 客户端一直显示 Connecting | 服务器窗口有没有报错？端口是否一致？换 `-Port 7790` 重试 |
| 两台电脑连不上 | 改为单机：服务器和两个客户端都在一台电脑上运行 |
| 提示找不到 `DeadFrequencyServer.exe`，或构建服务器时报 "Access is denied" | 杀毒软件把服务器程序当成可疑文件隔离了（没有数字签名、会监听网络端口的程序容易被误报）。打开 **Windows 安全中心 → 病毒和威胁防护 → 保护历史记录**，确认是 DeadFrequencyServer.exe 后选"还原"，再把 `Builds` 文件夹加入排除项，然后重新构建服务器 |
| 游戏卡住或崩溃 | 直接播放备用视频，继续讲解 |
| 时间不够 | 用 `-MatchSeconds 60` 让一局 1 分钟结束，直接展示结算页 |
