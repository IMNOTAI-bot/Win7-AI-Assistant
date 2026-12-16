<p align="center"><a href="README.md"><b>简体中文</b></a>　·　<b>English</b></p>

<p align="center"><img src="cover.png" width="100%" alt="Win7 AI Assistant — a lightweight desktop client for older Windows PCs"></p>

<p align="center">
  <b><a href="https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases/download/v0.1.0/Win7Assistant.exe">Download EXE · 124 KiB</a></b>　 ·　 <a href="https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases/tag/v0.1.0">Release notes &amp; checksums</a>　 ·　 <a href="#development-token-usage">Development token usage</a>　 ·　 <a href="https://github.com/IMNOTAI-bot/Win7-AI-Assistant/issues">Report an issue</a>
</p>

## A small AI client for an older PC

This project started with a 32-bit Windows 7 computer and 4 GB of RAM. I wanted to ask a model a question without first installing a development environment or loading a browser just to draw a chat box.

Win7 AI Assistant uses **C# and WPF** for the interface and connects to a model through an API. It ships as one executable. You don’t need Python, Node.js, WebView2, or a local language model to open it. A separate browser starts only for search and web tasks.

![Home screen with conversation history, plugin settings and task shortcuts](welcome.png)

> [!IMPORTANT]
> **v0.1.0 is a preview. The app’s interface and slash commands are in Chinese.** This guide includes the labels you’ll see. The target is Windows 7 SP1 x86 with .NET Framework 3.5.1, WPF, and TLS 1.2 support. Tests ran in a 32-bit process on Windows 10, not across all Windows 7 configurations. The 124 KiB figure is the size of the unsigned executable, not its memory use.

## Quick start

1. [Download the executable](https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases/download/v0.1.0/Win7Assistant.exe) and run it as a standard user. To try search without a model API key, enter `/搜索 WPF tutorial`. This requires a compatible installed browser.
2. Open **接口设置** (API settings) at the bottom left. Use an OpenAI-compatible Chat Completions service. For example, with [DeepSeek](https://api-docs.deepseek.com/):

   | Field | What to enter |
   | --- | --- |
   | 接口地址 · Endpoint | `https://api.deepseek.com/chat/completions` |
   | 模型名称 · Model | `deepseek-flash` or an ID supported by your provider |
   | API Key | Your provider’s key. Enter it only in the settings dialog. |
   | 流式显示回复 · Stream replies | Enable for streamed responses in Chat mode. |

3. Click **保存设置** (Save). Use the mode button beside the message box to select **纯对话** (Chat). Send a short message. For multi-step tasks, switch to **智能体** (Agent) and try: *Find the WPF getting-started guide and give me the source link.*

Only loopback services may use HTTP or an empty API key. When switching endpoints, re-enter the key and start a new conversation to avoid sharing old context with the new provider.

## Choose how to run a task

| Mode | What happens |
| --- | --- |
| **纯对话** · Chat | Sends conversation context to the model. No tool calls. |
| **直接指令** · Slash commands | Runs a tool directly without calling the model. Searches and page requests still go to the relevant websites. |
| **智能体** · Agent | Sends tool results back to the model for up to eight steps per request. The model must follow JSON instructions. Multiple API calls may incur charges. |

### Commands you can copy

| Command | Result |
| --- | --- |
| `/搜索 WPF tutorial` | Search Bing for titles, snippets, and source links. |
| `/网页 https://example.com` | Read a public page and list supported elements. |
| `/窗口` | List visible window titles. Requires desktop tools. |
| `/打开 记事本` or `/打开 计算器` | Open Notepad or Calculator. Requires desktop tools. |

`Enter` sends, `Shift+Enter` inserts a line break, `Ctrl+N` starts a new conversation, and `Esc` stops subsequent steps. Stopping cannot undo an action that already ran.

## Plugins and permissions

<img align="right" src="tools.png" width="35%" alt="Plugin settings panel with web, browser and desktop controls">

Open **插件管理** (Plugins) to choose what the assistant can access.

**联网搜索 · Search** uses Bing in a dedicated browser window. **浏览器操作 · Browser** reads the initial tab and can click or fill supported fields after confirmation. It looks for Chrome, Edge, or Supermium in standard install locations and uses a separate user data directory. Pop-ups, new tabs, CAPTCHAs, and some dynamic pages may not work.

**电脑操作 · Desktop** is off by default. It can list windows and controls, open Notepad or Calculator, and ask before invoking a button or replacing text in a supported Notepad editor. It cannot run arbitrary shell commands.

**自定义插件 · Custom plugins** are HTTPS query templates, not executable scripts. Enable Browser, click **导入 JSON** (Import JSON), select the [sample plugin](文档搜索.json), and try `/文档 WPF`.

<br clear="right">

## Privacy and security

- The API key is protected with Windows DPAPI for the current user. Settings, chat history, and browser data live under `%LOCALAPPDATA%\Win7AssistantWpf`. **Chat history is not encrypted.** Never upload this folder.
- Web pages can contain untrusted instructions. Check every confirmation dialog. Avoid passwords, payment details, and sensitive accounts on unsupported operating systems.
- If TLS fails, check the system clock, Windows and .NET updates, and trusted roots. Do not disable certificate validation.

## Development token usage

DeepSeek Harness recorded **7,931,291 tokens** from comparing approaches to packaging **v0.1.0**. Of those, **6,894,459** went into implementing, testing, and packaging the WPF client. These figures measure development work, not the cost of running the app or sending a message.

| Phase | Input tokens | Cached input (included) | Output tokens | Total |
| --- | ---: | ---: | ---: | ---: |
| 2026-12-15 · Research and technology selection | 1,032,319 | 984,856 | 4,513 | 1,036,832 |
| 2026-12-16 · WPF implementation, testing, and packaging | 6,857,007 | 6,736,530 | 37,452 | 6,894,459 |
| **Total** | **7,889,326** | **7,721,386** | **41,965** | **7,931,291** |

Totals sum input and output across requests. Repeated context accounts for much of the input: **97.87% of input tokens were cache hits**, leaving 167,940 uncached input tokens. These figures exclude the earlier Python prototype, setup support, GitHub publishing, and profile design.

## Build from source

On Windows, enable .NET Framework 3.5 and install the matching C# compiler and v3.0/v3.5 reference assemblies. Run these commands from the repository root:

```powershell
# Build out\Win7Assistant.exe
powershell -File .\build.ps1

# Run local tests with a mock API and a dedicated test window
powershell -File .\build.ps1 -test

# Optional: test browser interaction. Append live to query Bing.
.\out\Checks.exe web
```

[App.cs](App.cs) and [Main.xaml](Main.xaml) define the desktop client. [Core.cs](Core.cs) handles API requests and local storage, [Tools.cs](Tools.cs) handles tool dispatch and desktop automation, and [Browser.cs](Browser.cs) handles Chromium communication. The icon is included; Python and Pillow are only needed to redraw it.

## Feedback and license

[Open an issue](https://github.com/IMNOTAI-bot/Win7-AI-Assistant/issues/new) with your Windows version, CPU architecture, browser version, steps to reproduce, and expected and actual results. Redact keys, usernames, and private conversations from screenshots.

Independent project. Not affiliated with a model provider. Released under the [MIT License](LICENSE).
