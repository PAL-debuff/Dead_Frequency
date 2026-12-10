# Google Play 数据安全（Data safety）表单填写指南

适用版本：Dead Frequency（`com.paldebuff.deadfrequency`），带 Unity Relay 在线联机的 Android 版。
位置：Play Console → 你的应用 → **Policy and programs → App content → Data safety**。

> 原则：表单必须和隐私政策（`docs/privacy-policy.html`）以及游戏的真实行为一致。
> 如果以后加入广告、数据分析、内购或崩溃上报，必须回来更新表单和隐私政策。

---

## 游戏实际收集的数据（填表依据）

| 数据 | 是否离开设备 | 谁处理 | 是否存储 |
|---|---|---|---|
| 玩家昵称 | 是，发送给同局玩家；在线联机时经过 Unity Relay | Unity Relay（只转发，不保存） | 只存在玩家自己的设备上 |
| Unity 匿名玩家 ID | 是 | Unity Authentication | 由 Unity 保存，用于登录 |
| IP 地址 | 是，联网必然产生 | Unity Relay | 我们不接收也不保存 |
| 设置（音量、画质、上次的 IP） | 否 | — | 只在设备上 |

**不收集**：位置、通讯录、照片、文件、麦克风、摄像头、支付信息、广告 ID、使用分析、崩溃日志。
（Unity 的 Analytics、Crash Reporting、Performance Reporting 和 Engine Diagnostics 已全部关闭。）

---

## 第 1 页：Data collection and security

| 问题 | 选择 | 说明 |
|---|---|---|
| Does your app collect or share any of the required user data types? | **Yes** | 在线联机会发送昵称和匿名 ID。 |
| Is all of the user data collected by your app encrypted in transit? | **Yes** | 登录走 HTTPS，游戏数据走 DTLS 加密。 |
| Which of the following methods of account creation does your app support? | **My app does not allow users to create an account** | Unity 匿名登录是后台自动完成的，玩家没有用户名、密码，也没有注册流程。 |
| （如果出现）Do you provide a way for users to request that their data is deleted? | **Yes** | 删除方式：发邮件到隐私政策里的联系邮箱。需要填一个网址时，填隐私政策页面的网址，在网址末尾加 `#en`（第 6 节写了删除方法）。 |

---

## 第 2 页：Data types（只勾这两项，其余全部不勾）

### Personal info → **Name** ✅
（Google 的定义包括 nickname，也就是昵称。）

| 问题 | 选择 |
|---|---|
| Is this data collected, shared, or both? | **Collected**（不勾 Shared） |
| Is this data processed ephemerally? | **Yes, collected data is processed ephemerally** |
| Is this data required for your app, or can users choose whether it's collected? | **Data collection is required** |
| Why is this user data collected? | **App functionality** |

> 不勾 Shared 的原因：昵称只发给玩家自己选择加入的同一局玩家，这属于用户主动发起的操作；Unity 是代我们处理数据的服务提供商。按 Google 的定义，这两种情况都不算"共享（sharing）"。
> 选 ephemerally 的原因：Relay 只是转发昵称，不会保存；昵称只存在玩家自己的手机上。

### Device or other IDs → **Device or other IDs** ✅
（Unity Authentication 生成的匿名玩家 ID。）

| 问题 | 选择 |
|---|---|
| Is this data collected, shared, or both? | **Collected** |
| Is this data processed ephemerally? | **No** |
| Is this data required for your app, or can users choose whether it's collected? | **Data collection is required** |
| Why is this user data collected? | **App functionality** |

> 选 No 的原因：Unity 会保存这个匿名账号，玩家下次登录时还是同一个 ID。

### 其余类别全部不勾
Location、Financial info、Health and fitness、Messages、Photos and videos、Audio files、Files and docs、Calendar、Contacts、App activity、Web browsing、**App info and performance**（崩溃日志、诊断数据已关闭）。

> 关于 IP 地址：Google 的表单里没有单独的"IP 地址"类别。只有用 IP 推算玩家位置时，才需要申报"Approximate location"。本游戏没有这样做（Relay 是按网络延迟选服务器节点的），所以不用勾 Location。
>
> 关于对局数据（位置、操作）：只在对局进行时，在玩家之间实时交换，不保存，也不和身份关联，所以没有对应 App activity 的类别。如果审核人员提出疑问，可以补勾 App activity → Other actions，选 Collected / ephemerally / App functionality。

---

## 第 3 页：预览并提交
预览页上应该只显示：
- **Data collected**：Personal info（Name）、Device or other IDs
- **Data shared**：No data shared with third parties
- **Security practices**：Data is encrypted in transit；You can request that data be deleted

---

## App content 里还需要同时填的几项（和隐私相关）

| 项目 | 填写 |
|---|---|
| **Privacy policy** | 隐私政策页面的公开网址（见下方"发布隐私政策"）。 |
| **Ads** | **No, my app does not contain ads** |
| **App access** | **All functionality is available without special access**（不需要登录账号） |
| **Target audience and content** | 年龄段只选 **13–15、16–17、18+**，不要选 13 岁以下，否则要遵守"家庭政策"的额外要求。"Could your app unintentionally appeal to children?" 选 **No**。 |
| **Content rating（IARC 问卷）** | 暴力：有，卡通/幻想风格的暴力（丧尸），有血迹效果；玩家之间可以交互（在线联机）；没有聊天功能、没有内购、没有赌博、不会分享用户位置。预计分级约为 Teen / PEGI 12，以问卷结果为准。 |

---

## 发布隐私政策（免费）

隐私政策必须是任何人都能打开的网页，不能是 PDF。

**方法 A：GitHub Pages**
1. 在隐私政策文件里，把 `[DEVELOPER NAME]` 和 `[CONTACT EMAIL]` 换成你的名字（或工作室名）和联系邮箱。建议用一个专门用于游戏的邮箱。
2. 推送到 GitHub。
3. 打开仓库的 **Settings → Pages**，Source 选 **Deploy from a branch**，Branch 选文件所在的分支，文件夹选 `/docs`。
4. 网址会是：`https://pal-debuff.github.io/2D-Multiplayer-Game/privacy-policy.html`
5. 注意：私有仓库要付费账号才能开 GitHub Pages。如果仓库是私有的，用方法 B。

**方法 B：Google Sites**
新建一个网站，把隐私政策的文字粘贴进去，然后发布即可。

---

## 以后哪些改动需要更新表单
- 加入广告 → 要申报 Device or other IDs 的 Advertising 用途，Ads 改成 Yes。
- 加入 Unity Analytics、Firebase 或崩溃上报 → 要申报 App activity / App info and performance。
- 加入内购 → 要申报 Financial info（Purchase history）。
- 加入文字或语音聊天 → 要申报 Messages / Audio，并重新填写 IARC 问卷。
