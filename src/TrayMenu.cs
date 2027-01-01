using System;
using System.Drawing;
using System.Windows.Forms;

namespace AgyPet
{
    class TrayMenu : IDisposable
    {
        readonly NotifyIcon icon;
        readonly PetWindow window;
        readonly PetSettings settings;
        readonly Updater updater;
        ToolStripMenuItem skinClassicItem;
        ToolStripMenuItem skinDarkItem;
        ToolStripMenuItem skinLightItem;
        ToolStripMenuItem skinGeminiItem;
        ToolStripMenuItem popupThemeMenu;
        ToolStripMenuItem autoGeminiSkinItem;
        ToolStripMenuItem updateItem;
        ToolStripMenuItem headphonesItem;
        ToolStripMenuItem liveLyricsItem;
        ToolStripMenuItem lyricsSourceItem;
        ToolStripMenuItem newYearsCapItem;
        ToolStripMenuItem idleSnowItem;
        ToolStripMenuItem darkEyesItem;
        ToolStripMenuItem locationMenu;
        ToolStripMenuItem transitionMenu;
        ToolStripMenuItem pinAboveTaskbarItem;
        ToolStripMenuItem lockPositionItem;
        ToolStripMenuItem cliLocationMenu;
        ToolStripMenuItem hideInactiveItem;
        ToolStripMenuItem hideMinimizedItem;
        ToolStripMenuItem hideFullscreenItem;
        ToolStripMenuItem progressBubbleItem;
        ToolStripMenuItem languageMenu;
        TrackBar traySizeTrack;
        Label traySizeLabel;
        Panel traySizePanel;
        ContextMenuStrip menu;

        public TrayMenu(PetWindow window, PetSettings settings, Updater updater)
        {
            this.window = window;
            this.settings = settings;
            this.updater = updater;

            menu = BuildMenu();
            ApplyTrayTheme();
            HookMenuEvents(menu);

            icon = new NotifyIcon
            {
                Text = L.T("app.tooltip"),
                Icon = CreateTrayIcon(),
                Visible = true,
                ContextMenuStrip = menu,
            };
            icon.DoubleClick += (s, e) => window.Dispatcher.BeginInvoke(new Action(window.ResetPosition));
            if (updater != null) updater.Changed += () => window.Dispatcher.BeginInvoke(new Action(RefreshUpdateLabel));
            window.LanguageChanged += () => window.Dispatcher.BeginInvoke(new Action(RebuildForLanguage));
        }

        void HookMenuEvents(ContextMenuStrip target)
        {
            target.Opening += (s, e) => window.Dispatcher.BeginInvoke(new Action(() =>
            {
                window.SetExternalMenuOpen(true);
                RefreshUpdateLabel();
                RefreshCornerChecks();
            }));
            target.Closed += (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetExternalMenuOpen(false)));
        }

        void RebuildForLanguage()
        {
            var old = menu;
            menu = BuildMenu();
            ApplyTrayTheme();
            HookMenuEvents(menu);
            if (icon != null)
            {
                icon.Text = L.T("app.tooltip");
                icon.ContextMenuStrip = menu;
            }
            if (old != null) old.Dispose();
        }

        void RefreshUpdateLabel()
        {
            if (updateItem == null || updater == null) return;
            updateItem.Text = updater.UpdateReady
                ? L.F("menu.install_update", updater.ReadyTag)
                : L.F("menu.check_updates.status", updater.Status);
        }

        void RefreshCornerChecks()
        {
            if (locationMenu != null)
            {
                bool custom = settings.HasCustomFreePos;
                foreach (ToolStripItem item in locationMenu.DropDownItems)
                {
                    var mi = item as ToolStripMenuItem;
                    if (mi != null && mi.Tag is string)
                        mi.Checked = !custom && settings.MinimizedCorner == (string)mi.Tag;
                }
            }
            if (cliLocationMenu != null)
            {
                foreach (ToolStripItem item in cliLocationMenu.DropDownItems)
                {
                    var mi = item as ToolStripMenuItem;
                    if (mi != null && mi.Tag is string)
                        mi.Checked = settings.CliPlacement == (string)mi.Tag;
                }
            }
            if (transitionMenu != null)
            {
                foreach (ToolStripItem item in transitionMenu.DropDownItems)
                {
                    var mi = item as ToolStripMenuItem;
                    if (mi != null && mi.Tag is string)
                        mi.Checked = settings.TransitionStyle == (string)mi.Tag;
                }
            }
            if (autoGeminiSkinItem != null)
                autoGeminiSkinItem.Checked = settings.AutoGeminiSkin;
            if (hideInactiveItem != null)
                hideInactiveItem.Checked = settings.HideWhenInactive;
            if (hideMinimizedItem != null)
                hideMinimizedItem.Checked = settings.HideWhenMinimized;
            if (hideFullscreenItem != null)
                hideFullscreenItem.Checked = settings.HideInFullscreen;
            if (pinAboveTaskbarItem != null)
                pinAboveTaskbarItem.Checked = settings.PinAboveTaskbar;
            if (lockPositionItem != null)
                lockPositionItem.Checked = settings.LockPosition;
            if (progressBubbleItem != null)
                progressBubbleItem.Checked = settings.ShowProgressBubble;
            if (headphonesItem != null)
                headphonesItem.Checked = settings.Headphones;
            if (liveLyricsItem != null)
                liveLyricsItem.Checked = settings.LiveLyrics;
            if (lyricsSourceItem != null)
                lyricsSourceItem.Text = window.GetLyricsStatusSummary();
            if (newYearsCapItem != null)
                newYearsCapItem.Checked = settings.NewYearsCap;
            if (idleSnowItem != null)
                idleSnowItem.Checked = settings.IdleSnow;
            if (darkEyesItem != null)
                darkEyesItem.Checked = settings.DarkEyes;
            string activeSkin = Mascot.NormalizeSkin(window.EffectiveSkin);
            if (skinClassicItem != null) skinClassicItem.Checked = activeSkin == Mascot.ClassicSkin;
            if (skinDarkItem != null) skinDarkItem.Checked = activeSkin == Mascot.DarkSkin;
            if (skinLightItem != null) skinLightItem.Checked = activeSkin == Mascot.LightSkin;
            if (skinGeminiItem != null) skinGeminiItem.Checked = activeSkin == Mascot.GeminiSkin;
            if (popupThemeMenu != null)
            {
                string curTheme = PetSettings.NormalizePopupTheme(settings.PopupTheme);
                foreach (ToolStripItem item in popupThemeMenu.DropDownItems)
                {
                    var mi = item as ToolStripMenuItem;
                    if (mi != null && mi.Tag is string)
                        mi.Checked = curTheme == (string)mi.Tag;
                }
            }
            ApplyTrayTheme();
            if (traySizeTrack != null)
            {
                int val = Math.Max(traySizeTrack.Minimum, Math.Min(traySizeTrack.Maximum, (int)Math.Round(settings.PixelSize * 10.0)));
                if (traySizeTrack.Value != val) traySizeTrack.Value = val;
            }
            if (traySizeLabel != null)
                traySizeLabel.Text = L.F("menu.size.prefix", PetSettings.FormatSizeLabel(settings.PixelSize));
            if (languageMenu != null)
            {
                foreach (ToolStripItem item in languageMenu.DropDownItems)
                {
                    var mi = item as ToolStripMenuItem;
                    if (mi != null && mi.Tag is string)
                        mi.Checked = settings.Language == (string)mi.Tag;
                }
            }
        }

        void ApplyTrayTheme()
        {
            if (menu == null) return;
            string skin = Mascot.NormalizeSkin(window.EffectivePopupTheme);
            var ct = new SkinnedColorTable(skin);
            menu.Renderer = new ToolStripProfessionalRenderer(ct) { RoundedEdges = true };
            menu.ForeColor = ct.TextColor;
            menu.BackColor = ct.MenuBg;
            ApplyForeColors(menu.Items, ct.TextColor, ct.MenuBg);
            if (traySizePanel != null) { traySizePanel.BackColor = ct.MenuBg; traySizePanel.ForeColor = ct.TextColor; }
            if (traySizeLabel != null) { traySizeLabel.BackColor = ct.MenuBg; traySizeLabel.ForeColor = ct.TextColor; }
            if (traySizeTrack != null) { traySizeTrack.BackColor = ct.MenuBg; }
        }

        static void ApplyForeColors(ToolStripItemCollection items, Color fg, Color bg)
        {
            foreach (ToolStripItem it in items)
            {
                it.ForeColor = fg;
                var mi = it as ToolStripMenuItem;
                if (mi != null && mi.HasDropDownItems)
                {
                    mi.DropDown.BackColor = bg;
                    mi.DropDown.ForeColor = fg;
                    ApplyForeColors(mi.DropDownItems, fg, bg);
                }
            }
        }

        sealed class SkinnedColorTable : ProfessionalColorTable
        {
            public readonly Color MenuBg, HoverBg, BorderCol, TextColor;
            public SkinnedColorTable(string skin)
            {
                if (skin == Mascot.DarkSkin)
                {
                    MenuBg = Color.FromArgb(0x20, 0x24, 0x2E);
                    HoverBg = Color.FromArgb(0x30, 0x36, 0x45);
                    BorderCol = Color.FromArgb(0x45, 0x4D, 0x5E);
                    TextColor = Color.FromArgb(0xF1, 0xF3, 0xF7);
                }
                else if (skin == Mascot.LightSkin)
                {
                    MenuBg = Color.FromArgb(0xF6, 0xF8, 0xFB);
                    HoverBg = Color.FromArgb(0xE6, 0xEC, 0xF5);
                    BorderCol = Color.FromArgb(0xD0, 0xD7, 0xE2);
                    TextColor = Color.FromArgb(0x20, 0x21, 0x24);
                }
                else
                {
                    MenuBg = Color.FromArgb(0x07, 0x07, 0x08);
                    HoverBg = Color.FromArgb(0x1D, 0x22, 0x2E);
                    BorderCol = Color.FromArgb(0x34, 0x3A, 0x4A);
                    TextColor = Color.FromArgb(0xF8, 0xFA, 0xFC);
                }
            }
            public override Color ToolStripDropDownBackground { get { return MenuBg; } }
            public override Color MenuBorder { get { return BorderCol; } }
            public override Color MenuItemBorder { get { return HoverBg; } }
            public override Color MenuItemSelected { get { return HoverBg; } }
            public override Color MenuItemSelectedGradientBegin { get { return HoverBg; } }
            public override Color MenuItemSelectedGradientEnd { get { return HoverBg; } }
            public override Color ImageMarginGradientBegin { get { return MenuBg; } }
            public override Color ImageMarginGradientMiddle { get { return MenuBg; } }
            public override Color ImageMarginGradientEnd { get { return MenuBg; } }
            public override Color SeparatorDark { get { return BorderCol; } }
            public override Color SeparatorLight { get { return MenuBg; } }
            public override Color CheckBackground { get { return HoverBg; } }
            public override Color CheckSelectedBackground { get { return HoverBg; } }
        }

        ContextMenuStrip BuildMenu()
        {
            var menu = new ContextMenuStrip { Font = ThemeFonts.CreateWinFormsFont(9.5f) };

            // 1. Appearance (Skin, Size, Headphones)
            var appearanceMenu = new ToolStripMenuItem(L.T("menu.group.appearance"));
            var skinMenu = new ToolStripMenuItem(L.T("menu.skin"));
            skinClassicItem = new ToolStripMenuItem(L.T("menu.skin.classic"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.ApplySkin(Mascot.ClassicSkin))));
            skinDarkItem = new ToolStripMenuItem(L.T("menu.skin.dark"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.ApplySkin(Mascot.DarkSkin))));
            skinLightItem = new ToolStripMenuItem(L.T("menu.skin.light"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.ApplySkin(Mascot.LightSkin))));
            skinGeminiItem = new ToolStripMenuItem(L.T("menu.skin.gemini"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.ApplySkin(Mascot.GeminiSkin))));
            skinMenu.DropDownItems.AddRange(new ToolStripItem[] { skinClassicItem, skinDarkItem, skinLightItem, skinGeminiItem, new ToolStripSeparator() });
            autoGeminiSkinItem = new ToolStripMenuItem(L.T("menu.auto_gemini"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetAutoGeminiSkin(!settings.AutoGeminiSkin))));
            skinMenu.DropDownItems.Add(autoGeminiSkinItem);
            appearanceMenu.DropDownItems.Add(skinMenu);

            popupThemeMenu = new ToolStripMenuItem(L.T("menu.popup_theme"));
            bool addedThemeSep = false;
            foreach (var opt in PetSettings.PopupThemeOptions)
            {
                if (!addedThemeSep && opt.Id != "auto")
                {
                    popupThemeMenu.DropDownItems.Add(new ToolStripSeparator());
                    addedThemeSep = true;
                }
                string id = opt.Id;
                var ti = new ToolStripMenuItem(L.PopupThemeLabel(id), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetPopupTheme(id))))
                {
                    Tag = id,
                    Checked = PetSettings.NormalizePopupTheme(settings.PopupTheme) == id,
                };
                popupThemeMenu.DropDownItems.Add(ti);
            }
            appearanceMenu.DropDownItems.Add(popupThemeMenu);

            var sizeMenu = new ToolStripMenuItem(L.T("menu.size"));
            traySizePanel = new Panel { Width = 185, Height = 56, Padding = new Padding(8, 6, 8, 4) };
            traySizeLabel = new Label
            {
                Text = L.F("menu.size.prefix", PetSettings.FormatSizeLabel(settings.PixelSize)),
                AutoSize = false,
                Dock = DockStyle.Top,
                Height = 18,
            };
            traySizeTrack = new TrackBar
            {
                Minimum = (int)Math.Round(PetSettings.MinPixelSize * 10.0),
                Maximum = (int)Math.Round(PetSettings.MaxPixelSize * 10.0),
                Value = Math.Max(24, Math.Min(72, (int)Math.Round(settings.PixelSize * 10.0))),
                TickFrequency = 6,
                SmallChange = 1,
                LargeChange = 4,
                Dock = DockStyle.Top,
                AutoSize = false,
                Height = 28,
            };
            traySizeTrack.Scroll += (s, e) =>
            {
                double next = traySizeTrack.Value / 10.0;
                traySizeLabel.Text = L.F("menu.size.prefix", PetSettings.FormatSizeLabel(next));
                window.Dispatcher.BeginInvoke(new Action(() => window.ApplyPixelSize(next, false)));
            };
            traySizeTrack.MouseUp += (s, e) =>
            {
                double next = traySizeTrack.Value / 10.0;
                window.Dispatcher.BeginInvoke(new Action(() => window.ApplyPixelSize(next, true)));
            };
            traySizePanel.Controls.Add(traySizeTrack);
            traySizePanel.Controls.Add(traySizeLabel);
            sizeMenu.DropDownItems.Add(new ToolStripControlHost(traySizePanel));
            sizeMenu.DropDownItems.Add(L.T("menu.size.reset"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.ApplyPixelSize(PetSettings.DefaultPixelSize, true))));
            appearanceMenu.DropDownItems.Add(sizeMenu);
            appearanceMenu.DropDownItems.Add(new ToolStripSeparator());
            headphonesItem = new ToolStripMenuItem(L.T("menu.headphones"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetHeadphones(!settings.Headphones))));
            appearanceMenu.DropDownItems.Add(headphonesItem);
            liveLyricsItem = new ToolStripMenuItem(L.T("menu.live_lyrics"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetLiveLyrics(!settings.LiveLyrics))));
            appearanceMenu.DropDownItems.Add(liveLyricsItem);
            lyricsSourceItem = new ToolStripMenuItem(window.GetLyricsStatusSummary()) { Enabled = false };
            appearanceMenu.DropDownItems.Add(lyricsSourceItem);
            appearanceMenu.DropDownItems.Add(new ToolStripMenuItem(L.T("menu.lyrics_folder"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(window.OpenLyricsFolder))));
            appearanceMenu.DropDownItems.Add(new ToolStripMenuItem(L.T("menu.lyrics_reload"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(window.ReloadLyricPacks))));
            newYearsCapItem = new ToolStripMenuItem(L.T("menu.new_years_cap"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetNewYearsCap(!settings.NewYearsCap))));
            appearanceMenu.DropDownItems.Add(newYearsCapItem);
            idleSnowItem = new ToolStripMenuItem(L.T("menu.idle_snow"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetIdleSnow(!settings.IdleSnow))));
            appearanceMenu.DropDownItems.Add(idleSnowItem);
            darkEyesItem = new ToolStripMenuItem(L.T("menu.dark_eyes"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetDarkEyes(!settings.DarkEyes))));
            appearanceMenu.DropDownItems.Add(darkEyesItem);
            menu.Items.Add(appearanceMenu);

            // 2. Placement & Motion
            var placementMenu = new ToolStripMenuItem(L.T("menu.group.placement"));
            locationMenu = new ToolStripMenuItem(L.T("menu.location"));
            bool addedSep = false;
            foreach (var opt in PetSettings.AwayLocations)
            {
                if (!addedSep && opt.Id.StartsWith("taskbar-", StringComparison.Ordinal))
                {
                    locationMenu.DropDownItems.Add(new ToolStripSeparator());
                    addedSep = true;
                }
                string value = opt.Id;
                var mi = new ToolStripMenuItem(L.AwayLocationLabel(value, false), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetMinimizedCorner(value))))
                {
                    Tag = value
                };
                locationMenu.DropDownItems.Add(mi);
            }
            placementMenu.DropDownItems.Add(locationMenu);

            cliLocationMenu = new ToolStripMenuItem(L.T("menu.cli_location"));
            foreach (var opt in PetSettings.CliLocations)
            {
                string value = opt.Id;
                var mi = new ToolStripMenuItem(L.CliLocationLabel(value, false), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetCliPlacement(value))))
                {
                    Tag = value
                };
                cliLocationMenu.DropDownItems.Add(mi);
            }
            placementMenu.DropDownItems.Add(cliLocationMenu);

            transitionMenu = new ToolStripMenuItem(L.T("menu.transition"));
            foreach (var opt in PetSettings.TransitionOptions)
            {
                string value = opt.Id;
                var mi = new ToolStripMenuItem(L.TransitionLabel(value), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetTransitionStyle(value))))
                {
                    Tag = value
                };
                transitionMenu.DropDownItems.Add(mi);
            }
            placementMenu.DropDownItems.Add(transitionMenu);
            placementMenu.DropDownItems.Add(new ToolStripSeparator());
            pinAboveTaskbarItem = new ToolStripMenuItem(L.T("menu.pin_taskbar"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetPinAboveTaskbar(!settings.PinAboveTaskbar))));
            lockPositionItem = new ToolStripMenuItem(L.T("menu.lock_pos"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetLockPosition(!settings.LockPosition))));
            placementMenu.DropDownItems.Add(pinAboveTaskbarItem);
            placementMenu.DropDownItems.Add(lockPositionItem);
            placementMenu.DropDownItems.Add(L.T("menu.reset_pos"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(window.ResetPosition)));
            menu.Items.Add(placementMenu);

            // 3. Behavior & Display
            var behaviorMenu = new ToolStripMenuItem(L.T("menu.group.behavior"));
            var autoHideMenu = new ToolStripMenuItem(L.T("menu.autohide"));
            hideInactiveItem = new ToolStripMenuItem(L.T("menu.autohide.inactive"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetHideWhenInactive(!settings.HideWhenInactive))));
            hideMinimizedItem = new ToolStripMenuItem(L.T("menu.autohide.minimized"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetHideWhenMinimized(!settings.HideWhenMinimized))));
            hideFullscreenItem = new ToolStripMenuItem(L.T("menu.autohide.fullscreen"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetHideInFullscreen(!settings.HideInFullscreen))));
            autoHideMenu.DropDownItems.AddRange(new ToolStripItem[] { hideInactiveItem, hideMinimizedItem, hideFullscreenItem });
            behaviorMenu.DropDownItems.Add(autoHideMenu);
            behaviorMenu.DropDownItems.Add(new ToolStripSeparator());
            progressBubbleItem = new ToolStripMenuItem(L.T("menu.progress_bubble"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetShowProgressBubble(!settings.ShowProgressBubble))));
            behaviorMenu.DropDownItems.Add(progressBubbleItem);
            menu.Items.Add(behaviorMenu);

            // 4. Preferences & Updates
            var systemMenu = new ToolStripMenuItem(L.T("menu.group.system"));
            languageMenu = new ToolStripMenuItem(L.T("menu.language"));
            foreach (var opt in L.LanguageOptions)
            {
                string code = opt.Id;
                var mi = new ToolStripMenuItem(L.LanguageOptionLabel(code), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => window.SetLanguage(code))))
                {
                    Tag = code,
                    Checked = settings.Language == code
                };
                languageMenu.DropDownItems.Add(mi);
            }
            systemMenu.DropDownItems.Add(languageMenu);
            systemMenu.DropDownItems.Add(new ToolStripSeparator());
            updateItem = new ToolStripMenuItem(L.T("menu.check_updates"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => { if (updater != null) updater.CheckNow(); })));
            RefreshUpdateLabel();
            systemMenu.DropDownItems.Add(updateItem);
            menu.Items.Add(systemMenu);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(L.T("menu.walkthrough"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(window.OpenOnboardingWalkthrough)));
            menu.Items.Add(L.T("menu.feedback"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => FeedbackWindow.ShowDialogOnce(window.EffectivePopupTheme, settings.Size))));

            var creditsMenu = new ToolStripMenuItem(L.T("menu.credits"));
            creditsMenu.DropDownItems.Add(L.T("menu.credits.author"), null, (s, e) => PetWindow.OpenUrl("https://yassinr.me"));
            creditsMenu.DropDownItems.Add(L.T("menu.credits.github"), null, (s, e) => PetWindow.OpenUrl("https://github.com/yvs1n/agypet"));
            creditsMenu.DropDownItems.Add(L.T("menu.credits.agy"), null, (s, e) => PetWindow.OpenUrl("https://antigravity.google"));
            menu.Items.Add(creditsMenu);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(L.T("menu.restart"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(Program.RestartApplication)));
            menu.Items.Add(L.T("menu.quit"), null, (s, e) => window.Dispatcher.BeginInvoke(new Action(() => System.Windows.Application.Current.Shutdown())));
            return menu;
        }

        static Icon CreateTrayIcon()
        {
            using (var bmp = new Bitmap(16, 16))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                string[] mask =
                {
                    "......####......",
                    ".....######.....",
                    "....########....",
                    "....########....",
                    "...##########...",
                    "...##########...",
                    "..############..",
                    "..############..",
                    "..###......###..",
                    "..##........##..",
                    ".###........###.",
                    ".##..........##.",
                    "##............##",
                    "#..............#"
                };
                for (int r = 0; r < mask.Length; r++)
                {
                    for (int c = 0; c < 16; c++)
                    {
                        if (mask[r][c] != '#') continue;
                        Color col;
                        if (r <= 2) col = c < 7 ? Color.FromArgb(0xF8, 0xC6, 0x18) : (c < 10 ? Color.FromArgb(0xFA, 0x74, 0x20) : Color.FromArgb(0xEF, 0x44, 0x3A));
                        else if (r <= 6 && c < 7) col = Color.FromArgb(0x4E, 0xC4, 0x46);
                        else if (r <= 6 && c >= 9) col = Color.FromArgb(0x7B, 0x61, 0xEC);
                        else col = Color.FromArgb(0x1E, 0x78, 0xFF);
                        bmp.SetPixel(c, r + 1, col);
                    }
                }
                bmp.SetPixel(5, 6, Color.FromArgb(0x0B, 0x12, 0x20));
                bmp.SetPixel(10, 6, Color.FromArgb(0x0B, 0x12, 0x20));
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        public void Dispose()
        {
            if (icon != null)
            {
                icon.Visible = false;
                icon.Dispose();
            }
        }
    }
}
