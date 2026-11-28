# 独立依赖与小包更新（0.4.1 起）

日常发布只构建 `Satone-Study-Pack-版本.zip`，包含插件、安装器、服务脚本和小型上游依赖。语音运行环境、ASR 模型、记忆运行环境不再跟随每个 Mod 版本打包或上传。

| 组件 | 独立版本 |
| --- | --- |
| GPT-SoVITS / Python / ASR 推理库 | gsv-20250604-sherpa203-r1 |
| Fun-ASR-Nano INT8 模型 | funasr-nano-int8-20251230-r1 |
| Mem0 / Python 3.12 环境 | mem0-2.2.1-py312-r1 |

版本记录在 `dependencies.lock.json`。只改插件或服务脚本时无需更改这些 ID；改变某项依赖时只升级相应 ID，重建并发布该组件。打包器默认只构建小包，拒绝覆盖已有同名包。

## 已安装用户

退出游戏，解压最新版小包，运行“一键安装.cmd”。整合包管理的 `SatoneStudyPack-Voice` 和 `SatoneStudyPack-Companion` 会自动更新服务脚本；兼容的环境不重复下载、解压或运行 pip。更新保留原有配置、API Key 和记忆；只有明确选择安装语音时才重新设置语音服务路径。

0.4.0 的语音成功标记可以迁移；记忆服务也支持旧安装迁移。复用前仍校验 Python 包版本及导入，语音配置会实际加载 ASR 模型。新标记为各目录的 `environment.json`，不再以整合包版本命名。运行时与 ASR 模型分别判断版本和必要文件。

自定义的 `AIChatMod-Voice` 等环境不会自动接管或改动。当前开发者本机使用的自定义环境也保持不变。

## 首次离线安装：复用已发布的基础分卷

现有 [0.4.0 完整离线六卷](https://github.com/Winston20041027/Satone-Study-Pack/releases/tag/v0.4.0) 保留为基础资源，不重复上传。全部下载、用 7-Zip 打开 `.001` 解压，将解压出的目录与最新版小包并排放置：

```text
D:\Satone\
  Satone-Study-Pack-0.4.1\
    一键安装.cmd
  Satone-Study-Pack-Offline-0.4.0\
    offline\
      voice\
      companion\
```

**运行最新版小包中的安装器**，选择所需语音和记忆服务。安装器只读取旧分卷内的依赖，不安装旧版插件。旧依赖清单必须匹配锁文件中的 SHA256，复制每个文件时也会校验哈希。

也可显式指定解压目录：

```powershell
.\Install.ps1 -GamePath 'D:\SteamLibrary\steamapps\common\Chill with You Lo-Fi Story' -WithVoice -WithCompanion -DependencyPath 'D:\Satone\Satone-Study-Pack-Offline-0.4.0'
```

没有离线依赖时，首次安装仍可从锁定的上游地址下载。离线包不包含聊天 API 服务。

## 以后独立发布依赖

```powershell
python scripts/Build-Release.py GAME_ROOT OUTPUT_DIRECTORY
python scripts/Build-Release.py GAME_ROOT OUTPUT_DIRECTORY --component voice
python scripts/Build-Release.py GAME_ROOT OUTPUT_DIRECTORY --component asr
python scripts/Build-Release.py GAME_ROOT OUTPUT_DIRECTORY --component companion
```

后三条只有在需要发布相应依赖时才运行。依赖 ZIP 以独立 ID 命名，超过 1900 MiB 自动生成标准分卷。解压后为 `Satone-Dependencies/voice`、`asr` 或 `companion`，放在小包旁边即可发现；也支持 `-DependencyPath`。每项包含 `dependency.json` 与逐文件 SHA256 清单。当前 0.4.1 仅发布小包，未重复上传这三项大包；基础依赖仍由上面的旧离线分卷提供。

## 修复

兼容检查失败会停止并报告错误，不假装安装成功。使用 `-RepairDependencies` 可强制重新安装依赖，可搭配 `-DependencyPath` 使用离线源。它不会删除个人记忆。下载来源、文件版本与依赖 ID 应一起维护；不要只修改标记以绕过检查。

核心文件有事务备份；依赖安装不是完整事务，失败后可重试修复。退出游戏后再更新，避免正在运行的 Python 服务锁定文件。
