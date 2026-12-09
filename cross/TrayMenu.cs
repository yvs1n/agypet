using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace AgyPet
{
    // Native OS Menu Bar / System Tray integration via Avalonia TrayIcon + NativeMenu
    // (macOS Menu Bar NSStatusItem + Linux StatusNotifierItem / AppIndicator).
    class TrayMenu : IDisposable
    {
        readonly TrayIcon icon;
        readonly PetWindow window;
        readonly PetSettings settings;
        readonly Updater updater;

        NativeMenuItem skinClassicItem, skinDarkItem, skinLightItem, skinGeminiItem, autoGeminiSkinItem, headphonesItem, newYearsCapItem, idleSnowItem, darkEyesItem;
        static readonly double[] TraySizeSteps = { 2.5, 3.2, 3.7, 4.2, 4.7, 5.2, 6.0, 7.0 };
        readonly List<NativeMenuItem> sizeStepItems = new List<NativeMenuItem>();
        readonly List<KeyValuePair<MascotMood, NativeMenuItem>> previewMoodItems = new List<KeyValuePair<MascotMood, NativeMenuItem>>();
        NativeMenuItem pinAboveTaskbarItem, lockPosItem, hoverCardItem, progressBubbleItem, startupItem, autoUpdateItem;
        NativeMenuItem hideInactiveItem, hideMinimizedItem, hideFullscreenItem, liveModeItem, resetItem, updateItem;
        NativeMenu cornerMenu, cliMenu, transitionMenu, previewMenu, popupThemeMenu;
        bool disposed;

        static string PlatformLabel(string label)
        {
            return OperatingSystem.IsMacOS() ? label.Replace("Taskbar", "Dock").Replace("Barra de tarefas", "Dock") : label;
        }

        public TrayMenu(PetWindow window, PetSettings settings, Updater updater)
        {
            this.window = window;
            this.settings = settings;
            this.updater = updater;

            var menu = BuildNativeMenu();
            icon = new TrayIcon
            {
                ToolTipText = L.T("app.tooltip"),
                Menu = menu,
                IsVisible = true,
            };
            if (OperatingSystem.IsMacOS())
                MacOSProperties.SetIsTemplateIcon(icon, true);
            icon.Icon = OperatingSystem.IsMacOS() ? PetTheme.CreateMacMenuBarIcon() : PetTheme.CreateMascotWindowIcon();

            if (Application.Current != null)
            {
                var icons = TrayIcon.GetIcons(Application.Current);
                if (icons == null)
                    TrayIcon.SetIcons(Application.Current, new TrayIcons { icon });
                else if (!icons.Contains(icon))
                    icons.Add(icon);
            }

            updater.Changed += () => Dispatcher.UIThread.Post(SyncUpdateLabel);
            window.StateChanged += () => Dispatcher.UIThread.Post(SyncChecks);
            window.LanguageChanged += () => Dispatcher.UIThread.Post(() =>
            {
                if (icon != null)
                {
                    icon.ToolTipText = L.T("app.tooltip");
                    icon.Menu = BuildNativeMenu();
                    SyncChecks();
                    SyncUpdateLabel();
                }
            });
            SyncChecks();
            SyncUpdateLabel();
        }

        NativeMenu BuildNativeMenu()
        {
            sizeStepItems.Clear();
            previewMoodItems.Clear();
            var menu = new NativeMenu();
            menu.NeedsUpdate += (s, e) => SyncChecks();

            // 1. Appearance (Skin, Size, Headphones)
            var appearanceMenu = new NativeMenu();
            var skinMenu = new NativeMenu();
            skinClassicItem = Check(L.T("menu.skin.classic"), () => { window.ApplySkin(MascotCore.ClassicSkin); SyncChecks(); });
            skinDarkItem = Check(L.T("menu.skin.dark"), () => { window.ApplySkin(MascotCore.DarkSkin); SyncChecks(); });
            skinLightItem = Check(L.T("menu.skin.light"), () => { window.ApplySkin(MascotCore.LightSkin); SyncChecks(); });
            skinGeminiItem = Check(L.T("menu.skin.gemini"), () => { window.ApplySkin(MascotCore.GeminiSkin); SyncChecks(); });
            skinMenu.Add(skinClassicItem);
            skinMenu.Add(skinDarkItem);
            skinMenu.Add(skinLightItem);
            skinMenu.Add(skinGeminiItem);
            skinMenu.Add(new NativeMenuItemSeparator());
            autoGeminiSkinItem = Check(L.T("menu.auto_gemini"), () => { window.SetAutoGeminiSkin(!settings.AutoGeminiSkin); SyncChecks(); });
            skinMenu.Add(autoGeminiSkinItem);
            appearanceMenu.Add(new NativeMenuItem(L.T("menu.skin")) { Menu = skinMenu });

            popupThemeMenu = new NativeMenu();
            bool addedThemeSep = false;
            foreach (var opt in PetSettings.PopupThemeOptions)
            {
                if (!addedThemeSep && opt.Id != "auto")
                {
                    popupThemeMenu.Add(new NativeMenuItemSeparator());
                    addedThemeSep = true;
                }
                string id = opt.Id;
                popupThemeMenu.Add(Check(L.PopupThemeLabel(id), () => { window.SetPopupTheme(id); SyncChecks(); }));
            }
            appearanceMenu.Add(new NativeMenuItem(L.T("menu.popup_theme")) { Menu = popupThemeMenu });

            var sizeMenu = new NativeMenu();
            if (OperatingSystem.IsMacOS())
            {
                var smallerItem = new NativeMenuItem(L.T("menu.size.smaller"));
                smallerItem.Click += (s, e) => { window.ApplyPixelSize(settings.PixelSize - 0.2, true); SyncChecks(); };
                var largerItem = new NativeMenuItem(L.T("menu.size.larger"));
                largerItem.Click += (s, e) => { window.ApplyPixelSize(settings.PixelSize + 0.2, true); SyncChecks(); };
                sizeMenu.Add(smallerItem);
                sizeMenu.Add(largerItem);
                sizeMenu.Add(new NativeMenuItemSeparator());
            }
            foreach (double stepPx in TraySizeSteps)
            {
                double captured = stepPx;
                var item = Check(PetSettings.FormatSizeLabel(captured), () => { window.ApplyPixelSize(captured, true); SyncChecks(); });
                sizeStepItems.Add(item);
                sizeMenu.Add(item);
            }
            if (OperatingSystem.IsMacOS())
            {
                sizeMenu.Add(new NativeMenuItemSeparator());
                var resetSizeItem = new NativeMenuItem(L.T("menu.size.reset"));
                resetSizeItem.Click += (s, e) => { window.ApplyPixelSize(PetSettings.DefaultPixelSize, true); SyncChecks(); };
                sizeMenu.Add(resetSizeItem);
            }
            appearanceMenu.Add(new NativeMenuItem(L.T("menu.size")) { Menu = sizeMenu });
            appearanceMenu.Add(new NativeMenuItemSeparator());
            headphonesItem = Check(L.T("menu.headphones"), () => { window.SetHeadphones(!settings.Headphones); SyncChecks(); });
            appearanceMenu.Add(headphonesItem);
            newYearsCapItem = Check(L.T("menu.new_years_cap"), () => { window.SetNewYearsCap(!settings.NewYearsCap); SyncChecks(); });
            appearanceMenu.Add(newYearsCapItem);
            idleSnowItem = Check(L.T("menu.idle_snow"), () => { window.SetIdleSnow(!settings.IdleSnow); SyncChecks(); });
            appearanceMenu.Add(idleSnowItem);
            darkEyesItem = Check(L.T("menu.dark_eyes"), () => { window.SetDarkEyes(!settings.DarkEyes); SyncChecks(); });
            appearanceMenu.Add(darkEyesItem);
            menu.Add(new NativeMenuItem(L.T("menu.group.appearance")) { Menu = appearanceMenu });

            // 2. Placement & Motion
            var placementMenu = new NativeMenu();
            cornerMenu = new NativeMenu();
            bool sepAdded = false;
            foreach (var opt in PetSettings.AwayLocations)
            {
                if (!sepAdded && opt.Id.StartsWith("taskbar-", StringComparison.Ordinal))
                {
                    cornerMenu.Add(new NativeMenuItemSeparator());
                    sepAdded = true;
                }
                string id = opt.Id;
                var item = new NativeMenuItem(L.AwayLocationLabel(id, OperatingSystem.IsMacOS())) { ToggleType = NativeMenuItemToggleType.CheckBox };
                item.Click += (s, e) => { window.SetMinimizedCorner(id); SyncChecks(); };
                cornerMenu.Add(item);
            }
            placementMenu.Add(new NativeMenuItem(L.T("menu.location")) { Menu = cornerMenu });

            cliMenu = new NativeMenu();
            foreach (var opt in PetSettings.CliLocations)
            {
                string id = opt.Id;
                var item = new NativeMenuItem(L.CliLocationLabel(id, OperatingSystem.IsMacOS())) { ToggleType = NativeMenuItemToggleType.CheckBox };
                item.Click += (s, e) => { window.SetCliPlacement(id); SyncChecks(); };
                cliMenu.Add(item);
            }
            placementMenu.Add(new NativeMenuItem(L.T("menu.cli_location")) { Menu = cliMenu });

            transitionMenu = new NativeMenu();
            foreach (var opt in PetSettings.TransitionOptions)
            {
                string id = opt.Id;
                var item = new NativeMenuItem(L.TransitionLabel(id)) { ToggleType = NativeMenuItemToggleType.CheckBox };
                item.Click += (s, e) => { window.SetTransitionStyle(id); SyncChecks(); };
                transitionMenu.Add(item);
            }
            placementMenu.Add(new NativeMenuItem(L.T("menu.transition")) { Menu = transitionMenu });
            placementMenu.Add(new NativeMenuItemSeparator());
            pinAboveTaskbarItem = Check(PlatformLabel(L.T("menu.pin_taskbar")), () => { window.SetPinAboveTaskbar(!settings.PinAboveTaskbar); SyncChecks(); });
            lockPosItem = Check(L.T("menu.lock_pos"), () => { window.SetLockPosition(!settings.LockPosition); SyncChecks(); });
            resetItem = new NativeMenuItem(L.T("menu.reset_pos.window"));
            resetItem.Click += (s, e) => window.ResetPosition();
            placementMenu.Add(pinAboveTaskbarItem);
            placementMenu.Add(lockPosItem);
            placementMenu.Add(resetItem);
            menu.Add(new NativeMenuItem(L.T("menu.group.placement")) { Menu = placementMenu });

            // 3. Behavior & Display
            var behaviorMenu = new NativeMenu();
            var autoHideMenu = new NativeMenu();
            hideInactiveItem = Check(L.T("menu.autohide.inactive"), () => { window.SetHideWhenInactive(!settings.HideWhenInactive); SyncChecks(); });
            hideMinimizedItem = Check(L.T("menu.autohide.minimized"), () => { window.SetHideWhenMinimized(!settings.HideWhenMinimized); SyncChecks(); });
            hideFullscreenItem = Check(L.T("menu.autohide.fullscreen"), () => { window.SetHideInFullscreen(!settings.HideInFullscreen); SyncChecks(); });
            autoHideMenu.Add(hideInactiveItem);
            autoHideMenu.Add(hideMinimizedItem);
            autoHideMenu.Add(hideFullscreenItem);
            behaviorMenu.Add(new NativeMenuItem(L.T("menu.autohide")) { Menu = autoHideMenu });
            behaviorMenu.Add(new NativeMenuItemSeparator());
            hoverCardItem = Check(L.T("menu.hover_card"), () =>
            {
                settings.ShowHoverCard = !settings.ShowHoverCard;
                settings.Save();
                if (!settings.ShowHoverCard) window.HideHoverCard();
                SyncChecks();
            });
            progressBubbleItem = Check(L.T("menu.progress_bubble"), () => { window.SetShowProgressBubble(!settings.ShowProgressBubble); SyncChecks(); });
            behaviorMenu.Add(hoverCardItem);
            behaviorMenu.Add(progressBubbleItem);
            menu.Add(new NativeMenuItem(L.T("menu.group.behavior")) { Menu = behaviorMenu });

            // 4. Preview Mood
            previewMenu = new NativeMenu();
            liveModeItem = Check(L.T("menu.preview.live"), () => { window.SetPreviewMood(null); SyncChecks(); });
            previewMenu.Add(liveModeItem);
            previewMenu.Add(new NativeMenuItemSeparator());
            foreach (MascotMood m in Enum.GetValues<MascotMood>())
            {
                var captured = m;
                var item = new NativeMenuItem(L.MoodName(captured)) { ToggleType = NativeMenuItemToggleType.CheckBox };
                item.Click += (s, e) => { window.SetPreviewMood(captured); SyncChecks(); };
                previewMoodItems.Add(new KeyValuePair<MascotMood, NativeMenuItem>(captured, item));
                previewMenu.Add(item);
            }
            menu.Add(new NativeMenuItem(L.T("menu.preview")) { Menu = previewMenu });

            // 5. Preferences & Updates
            var systemMenu = new NativeMenu();
            var langMenu = new NativeMenu();
            foreach (var opt in L.LanguageOptions)
            {
                string code = opt.Id;
                var item = new NativeMenuItem(L.LanguageOptionLabel(code))
                {
                    ToggleType = NativeMenuItemToggleType.CheckBox,
                    IsChecked = settings.Language == code,
                };
                item.Click += (s, e) => { window.SetLanguage(code); };
                langMenu.Add(item);
            }
            systemMenu.Add(new NativeMenuItem(L.T("menu.language")) { Menu = langMenu });
            systemMenu.Add(new NativeMenuItemSeparator());
            startupItem = Check(L.T("menu.startup.login"), () =>
            {
                settings.StartWithWindows = !settings.StartWithWindows;
                settings.Save();
                PetSettings.ApplyStartup(settings.StartWithWindows, Updater.ResolveExecutablePath());
                SyncChecks();
            });
            autoUpdateItem = Check(L.T("menu.autoupdate"), () => window.SetAutoUpdate(!settings.AutoUpdate));
            updateItem = new NativeMenuItem(L.T("menu.check_updates"));
            updateItem.Click += (s, e) => updater.CheckNow();
            systemMenu.Add(startupItem);
            systemMenu.Add(autoUpdateItem);
            systemMenu.Add(updateItem);
            menu.Add(new NativeMenuItem(L.T("menu.group.system")) { Menu = systemMenu });

            menu.Add(new NativeMenuItemSeparator());
            var setupItem = new NativeMenuItem(L.T("menu.walkthrough"));
            setupItem.Click += (s, e) => window.OpenOnboardingWalkthrough();
            menu.Add(setupItem);

            var fbItem = new NativeMenuItem(L.T("menu.feedback"));
            fbItem.Click += (s, e) => FeedbackWindow.ShowDialogOnce(window.EffectivePopupTheme, settings.Size);
            menu.Add(fbItem);

            var creditsMenu = new NativeMenu();
            var cr1 = new NativeMenuItem(L.T("menu.credits.author"));
            cr1.Click += (s, e) => PetWindow.OpenUrl("https://yassinr.me");
            var cr2 = new NativeMenuItem(L.T("menu.credits.github"));
            cr2.Click += (s, e) => PetWindow.OpenUrl("https://github.com/yvs1n/agypet");
            var cr3 = new NativeMenuItem(L.T("menu.credits.agy"));
            cr3.Click += (s, e) => PetWindow.OpenUrl("https://antigravity.google");
            creditsMenu.Add(cr1);
            creditsMenu.Add(cr2);
            creditsMenu.Add(cr3);
            menu.Add(new NativeMenuItem(L.T("menu.credits")) { Menu = creditsMenu });

            menu.Add(new NativeMenuItemSeparator());
            var restartItem = new NativeMenuItem(L.T("menu.restart"));
            restartItem.Click += (s, e) => Program.RestartApplication();
            menu.Add(restartItem);
            var quitItem = new NativeMenuItem(L.T("menu.quit"));
            quitItem.Click += (s, e) => Program.ShutdownApplication();
            menu.Add(quitItem);
            return menu;
        }

        static NativeMenuItem Check(string label, Action onClick)
        {
            var item = new NativeMenuItem(label) { ToggleType = NativeMenuItemToggleType.CheckBox };
            item.Click += (s, e) => onClick();
            return item;
        }

        public void SyncChecks()
        {
            string activeSkin = MascotCore.NormalizeSkin(window.EffectiveSkin);
            skinClassicItem.IsChecked = activeSkin == MascotCore.ClassicSkin;
            skinDarkItem.IsChecked = activeSkin == MascotCore.DarkSkin;
            if (skinLightItem != null) skinLightItem.IsChecked = activeSkin == MascotCore.LightSkin;
            if (skinGeminiItem != null) skinGeminiItem.IsChecked = activeSkin == MascotCore.GeminiSkin;
            if (popupThemeMenu != null)
            {
                string curTheme = PetSettings.NormalizePopupTheme(settings.PopupTheme);
                int ptIdx = 0;
                foreach (var raw in popupThemeMenu.Items)
                {
                    var mi = raw as NativeMenuItem;
                    if (mi == null || ptIdx >= PetSettings.PopupThemeOptions.Length) continue;
                    mi.IsChecked = curTheme == PetSettings.PopupThemeOptions[ptIdx].Id;
                    ptIdx++;
                }
            }
            if (autoGeminiSkinItem != null) autoGeminiSkinItem.IsChecked = settings.AutoGeminiSkin;
            if (headphonesItem != null) headphonesItem.IsChecked = settings.Headphones;
            if (newYearsCapItem != null) newYearsCapItem.IsChecked = settings.NewYearsCap;
            if (idleSnowItem != null) idleSnowItem.IsChecked = settings.IdleSnow;
            if (darkEyesItem != null) darkEyesItem.IsChecked = settings.DarkEyes;
            int nearestIdx = 0;
            double bestDiff = double.MaxValue;
            for (int i = 0; i < TraySizeSteps.Length; i++)
            {
                double diff = Math.Abs(TraySizeSteps[i] - settings.PixelSize);
                if (diff < bestDiff) { bestDiff = diff; nearestIdx = i; }
            }
            for (int i = 0; i < sizeStepItems.Count; i++)
                sizeStepItems[i].IsChecked = i == nearestIdx;
            pinAboveTaskbarItem.IsChecked = settings.PinAboveTaskbar;
            lockPosItem.IsChecked = settings.LockPosition;
            hideInactiveItem.IsChecked = settings.HideWhenInactive;
            hideMinimizedItem.IsChecked = settings.HideWhenMinimized;
            if (hideFullscreenItem != null) hideFullscreenItem.IsChecked = settings.HideInFullscreen;
            hoverCardItem.IsChecked = settings.ShowHoverCard;
            if (progressBubbleItem != null) progressBubbleItem.IsChecked = settings.ShowProgressBubble;
            startupItem.IsChecked = settings.StartWithWindows;
            autoUpdateItem.IsChecked = settings.AutoUpdate;
            liveModeItem.IsChecked = !window.IsPreviewMode;
            for (int i = 0; i < previewMoodItems.Count; i++)
                previewMoodItems[i].Value.IsChecked = window.IsPreviewMode && window.PreviewMood == previewMoodItems[i].Key;

            if (OperatingSystem.IsMacOS() && resetItem != null)
            {
                resetItem.Header = settings.PinAboveTaskbar
                    ? "Reset Pinned Position"
                    : (!window.IsAnyAntigravityOpen ? "Reset / Snap Back Above Dock" : "Reset / Snap Back Above Window");
            }

            int locIdx = 0;
            foreach (var raw in cornerMenu.Items)
            {
                var mi = raw as NativeMenuItem;
                if (mi == null || locIdx >= PetSettings.AwayLocations.Length) continue;
                mi.IsChecked = !settings.HasCustomFreePos && settings.MinimizedCorner == PetSettings.AwayLocations[locIdx].Id;
                locIdx++;
            }

            int cliIdx = 0;
            foreach (var raw in cliMenu.Items)
            {
                var mi = raw as NativeMenuItem;
                if (mi == null || cliIdx >= PetSettings.CliLocations.Length) continue;
                mi.IsChecked = settings.CliPlacement == PetSettings.CliLocations[cliIdx].Id;
                cliIdx++;
            }

            if (transitionMenu != null)
            {
                int trIdx = 0;
                foreach (var raw in transitionMenu.Items)
                {
                    var mi = raw as NativeMenuItem;
                    if (mi == null || trIdx >= PetSettings.TransitionOptions.Length) continue;
                    mi.IsChecked = settings.TransitionStyle == PetSettings.TransitionOptions[trIdx].Id;
                    trIdx++;
                }
            }
        }

        void SyncUpdateLabel()
        {
            if (updateItem == null || updater == null) return;
            updateItem.Header = updater.UpdateReady
                ? "Install Update (" + updater.ReadyTag + ")"
                : "Check for Updates (" + updater.Status + ")";
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try
            {
                icon.IsVisible = false;
                if (Application.Current != null)
                {
                    var icons = TrayIcon.GetIcons(Application.Current);
                    if (icons != null) icons.Remove(icon);
                }
                icon.Dispose();
            }
            catch { }
        }
    }
}
