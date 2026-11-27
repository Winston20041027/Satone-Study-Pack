# 架构与维护边界

本地开发版，2026-11-28。保持原版资源、动作状态机和已有配置兼容；本次没有更换聊天、ASR 或 TTS 模型。

## 模块职责

| 模块 | 职责 |
|---|---|
| Plugin / ScheduledLook / Decision | 巡查调度、转头所有权、采集与提醒判定 |
| Settings / NativeSettingsFrame / NativeGameTheme | 原版设置接入及外观资源 |
| ChatComposer / MicrophoneSettings / VoicePreroll | 输入框、设备选择、录音首尾保护 |
| SpeechWait / SpeechAnimation | 离座等待、动作交接、保留活动姿势的口型 |
| GameCommandSession | 单轮请求所有权及失效处理；不依赖 Unity |
| GameCommandParser / GameIntent | 快速语法、模型分类规则和严格解码；不发网络请求 |
| NaturalGameCommands | 复用已有模型传输、超时与协程清理 |
| GameCommands | 音乐、专注计时、原版窗户动作的执行与结果核验 |
| NativeGameAccess | 缓存反射元数据；服务实例仍从当前场景解析 |
| WindowAudio | 窗户状态与室外声音增益，退出时恢复 |
| Companion / src/Companion | 对话背景注入与独立记忆、天气服务 |
| VoiceLauncher / scripts/voice_supervisor.py | 游戏拥有的语音服务启动、恢复及退出清理 |

## 本次改进

- 每轮聊天拥有独立请求对象。异步识别结果只写回仍有效的请求，旧协程的 finally 不再清除后来开始的请求。
- 分类规则与解析从网络协程中分离，可用纯逻辑测试覆盖，不必启动游戏或调用付费模型。
- 原版字段、属性、方法的反射元数据按类型缓存；不缓存跨场景的服务实例。
- 窗户音效独立成文件，室外类型只枚举一次；每 250ms 检查时仅在有效增益变化后写回。原版调音和重播会使缓存失效。退出恢复原音量，不改存档偏好。
- 移除设置界面对不存在的原版 IsActive 方法的逐帧探测，消除相应 Harmony 警告刷屏。

这是渐进式拆分：Unity 生命周期和 Harmony 挂钩仍由 Plugin 的 partial 文件协调，并非彻底消除了共享状态。下一步值得拆分 UI 页面控制器和独立采集服务，但应分别带着场景切换、设备释放测试推进，避免一次重写所有挂钩。

## 验证与发布

`tests/CommandSessionTests.cs` 覆盖请求替换、旧请求清理和非法意图；现有游戏内探针覆盖真实原版接口。

`scripts/Build-RegressionProbes.ps1 -GamePath <游戏目录>` 仅构建测试插件，串行运行各套探针，并在测试期间禁止把测试对白写入 Companion 记忆。运行会改变角色状态、计时器、音量并使用本地设备；必须在开发测试中运行。结束后移除测试 DLL 并重启游戏。**RegressionProbes.dll、UiDeviceProbe.dll 以及测试报告不能打进正式 payload。**

在线模型测试只在显式执行 `test_natural_intent_live.py` 或 `test_companion_live.py` 时运行；普通模块导入不触发网络请求。后者使用隔离的临时记忆库。

反射缓存只适用于现有 Unity 主线程调用；新增后台线程调用需同步访问。原版同名方法新增重载或游戏升级时，必须重新核对方法绑定及运行探针。
