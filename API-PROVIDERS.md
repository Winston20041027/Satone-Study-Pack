# 通用 OpenAI 兼容 API

支持 **Chat Completions 协议**的服务，可使用自定义地址、密钥和模型；不需要为每一家重新打包。不是所有服务或所有模型都支持图片、结构化输出、嵌入，这些能力需要按用途选择。

## 聊天

F6 → AI 聊天 → 聊天模型，设置 API 地址、密钥和模型，分别保存。该页面支持基础地址并补上 `/chat/completions`；F9 原版设置建议直接填写完整地址。游戏自然语言控制沿用聊天接口。

| 服务 | 完整聊天地址 |
| --- | --- |
| OpenAI | `https://api.openai.com/v1/chat/completions` |
| DeepSeek | `https://api.deepseek.com/chat/completions` |
| 硅基流动 | `https://api.siliconflow.cn/v1/chat/completions` |
| OpenRouter | `https://openrouter.ai/api/v1/chat/completions` |
| 第三方中转 | 按服务商给出的兼容地址填写，保留其自定义路径 |
| 本机兼容服务 | 例如 `http://127.0.0.1:8000/v1/chat/completions` |

模型 ID 按服务商控制台填写，不自动替换、不自动切换到另一家服务。此版本不支持 Claude `/messages`、Gemini `generateContent`、Azure 专用部署参数等原生协议；这些模型通过兼容网关提供 Chat Completions 时可以使用。聊天仍由 AIChat 处理，部分服务若不支持其结构化响应选项，需要在 AIChat 设置中关闭对应选项。

## 督学视觉

F6 → 专注督学：视觉地址与模型留空时沿用聊天。聊天模型不支持图片时，在此填写独立的视觉地址、模型和密钥。

- 独立地址与聊天地址不同时，必须填写对应密钥；不会自动把聊天密钥发给另一家服务。
- 默认不用 `response_format`，通过提示词要求 JSON；服务明确支持时可开启“视觉 JSON Object 参数”。支持普通 JSON、Markdown JSON 代码块以及文本块形式的响应。
- 仅 OpenAI 官方地址添加 `store=false`；其他服务按其实际协议处理。请求失败或无法解析时不提醒，不会换一家服务重发图片。
- 当前摄像头和屏幕采集开关仍是总开关，默认不主动开启。巡查图片会发送给你配置的视觉服务。

## 长期记忆

记忆提取使用聊天接口；F6 → 日常陪伴提供嵌入 API 地址、密钥、模型和向量维度。该服务需要支持 `/embeddings`。地址留空沿用聊天；只有相同基础地址才自动沿用聊天密钥。

OpenAI 官方默认继续使用 `text-embedding-3-small` 和 1536 维，保留原有记忆库。其他服务须明确填写它支持的嵌入模型及其实际输出维度；维度只配置本机向量库，不向服务强塞 `dimensions` 参数。

修改记忆接口后重启游戏生效。更换嵌入地址、模型或维度会使用独立向量库与历史库，旧库仍保留；切回原配置即可继续使用原库。记忆管理的删除/编辑作用于当前库，最近对话摘录仍共用。没有嵌入服务时可关闭长期记忆，聊天、游戏控制与本地语音不受影响。

本次验证包括 25 项 C# 地址/视觉请求/响应检查、6 项 Python 配置与实际 Mem0 本机模拟接口测试，以及 9 项原有记忆回归测试。未使用用户密钥逐家进行收费联网实测，不能保证所有中转的非标准实现都兼容。

官方协议参考：[DeepSeek](https://api-docs.deepseek.com/quick_start/agent_integrations/)、[硅基流动](https://docs.siliconflow.cn/docs/api/chat-completions-post)、[OpenRouter 嵌入接口](https://openrouter.ai/docs/api/api-reference/embeddings/create-embeddings)。
