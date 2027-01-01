using System;
using System.Collections.Generic;
using System.Globalization;

namespace AgyPet
{
    public static class L
    {
        public const string AutoLang = "auto";
        public const string EnglishLang = "en";
        public const string PortugueseBrLang = "pt-BR";

        public struct LanguageOption
        {
            public readonly string Id, Label;
            public LanguageOption(string id, string label) { Id = id; Label = label; }
        }

        public static readonly LanguageOption[] LanguageOptions =
        {
            new LanguageOption(AutoLang, "Auto (System)"),
            new LanguageOption(EnglishLang, "English"),
            new LanguageOption(PortugueseBrLang, "Português (Brasil)"),
        };

        static string currentLang = ResolveLanguage(AutoLang);

        public static string CurrentLanguage { get { return currentLang; } }
        public static bool IsPortuguese { get { return currentLang == PortugueseBrLang; } }

        public static string NormalizeLanguage(string lang)
        {
            if (string.IsNullOrWhiteSpace(lang)) return AutoLang;
            string s = lang.Trim().ToLowerInvariant();
            if (s == "pt" || s == "pt-br" || s == "pt_br" || s == "portuguese" || s == "portugues" || s == "português")
                return PortugueseBrLang;
            if (s == "en" || s == "en-us" || s == "en-gb" || s == "english" || s == "inglês" || s == "ingles")
                return EnglishLang;
            return AutoLang;
        }

        public static string ResolveLanguage(string lang)
        {
            string norm = NormalizeLanguage(lang);
            if (norm == PortugueseBrLang) return PortugueseBrLang;
            if (norm == EnglishLang) return EnglishLang;
            try
            {
                if (string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "pt", StringComparison.OrdinalIgnoreCase))
                    return PortugueseBrLang;
            }
            catch { }
            return EnglishLang;
        }

        public static void Apply(string langSetting)
        {
            currentLang = ResolveLanguage(langSetting);
        }

        public static string LanguageOptionLabel(string id)
        {
            if (id == AutoLang) return T("lang.auto");
            if (id == PortugueseBrLang) return "Português (Brasil)";
            return "English";
        }

        public static string T(string key)
        {
            if (key == null) return "";
            string val;
            if (IsPortuguese && PtBr.TryGetValue(key, out val)) return val;
            if (En.TryGetValue(key, out val)) return val;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            try { return string.Format(T(key), args); }
            catch { return T(key); }
        }

        public static string MoodName(MascotMood mood)
        {
            return T("mood." + mood.ToString());
        }

        public static string AwayLocationLabel(string id, bool isMacOs)
        {
            string key = "away." + (id ?? "top-right");
            string text = T(key);
            if (isMacOs)
            {
                text = text.Replace("Taskbar", "Dock").Replace("Barra de tarefas", "Dock");
            }
            return text;
        }

        public static string CliLocationLabel(string id, bool isMacOs)
        {
            string key = "cli." + (id ?? "bottom-right");
            string text = T(key);
            if (isMacOs)
            {
                text = text.Replace("Taskbar", "Dock").Replace("Barra de tarefas", "Dock");
            }
            return text;
        }

        public static string TransitionLabel(string id)
        {
            return T("trans." + MascotCore.NormalizeTransitionStyle(id));
        }

        public static string PopupThemeLabel(string id)
        {
            string norm = PetSettings.NormalizePopupTheme(id);
            if (norm == "auto") return T("menu.popup_theme.auto");
            return T("menu.skin." + norm);
        }

        static readonly Dictionary<string, string> En = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Tray & Context Menu
            { "app.tooltip", "AgyPet — Antigravity Companion" },
            { "menu.group.appearance", "Appearance" },
            { "menu.group.placement", "Placement & Motion" },
            { "menu.group.behavior", "Behavior & Display" },
            { "menu.group.system", "Preferences & Updates" },
            { "menu.skin", "Skin" },
            { "menu.skin.classic", "Classic (Official Antigravity Colors)" },
            { "menu.skin.classic.tray", "Skin: Classic (Official Colors)" },
            { "menu.skin.dark", "Dark Remake (Monochrome)" },
            { "menu.skin.dark.tray", "Skin: Dark Remake (Monochrome)" },
            { "menu.skin.light", "Light (Frost & Charcoal)" },
            { "menu.skin.light.tray", "Skin: Light (Frost & Charcoal)" },
            { "menu.skin.gemini", "Gemini (Sparkle Star)" },
            { "menu.skin.gemini.tray", "Skin: Gemini (Sparkle Star)" },
            { "menu.popup_theme", "Menu & Popup Theme" },
            { "menu.popup_theme.auto", "Automatic (Match Skin)" },
            { "menu.auto_gemini", "Auto-Switch to Gemini in Gemini App" },
            { "menu.headphones", "Headphones (Music Notes)" },
            { "menu.live_lyrics", "Live Lyrics (Edit-Style)" },
            { "menu.lyrics_folder", "Open Lyrics Folder" },
            { "menu.lyrics_reload", "Reload Lyric Packs" },
            { "menu.new_years_cap", "New Year's Cap" },
            { "menu.idle_snow", "Falling Snow" },
            { "menu.dark_eyes", "Classic Dark Eyes (White Glint)" },
            { "menu.transition", "Transition Animation" },
            { "menu.location", "Location When Away / Minimized" },
            { "menu.pin_taskbar", "Pin Above Taskbar (Stay in Place)" },
            { "menu.lock_pos", "Lock Position (Disable Dragging)" },
            { "menu.cli_location", "CLI Terminal Placement" },
            { "menu.autohide", "Auto-Hide" },
            { "menu.autohide.inactive", "Hide When Inactive (App & CLI Closed)" },
            { "menu.autohide.minimized", "Hide When Minimized" },
            { "menu.autohide.fullscreen", "Hide When Other App Is Fullscreen" },
            { "menu.size", "Size" },
            { "menu.size.prefix", "Size: {0}" },
            { "menu.size.smaller", "Smaller (-)" },
            { "menu.size.larger", "Larger (+)" },
            { "menu.size.reset", "Reset Default (100% · 4.2 px)" },
            { "menu.preview", "Preview Mood" },
            { "menu.preview.live", "Live Mode (Auto-react to Antigravity)" },
            { "menu.hover_card", "Show Hover Progress Card" },
            { "menu.progress_bubble", "Show Progress Chat Bubble" },
            { "menu.startup.win", "Start With Windows" },
            { "menu.startup.login", "Launch on Login" },
            { "menu.reset_pos", "Reset Position" },
            { "menu.reset_pos.window", "Reset / Snap Back Above Window" },
            { "menu.autoupdate", "Auto-Update from GitHub" },
            { "menu.check_updates", "Check for Updates" },
            { "menu.check_updates.status", "Check for Updates ({0})" },
            { "menu.install_update", "Install Update ({0})" },
            { "menu.walkthrough", "Setup Walkthrough..." },
            { "menu.feedback", "Send Feedback (GitHub Issue)..." },
            { "menu.credits", "Credits" },
            { "menu.credits.author", "Made by Yassin Ragab (yassinr.me)" },
            { "menu.credits.github", "GitHub: yvs1n/agypet" },
            { "menu.credits.agy", "For Antigravity, built with Antigravity" },
            { "menu.language", "Language" },
            { "lang.auto", "Auto (System)" },
            { "menu.restart", "Restart AgyPet" },
            { "menu.quit", "Quit AgyPet" },

            // Away locations
            { "away.top-right", "Top-Right" },
            { "away.top-left", "Top-Left" },
            { "away.bottom-right", "Bottom-Right (Above Taskbar)" },
            { "away.bottom-center", "Bottom-Middle (Above Taskbar)" },
            { "away.bottom-left", "Bottom-Left (Above Taskbar)" },
            { "away.taskbar-left", "Taskbar · Left" },
            { "away.taskbar-center", "Taskbar · Middle" },
            { "away.taskbar-right", "Taskbar · Right" },

            // CLI locations
            { "cli.bottom-right", "Bottom-Right (CLI Prompt)" },
            { "cli.bottom-center", "Bottom-Middle (Prompt Center)" },
            { "cli.bottom-left", "Bottom-Left (Above Prompt)" },
            { "cli.top-right", "Top-Right (Window Edge)" },
            { "cli.top-left", "Top-Left (Window Edge)" },
            { "cli.off", "Off (Corner / Taskbar Only)" },

            // Transitions
            { "trans.glide", "Smooth Glide (Default)" },
            { "trans.hop", "Arc Hop" },
            { "trans.swoop", "Sky Swoop" },
            { "trans.skip", "Playful Skips" },
            { "trans.dash", "Sonic Dash" },
            { "trans.warp", "Portal Warp" },
            { "trans.spring", "Spring Bounce" },
            { "trans.float", "Gentle Float" },
            { "trans.instant", "Snap (Instant)" },

            // Moods
            { "mood.Idle", "Idle" },
            { "mood.Sleeping", "Sleeping" },
            { "mood.Listening", "Listening" },
            { "mood.Thinking", "Thinking" },
            { "mood.Speaking", "Speaking" },
            { "mood.Typing", "Typing" },
            { "mood.Searching", "Searching" },
            { "mood.Reading", "Reading" },
            { "mood.Working", "Working" },
            { "mood.Terminal", "Terminal" },
            { "mood.Browsing", "Browsing" },
            { "mood.Delegating", "Delegating" },
            { "mood.Multitasking", "Multitasking" },
            { "mood.Background", "Background" },
            { "mood.Alert", "Alert" },
            { "mood.Question", "Question" },
            { "mood.Done", "Done" },
            { "mood.LowUsage", "Low Usage" },
            { "mood.QuotaExhausted", "Limit Reached" },
            { "mood.Error", "Error" },

            // Hover Card & Status
            { "status.ready", "At rest · Ready" },
            { "status.preview", "Preview · {0}" },
            { "status.progress.exact", "{0}% done · {1}% left" },
            { "status.progress.est", "~{0}% done · ~{1}% left (estimated)" },
            { "status.steps", "{0}/{1} steps" },
            { "status.sessions", "{0} active sessions" },
            { "status.sleep", "Extended quiet · Click to wake" },
            { "status.gemini_ready", "At rest · Gemini ready" },
            { "status.gemini_app", "Gemini Desktop App" },
            { "status.mini_chat", "Mini Chat Bar" },
            { "menu.reset_pinned", "Reset Pinned Position" },
            { "menu.snap_chatbox", "Snap Back Above Chatbox" },
            { "bubble.steps_header", "{0}/{1} steps · {2}" },
            { "bubble.all_done", "All done!" },
            { "bubble.pct_left", "{0}% left" },
            { "bubble.done_prefix", "Done: {0}" },
            { "bubble.done_of", "{0} of {1} done" },
            { "bubble.next_prefix", "Next: {0}" },
            { "bubble.step_left_1", "1 step left" },
            { "bubble.step_left_n", "{0} steps left" },
            { "bubble.checklist_complete", "Checklist complete!" },
            { "bubble.milestone_prefix", "Milestone: {0}" },

            // Onboarding Walkthrough
            { "ob.window_title", "Welcome to AgyPet" },
            { "ob.step_badge", "STEP {0} OF {1} · AGYPET SETUP" },
            { "ob.skip", "Skip" },
            { "ob.back", "Back" },
            { "ob.next", "Next →" },
            { "ob.finish", "Start Using AgyPet" },
            { "ob.step0.title", "Meet your Antigravity companion" },
            { "ob.step0.sub", "Pick your language, pixel art skin, and mascot size — preview live right above." },
            { "ob.section.language", "Language / Idioma" },
            { "ob.section.skin", "Mascot Skin" },
            { "ob.skin.classic.name", "Classic Official" },
            { "ob.skin.classic.desc", "Vibrant Antigravity four-color gradient arch" },
            { "ob.skin.dark.name", "Dark Remake" },
            { "ob.skin.dark.desc", "Sleek obsidian & graphite monochrome arch" },
            { "ob.skin.light.name", "Light Frost" },
            { "ob.skin.light.desc", "Crisp frosted silver-white arch with dark eyes" },
            { "ob.skin.gemini.name", "Gemini Sparkle" },
            { "ob.skin.gemini.desc", "Google Gemini 4-point pixel sparkle star" },
            { "ob.section.size", "Mascot Size · {0}" },
            { "ob.step1.title", "Choose where Agy rests" },
            { "ob.step1.sub", "Agy perches above your Antigravity chatbox while active, and glides to your chosen spot when away." },
            { "ob.section.away", "Location When Away / Minimized" },
            { "ob.section.cli", "CLI Terminal Placement (agy CLI)" },
            { "ob.section.trans", "Placement Transition Animation" },
            { "ob.toggle.pin.title", "Pin Above Taskbar" },
            { "ob.toggle.pin.desc", "Keep Agy resting right above your taskbar" },
            { "ob.toggle.lock.title", "Lock Position" },
            { "ob.toggle.lock.desc", "Prevent accidental dragging of the mascot" },
            { "ob.step2.title", "Customize reactions & behavior" },
            { "ob.step2.sub", "Tailor notifications, audio reactions, visibility, and startup preferences to match your workflow." },
            { "ob.toggle.hover.title", "Show Hover Status Card" },
            { "ob.toggle.hover.desc", "Display live task progress & model info when hovering Agy" },
            { "ob.toggle.bubble.title", "Show Progress Chat Bubble (When Away)" },
            { "ob.toggle.bubble.desc", "Pop up brief milestone bubbles when Antigravity finishes steps in the background" },
            { "ob.toggle.headphones.title", "Headphones (Music Notes)" },
            { "ob.toggle.headphones.desc", "Put headphones on Agy and float music notes when audio plays" },
            { "ob.toggle.fullscreen.title", "Hide in Fullscreen Apps" },
            { "ob.toggle.fullscreen.desc", "Automatically step aside during fullscreen videos or games" },
            { "ob.toggle.inactive.title", "Hide When Antigravity Is Inactive" },
            { "ob.toggle.inactive.desc", "Only appear while Antigravity is running" },
            { "ob.toggle.autogemini.title", "Auto-Switch to Gemini Skin in Gemini App" },
            { "ob.toggle.autogemini.desc", "Automatically wear the Gemini Sparkle skin when perched on the Gemini desktop app" },
            { "ob.toggle.startup.win.title", "Start With Windows" },
            { "ob.toggle.startup.login.title", "Launch on Login" },
            { "ob.toggle.startup.desc", "Launch AgyPet automatically when you sign in" },
            { "ob.toggle.autoupdate.title", "Auto-Update" },
            { "ob.toggle.autoupdate.desc", "Download and apply AgyPet updates automatically" },
            { "ob.step3.title", "You're all set!" },
            { "ob.step3.sub", "Agy is ready to perch above your Antigravity chats and react in real time." },
            { "ob.tip.title", "How to change settings anytime" },
            { "ob.tip.body", "• On Windows & Linux: Right-click the mascot (or click the system tray icon) to open all settings, skins, and previews.\n• On macOS: Use the monochrome AgyPet icon in your top Menu Bar to configure everything cleanly." },

            // Feedback Window
            { "fb.title", "Send AgyPet Feedback" },
            { "fb.header", "Send Feedback" },
            { "fb.sub", "Suggest a reaction, report a bug, or share ideas on GitHub." },
            { "fb.category", "Category" },
            { "fb.cat.bug", "Bug Report" },
            { "fb.cat.feature", "Feature Request" },
            { "fb.cat.reaction", "Reaction Idea" },
            { "fb.cat.general", "General Feedback" },
            { "fb.message", "Message" },
            { "fb.cancel", "Cancel" },
            { "fb.submit", "Open GitHub Issue" },
        };

        static readonly Dictionary<string, string> PtBr = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Tray & Context Menu
            { "app.tooltip", "AgyPet — Companheiro do Antigravity" },
            { "menu.group.appearance", "Aparência" },
            { "menu.group.placement", "Posição e Movimento" },
            { "menu.group.behavior", "Comportamento e Exibição" },
            { "menu.group.system", "Preferências e Atualizações" },
            { "menu.skin", "Visual (Skin)" },
            { "menu.skin.classic", "Clássico (Cores Oficiais do Antigravity)" },
            { "menu.skin.classic.tray", "Visual: Clássico (Cores Oficiais)" },
            { "menu.skin.dark", "Dark Remake (Monocromático)" },
            { "menu.skin.dark.tray", "Visual: Dark Remake (Monocromático)" },
            { "menu.skin.light", "Light Frost (Branco e Grafite)" },
            { "menu.skin.light.tray", "Visual: Light Frost (Branco e Grafite)" },
            { "menu.skin.gemini", "Gemini (Estrela Brilhante)" },
            { "menu.skin.gemini.tray", "Visual: Gemini (Estrela Brilhante)" },
            { "menu.popup_theme", "Tema de menus e pop-ups" },
            { "menu.popup_theme.auto", "Automático (Seguir skin)" },
            { "menu.auto_gemini", "Trocar automaticamente para Gemini no app Gemini" },
            { "menu.headphones", "Fones de ouvido (Notas musicais)" },
            { "menu.live_lyrics", "Letras ao vivo (Edit-Style)" },
            { "menu.lyrics_folder", "Abrir pasta de letras" },
            { "menu.lyrics_reload", "Recarregar pacotes de letras" },
            { "menu.new_years_cap", "Gorro de Ano Novo" },
            { "menu.idle_snow", "Neve caindo" },
            { "menu.dark_eyes", "Olhos escuros clássicos (Brilho branco)" },
            { "menu.transition", "Animação de transição" },
            { "menu.location", "Local quando ausente / minimizado" },
            { "menu.pin_taskbar", "Fixar acima da barra de tarefas" },
            { "menu.lock_pos", "Travar posição (Desativar arraste)" },
            { "menu.cli_location", "Posição no terminal CLI (agy)" },
            { "menu.autohide", "Ocultar automaticamente" },
            { "menu.autohide.inactive", "Ocultar quando inativo (App e CLI fechados)" },
            { "menu.autohide.minimized", "Ocultar quando minimizado" },
            { "menu.autohide.fullscreen", "Ocultar quando outro app estiver em tela cheia" },
            { "menu.size", "Tamanho" },
            { "menu.size.prefix", "Tamanho: {0}" },
            { "menu.size.smaller", "Menor (-)" },
            { "menu.size.larger", "Maior (+)" },
            { "menu.size.reset", "Restaurar padrão (100% · 4.2 px)" },
            { "menu.preview", "Pré-visualizar reação" },
            { "menu.preview.live", "Modo ao vivo (Reagir ao Antigravity)" },
            { "menu.hover_card", "Mostrar cartão de progresso ao passar o mouse" },
            { "menu.progress_bubble", "Mostrar balão de progresso" },
            { "menu.startup.win", "Iniciar com o Windows" },
            { "menu.startup.login", "Iniciar ao fazer login" },
            { "menu.reset_pos", "Redefinir posição" },
            { "menu.reset_pos.window", "Redefinir / Voltar para cima da janela" },
            { "menu.autoupdate", "Atualização automática pelo GitHub" },
            { "menu.check_updates", "Verificar atualizações" },
            { "menu.check_updates.status", "Verificar atualizações ({0})" },
            { "menu.install_update", "Instalar atualização ({0})" },
            { "menu.walkthrough", "Guia de configuração..." },
            { "menu.feedback", "Enviar feedback (GitHub Issue)..." },
            { "menu.credits", "Créditos" },
            { "menu.credits.author", "Feito por Yassin Ragab (yassinr.me)" },
            { "menu.credits.github", "GitHub: yvs1n/agypet" },
            { "menu.credits.agy", "Para o Antigravity, feito com o Antigravity" },
            { "menu.language", "Idioma" },
            { "lang.auto", "Automático (Sistema)" },
            { "menu.restart", "Reiniciar AgyPet" },
            { "menu.quit", "Sair do AgyPet" },

            // Away locations
            { "away.top-right", "Superior direito" },
            { "away.top-left", "Superior esquerdo" },
            { "away.bottom-right", "Inferior direito (Acima da Barra de tarefas)" },
            { "away.bottom-center", "Inferior central (Acima da Barra de tarefas)" },
            { "away.bottom-left", "Inferior esquerdo (Acima da Barra de tarefas)" },
            { "away.taskbar-left", "Barra de tarefas · Esquerda" },
            { "away.taskbar-center", "Barra de tarefas · Centro" },
            { "away.taskbar-right", "Barra de tarefas · Direita" },

            // CLI locations
            { "cli.bottom-right", "Inferior direito (Prompt CLI)" },
            { "cli.bottom-center", "Inferior central (Centro do Prompt)" },
            { "cli.bottom-left", "Inferior esquerdo (Acima do Prompt)" },
            { "cli.top-right", "Superior direito (Borda da janela)" },
            { "cli.top-left", "Superior esquerdo (Borda da janela)" },
            { "cli.off", "Desativado (Apenas canto / Barra de tarefas)" },

            // Transitions
            { "trans.glide", "Deslize suave (Padrão)" },
            { "trans.hop", "Pulo em arco" },
            { "trans.swoop", "Voo em curva" },
            { "trans.skip", "Saltos divertidos" },
            { "trans.dash", "Arrancada veloz" },
            { "trans.warp", "Teleporte" },
            { "trans.spring", "Mola elástica" },
            { "trans.float", "Flutuação suave" },
            { "trans.instant", "Instantâneo" },

            // Moods
            { "mood.Idle", "Em espera" },
            { "mood.Sleeping", "Dormindo" },
            { "mood.Listening", "Ouvindo" },
            { "mood.Thinking", "Pensando" },
            { "mood.Speaking", "Falando" },
            { "mood.Typing", "Digitando" },
            { "mood.Searching", "Pesquisando" },
            { "mood.Reading", "Lendo" },
            { "mood.Working", "Trabalhando" },
            { "mood.Terminal", "Terminal" },
            { "mood.Browsing", "Navegando" },
            { "mood.Delegating", "Delegando" },
            { "mood.Multitasking", "Multitarefa" },
            { "mood.Background", "Em segundo plano" },
            { "mood.Alert", "Alerta" },
            { "mood.Question", "Pergunta" },
            { "mood.Done", "Concluído" },
            { "mood.LowUsage", "Uso baixo" },
            { "mood.QuotaExhausted", "Limite atingido" },
            { "mood.Error", "Erro" },

            // Hover Card & Status
            { "status.ready", "Em repouso · Pronto" },
            { "status.preview", "Prévia · {0}" },
            { "status.progress.exact", "{0}% concluído · {1}% restante" },
            { "status.progress.est", "~{0}% concluído · ~{1}% restante (estimado)" },
            { "status.steps", "{0}/{1} etapas" },
            { "status.sessions", "{0} sessões ativas" },
            { "status.sleep", "Inativo · Clique para acordar" },
            { "status.gemini_ready", "Em repouso · Gemini pronto" },
            { "status.gemini_app", "App Google Gemini" },
            { "status.mini_chat", "Mini barra de chat" },
            { "menu.reset_pinned", "Redefinir posição fixada" },
            { "menu.snap_chatbox", "Voltar para cima do chat" },
            { "bubble.steps_header", "{0}/{1} etapas · {2}" },
            { "bubble.all_done", "Tudo concluído!" },
            { "bubble.pct_left", "{0}% restante" },
            { "bubble.done_prefix", "Feito: {0}" },
            { "bubble.done_of", "{0} de {1} concluídas" },
            { "bubble.next_prefix", "Próximo: {0}" },
            { "bubble.step_left_1", "1 etapa restante" },
            { "bubble.step_left_n", "{0} etapas restantes" },
            { "bubble.checklist_complete", "Lista concluída!" },
            { "bubble.milestone_prefix", "Marco: {0}" },

            // Onboarding Walkthrough
            { "ob.window_title", "Bem-vindo ao AgyPet" },
            { "ob.step_badge", "ETAPA {0} DE {1} · CONFIGURAÇÃO DO AGYPET" },
            { "ob.skip", "Pular" },
            { "ob.back", "Voltar" },
            { "ob.next", "Próximo →" },
            { "ob.finish", "Começar a usar o AgyPet" },
            { "ob.step0.title", "Conheça seu companheiro do Antigravity" },
            { "ob.step0.sub", "Escolha o idioma, o visual em pixel art e o tamanho do mascote — veja a prévia acima." },
            { "ob.section.language", "Idioma / Language" },
            { "ob.section.skin", "Visual do mascote" },
            { "ob.skin.classic.name", "Clássico Oficial" },
            { "ob.skin.classic.desc", "Arco vibrante com as quatro cores oficiais do Antigravity" },
            { "ob.skin.dark.name", "Dark Remake" },
            { "ob.skin.dark.desc", "Arco monocromático em obsidiana e grafite" },
            { "ob.skin.light.name", "Light Frost" },
            { "ob.skin.light.desc", "Arco branco fosco com olhos escuros" },
            { "ob.skin.gemini.name", "Gemini Sparkle" },
            { "ob.skin.gemini.desc", "Estrela pixel art de 4 pontas do Google Gemini" },
            { "ob.section.size", "Tamanho do mascote · {0}" },
            { "ob.step1.title", "Escolha onde o Agy descansa" },
            { "ob.step1.sub", "O Agy fica sobre a caixa de chat do Antigravity quando ativo e desliza para o local escolhido quando você muda de janela." },
            { "ob.section.away", "Local quando ausente / minimizado" },
            { "ob.section.cli", "Posição no terminal CLI (agy CLI)" },
            { "ob.section.trans", "Animação de transição" },
            { "ob.toggle.pin.title", "Fixar acima da barra de tarefas" },
            { "ob.toggle.pin.desc", "Mantém o Agy descansando logo acima da barra de tarefas" },
            { "ob.toggle.lock.title", "Travar posição" },
            { "ob.toggle.lock.desc", "Impede que o mascote seja arrastado por acidente" },
            { "ob.step2.title", "Personalize reações e comportamento" },
            { "ob.step2.sub", "Ajuste notificações, reações de áudio, visibilidade e inicialização conforme seu fluxo de trabalho." },
            { "ob.toggle.hover.title", "Mostrar cartão de status ao passar o mouse" },
            { "ob.toggle.hover.desc", "Exibe progresso das tarefas e informações do modelo ao passar o mouse sobre o Agy" },
            { "ob.toggle.bubble.title", "Mostrar balão de progresso (Quando ausente)" },
            { "ob.toggle.bubble.desc", "Exibe pequenos balões quando o Antigravity conclui etapas em segundo plano" },
            { "ob.toggle.headphones.title", "Fones de ouvido (Notas musicais)" },
            { "ob.toggle.headphones.desc", "Coloca fones no Agy e mostra notas musicais quando há áudio tocando" },
            { "ob.toggle.fullscreen.title", "Ocultar em apps em tela cheia" },
            { "ob.toggle.fullscreen.desc", "Sai de cena automaticamente durante vídeos ou jogos em tela cheia" },
            { "ob.toggle.inactive.title", "Ocultar quando o Antigravity estiver inativo" },
            { "ob.toggle.inactive.desc", "Aparece apenas enquanto o Antigravity estiver em execução" },
            { "ob.toggle.autogemini.title", "Trocar automaticamente para o visual Gemini no app Gemini" },
            { "ob.toggle.autogemini.desc", "Usa automaticamente o visual Gemini Sparkle quando estiver no app Google Gemini" },
            { "ob.toggle.startup.win.title", "Iniciar com o Windows" },
            { "ob.toggle.startup.login.title", "Iniciar ao fazer login" },
            { "ob.toggle.startup.desc", "Abre o AgyPet automaticamente quando você entra no sistema" },
            { "ob.toggle.autoupdate.title", "Atualização automática" },
            { "ob.toggle.autoupdate.desc", "Baixa e aplica atualizações do AgyPet automaticamente" },
            { "ob.step3.title", "Tudo pronto!" },
            { "ob.step3.sub", "O Agy está pronto para ficar sobre seus chats do Antigravity e reagir em tempo real." },
            { "ob.tip.title", "Como alterar configurações a qualquer momento" },
            { "ob.tip.body", "• No Windows e Linux: clique com o botão direito no mascote (ou no ícone da bandeja do sistema) para abrir todas as configurações, visuais e prévias.\n• No macOS: use o ícone monocromático do AgyPet na barra de menus superior para configurar tudo." },

            // Feedback Window
            { "fb.title", "Enviar feedback do AgyPet" },
            { "fb.header", "Enviar feedback" },
            { "fb.sub", "Sugira uma reação, relate um bug ou compartilhe ideias no GitHub." },
            { "fb.category", "Categoria" },
            { "fb.cat.bug", "Relato de bug" },
            { "fb.cat.feature", "Sugestão de recurso" },
            { "fb.cat.reaction", "Ideia de reação" },
            { "fb.cat.general", "Feedback geral" },
            { "fb.message", "Mensagem" },
            { "fb.cancel", "Cancelar" },
            { "fb.submit", "Abrir issue no GitHub" },
        };
    }
}
