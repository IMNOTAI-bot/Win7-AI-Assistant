<p align="center"><b>English</b> · <a href="README.md">Simplified Chinese</a></p>

<p align="center"><img src="cover-en.png" width="100%" alt="Win7 AI Assistant — a lightweight AI client for older PCs"></p>

<p align="center">
  <b><a href="https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases/download/v0.2.0/Win7Assistant-en.exe">Download English EXE · 148 KiB</a></b> · <a href="https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases/download/v0.2.0/Win7Assistant-en-x86.zip">English ZIP</a> · <a href="https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases/tag/v0.2.0">Release notes &amp; checksums</a> · <a href="#development-token-usage">Development tokens</a>
</p>

## AI for an older PC

This project started with a 32-bit Windows 7 computer and 4 GB of RAM. I wanted to write, search and ask questions without installing a development environment or launching a browser just to draw a chat box.

Win7 AI Assistant uses **C# and WPF** for the interface and connects to a model through an API. It ships as one executable. You don’t need Python, Node.js, WebView2 or a local language model. A separate browser starts only for search and web tasks.

![English home screen with recent chats, API settings and task shortcuts](welcome-en.png)

> [!IMPORTANT]
> **v0.2.0 is a preview.** The English edition targets Windows 7 SP1 x86 with .NET Framework 3.5.1, WPF and TLS 1.2 support. It was tested in a 32-bit process on Windows 10, not on a physical Windows 7 system. The download size is not a memory requirement. The EXE is unsigned.

## Quick start

1. Download [Win7Assistant-en.exe](https://github.com/IMNOTAI-bot/Win7-AI-Assistant/releases/download/v0.2.0/Win7Assistant-en.exe) and run it as a standard user. For a quick test without an API key, enter `/search WPF tutorial`. You’ll need a compatible browser for this step.
2. Open **API settings** at the bottom left. Connect an OpenAI-compatible Chat Completions service. Here’s an example using [DeepSeek](https://api-docs.deepseek.com/):

   | Field | What to enter |
   | --- | --- |
   | Endpoint | `https://api.deepseek.com/chat/completions` |
   | API Key | Your provider’s key. Enter it only in the settings dialog. |
   | Model ID | `deepseek-flash` or an ID supported by your provider |
   | Stream replies | Enable for streamed responses in Chat mode. |

3. Click **Save settings**. Use the mode button beside the message box to select **Chat**. Send a short message. For multi-step tasks, switch to **Agent** and try: *Find the WPF getting-started guide and give me the source link.*

Only loopback services may use HTTP or an empty API key. When switching endpoints, re-enter the key and start a new chat to avoid sharing old context with the new provider.

Both editions use the same local settings and chat history. Close one before launching the other. Existing chats, web content, operating system dialogs and third-party responses retain their original language. New model replies default to English unless you ask otherwise.

## Choose how to run a task

| Mode | What happens |
| --- | --- |
| **Chat** | Sends conversation context to the model. No tool calls. |
| **Slash commands** | Runs a tool directly without calling the model. Search terms and page requests still go to the relevant websites. |
| **Agent** | Sends tool results back to the model for up to eight steps per request. The model must follow JSON instructions. Multiple API calls may incur charges. |

### Commands you can copy

| Command | Result |
| --- | --- |
| `/search WPF tutorial` | Search Bing for titles, snippets and source links. |
| `/web https://example.com` | Read a public page and list supported elements. |
| `/windows` | List visible window titles. Requires Desktop. |
| `/open notepad` or `/open calculator` | Open Notepad or Calculator. Requires Desktop. |

`Enter` sends, `Shift+Enter` inserts a line break, `Ctrl+N` starts a new chat and `Esc` stops subsequent steps. Stopping cannot undo an action that already ran.

## Plugins and permissions

<img align="right" src="tools-en.png" width="38%" alt="English panel for Web search, Browser, Desktop and custom plugins">

Open **Plugins** to choose what the assistant can access.

**Web search** uses Bing in a dedicated browser window. **Browser** reads the initial tab and can click or fill supported fields after confirmation. It looks for Chrome, Edge or Supermium in standard install locations and uses a separate user data directory. Pop-ups, new tabs, CAPTCHAs and some dynamic pages may not work.

**Desktop** is off by default. It can list windows and controls, open Notepad or Calculator, and ask before invoking a button or replacing text in a supported Notepad editor. It cannot run arbitrary shell commands.

**Custom plugins** are HTTPS query templates, not executable scripts. Enable Browser, click **Import JSON**, select the [sample plugin](docs.json), and try `/docs WPF`. If an older plugin shares a built-in command name, rename it and import it again.

<br clear="right">

## Privacy and security

- The API key is protected with Windows DPAPI for the current user. Settings, chat history and browser data live under `%LOCALAPPDATA%\Win7AssistantWpf`. **Chat history is not encrypted.** Never upload this folder.
- Web pages can contain untrusted instructions. Check every confirmation dialog. Avoid passwords, payment details and sensitive accounts on unsupported operating systems.
- If TLS fails, check the system clock, Windows and .NET updates and trusted roots. Do not disable certificate validation.

## Development token usage

**v0.2.0 added 3,874,733 tokens** through the tested build: 3,862,860 input (3,763,248 cached) and 11,873 output. This is a development snapshot, not the entire publishing session.

[Usage by update](TOKEN_USAGE.md) records the new input, cache hits, uncached input, output and total for each version. Cached input is already part of input. These are development counts, not the cost of running the app or sending a message.

The **v0.1.0** baseline was **7,931,291 tokens**: 1,036,832 for research and 6,894,459 for implementing, testing and packaging the WPF client.

## Build from source

On Windows, enable .NET Framework 3.5 and install the matching C# compiler and v3.0/v3.5 reference assemblies. Run these commands from the repository root:

```powershell
# Build both editions, including out\Win7Assistant-en.exe
powershell -File .\build.ps1

# Run local tests with a mock API and a dedicated test window
powershell -File .\build.ps1 -test

# Optional: test browser interaction. Append live to query Bing.
.\out\Checks-en.exe web
```

[App.cs](App.cs) and [Main.xaml](Main.xaml) define the desktop client. [Strings.cs](Strings.cs) and [Main.en.tsv](Main.en.tsv) provide language resources. [Core.cs](Core.cs) handles API requests and storage, [Tools.cs](Tools.cs) handles tool dispatch and desktop automation, and [Browser.cs](Browser.cs) handles Chromium communication. The icon is included. Redrawing it requires Python and Pillow.

## Feedback and license

[Open an issue](https://github.com/IMNOTAI-bot/Win7-AI-Assistant/issues/new) with your Windows version, CPU architecture, browser version, steps to reproduce and expected and actual results. Redact keys, usernames and private conversations from screenshots.

Independent project. Not affiliated with a model provider. Released under the [MIT License](LICENSE).
