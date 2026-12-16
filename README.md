<p align="center"><b>简体中文</b>　·　<a href="README.en.md"><b>English edition</b></a>　·　<a href="https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases/download/v0.2.0/Win7Assistant-en.exe"><b>Download English EXE</b></a></p>

<p align="center">
  <img src="cover.png" width="100%" alt="Win7 AI Assistant · 给旧电脑的轻量 AI 助手">
</p>

<p align="center">A native AI assistant for 32-bit Windows 7. One executable, with a browser only when you need the web.<br><a href="README.en.md"><b>English guide &amp; screenshots</b></a>　·　<a href="https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases/download/v0.2.0/Win7Assistant-en.exe"><b>Download English EXE · 148 KiB</b></a></p>

<p align="center">
  <b><a href="https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases/download/v0.2.0/Win7Assistant.exe">下载中文版 EXE · 132 KiB</a></b>　 ·　 <a href="https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases/tag/v0.2.0">版本说明与校验值</a>　 ·　 <a href="使用说明.md">使用手册</a>　 ·　 <a href="#开发用量">开发 Token 消耗</a>　 ·　 <a href="https://github.com/IMNOTAI-bot/Win7-AI-Assistant/issues">反馈问题</a>
</p>

## 让旧电脑也能用上 AI

这款助手起于一台只有 **4 GB 内存、运行 32 位 Windows 7** 的电脑。想在上面用 AI 写点东西、查资料，为什么要先装一整套开发环境？

所以，聊天窗口用 C# 和 WPF 来做，模型通过 API 接入。**双击一个 EXE 就能打开窗口，只有搜索或操作网页时才启动浏览器。** 不需要 Python、Node.js 或 WebView2，也不把大模型塞进你的电脑。

![软件首页：左侧为历史记录与插件管理，右侧为搜索、网页和桌面任务入口](welcome.png)

> [!IMPORTANT]
> **v0.2.0 是预览版。** 中英文客户端共用设置与历史记录，切换前请退出另一版本。目标系统为 Windows 7 SP1 x86，需 .NET Framework 3.5.1、WPF 与 TLS 1.2 支持。已在 Windows 10 的 32 位进程中测试，尚未在 Win7 实机验证。下载大小不是内存占用。程序未做代码签名。

## 第一次使用

1. 从 [Releases](https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases) 下载 `Win7Assistant.exe`，以普通用户身份打开。可先输入 `/搜索 WPF 入门`，不需要模型密钥。
2. 点击左下角 **接口设置**，填写 OpenAI 兼容的 Chat Completions 接口、API Key 和模型名称。以 [DeepSeek 官方接口](https://api-docs.deepseek.com/zh-cn/) 为例：

   | 设置 | 示例 |
   | --- | --- |
   | 接口地址 | `https://api.deepseek.com/chat/completions` |
   | 模型名称 | `deepseek-flash` |
   | API Key | 在服务商处申请，只填在本机设置里 |

3. 切到 **纯对话** 试发一条消息。需要执行任务时再切回 **智能体**，例如：`帮我搜索 WPF 的入门文档，列出三条适合新手的资料和来源链接。`

## 三种用法，分清哪些内容会发给模型

| 用法 | 可以做什么 | 数据去向 |
| --- | --- | --- |
| 纯对话 | 写作、翻译、总结，可流式显示 | 对话上下文发给选定的模型服务 |
| 直接指令 | `/搜索 关键词`、`/网页 https://example.com`、`/窗口`、`/打开 记事本` | 不调用模型。搜索词和网址仍会发给相应网站 |
| 智能体 | 让模型分步查询、读网页和操作控件 | 工具返回内容会进入模型上下文；每轮最多执行 8 步，可能产生多次计费 |

### 把操作范围留给自己决定

<img align="right" src="tools.png" width="36%" alt="插件管理面板截图">

**联网搜索** 通过独立的浏览器窗口访问必应，提取标题、摘要与来源链接。

**浏览器操作** 使用专属配置目录，不接管日常标签页。支持读取、点击和填写普通输入框，需要已安装支持调试协议的 Chrome、Edge 或 Supermium。仅操作初始标签页；弹窗、验证码和部分动态网页可能无法处理。

**电脑操作** 默认关闭。开启后能启动记事本和计算器，列出窗口、查看控件、点击受支持的按钮，或替换记事本文本。点击和写入前会请求确认。没有通用命令执行器。

**自定义插件** 是 HTTPS 查询模板，不运行脚本。导入 [文档搜索示例](文档搜索.json)，开启浏览器操作，输入 `/文档 WPF` 即可试用。

<br clear="right">

## 安全与隐私

- API Key 使用当前 Windows 账户的 DPAPI 加密。聊天记录、配置与助手浏览器数据保存在 `%LOCALAPPDATA%\Win7AssistantWpf`，**聊天记录未加密**。不要上传这个目录。
- 网页内容不一定可信。核对每一次确认弹窗，不要在旧系统上处理密码、支付或敏感账号。按 `Esc` 可以停止后续步骤，但不能撤销已执行的操作。
- 服务端证书错误或 TLS 不兼容时，请更新系统补丁和根证书，勿关闭证书校验。更换服务商后建议新建对话。

## 开发用量

**v0.2.0 新增 3,874,733 个 Token**：输入 3,862,860（其中缓存命中 3,763,248），输出 11,873。统计截至英文版通过测试时的开发快照，不含后续发布操作。

从 v0.2.0 起，[逐版 Token 记录](TOKEN_USAGE.md) 单独列出每次更新新增的输入、缓存命中、未命中、输出和合计。缓存命中已含在输入中，不重复相加。

从比较技术方案到打包 **v0.1.0**，我用 DeepSeek Harness 记录了 **7,931,291 个 Token**。其中，WPF 实现、测试与打包用了 **6,894,459 个**。这些是开发时的模型用量，不是运行助手一次的消耗。

| 阶段 | 输入 Token | 其中缓存命中 | 输出 Token | 合计 |
| --- | ---: | ---: | ---: | ---: |
| 2026-12-15 · 方案调研与选型 | 1,032,319 | 984,856 | 4,513 | 1,036,832 |
| 2026-12-16 · WPF 实现、测试与打包 | 6,857,007 | 6,736,530 | 37,452 | 6,894,459 |
| **合计** | **7,889,326** | **7,721,386** | **41,965** | **7,931,291** |

合计为每次请求的输入与输出之和。多轮开发会反复传入上下文，**97.87% 的输入命中了缓存**，已计入输入列。未命中的输入为 167,940 个 Token。统计不含早期 Python 原型、接口配置答疑、GitHub 发布及个人主页制作。

## 从源码构建

在 Windows 上启用 .NET Framework 3.5，确保有对应的 C# 编译器及 v3.0、v3.5 引用程序集。在项目根目录执行：

```powershell
# 生成 out\Win7Assistant.exe 和 out\Win7Assistant-en.exe
powershell -File .\build.ps1

# 运行本地模拟 API、WPF 窗口、权限与停止测试
powershell -File .\build.ps1 -test

# 可选：独立无头浏览器测试；末尾追加 live 会访问必应
.\out\Checks.exe web
```

入口和界面见 [App.cs](App.cs) 与 [Main.xaml](Main.xaml)。[Core.cs](Core.cs) 处理 API、密钥和历史记录，[Tools.cs](Tools.cs) 负责工具调度和桌面控件，[Browser.cs](Browser.cs) 负责浏览器连接和网页交互。仓库已包含图标；仅重新绘制图标需要 Python 与 Pillow。

## 一起改进

欢迎带着旧电脑的真实使用结果来 [提交 Issue](https://github.com/IMNOTAI-bot/Win7-AI-Assistant/issues)。请写明系统版本与位数、浏览器版本、复现步骤、预期和实际结果。截图请遮住密钥、用户名和聊天内容。

本项目为独立开发的客户端，与任何模型服务商无隶属关系。按 [MIT 许可证](LICENSE) 开源。
