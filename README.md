<div align="center">

<h1>AgyPet</h1>

<p><strong>A live, zero-bloat pixel companion for Google Antigravity App, Antigravity IDE, and Antigravity CLI (<code>agy</code>).</strong><br/>Single-file run across <strong>Windows</strong>, <strong>macOS Universal</strong>, and <strong>Linux</strong> — zero Electron patches, zero telemetry.</p>

<p>
  <a href="https://github.com/yvs1n/agypet/releases/latest"><img src="https://img.shields.io/github/v/release/yvs1n/agypet?label=Download&color=1E78FF" alt="Latest Release" /></a>
  <a href="https://github.com/yvs1n/agypet/actions/workflows/ci.yml"><img src="https://github.com/yvs1n/agypet/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <a href="https://github.com/yvs1n/agypet/actions/workflows/release.yml"><img src="https://github.com/yvs1n/agypet/actions/workflows/release.yml/badge.svg" alt="Release" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-4EC446.svg" alt="License: MIT" /></a>
</p>

<p>
  <a href="https://github.com/yvs1n/agypet/releases/latest"><strong>Download Latest Release</strong></a>
  &nbsp;·&nbsp;
  <a href="site/index.html"><strong>Interactive Website &amp; Preview</strong></a>
  &nbsp;·&nbsp;
  <a href="#all-20-live-reactions"><strong>20 Reactions</strong></a>
  &nbsp;·&nbsp;
  <a href="#build-from-source"><strong>Build from Source</strong></a>
</p>

<br/>

<img src="docs/agypet-preview.gif" alt="AgyPet Live Preview perched inside Google Antigravity" width="820" />

</div>

---

## Quick Download (One-File Run)

Grab the single executable for your OS from [`yvs1n/agypet` Latest Release](https://github.com/yvs1n/agypet/releases/latest) — no external runtimes or plugins required:

| Platform | Download | Notes |
| :--- | :--- | :--- |
| **Windows 10 / 11** | **[`AgyPet.exe`](https://github.com/yvs1n/agypet/releases/latest/download/AgyPet.exe)** | ~160 KB portable WPF binary (built-in `.NET 4.x`; click *More info → Run anyway* if SmartScreen prompts) |
| **macOS (Apple Silicon & Intel)** | **[`AgyPet-macOS.dmg`](https://github.com/yvs1n/agypet/releases/latest/download/AgyPet-macOS.dmg)** | True `lipo` Universal `.app` with monochrome Menu Bar template icon (runs without a Dock icon) |
| **Linux (`x64` / `arm64`)** | **[`AgyPet-linux-x64`](https://github.com/yvs1n/agypet/releases/latest/download/AgyPet-linux-x64)** · **[`AgyPet-linux-arm64`](https://github.com/yvs1n/agypet/releases/latest/download/AgyPet-linux-arm64)** | Self-contained trimmed binary (~20 MB), zero FUSE or extra libraries required |

```bash
# Linux quick run
chmod +x AgyPet-linux-x64 && ./AgyPet-linux-x64
```

### macOS First-Launch Setup

Because `AgyPet.app` is ad-hoc signed rather than notarized with an Apple Developer ID, macOS Gatekeeper may block it the first time you open it:

1. Open **`AgyPet-macOS.dmg`** and drag **`AgyPet.app`** into **`Applications`**.
2. Open **`AgyPet.app`**. If macOS blocks it (*"AgyPet" Not Opened* / *"Apple could not verify 'AgyPet' is free of malware"*), click **Done**.
3. Open **System Settings → Privacy & Security**, scroll down to the **Security** section, locate *"AgyPet was blocked to protect your Mac"*, and click **Open Anyway**.
4. Click **Open Anyway** again in the confirmation dialog and authenticate with Touch ID or your password (this is only required once).

Alternatively, you can clear the quarantine attribute from Terminal:

```bash
xattr -dr com.apple.quarantine /Applications/AgyPet.app
```

> **Force-Quitting on macOS**: Because `AgyPet` runs as a menu-bar accessory without a Dock icon (`LSUIElement`), macOS intentionally omits it from the `⌥⌘Esc` Force Quit Applications menu. If it ever becomes unresponsive, open **Activity Monitor**, search for **`AgyPet`**, and click **`⊗` → Force Quit** (or run `killall AgyPet` in Terminal).

> AgyPet checks GitHub Releases right from its tray / menu bar (**Check for Updates**) and automatically updates your login startup entry if you move or replace the binary.

---

## Three Official Pixel Skins

Switch live at any time from the right-click menu, Menu Bar, or System Tray — zero restart required:

| Classic Official | Dark Remake | Light Frost |
| :---: | :---: | :---: |
| ![Classic Official Skin Showcase](docs/showcase-classic.gif) | ![Dark Remake Skin Showcase](docs/showcase-dark.gif) | ![Light Frost Skin Showcase](docs/showcase-light.gif) |
| *Official vivid Antigravity logo gradient & blurred-mesh menus* | *Obsidian-to-graphite monochrome arch & obsidian glass menus* | *Inverted Dark Remake — pearl-white arch, deep ink props & frosted menus* |

---

## Highlights

- **Zero-Patch Chatbox & CLI Perching**: Floats cleanly above the top-right edge of Antigravity's prompt box (including multi-line inputs & attachments) or attaches to **`agy` CLI** terminals across Windows Terminal, iTerm2, Ghostty, PowerShell, CMD, Alacritty, WezTerm, Warp, Hyper, Tabby, and Mintty.
- **Fullscreen Auto-Hide (Windows, macOS & Linux)**: Automatically hides whenever another app (YouTube, games, media players, presentations) goes fullscreen on the same screen, while staying visible & properly bounded when Antigravity or `agy` CLI itself is fullscreen.
- **Skin-Themed Menus & Full-Wrap Hover Cards**: Switch seamlessly between **Classic Official**, **Dark Remake**, and inverted **Light Frost** skins with matching blurred-mesh / obsidian / frosted glass context menus and hover cards. Chat titles always wrap cleanly in full, step counts hide when no checklist exists, and hovering displays the steady active track (`♪ <Track>`).
- **20 Live Reactions & Model Usage Indicators**: Covers coding, agent, voice, and rest states plus **`LowUsage`** (`5H` / `WK` / `5+W` low-battery gauge + persistent tired eyes & temple sweat across active animations) and **`QuotaExhausted`** (slumped posture, flashing empty battery, and flipping reset hourglass with reset countdown).
- **Tactile Petting, Dance & Anchored Gaze**: Single-clicking gently squishes Agy with planted feet and a floating pixel heart/sparkle; 3× rapid clicks dance in `Idle` (or wince `> <` while busy). Pupils smoothly track your cursor in `Idle` and `Listening`.
- **Headphones & Smart Music Notes**: Optional **Headphones (Music Notes)** toggle renders theme-matched pixel headphones whenever system audio plays (WASAPI on Windows, `CoreAudio` on macOS, ALSA/`pactl` on Linux), showing floating musical notes during `Idle` & `Sleeping` and keeping headphones only while actively working (suppressed in Voice Mode).
- **Continuous Scaling & Multi-Session Juggling**: Resize continuously from `2.4 px` to `7.2 px` (`60%–171%`), juggle `2–8` session orbs in `Multitasking`, and park cleanly in screen corners or empty taskbar/Dock gaps.

---

## How It Works

```text
┌───────────────────────────┐      Read-only watcher       ┌───────────────────────────────┐
│  Google Antigravity App   │  (Local SQLite + transcripts) │         AgyPet Overlay        │
│  Antigravity IDE / agy    │ ─────────────────────────────▶│  • 20 real-time reactions     │
└───────────────────────────┘                               │  • App / CLI / Taskbar perch  │
                                                            │  • Fullscreen & Audio smart   │
  Zero Electron / CDP injection · Zero telemetry            └───────────────────────────────┘
```

1. **Read-Only Local Listeners**: File watchers detect Antigravity transcript updates in under `100 ms` with minimum busy-dwell smoothing so rapid tool chains never flicker.
2. **Focus & Z-Order Aware**: Matches the focused chat tab or `agy` terminal window, stays perched during side-by-side work (`IsTargetVisible`), and yields cleanly whenever fullscreen apps take over.

---

## All 20 Live Reactions

| Reaction | Trigger in Antigravity | Reaction | Trigger in Antigravity |
| :--- | :--- | :--- | :--- |
| **Typing** | Streaming reply or you typing in prompt / CLI | **Speaking** | Antigravity speaking in Voice Mode |
| **Thinking** | Planner reasoning before tool calls | **Multitasking** | Away / minimized with 2+ active sessions |
| **Working** | `edit_file`, `write_file`, code edits | **Background** | Chat finished with live dev server running |
| **Terminal** | `run_command` / shell execution | **Alert** | Permission or confirmation needed |
| **Browsing** | Live browser agent & DevTools | **Question** | `ask_question` awaiting your choice |
| **Delegating** | `invoke_subagent`, `swarm`, `run_workflow` | **Done** | Turn finished celebration |
| **Reading** | `read_file`, `grep`, `glob`, `list` | **LowUsage** | Low `5H` / `WK` model quota warning |
| **Searching** | `search_web`, `search_marketplace`, `fetch` | **QuotaExhausted** | Usage finished (`429` / reset countdown) |
| **Listening** | Dictation mic active / user speaking in Voice | **Error** | Tool or turn failure |
| **Idle** | Ready at rest | **Sleeping** | Quiet after extended idle (click to wake) |

---

## Controls

- **Left-click mascot**: Gentle bottom-anchored petting squish with floating heart & sparkle (wakes up if `Sleeping`). Click **3× rapidly** to make Agy dance (`Idle`) or wince (`> <` when busy).
- **Left-drag**: Freely reposition anywhere on screen (snaps back above the chatbox next time you focus Antigravity).
- **Hover (when outside Antigravity)**: Opens the scrollable multi-session progress card.
- **Menu Bar (macOS) / Right-click & System Tray (Windows & Linux)**:
  - Switch **Skin** (`Classic` / `Dark Remake` / `Light Frost`), toggle **Headphones (Music Notes)**, or **Preview Mood** (`20` states).
  - Configure **Location When Away / Minimized** (`Corners` or `Taskbar / Dock · Left · Middle · Right`), **Pin Above Taskbar / Dock**, **Lock Position**, and **CLI Terminal Placement**.
  - Set **Auto-Hide** (`Hide When Inactive`, `Hide When Minimized`, `Hide When Other App Is Fullscreen`), adjust **Size** (`2.4–7.2 px`), toggle **Launch on Login**, **Check for Updates**, or **Send Feedback**.

---

## Build from Source

**Windows** builds with zero SDK installs using the built-in `.NET Framework 4.x` C# compiler:

```powershell
.\build.ps1            # Build bin\AgyPet.exe
.\build.ps1 -Test      # Run all Windows unit tests
.\build.ps1 -Showcase  # Render docs\showcase-*.png & site\og-screen.png
```

**macOS & Linux** use the shared `.NET 8` + Avalonia project under `cross/`:

```bash
dotnet run --project cross/tests/AgyPet.Cross.Tests.csproj -c Release  # Cross-platform unit tests
dotnet build cross/AgyPet.Cross.csproj -c Release                       # Release build
```

---

## Feedback & Credits

- **Bug reports or reaction ideas**: **[Open a GitHub Issue](https://github.com/yvs1n/agypet/issues/new/choose)**, use **Send Feedback...** in the tray menu, or submit from the **[landing page](site/index.html#feedback)**.
- Made by **[Yassin Ragab](https://yassinr.me)** for **[Google Antigravity](https://antigravity.google)**, built with Antigravity · **[MIT License](LICENSE)** *(see [CHANGELOG.md](CHANGELOG.md) for historical `0.2.0`–`0.2.3` attribution)*.
