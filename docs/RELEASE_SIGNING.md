# 正式版签名（上传密钥）

Google Play 要求上传的 AAB 必须用你自己的**上传密钥（upload key）** 签名。上传后，Play 会再用它自己保管的应用签名密钥（Play App Signing）重新签名，再分发给玩家。

> ⚠️ 这个密钥文件和密码**只属于你**：
> - 不要提交到 git（`.gitignore` 已经排除了 `*.keystore` 和 `*.jks`），不要发给任何人，包括 AI 助手。
> - 一定要备份两份，例如一份在 U 盘、一份在云盘，并把密码记在密码管理器里。
> - 丢了上传密钥可以向 Google 申请重置，但流程麻烦，要等好几天。

## 1. 生成密钥（只做一次）

最简单的方法：在项目文件夹里运行下面的脚本。它会让你**自己输入**密码，然后生成密钥并设置好第 2 步的 4 个环境变量；已有密钥时不会覆盖。

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\tools\New-ReleaseKeystore.ps1
```

用了脚本就可以直接跳到第 3 步。想手动做的话，
在 PowerShell 里运行下面的命令（`keytool` 来自 Unity 自带的 JDK）。运行后它会让你**自己输入**密码，以及名字、地区等信息：

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.13f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" -genkeypair -v -keystore "$env:USERPROFILE\deadfrequency-upload.keystore" -alias deadfrequency -keyalg RSA -keysize 2048 -validity 10000
```

生成的文件在 `C:\Users\<你的用户名>\deadfrequency-upload.keystore`，**放在项目文件夹外面**。

## 2. 告诉 Unity 密钥在哪里（环境变量）

在 PowerShell 里运行（把 `你的密码` 换成刚才设置的密码）。这些值只保存在你这台电脑的用户环境变量里，不会进入项目：

```powershell
[Environment]::SetEnvironmentVariable("DF_KEYSTORE", "$env:USERPROFILE\deadfrequency-upload.keystore", "User")
```

```powershell
[Environment]::SetEnvironmentVariable("DF_KEY_ALIAS", "deadfrequency", "User")
```

```powershell
[Environment]::SetEnvironmentVariable("DF_KEYSTORE_PASS", "你的密码", "User")
```

```powershell
[Environment]::SetEnvironmentVariable("DF_KEY_PASS", "你的密码", "User")
```

设置完不用重启 Unity，构建菜单会直接读取用户环境变量。

## 3. 构建正式版

Unity 菜单 **Dead Frequency → Build → Android Release AAB (Play Store)**，输出文件是 `Builds/Android/DeadFrequency.aab`。

itch.io 用的 APK：菜单 **Dead Frequency → Build → Android Release APK (itch.io)**，输出 `Builds/Android/DeadFrequency-<版本>.apk`。没设密钥时它会退回调试签名，并在 Console 里警告；正式发布前要用你的密钥重新构建。详见 `docs/itch/ITCH_RELEASE.md`。

- 如果没设好密钥，构建会停下，并在 Console 里提示缺少哪个变量。
- 每次上传新版本前，先把 `Assets/_Project/Scripts/Editor/BuildMenu.cs` 里的 `AndroidVersionCode` 加 1（Play 要求版本号递增），`GameConstants.GameVersion` 按需要更新。

## 4. 第一次上传时
在 Play Console 创建应用后上传 AAB，接受 **Play App Signing**（默认就是开启的）。之后每次更新都用同一个上传密钥签名即可。
