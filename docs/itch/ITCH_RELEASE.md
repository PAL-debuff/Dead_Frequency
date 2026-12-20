# itch.io 发布指南（Android 版）

这个文件夹里有 itch.io 商店页需要的全部素材：

| 文件 | 用途 |
|---|---|
| `cover_630x500.png` | 封面图（Cover image），itch 推荐 630×500 |
| `screenshots/01–06*.png` | 商店截图，手机横屏比例（20:9） |
| 本文件下方的英文文案 | 直接复制到 itch 的各个栏位 |

安装包：`Builds/Android/DeadFrequency-1.0.0.apk`（不在 git 里，用 Unity 菜单 **Dead Frequency → Build → Android Release APK (itch.io)** 生成）。

---

## 第 1 步：用你自己的密钥签名（发布前必须做一次）

没有设置密钥时，构建出来的 APK 用的是 Unity 的调试签名，只适合测试。以后发更新时，玩家手机上的旧版和新版**签名必须一致**才能直接覆盖安装，所以第一版就要用你自己的密钥。

1. 按 `docs/RELEASE_SIGNING.md` 第 1、2 步生成密钥并设置环境变量。密码只由你自己输入，不要发给任何人。
2. 完全关闭并重新打开 Unity。
3. 菜单 **Dead Frequency → Build → Android Release APK (itch.io)**。Console 里**没有**出现 "signed with Unity's debug key" 警告，就说明用的是你的密钥。

## 第 2 步：真机测试（上传前）

在手机上安装 APK（需要允许“安装未知来源应用”），至少确认：

- [ ] PLAY SOLO 能完整玩一局（关掉 Wi-Fi 和移动数据也能玩）
- [ ] HOST GAME → HOST ONLINE 会显示 6 位房间码；另一台手机（或用 Android 分支打的 Windows 版）输入房间码能加入
- [ ] 没网时点 HOST ONLINE，会提示 “No internet connection”，并提供 PLAY SOLO
- [ ] 刘海或挖孔屏下，HUD、按钮都没有被挡住
- [ ] 主菜单按返回键会弹出 “LEAVE THE GAME?”
- [ ] 第一局开始有互动教程：移动 → 冲刺 → 拿物品 → 送到车站，箭头会指向目标；拿到物品后送达，会显示 “TUTORIAL COMPLETE”。想再看一次教程，需要清除应用数据或重装。

## 第 3 步：在 itch.io 创建页面

1. 登录 itch.io → 右上角头像 → **Upload new project**。
2. 按下表填写：

| 栏位 | 填写 |
|---|---|
| Title | `Dead Frequency` |
| Project URL | `dead-frequency`（或你喜欢的） |
| Short description or tagline | 见下方 “Tagline” |
| Classification | Games |
| Kind of project | Downloadable |
| Release status | Released（如果想表示还在更新，可以选 In development） |
| Pricing | No payments（免费），或 Donate（允许打赏） |
| Uploads | 上传 `DeadFrequency-1.0.0.apk`，勾选 **Android** |
| Description | 复制下方 “Description” |
| Genre | Action |
| Tags | `zombies`, `co-op`, `multiplayer`, `survivors-like`, `top-down`, `roguelite`, `android`, `local-multiplayer`, `online` |
| AI generation disclosure | 按实际情况如实填写 |
| Cover image | `cover_630x500.png` |
| Screenshots | `screenshots/` 里的 6 张图 |
| Visibility | 先选 **Draft** 预览，确认没问题后改成 **Public** |

3. 点 **Save & view page** 预览。确认无误后，在 Edit 页面把 Visibility 改成 Public 再保存，页面就公开了。

> 公开后，任何人都能看到和下载。是否公开、何时公开由你决定。

---

## 页面文案（英文，直接复制）

### Tagline

```
Survive the horde, rebuild the radio, call the helicopter. Solo offline or co-op online with a room code.
```

### Description

```
DEAD FREQUENCY

Halden Crossing has fallen. The military will only answer a working radio.

Dead Frequency is a top-down co-op zombie survival game for Android. Your weapons fire on their own, so you focus on moving, scavenging and working together. Level up as a team, pick upgrade cards, and deliver the parts each camp station needs. Send three radio signals, then hold the helipad until the evac helicopter lands.

HOW TO PLAY
- Move: drag anywhere on the left half of the screen
- DASH: dash through a gap
- GRAB: pick up a part or deliver it to a station
- HOLD: craft at the workbench, or revive a downed teammate
- DROP: drop what you are carrying
Your first match starts with an interactive tutorial that walks you through moving, dashing, scavenging and delivering, one step at a time (you can skip it). HOW TO PLAY in the main menu explains the rest.

PLAY MODES
- PLAY SOLO: offline, no internet needed. The game pauses when you pause.
- HOST ONLINE: creates a room and shows a 6-letter code. Friends anywhere type the code in JOIN GAME. Up to 4 players.
- LAN: on the same Wi-Fi, host with LAN HOST and join with the host's IP address.

FEATURES
- 4 survivors with different roles
- Auto-firing weapons, team levels and upgrade cards
- Scavenge, craft and deliver supply orders under pressure
- Revive teammates before they bleed out
- Server-authoritative netcode with client-side prediction (Unity Netcode for GameObjects + Unity Relay)

REQUIREMENTS
- Android 8.0 or newer, 64-bit (ARM64) phone
- Internet only for online rooms

INSTALL
Download the APK on your phone, open it, and allow "Install unknown apps" for your browser or file manager when Android asks.
```

---

## 以后发布更新

1. 把 `Assets/_Project/Scripts/Core/GameConstants.cs` 里的 `GameVersion` 改成新版本号，例如 `1.0.1`；把 `BuildMenu.cs` 里的 `AndroidVersionCode` 加 1。
2. 用同一个密钥重新构建 APK。
3. 在 itch 的 Edit 页面上传新 APK，删掉或隐藏旧的那个。
4. 可以在页面底部 **Devlogs** 写一条更新说明。

注意：联机时，双方的 `GameVersion` 必须一致，否则会提示 “Version mismatch”。
