<div align="center">

<h1>AgyPet</h1>

<p><strong>A live, zero-bloat pixel companion for Google Antigravity App, Antigravity IDE, Antigravity CLI (<code>agy</code>), and Google Gemini Desktop App.</strong><br/>Single-file run across <strong>Windows</strong>, <strong>macOS Universal</strong>, and <strong>Linux</strong> — zero Electron patches, zero telemetry.</p>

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
| **Windows 10 / 11** | **[`AgyPet.exe`](https://github.com/yvs1n/agypet/releases/latest/download/AgyPet.exe)** | ~429 KB portable WPF binary with GZip-compressed website typography (built-in `.NET 4.x`; click *More info → Run anyway* if SmartScreen prompts) |
| **macOS (Apple Silicon & Intel)** | **[`AgyPet-macOS.dmg`](https://github.com/yvs1n/agypet/releases/latest/download/AgyPet-macOS.dmg)** | True `lipo` Universal `.app` compiled with `.NET 8` NativeAOT & monochrome Menu Bar controls (runs cleanly without a Dock icon) |
| **Linux (`x64` / `arm64`)** | **[`AgyPet-linux-x64`](https://github.com/yvs1n/agypet/releases/latest/download/AgyPet-linux-x64)** · **[`AgyPet-linux-arm64`](https://github.com/yvs1n/agypet/releases/latest/download/AgyPet-linux-arm64)** | Self-extracting `.NET 8` NativeAOT binary, zero `.NET` runtime or FUSE required |

```bash
# Linux quick run
chmod +x AgyPet-linux-x64 && ./AgyPet-linux-x64
```

> AgyPet checks GitHub Releases automatically every hour (plus startup & resume) when **Auto-Check Updates** is enabled — auto-installing updates on Windows/Linux and staging `.dmg` updates silently on macOS — and updates your login startup entry if you move or replace the binary.

### macOS First-Launch Setup

Because `AgyPet.app` is ad-hoc signed rather than notarized with an Apple Developer ID, macOS Gatekeeper may block it the first time you open it:

1. Open **`AgyPet-macOS.dmg`** and drag **`AgyPet.app`** into **`Applications`**.
2. Open **`AgyPet.app`**. If macOS blocks it (*"AgyPet" Not Opened* / *"Apple could not verify 'AgyPet' is free of malware"*), click **Done**.
3. Open **System Settings → Privacy & Security**, scroll down to the **Security** section, locate *"AgyPet was blocked to protect your Mac"*, and click **Open Anyway**.
4. Click **Open Anyway** again in the confirmation dialog and authenticate with Touch ID or your password (this is only required once).

---

## Four Official Pixel Skins (`1.55×` High-Res)

Switch live at any time from the right-click menu, Menu Bar, or System Tray — zero restart required:

| Classic Official (`30×27`) | Dark Remake (`30×27`) | Light Frost (`30×27`) | Gemini Sparkle (`28×28`) |
| :---: | :---: | :---: | :---: |
| ![Classic Official Skin Showcase](docs/showcase-classic.gif) | ![Dark Remake Skin Showcase](docs/showcase-dark.gif) | ![Light Frost Skin Showcase](docs/showcase-light.gif) | ![Gemini Sparkle Skin Showcase](docs/showcase-gemini.gif) |
| *SVG-matched radial Antigravity gradient, crisp white eyeballs & `#070708` logo-rainbow pixel popups* | *Obsidian-to-graphite monochrome arch, white eyeballs & obsidian pixel menus* | *Inverted Dark Remake — pearl white with inverted black eyeballs & light pixel menus* | *4-pointed Google Gemini SVG gradient star & unified `#070708` + logo-rainbow pixel popups* |

---

## Highlights

- **Antigravity App, IDE, `agy` CLI & Google Gemini Desktop App**: Floats cleanly above Antigravity's prompt box (including multi-line inputs & attachments), attaches to **`agy` CLI** terminals (Windows Terminal, iTerm2, Ghostty, PowerShell, CMD, Alacritty, WezTerm, Warp, Hyper, Tabby, Mintty), and natively integrates with the **Google Gemini Desktop App** (`Gemini.exe` / `Gemini.app`) — perching smoothly on Gemini composer & mini-chat bars with anti-flash settling while ignoring separate external web browser windows.
- **Unified `#070708` + Logo Rainbow Pixel Design System & First-Run Walkthrough**: Classic and Gemini share pixel-art floating chatbox popups (`#070708` canvas + 4-color logo rainbow bar + active chat title header), matched Google Sans / Plus Jakarta Sans typography, **English / Português (Brasil)** localization, and an interactive **Setup Walkthrough**.
- **`1.55×` SVG-Matched Pixel Art & Friendly Eyes**: Re-authored silhouettes (`30×27` Antigravity arch, `28×28` symmetric Gemini star with tip-aligned headphones) matched directly to official SVGs with crisp ~10% smaller white eyeballs + black pupils (inverted to black eyeballs + white pupils on **Light Frost**).
- **9 Smooth Transitions with Path Reversal & Linear Sizing**: Pick **Smooth Glide**, **Arc Hop**, **Sky Swoop**, **Playful Skips**, **Sonic Dash**, **Portal Warp**, **Spring Bounce**, **Gentle Float**, or **Snap (Instant)**. Zero-glitch C1 scale continuity handles takeoff through landing squash seamlessly; switching windows back mid-flight returns along the **exact same traveled trajectory** while resizing cleanly between chatbox and taskbar dimensions.
- **50 FPS Continuous Animations & Start Menu Stability**: Runs on a smooth `50 FPS` continuous clock across moods (`Idle` arm-free rest & shooting-star sparkle ignition, open hardcover `Reading` book with bookmark ribbon & flipping leaf, streaming `Terminal` log lines, synchronized `Delegating` packet throws, and classic `Done` confetti), filters Windows Start/Search popups so minimized taskbar positioning never jumps away, and collapses duplicate popup accent bars when progress bars are shown.
- **Fullscreen Auto-Hide (Windows, macOS & Linux)**: Automatically hides whenever another app (YouTube, games, media players, presentations) goes fullscreen on the same screen, while staying visible & properly bounded when Antigravity, Gemini, or `agy` CLI is fullscreen.
- **20 Live Reactions & Strict Quota Detection**: Covers coding, agent, voice, and rest states plus **`LowUsage`** (`5H` / `WK` / `5+W` low-battery gauge + persistent tired eyes & temple sweat) and **`QuotaExhausted`** (slumped posture, flashing empty battery, flipping reset hourglass). Quota inspection is restricted strictly to bottom status bars and composer banners (zero false triggers from chat code, suppressed in Gemini, and cleared on account switch).
- **Away-Only Progress Chatbox Bubbles & Hover Cards**: Progress milestone chatbox popups only appear while outside the app with the active chat title at the top so your prompt box never gets covered; hovering while away shows scrollable multi-session cards (`estimated` labeled honestly) and the playing track (`♪ <Track>`).
- **Tactile Tap, Dance, Headphones, New Year's Cap & Falling Snow**: Left-clicking pets with tight rising stars (wakes from `Sleeping` with a brief wince), 3× clicks dance (`Idle`) or wince (`> <` when working), global **Appearance** toggles add a cozy **New Year's Cap** (snug across Classic, Dark, Light, and tapered for Gemini) and continuous **Falling Snow**, **Headphones (Music Notes)** follow WASAPI/`CoreAudio`/ALSA playback cleanly across quiet beats and track gaps, and continuous scaling spans `2.4–7.2 px` (`60%–171%`).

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
| **Working** | `edit_file`, `write_file`, `replace_file_content`, code edits | **Background** | Chat finished with live dev server running |
| **Terminal** | `run_command`, `command_status`, shell execution | **Alert** | Permission or confirmation needed |
| **Browsing** | Live browser agent & DevTools | **Question** | `ask_question` awaiting your choice |
| **Delegating** | `invoke_subagent`, `swarm`, `run_workflow` | **Done** | Turn finished celebration |
| **Reading** | `read_file`, `view_file`, `grep`, `glob`, `list` | **LowUsage** | Low `5H` / `WK` model quota warning |
| **Searching** | `search_web`, `find_by_name`, `search_marketplace`, `fetch` | **QuotaExhausted** | Usage finished (`429` / reset countdown) |
| **Listening** | Dictation mic active / user speaking in Voice | **Error** | Tool or turn failure |
| **Idle** | Ready at rest | **Sleeping** | Quiet after extended idle (click to wake) |

---

## Controls

- **Left-click mascot**: Smooth spring squish with close rising pixel stars (wakes up with a brief `> <` wince if `Sleeping`). Click **3× rapidly** to make Agy dance (`Idle`) or wince (`> <` when working).
- **Left-drag**: Freely reposition anywhere on screen (snaps back above the chatbox next time you focus Antigravity).
- **Hover (when outside Antigravity)**: Opens the scrollable multi-session pixel chatbox card (explicitly labeling `(estimated)` when approximating without a checklist).
- **Menu Bar (macOS) / Right-click & System Tray (Windows & Linux)** — anchored cleanly above the mascot with right-side toggles that stay open while tweaking settings:
  - **Quick Skin Switcher (Top Card)**: 4 live pixel-art skin buttons (**Classic**, **Dark**, **Light**, **Gemini**) + live mood status pill right at the top of the right-click menu.
  - **Appearance**: **Menu & Popup Theme**, **Auto-Switch to Gemini in Gemini App**, **Size** (`2.4–7.2 px` live slider), **Headphones (Music Notes)**, **New Year's Cap**, **Falling Snow**, and **Classic Dark Eyes (White Glint)**.
  - **Placement & Motion**: **Location When Away / Minimized**, **CLI Terminal Placement**, **Transition Animation** (`Smooth Glide`, `Arc Hop`, `Sky Swoop`, `Playful Skips`, `Sonic Dash`, `Portal Warp`, `Spring Bounce`, `Gentle Float`, `Snap`), **Pin Above Taskbar / Dock**, **Lock Position**, and **Snap Back to Chatbox**.
  - **Behavior & Display**: **Auto-Hide** (`Hide When Inactive`, `Hide When Minimized`, `Hide When Other App Is Fullscreen`), **Show Hover Session Card**, and **Show Progress Chat Bubble**.
  - **Preview Mood (`20` states)** and **Preferences & Updates** (**Language**: English / Português (Brasil), **Launch on Login**, **Auto-Check Updates**, **Check for Updates**, **Setup Walkthrough...**, **Send Feedback**).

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
- Made by **[Yassin Ragab](https://yassinr.me)** for **[Google Antigravity](https://antigravity.google)**, built with Antigravity · **[MIT License](LICENSE)**.

### Contributors

- **[@Dunya2200](https://github.com/Dunya2200)** — Inner prompt box bounds, Pin Above Taskbar & Lock Position (`PR #8`), headphones music foundation, Z-order perch persistence, and startup path sync (`PR #10`), **Classic Dark Eyes** (`#13`), hourly & startup auto-install updater (`PR #14`), and **New Year's Cap** (`#15`)
- **[@s6-r1](https://github.com/s6-r1)** — macOS Menu Bar status item, Universal `lipo` packaging & above-Dock default (`PR #9`, `PR #12`)
- **[@Bobdo-b](https://github.com/Bobdo-b)** — Taskbar left/middle/right & bottom-middle docking (`#1`) and Auto-Hide when inactive or minimized (`PR #7`)
- **[@Manufacturing-Downtime](https://github.com/Manufacturing-Downtime)** — Requested Auto-Hide when inactive or minimized (`#3`)
