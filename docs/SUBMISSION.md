# 提交清单（CMD3833）

- **作业提交**：PDF 写的是 29 December 2025（Week 12），学期是 2026/2027，应该是 **2026 年 12 月 29 日**，请以 Google Classroom 上的日期为准。
- **小组演讲**：12 January（Week 14），5–7 分钟，现场演示加讲解。

## 要上传到 Google Classroom 的内容

PDF 要求打包（zip 或 rar）：游戏源代码、database schema、git report url、演讲幻灯片。

| 要求 | 对应文件 |
|---|---|
| 游戏源代码 | `main` 分支的 Unity 项目，打包方法见下 |
| Database schema | `docs/DATA_SCHEMA.md`（游戏不使用数据库，文档描述数据模型、网络同步数据和本地存储） |
| Git report URL | 仓库链接 <https://github.com/PAL-debuff/2D-Multiplayer-Game>，加上 `docs/GIT_REPORT.md` |
| 演讲幻灯片 | `docs/Dead_Frequency_Presentation.pptx`（另存一份 PDF 一起放进去，防止老师电脑没有 PowerPoint） |
| 加分：公开发布 | itch.io 页面 <https://denis-tang.itch.io/dead-frequency>，截图在 `docs/itch/store_page.png` |
| 可选：可运行版本 | `Builds/Client` 和 `Builds/Server` 文件夹，评分标准里有一项是能构建客户端和专用服务器 |

## 打包源代码（用干净的 `main`）

`main` 有 84 个 Git LFS 文件（模型、贴图等），直接用 GitHub 的 "Download ZIP" 只能下载到 LFS 的指针文件，项目会打不开。正确做法是重新 clone 一份：

```powershell
git clone --branch main https://github.com/PAL-debuff/2D-Multiplayer-Game.git "$env:USERPROFILE\Desktop\DeadFrequency_main"
```

```powershell
cd "$env:USERPROFILE\Desktop\DeadFrequency_main"; git lfs pull
```

```powershell
Compress-Archive -Path Assets, Packages, ProjectSettings, docs, tools, README.md, .gitignore, .gitattributes -DestinationPath "$env:USERPROFILE\Desktop\DeadFrequency_Source.zip"
```

不要打包 `Library`、`Temp`、`Logs`、`Builds`、`UserSettings`，这些文件夹 Unity 会自动重新生成，而且很大。

## 提交前检查

- [ ] 在 GitHub 上确认仓库是 **Public**，或者已经把老师加为 collaborator，否则老师打不开 git 链接。
- [ ] 用上面 clone 的干净项目在 Unity 6000.3.13f1 打开，Console 没有红色错误。
- [ ] **Window → General → Test Runner → EditMode → Run All**，全部通过。
- [ ] 菜单 **Dead Frequency → Build → Client** 和 **Dedicated Server** 都构建成功。
- [ ] 运行 `powershell -ExecutionPolicy Bypass -File tools\DemoRun.ps1 -Bots -MatchSeconds 60`，两个客户端都能连上服务器并打完一局。
- [ ] 重新生成 git 报告，让它包含最后一次提交：`python tools/git_report.py main`，然后提交并推送。
- [ ] 幻灯片按 `docs/PRESENTATION.md` 的时间表计时排练一遍，控制在 7 分钟以内。
- [ ] 备用演示视频已经录好（见 `docs/DEMO_CHECKLIST.md`）。
