# MicBoard · 开黑音效盒

把**你的真实麦克风**、**音效**、**BGM** 和**指定程序的声音**混合后，通过虚拟声卡送进游戏 / Discord / 微信的麦克风。队友会同时听到你说话、你按快捷键放出的整活音效，以及你播放的背景音乐。

> 纯本地离线工具，不上传任何音频；支持 Windows 10 / 11 x64。
> 仅供个人娱乐，请遵守游戏规则和当地法律。

---

## 1. 30 秒上手

1. 解压整个文件夹（不要只拖出 exe）。
2. 如果还没安装虚拟声卡：右键 `tools\VB-CABLE\VBCABLE_Setup_x64.exe` → **以管理员身份运行** → 点 **Install Driver** → 重启电脑。
3. 双击 `MicBoard.exe`。
4. 首次向导会自动检测 `CABLE Input` / `CABLE Output`，点“测试声音回环”确认整条链路正常。
5. 在游戏 / Discord 的语音设置里，把**麦克风输入**设为：

   ```text
   CABLE Output (VB-Audio Virtual Cable)
   ```

6. 在 MicBoard 里把输出设为 `CABLE Input (VB-Audio Virtual Cable)`，选好真实麦克风。
7. 导入音效 / BGM，给音效绑定快捷键，开麦即可整活。

> 建议全程戴耳机。外放会让麦克风把音箱声音再次收进去，形成回音。
>
> 这是个人自制工具，exe 没有商业代码签名。如果 Windows SmartScreen 提示“未知发布者”，点“更多信息 → 仍要运行”即可。请只从你信任的来源获取本工具。

---

## 2. 声音是怎么走的

```text
HyperX / 任意麦克风 ─────┐
                         ├─ MicBoard 内置混音器 ── 限幅 ──> CABLE Input
音效 / BGM / 指定程序声 ──┘                                  │
                                                      VB-CABLE 驱动
                                                            ↓
                                                       CABLE Output
                                                            ↓
                                              游戏 / Discord 的麦克风输入
```

MicBoard 自己负责“真人声 + 音效”的实时混合；VB-CABLE 只负责把混音结果从播放设备传给录音设备。
因此游戏里**不要再选真实麦克风**，否则只会听到原声，听不到音效。

---

## 3. 功能

### 音效板
- 拖入或导入 `MP3 / WAV / OGG / FLAC / M4A / AAC / WMA / AIFF`
- 卡片式音效库，分类、搜索、收藏
- 每个音效单独设置音量、单次 / 循环、快捷键、主题色
- 卡片上的快捷键角标本身就是一个按钮：点一下即可绑定 / 修改按键
- 卡片右下角“…”打开美化后的操作菜单：重命名、编辑音频、绑定按键、换颜色、删除
- 24 种预设颜色 + 自定义 `#RRGGBB` 十六进制颜色，卡片边框、播放按钮和音量条会同步换色
- 卡片名称可自定义；支持中文、英文、数字，改名后立即保存
- 支持多个音效同时叠加；再次点击播放中的音效会停止它
- 长音效全局控制：**暂停 / 继续（保留播放位置）**、**立即取消全部音效**，都可在设置中改快捷键
- 双击卡片或点卡片右下角铅笔可进入音频编辑
- 一键导入示例音效包

### 音效编辑
- 波形显示，拖动两端手柄裁剪
- 淡入 / 淡出
- 变调 / 变速（±12 半音）
- 响度标准化
- 原始文件不修改，生成独立缓存；随时可以“恢复原声”

### BGM
- 播放列表、文件夹导入、上一首 / 下一首
- 顺序 / 列表循环 / 单曲循环、随机播放
- 独立音量、进度跳转、淡入淡出
- 语音闪避：检测到说话时自动压低 BGM
- BGM 与音效分别控制，互不影响

### 系统声音采集
- **按程序采集（推荐）**：只把 Chrome、播放器、微信等指定程序的声音送进麦克风，**不包含游戏声音**
- 整个输出设备回环：会把这个设备上的所有声音送进麦克风，可能把游戏声和队友语音回传，界面有明确警告
- 全局快捷键 `Ctrl + Alt + U` 快速开关

### 全局快捷键
默认值（可在设置中修改）：

| 功能 | 默认快捷键 |
|---|---|
| BGM 播放 / 暂停 | `Ctrl + Alt + P` |
| 下一首 BGM | `Ctrl + Alt + Right` |
| 上一首 BGM | `Ctrl + Alt + Left` |
| 麦克风静音 / 开麦 | `Ctrl + Alt + M` |
| 暂停 / 继续音效 | `Ctrl + Alt + Z` |
| 取消全部音效（立即停止） | `Ctrl + Alt + S` |
| 系统声音开关 | `Ctrl + Alt + U` |
| 显示 / 隐藏迷你条 | `Ctrl + Alt + B` |
| 显示主窗口 | `Ctrl + Alt + O` |

- 音效快捷键点卡片上的快捷键角标绑定；全局暂停 / 取消音效在“设置 → 全局快捷键”中修改
- 导入新音效时会自动分配空格子（`Ctrl+Alt+数字`）
- 使用 Windows 标准 `RegisterHotKey`，**不做键盘钩子、不做注入**，对反作弊更友好
- 如果游戏以管理员身份运行，请把 MicBoard 也“以管理员身份重启”

### 其他
- 深色界面，黑色背景 + 白字 + 蓝 / 绿 / 红功能色
- 迷你悬浮条：置顶、可拖动，适合游戏时快速静音 / 切歌
- 系统托盘：显示主界面、静音、取消全部音效、暂停 / 继续音效、BGM 控制、退出
- 首次安装向导 + VB-CABLE 回环自测
- 开机自启（可选）、关闭到托盘、配置自动保存
- 音效包 `.mbpack` 导入 / 导出，方便分享
- 本地监听：音效和 BGM 会同时从耳机播放（可开关），**不包含麦克风**，避免回声
- 本地试听只走耳机，不会进入麦克风

> 如果听不到自己播放的音效，检查右上角的喇叭按钮是否蓝色（本地监听开启）。
> 本地监听只播放音效和 BGM，不会播放你自己的麦克风声音。

---

## 4. 首次安装 VB-CABLE

安装包位于：

```text
tools\VB-CABLE\VBCABLE_Setup_x64.exe
```

1. 右键 → 以管理员身份运行
2. 点 **Install Driver**
3. 完成后重启电脑
4. 重启后打开 MicBoard，进入“首次安装向导” → “检测虚拟声卡” → “测试声音回环”

> VB-CABLE 安装后可能把 Windows 默认播放设备改成 `CABLE Input`，导致耳机突然没声音。
> 如果发生：打开 MicBoard 向导 → 第 3 步 → 点 **恢复默认播放**；
> 或手动在 Windows 声音设置里把默认播放改回耳机。
> 游戏 / Discord 的**麦克风**才应该选 `CABLE Output`，播放设备保持耳机。

---

## 5. 游戏 / Discord 设置要点

- 麦克风输入：`CABLE Output (VB-Audio Virtual Cable)`
- 输出 / 耳机：保持你的真实耳机，不要选 CABLE
- 关闭 Discord 的**回声消除**和**噪声抑制**（Krisp 等），否则 BGM 可能被当成噪音过滤
- 关闭游戏的“自动增益 / 噪声抑制 / 回声消除”（如果有）
- 使用耳机，不要外放
- 如果游戏是独占全屏，建议改为**无边框窗口**，否则全局快捷键可能被游戏拦截
- 如果游戏管理员权限运行，MicBoard 也需要管理员权限

---

## 6. 常见问题

### 队友听不到音效，但能听到我说话
- 游戏麦克风是不是还选着真实麦克风？改为 `CABLE Output`
- MicBoard 的输出是不是 `CABLE Input`？
- 设置 → 设备 → 点“重新检测设备”，再跑一次“测试声音回环”
- Windows 录音设备里 `CABLE Output` 是否被禁用？右键声音设置 → 录制 → 显示禁用设备

### 我自己听不到音效，但队友能听到
- 这是正常的：工具默认把混音送去虚拟麦克风，只有队友能听到
- 点右上角的**喇叭按钮**打开“本地监听”，音效和 BGM 会同时从耳机播放
- 或者右键音效卡片 → **试听（只在本机）**
- 本地监听不包含你的麦克风声音，避免回音

### 队友听不到我说话
- 设置里选的麦克风是否正确
- 是否按了 `Ctrl + Alt + M` 静音
- Windows 隐私设置是否允许桌面应用访问麦克风
- 耳机麦克风是否被游戏独占？换一个设备试试

### 耳机突然没声音
- VB-CABLE 安装后把默认播放改成了 `CABLE Input`
- 向导第 3 步点“恢复默认播放”，或在 Windows 声音设置里改回耳机

### 快捷键在游戏里没反应
- 先用记事本测试快捷键是否全局生效
- 游戏是否以管理员权限运行？把 MicBoard 以管理员身份重启
- 是否冲突？设置 → 全局快捷键，换一个组合
- 独占全屏游戏可能拦截；改为无边框窗口
- 极少数反作弊会限制模拟输入，但**物理按键**通常不受影响

### 有回音 / 队友听到自己
- 不要外放，戴耳机
- 不要同时开启“整设备采集”把游戏声送进麦克风
- 不要同时打开真实麦克风和 CABLE Output 的监听
- Discord 关闭回声消除后，确保没有其他程序在监听

### BGM 被 Discord 降噪吃掉
- 关闭 Discord 的噪声抑制（Krisp）和回声消除
- 某些游戏内置语音也会做降噪，属正常现象
- 不要用蓝牙耳机的 Hands-Free 模式，改用有线耳机

### 延迟大
- 设置 → 设备 → 输出延迟，从 30ms 试到 20ms
- 使用有线耳机，避免蓝牙
- 关闭“整设备采集”；按程序采集更轻量

### 音效文件太大 / 加载慢
- 音效板适合短音效（建议 < 2 分钟）
- 长音乐请放 BGM 列表，BGM 是流式读取
- 编辑过的音效会生成缓存，删除缓存后首次播放会重新加载

---

## 7. 数据与隐私

所有数据保存在：

```text
%AppData%\MicBoard\
├─ config.json          设置
├─ library.json         音效 / BGM 媒体库
├─ sounds\              导入的音效副本
├─ cache\               编辑后的音频缓存
├─ packs\               音效包
└─ logs\micboard.log    运行日志
```

- 不联网、不上传、不收集数据
- 删除整个 `%AppData%\MicBoard` 即可恢复初始状态
- 音效包 `.mbpack` 是一个 zip，内含 `manifest.json` 和音频文件，可自行解开检查

---

## 8. 从源码构建

要求：Windows 10 / 11 x64 + **.NET 10 SDK**（因为 NAudio 3 需要 .NET 9+，项目使用 .NET 10 LTS）。

```powershell
dotnet restore
dotnet build src\MicBoard\MicBoard.csproj -c Release
dotnet publish src\MicBoard\MicBoard.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o dist\app
```

或直接运行：

```powershell
powershell -ExecutionPolicy Bypass -File build\publish.ps1
```

---

## 9. 许可与致谢

- 音频引擎：[NAudio](https://github.com/naudio/NAudio)（MIT）
- OGG 解码：[NAudio.Vorbis](https://github.com/naudio/Vorbis)（MIT）、[NVorbis](https://github.com/icedog/NVorbis)（MIT）
- 虚拟声卡：[VB-CABLE](https://vb-audio.com/Cable/)（Vincent Burel，Donationware）
- 示例音效由本项目自制，可自由使用

VB-CABLE 是 VB-Audio 的捐赠软件（Donationware），本工具随包分发原始安装程序，
安装包内的 `readme.txt` 和本目录 `tools\VB-CABLE\VB-CABLE说明.txt` 保留了来源与捐赠说明。
如果它对你的帮助很大，欢迎到 [vb-audio.com](https://vb-audio.com/Cable/) 支持作者。

MicBoard 源代码采用 **Apache License 2.0**；第三方组件的许可见
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 与 `assets/licenses/`。

MicBoard 本身仅供个人娱乐使用。请勿用于骚扰、冒充、未经允许的录音，或违反游戏 / 平台规则的行为。
