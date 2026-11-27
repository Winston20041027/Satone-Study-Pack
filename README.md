# 聪音督学整合包 · Satone Study Pack

为 Steam《Chill with You: Lo-Fi Story》制作的 Windows 一键安装器：AI 聊天、多屏督学、小窗，以及可选的日语语音与中日英语音识别。非游戏官方项目，需要已安装的正版游戏。

## 下载与安装

### 完整离线版（约 11.6 GB）

在 [Release](https://github.com/Winston20041027/Satone-Study-Pack/releases/tag/v0.3.0) 下载 `Satone-Study-Pack-Offline-0.3.0.zip.001` 至 `.006` **全部六卷**，放在同一个文件夹。使用 [7-Zip](https://www.7-zip.org/) 打开 `.001` 并解压，其余分卷会自动读取，**无需合并脚本**。

解压到短路径（如 `D:\SatonePack`），退出游戏，双击 **一键安装.cmd**。安装语音选 `y`，使用包内语音环境与模型；建议预留约 45 GB 空间。各卷可按附件 `OFFLINE-SHA256SUMS.txt` 校验。缺卷或校验失败时重新下载对应分卷。

离线指安装依赖齐全，不代表 AI 聊天／视觉模型在本地运行；这两项仍需自己的 OpenAI API 和网络。包内旧“本地交付”文字为制作时备注，以本页和 Release 附件 `OFFLINE-README.txt` 为准。

### 小型联网安装器

1. 前往 [Releases](https://github.com/Winston20041027/Satone-Study-Pack/releases/latest)，下载 **Satone-Study-Pack-0.3.0.zip**，完整解压到可写目录。
2. 退出游戏，双击 **一键安装.cmd**（或 `Install.cmd`）。通常不需要管理员权限。
3. 安装器自动寻找 Steam 游戏目录；找不到时选择包含 `Chill With You.exe` 的文件夹。
4. 确认安装，选择是否下载语音环境。首次安装可输入自己的 OpenAI API Key 和模型，也可回车跳过，进游戏后按 **F9** 配置。
5. 用 Steam 启动游戏。**F6** 打开督学，选好摄像头／屏幕并开启；填写具体学习目标后开始专注计时。

安装器不赠送 API 额度。聊天与视觉判断需要你自己的 API 账户；督学当前只支持 `api.openai.com`。默认模型为支持图像输入的 `gpt-4.1-mini`，可在 F9 改为你账户可用的兼容视觉模型。已有模型、密钥和个人设置会保留。

## 快捷键

| 按键 | 功能 |
| --- | --- |
| F6 | 督学设置、设备选择、摄像头本机预览 |
| F9 / F10 | AIChat 聊天与设置 |
| F3 | 切换小窗 |
| Ctrl + 鼠标左键 | 拖动小窗 |

## 督学规则

- 仅专注期间，每 90 秒尝试让聪音转头；剧情、聊天或预览期间暂缓。
- 每次读取 3 组画面，间隔至少 3 秒，覆盖约 6 秒。
- 摄像头、每块扩展屏分别对照学习目标判断；一屏学习不会抵消另一屏明确的无关娱乐。
- 三组完整样本均支持无关活动、模型评分达到阈值才提醒。阈值不代表经过校准的识别准确率。
- 阅读、写字、课程视频、查资料及聪音陪伴窗口属于允许内容。不分析被窗口遮住的区域。
- 正常时安静继续；证据不足显示无法判断。提醒最小间隔 60 秒。
- 暂停／休息／退出后停止巡查；关闭本机预览会释放摄像头。

这是间歇观察，不是持续监控，也不能证明一个人是否认真学习。请在 F6 写清任务，例如“学习 C++ 快速排序，可看相关课程和查文档”，以减少误报。

## 可选语音

选择语音安装后，自动下载官方 GPT-SoVITS v2Pro Windows 环境（约 8.2 GB）和 faster-whisper-large-v3-turbo 模型（约 1.6 GB），请预留约 30 GB 空间。下载缓存支持续传并检查 SHA256。

- 日语合成语音，沿用 AIChat 的中文字幕能力。
- 识别语言限定中文、日语、英语，支持逐段自动判断；不保证所有句内混说都准确。
- 优先 NVIDIA CUDA；未检测到 CUDA 时配置 CPU，速度可能较慢。
- 环境单独放在游戏目录 `SatoneStudyPack-Voice`，不改动其他已有语音环境。
- 联网版语音参考文件由安装器从上游 AIChat 发布包取得；完整离线分卷包含该上游包及参考语音。参考语音保留原始权利，不属于本仓库自有 MIT 代码。
- 核心安装和真实游戏督学已验证；全新机器的大型语音下载与部署仍属预览功能。RTX 50 系列、非 NVIDIA GPU 和其他硬件组合未完成验证。

不选择语音时可使用文字聊天和督学文字提醒。已有语音配置保持原样。现有音乐插件也会保留，本包不分发音乐文件或另装音乐插件。

## 隐私

全新安装默认关闭督学、摄像头与屏幕采集。用户在 F6 主动开启后，选中的摄像头画面和**所有已启用显示器**的可见画面会发给 OpenAI，产生 API 费用。本插件不在本机保存这些图片，视觉请求使用 `store=false`；这不等于 API 服务零保留。

安装器不会上传本地文件、密钥或日志。密钥仅写入游戏本地 AIChat 配置；AIChat 的聊天历史、语音服务日志等受各自组件设置管理。**不要分享整个游戏文件夹、配置、安装备份或语音日志。**

## 更新与回退

重新运行安装器会安装本版本锁定的插件，并保留已有配置。替换前的文件备份在游戏目录 `.satone-study-pack/backups/时间戳/`，`journal.json` 列出改动文件。核心安装出错时自动恢复已改动文件；可选语音的下载缓存／未完成环境会保留，方便重试。

手动回退：退出游戏，对照 `journal.json` 将备份文件复制回原路径；`existed: false` 的文件为此次新增，可移出游戏目录。不要直接删除整个 BepInEx。备份可能包含本人的密钥，勿上传。

## 故障排查

- 找不到游戏：选择游戏根目录，不是 `Chill With You_Data`。
- 下载失败：检查 GitHub／Hugging Face 连接后重试。校验不符时安装器会停止，按提示重命名损坏缓存文件后重下。
- API 404：在 F9 检查 API 地址、模型名称和账户权限。
- 摄像头未收到画面：关闭占用设备的预览／美颜软件，在 F6 选择实际设备名。
- 语音环境未就绪：先使用核心版，查看 `SatoneStudyPack-Voice/voice-service.log`；分享前移除识别文本等个人内容。
- 游戏更新后不兼容：使用备份回退，并提交包含游戏版本和错误类型的 Issue，不要附带配置或密钥。

## 开发与验证

源码位于 `src/StudySupervisor`，安装器位于 `Install.ps1` 和 `scripts`。版本及 SHA256 固定在 `dependencies.lock.json`，不会静默跟随上游最新版。

构建插件需本机合法安装游戏和依赖：

```powershell
powershell -File scripts/Build.ps1 -GamePath '你的游戏目录'
```

已验证：插件编译、1769 个判定用例、不同 DPI 的双扩展屏采集、实际游戏的扩展屏分心提醒及日语语音链路。安装器另做模拟目录的首次／重复安装、保留配置、回滚、路径越界和哈希错误测试。模拟安装不等同于全新电脑端到端验证。

## 来源与许可

本仓库自有源码使用 MIT，第三方组件保留各自许可；这些许可不授予游戏本体或音频的再分发权。

| 组件／参考 | 固定版本或用途 |
| --- | --- |
| [BepInEx](https://github.com/BepInEx/BepInEx) | 5.4.23.4，LGPL-2.1 |
| [AIChat](https://github.com/qzrs777/AIChat) | 1.11.0，MIT |
| [iGPUSavior](https://github.com/Small-tailqwq/iGPUSaviorMod) | 1.9.3，MIT |
| [GPT-SoVITS](https://github.com/RVC-Boss/GPT-SoVITS) | v2Pro Windows 20250604，MIT；模型按各自许可 |
| [faster-whisper](https://github.com/SYSTRAN/faster-whisper) | 1.1.1，MIT；模型来自 mobiuslabsgmbh |
| [7-Zip](https://github.com/ip7z/7zip) | 7zr 26.06，保留上游许可 |
| [Focus Buddy](https://github.com/satsushis/focus-buddy)／[Nudge](https://github.com/felipap/nudge) | 持续证据、多屏和任务相关性判断的设计参考，未捆绑其应用代码 |
| [BepInEx Mono 技能](https://github.com/KaelLim/bepinex-modding/tree/main/skills/bepinex-mono-modding) | 开发流程参考 |
