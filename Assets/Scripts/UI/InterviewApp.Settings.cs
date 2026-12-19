using System.Collections.Generic;
using InterviewSimulator.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace InterviewSimulator.UI
{
    public sealed partial class InterviewApp
    {
        private const string ResetConfirmOverlayName = "ResetConfirmOverlay";
        private const string ExitRunConfirmOverlayName = "ExitRunConfirmOverlay";
        private readonly Dictionary<string, ToggleButtonVisual> settingsOptionVisuals =
            new Dictionary<string, ToggleButtonVisual>();

        private static void ApplySettings()
        {
            if (UiSettings.PerformanceTier <= 0)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 60;
            }
            else if (UiSettings.PerformanceTier == 1)
            {
                QualitySettings.vSyncCount = 1;
                Application.targetFrameRate = 60;
            }
            else
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 120;
            }
            ApplyDisplaySettings();
            UiAudioBus.RefreshMusicVolume();
        }

        private static void ApplyDisplaySettings()
        {
            if (Application.platform == RuntimePlatform.Android)
            {
                return;
            }
            int width = UiSettings.ResolutionWidth;
            int height = UiSettings.ResolutionHeight;
            if (!DisplayResolutionOptions.IsSupported(width, height))
            {
                width = DisplayResolutionOptions.DefaultWidth;
                height = DisplayResolutionOptions.DefaultHeight;
            }

            if (UiSettings.Fullscreen)
            {
                Resolution desktop = Screen.currentResolution;
                if (Screen.fullScreenMode != FullScreenMode.FullScreenWindow ||
                    Screen.width != desktop.width ||
                    Screen.height != desktop.height)
                {
                    Screen.SetResolution(desktop.width, desktop.height, FullScreenMode.FullScreenWindow);
                }
            }
            else if (Screen.fullScreenMode != FullScreenMode.Windowed ||
                     Screen.width != width ||
                     Screen.height != height)
            {
                Screen.SetResolution(width, height, FullScreenMode.Windowed);
            }
        }

        private void TryOpenSettings()
        {
            if (screenRoot == null || !InputReady() ||
                screenRoot.Find(SettingsOverlayName) != null ||
                screenRoot.Find(ResetConfirmOverlayName) != null ||
                screenRoot.Find(ExitRunConfirmOverlayName) != null ||
                screenRoot.Find(JobPoolOverlayName) != null)
            {
                return;
            }
            BuildSettingsOverlay();
            inputUnlockAt = Time.unscaledTime + 0.10f;
        }

        private void CloseSettings()
        {
            if (screenRoot == null)
            {
                return;
            }
            Transform overlay = screenRoot.Find(SettingsOverlayName);
            if (overlay != null)
            {
                UiFactory.DismissOverlay(overlay.gameObject);
            }
            settingsOptionVisuals.Clear();
            inputUnlockAt = Time.unscaledTime + 0.18f;
        }

        private void TryOpenJobPool()
        {
            if (screenRoot == null || !InputReady() ||
                screenRoot.Find(JobPoolOverlayName) != null ||
                screenRoot.Find(SettingsOverlayName) != null ||
                screenRoot.Find(ResetConfirmOverlayName) != null ||
                screenRoot.Find(ExitRunConfirmOverlayName) != null)
            {
                return;
            }
            BuildJobPoolOverlay();
            inputUnlockAt = Time.unscaledTime + 0.10f;
        }

        private void CloseJobPool()
        {
            if (screenRoot == null)
            {
                return;
            }
            Transform overlay = screenRoot.Find(JobPoolOverlayName);
            if (overlay != null)
            {
                UiFactory.DismissOverlay(overlay.gameObject);
            }
            inputUnlockAt = Time.unscaledTime + 0.18f;
        }

        private void BuildJobPoolOverlay()
        {
            RectTransform overlay = UiFactory.Stretch(screenRoot, JobPoolOverlayName);
            Image scrim = overlay.gameObject.AddComponent<Image>();
            scrim.color = UiFactory.WithAlpha(UiFactory.Night, 0.88f);
            scrim.raycastTarget = true;
            Button scrimButton = overlay.gameObject.AddComponent<Button>();
            scrimButton.targetGraphic = scrim;
            scrimButton.transition = Selectable.Transition.None;
            scrimButton.onClick.AddListener(CloseJobPool);

            UiFactory.GradientImage(
                overlay,
                "JobPoolTopGlow",
                0f,
                0f,
                CanvasWidth,
                250f,
                UiFactory.WithAlpha(UiFactory.Blue, 0.28f),
                UiFactory.WithAlpha(UiFactory.Blue, 0f),
                false);
            float jobPoolCardWidth = 1296f;
            float jobPoolCardX = (CanvasWidth - jobPoolCardWidth) * 0.5f;
            UiFactory.Image(overlay, "JobPoolRedLine", 0f, 0f, 12f, CanvasHeight, UiFactory.Crimson);
            UiFactory.Image(overlay, "JobPoolGoldLine", jobPoolCardX - 14f, 42f, 6f, 806f, UiFactory.Amber);

            RectTransform card = UiFactory.CutPanel(
                overlay,
                "JobPoolCard",
                jobPoolCardX,
                34f,
                jobPoolCardWidth,
                832f,
                UiFactory.Paper,
                UiFactory.Ink,
                4f,
                true,
                12f,
                30);
            RectTransform cardFrame = (RectTransform)card.parent;
            cardFrame.GetComponent<Image>().raycastTarget = true;

            UiFactory.Image(card, "JobPoolHeaderRail", 0f, 0f, 10f, 98f, UiFactory.Crimson);
            UiFactory.Text(card, "JobPoolKicker", "INTERVIEW SIMULATOR  //  JOB DIRECTORY", 32f, 15f, 520f, 20f, 10, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(card, "JobPoolTitle", "岗位目录", 30f, 34f, 170f, 48f, 32, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(card, "JobPoolLead", JobCatalog.TotalJobs + " 个岗位方向  /  五条专业路线  /  全部进入随机面试", 194f, 46f, 690f, 28f, 14, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.CutButton(
                card,
                "JobPoolClose",
                "关闭",
                1152f,
                21f,
                108f,
                46f,
                UiFactory.Steel,
                UiFactory.White,
                font,
                CloseJobPool,
                12,
                false,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                12);
            UiFactory.Image(card, "JobPoolHeaderRule", 28f, 96f, 1238f, 3f, UiFactory.Ink);

            for (int track = 0; track < JobCatalog.TrackCount; track++)
            {
                int trackIndex = track;
                RectTransform row = UiFactory.Panel(
                    card,
                    "JobTrack" + trackIndex,
                    24f,
                    108f + trackIndex * 131f,
                    1240f,
                    126f,
                    trackIndex % 2 == 0
                        ? UiFactory.SkyPale
                        : Color.Lerp(UiFactory.Paper, UiFactory.SkyPale, 0.38f),
                    UiFactory.WithAlpha(UiFactory.Ink, 0.28f),
                    1.5f,
                    false,
                    0f,
                    14f);
                UiFactory.Image(row, "TrackRail" + trackIndex, 0f, 0f, 6f, 122f, trackIndex % 2 == 0 ? UiFactory.Crimson : UiFactory.Blue);
                UiFactory.Text(row, "TrackIndex" + trackIndex, (trackIndex + 1).ToString("00"), 18f, 25f, 38f, 20f, 10, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiFactory.Text(row, "TrackTitle" + trackIndex, JobCatalog.GetTrackTitle(trackIndex), 18f, 44f, 164f, 30f, 18, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiFactory.Text(row, "TrackCount" + trackIndex, JobCatalog.JobsPerTrack + " 个方向", 18f, 78f, 150f, 18f, 9, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);

                for (int job = 0; job < JobCatalog.JobsPerTrack; job++)
                {
                    JobDefinition definition = JobCatalog.Get(trackIndex, job);
                    int column = job % 6;
                    int line = job / 6;
                    RectTransform tag = UiFactory.Panel(
                        row,
                        "Job" + trackIndex + "_" + job,
                        194f + column * 168f,
                        15f + line * 52f,
                        161f,
                        46f,
                        UiFactory.White,
                        UiFactory.WithAlpha(UiFactory.Ink, 0.46f),
                        1.5f,
                        false,
                        0f,
                        10f);
                    UiFactory.Image(tag, "JobMark" + job, 9f, 19f, 7f, 7f, trackIndex % 2 == 0 ? UiFactory.Crimson : UiFactory.Blue);
                    UiFactory.Text(
                        tag,
                        "JobTitle" + job,
                        definition.Title,
                        18f,
                        3f,
                        136f,
                        38f,
                        10,
                        UiFactory.Ink,
                        font,
                        TextAnchor.MiddleLeft,
                        FontStyle.Bold);
                }
            }

            UiFactory.Image(card, "JobPoolFooterRule", 28f, 778f, 1238f, 2f, UiFactory.WithAlpha(UiFactory.Ink, 0.18f));
            UiFactory.Text(card, "JobPoolHint", "岗位随战役关卡与快速面试进入对局；简历、问题和结局会保持一致。", 30f, 789f, 900f, 28f, 11, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(card, "JobPoolCloseHint", IsMobileLayout ? "点击关闭" : "ESC  关闭", 1078f, 789f, 186f, 28f, 11, UiFactory.RedDark, font, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        private void RefreshSettingsOverlay()
        {
            if (screenRoot == null)
            {
                return;
            }
            Transform overlay = screenRoot.Find(SettingsOverlayName);
            if (overlay == null)
            {
                BuildSettingsOverlay();
                return;
            }
            SyncSettingsOverlay();
            inputUnlockAt = Mathf.Min(inputUnlockAt, Time.unscaledTime + 0.04f);
        }

        private void SyncSettingsOverlay()
        {
            SetSettingsOption("SpeedFast", Mathf.Abs(UiSettings.PerformanceSpeed - 1.25f) < 0.05f);
            SetSettingsOption("SpeedNormal", Mathf.Abs(UiSettings.PerformanceSpeed - 1f) < 0.05f);
            SetSettingsOption("SpeedSlow", Mathf.Abs(UiSettings.PerformanceSpeed - 0.8f) < 0.05f);

            SetSettingsOption("MotionLow", Mathf.Abs(UiSettings.MotionScale - 0.7f) < 0.05f);
            SetSettingsOption("MotionNormal", Mathf.Abs(UiSettings.MotionScale - 1f) < 0.05f);
            SetSettingsOption("MotionRich", Mathf.Abs(UiSettings.MotionScale - 1.2f) < 0.05f);

            SetSettingsOption("QualityLow", UiSettings.PerformanceTier == 0);
            SetSettingsOption("QualityNormal", UiSettings.PerformanceTier == 1);
            SetSettingsOption("QualityHigh", UiSettings.PerformanceTier == 2);

            float[] volumes = { 0f, 0.25f, 0.5f, 0.75f, 1f };
            for (int i = 0; i < volumes.Length; i++)
            {
                SetSettingsOption("Volume" + i, Mathf.Abs(UiSettings.SfxVolume - volumes[i]) < 0.04f);
                SetSettingsOption("MusicVolume" + i, Mathf.Abs(UiSettings.MusicVolume - volumes[i]) < 0.04f);
            }

            SetSettingsOption("InspectOn", UiSettings.HoverInspectEnabled);
            SetSettingsOption("InspectOff", !UiSettings.HoverInspectEnabled);
            SetSettingsOption("FullscreenOn", UiSettings.Fullscreen);
            SetSettingsOption("FullscreenOff", !UiSettings.Fullscreen);

            for (int i = 0; i < DisplayResolutionOptions.Count; i++)
            {
                int width;
                int height;
                DisplayResolutionOptions.TryGet(i, out width, out height);
                SetSettingsOption(
                    "Resolution" + i,
                    UiSettings.ResolutionWidth == width && UiSettings.ResolutionHeight == height);
            }
        }

        private void SetSettingsOption(string name, bool selected)
        {
            ToggleButtonVisual visual;
            if (settingsOptionVisuals.TryGetValue(name, out visual) && visual != null)
            {
                visual.SetSelected(selected);
            }
        }

        private void ResetSettings()
        {
            UiSettings.ResetToDefaults();
            ApplySettings();
            SaveSettings();
            RefreshSettingsOverlay();
        }

        private void SetMotionScale(float value)
        {
            UiSettings.MotionScale = Mathf.Clamp(value, 0.5f, 1.2f);
            SaveSettings();
            RefreshSettingsOverlay();
        }

        private void SetPerformanceSpeed(float value)
        {
            UiSettings.PerformanceSpeed = Mathf.Clamp(value, 0.7f, 1.4f);
            SaveSettings();
            RefreshSettingsOverlay();
        }

        private void SetPerformanceTier(int value)
        {
            UiSettings.PerformanceTier = Mathf.Clamp(value, 0, 2);
            ApplySettings();
            SaveSettings();
            RefreshSettingsOverlay();
        }

        private void SetSfxVolume(float value)
        {
            UiSettings.SfxVolume = Mathf.Clamp01(value);
            SaveSettings();
            if (UiSettings.SfxVolume > 0.001f)
            {
                UiAudioBus.Play(UiSoundCue.CardReady, 0.5f);
            }
            RefreshSettingsOverlay();
        }

        private void SetMusicVolume(float value)
        {
            UiSettings.MusicVolume = Mathf.Clamp01(value);
            UiAudioBus.RefreshMusicVolume();
            SaveSettings();
            RefreshSettingsOverlay();
        }

        private void SetHoverInspect(bool value)
        {
            UiSettings.HoverInspectEnabled = value;
            SaveSettings();
            RefreshSettingsOverlay();
        }

        private void SetFullscreen(bool value)
        {
            UiSettings.Fullscreen = value;
            ApplySettings();
            SaveSettings();
            RefreshSettingsOverlay();
        }

        private void SetResolutionPreset(int index)
        {
            int width;
            int height;
            if (!DisplayResolutionOptions.TryGet(index, out width, out height))
            {
                return;
            }
            UiSettings.ResolutionWidth = width;
            UiSettings.ResolutionHeight = height;
            ApplyDisplaySettings();
            SaveSettings();
            RefreshSettingsOverlay();
        }

        private void BuildSettingsOverlay()
        {
            settingsOptionVisuals.Clear();
            RectTransform overlay = UiFactory.Stretch(screenRoot, SettingsOverlayName);
            Image scrim = overlay.gameObject.AddComponent<Image>();
            scrim.color = UiFactory.WithAlpha(UiFactory.Night, 0.84f);
            scrim.raycastTarget = true;
            Button scrimButton = overlay.gameObject.AddComponent<Button>();
            scrimButton.targetGraphic = scrim;
            scrimButton.transition = Selectable.Transition.None;
            scrimButton.onClick.AddListener(CloseSettings);

            UiFactory.GradientImage(
                overlay,
                "SettingsTopGlow",
                0f,
                0f,
                CanvasWidth,
                230f,
                UiFactory.WithAlpha(UiFactory.Sky, 0.18f),
                UiFactory.WithAlpha(UiFactory.Sky, 0f),
                false);
            const float settingsCardWidth = 1076f;
            float settingsCardX = (CanvasWidth - settingsCardWidth) * 0.5f;
            UiFactory.Image(overlay, "SettingsRedLine", 0f, 0f, 12f, CanvasHeight, UiFactory.Crimson);
            UiFactory.Image(overlay, "SettingsGoldLine", settingsCardX - 14f, 62f, 6f, 776f, UiFactory.Amber);

            RectTransform card = UiFactory.CutPanel(
                overlay,
                "SettingsCard",
                settingsCardX,
                62f,
                settingsCardWidth,
                776f,
                UiFactory.Paper,
                UiFactory.Ink,
                4f,
                true,
                12f,
                30);
            RectTransform cardFrame = (RectTransform)card.parent;
            Image cardRaycast = cardFrame.GetComponent<Image>();
            cardRaycast.raycastTarget = true;

            UiFactory.Image(card, "SettingsHeaderRail", 0f, 0f, 10f, 108f, UiFactory.Crimson);
            UiFactory.Text(card, "SettingsKicker", "INTERVIEW SIMULATOR  //  PREFERENCES", 34f, 17f, 520f, 20f, 10, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(card, "SettingsTitle", "设置", 32f, 36f, 150f, 50f, 32, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(card, "SettingsLead", "让演出与操作更贴合你的节奏", 174f, 44f, 430f, 34f, 15, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(card, "SettingsAutoSave", "AUTO SAVE", 840f, 43f, 92f, 22f, 9, UiFactory.InkSoft, font, TextAnchor.MiddleRight, FontStyle.Bold);
            UiFactory.CutButton(
                card,
                "SettingsCloseTop",
                "关闭",
                946f,
                24f,
                104f,
                46f,
                UiFactory.Steel,
                UiFactory.White,
                font,
                CloseSettings,
                12,
                false,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                12);
            UiFactory.Image(card, "SettingsHeaderRule", 28f, 106f, 1020f, 3f, UiFactory.Ink);

            bool mobileSettings = IsMobileLayout;
            float rowY = 112f;
            const float rowStep = 54f;
            BuildSettingsRowLabel(card, "Speed", "演出速度", "调整出牌、反应、回弹与过场节奏。", rowY);
            BuildSettingsOption(card, "SpeedFast", "利落", 612f, rowY + 5f, 122f, 40f, Mathf.Abs(UiSettings.PerformanceSpeed - 1.25f) < 0.05f, delegate { SetPerformanceSpeed(1.25f); });
            BuildSettingsOption(card, "SpeedNormal", "标准", 746f, rowY + 5f, 122f, 40f, Mathf.Abs(UiSettings.PerformanceSpeed - 1f) < 0.05f, delegate { SetPerformanceSpeed(1f); });
            BuildSettingsOption(card, "SpeedSlow", "舒展", 880f, rowY + 5f, 122f, 40f, Mathf.Abs(UiSettings.PerformanceSpeed - 0.8f) < 0.05f, delegate { SetPerformanceSpeed(0.8f); });
            BuildSettingsDivider(card, rowY + 50f);

            rowY += rowStep;
            BuildSettingsRowLabel(card, "Motion", "动态强度", "控制人物、环境与按钮的动作幅度。", rowY);
            BuildSettingsOption(card, "MotionLow", "克制", 612f, rowY + 5f, 122f, 40f, Mathf.Abs(UiSettings.MotionScale - 0.7f) < 0.05f, delegate { SetMotionScale(0.7f); });
            BuildSettingsOption(card, "MotionNormal", "标准", 746f, rowY + 5f, 122f, 40f, Mathf.Abs(UiSettings.MotionScale - 1f) < 0.05f, delegate { SetMotionScale(1f); });
            BuildSettingsOption(card, "MotionRich", "丰富", 880f, rowY + 5f, 122f, 40f, Mathf.Abs(UiSettings.MotionScale - 1.2f) < 0.05f, delegate { SetMotionScale(1.2f); });
            BuildSettingsDivider(card, rowY + 50f);

            rowY += rowStep;
            BuildSettingsRowLabel(card, "Quality", "画质", "调整环境光尘、光束与拖牌残影的负载。", rowY);
            BuildSettingsOption(card, "QualityLow", "流畅", 612f, rowY + 5f, 122f, 40f, UiSettings.PerformanceTier == 0, delegate { SetPerformanceTier(0); });
            BuildSettingsOption(card, "QualityNormal", "标准", 746f, rowY + 5f, 122f, 40f, UiSettings.PerformanceTier == 1, delegate { SetPerformanceTier(1); });
            BuildSettingsOption(card, "QualityHigh", "精细", 880f, rowY + 5f, 122f, 40f, UiSettings.PerformanceTier == 2, delegate { SetPerformanceTier(2); });
            BuildSettingsDivider(card, rowY + 50f);

            rowY += rowStep;
            BuildSettingsRowLabel(card, "Volume", "音效音量", "按钮、拖牌、交锋与面试官反馈音效。", rowY);
            float[] volumes = { 0f, 0.25f, 0.5f, 0.75f, 1f };
            string[] volumeLabels = { "0%", "25%", "50%", "75%", "100%" };
            for (int i = 0; i < volumes.Length; i++)
            {
                float volume = volumes[i];
                BuildSettingsOption(
                    card,
                    "Volume" + i,
                    volumeLabels[i],
                    584f + i * 82f,
                    rowY + 5f,
                    78f,
                    40f,
                    Mathf.Abs(UiSettings.SfxVolume - volume) < 0.04f,
                    delegate { SetSfxVolume(volume); },
                    10);
            }
            BuildSettingsDivider(card, rowY + 50f);

            rowY += rowStep;
            BuildSettingsRowLabel(card, "Music", "音乐音量", "界面与面试交锋的循环背景音乐。", rowY);
            for (int i = 0; i < volumes.Length; i++)
            {
                float volume = volumes[i];
                BuildSettingsOption(
                    card,
                    "MusicVolume" + i,
                    volumeLabels[i],
                    584f + i * 82f,
                    rowY + 5f,
                    78f,
                    40f,
                    Mathf.Abs(UiSettings.MusicVolume - volume) < 0.04f,
                    delegate { SetMusicVolume(volume); },
                    10);
            }
            BuildSettingsDivider(card, rowY + 50f);

            rowY += rowStep;
            BuildSettingsRowLabel(
                card,
                "Inspect",
                mobileSettings ? "按住检视" : "悬停检视",
                mobileSettings ? "按住卡牌时放大查看牌面，拖动后自动收起。" : "鼠标停在卡牌上时，是否放大查看牌面。",
                rowY);
            BuildSettingsOption(card, "InspectOn", "开启", 744f, rowY + 5f, 132f, 40f, UiSettings.HoverInspectEnabled, delegate { SetHoverInspect(true); });
            BuildSettingsOption(card, "InspectOff", "关闭", 890f, rowY + 5f, 132f, 40f, !UiSettings.HoverInspectEnabled, delegate { SetHoverInspect(false); });
            BuildSettingsDivider(card, rowY + 50f);

            if (mobileSettings)
            {
                rowY += rowStep;
                BuildSettingsRowLabel(card, "Touch", "触控出牌", "按住卡牌放大检视；向上拖过出牌线后松手。", rowY);
                BuildSettingsDivider(card, rowY + 50f);
                rowY += rowStep;
                BuildSettingsRowLabel(card, "Adaptive", "横屏适配", "自动利用宽屏空间，并避让刘海、挖孔与圆角。", rowY);
            }
            else
            {
                rowY += rowStep;
                BuildSettingsRowLabel(card, "Display", "显示模式", "全屏时按桌面铺满，窗口模式可继续选择分辨率。", rowY);
                BuildSettingsOption(card, "FullscreenOn", "全屏", 744f, rowY + 5f, 132f, 40f, UiSettings.Fullscreen, delegate { SetFullscreen(true); });
                BuildSettingsOption(card, "FullscreenOff", "窗口", 890f, rowY + 5f, 132f, 40f, !UiSettings.Fullscreen, delegate { SetFullscreen(false); });
                BuildSettingsDivider(card, rowY + 50f);

                rowY += rowStep;
                BuildSettingsRowLabel(card, "Resolution", "窗口分辨率", "支持 1280×720、1280×800、1440×900 与 1920×1080。", rowY);
                string[] resolutionLabels = { "720p", "800p", "900p", "1080p" };
                for (int i = 0; i < DisplayResolutionOptions.Count; i++)
                {
                    int width;
                    int height;
                    DisplayResolutionOptions.TryGet(i, out width, out height);
                    bool selected = UiSettings.ResolutionWidth == width && UiSettings.ResolutionHeight == height;
                    int presetIndex = i;
                    BuildSettingsOption(
                        card,
                        "Resolution" + i,
                        resolutionLabels[i],
                        584f + i * 104f,
                        rowY + 5f,
                        98f,
                        40f,
                        selected,
                        delegate { SetResolutionPreset(presetIndex); },
                        11);
                }
            }

            UiFactory.Image(card, "SettingsFooterRule", 30f, 588f, 1014f, 2f, UiFactory.WithAlpha(UiFactory.Ink, 0.25f));
            UiFactory.Text(card, "SettingsFooterText", "更改即时生效并自动保存", 32f, 612f, 360f, 30f, 12, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.CutButton(
                card,
                "SettingsReset",
                "恢复默认",
                32f,
                682f,
                178f,
                48f,
                UiFactory.White,
                UiFactory.Ink,
                font,
                ResetSettings,
                12,
                false,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                12);
            UiFactory.CutButton(
                card,
                "SettingsDone",
                "完成",
                890f,
                682f,
                154f,
                48f,
                UiFactory.Crimson,
                UiFactory.White,
                font,
                CloseSettings,
                14,
                true,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                14);
            UiFactory.Reveal(cardFrame, 0.01f, new Vector2(0f, 18f), 0.24f);
        }

        private void BuildSettingsRowLabel(Transform parent, string name, string title, string detail, float y)
        {
            UiFactory.Image(parent, "SettingsRowMark_" + name, 30f, y + 8f, 6f, 30f, UiFactory.Crimson);
            UiFactory.Text(parent, "SettingsRowTitle_" + name, title, 48f, y + 2f, 300f, 24f, 18, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(parent, "SettingsRowDetail_" + name, detail, 48f, y + 26f, 520f, 21f, 11, UiFactory.InkSoft, font, TextAnchor.MiddleLeft, FontStyle.Normal);
        }

        private void BuildSettingsDivider(Transform parent, float y)
        {
            UiFactory.Image(parent, "SettingsRowRule_" + Mathf.RoundToInt(y), 30f, y, 1014f, 1.5f, UiFactory.WithAlpha(UiFactory.Ink, 0.16f));
        }

        private Button BuildSettingsOption(
            Transform parent,
            string name,
            string label,
            float x,
            float y,
            float width,
            float height,
            bool selected,
            UnityAction onClick,
            int fontSize = 12)
        {
            Button button = UiFactory.CutButton(
                parent,
                name,
                selected ? label + "  ✓" : label,
                x,
                y,
                width,
                height,
                selected ? UiFactory.Crimson : UiFactory.White,
                selected ? UiFactory.White : UiFactory.Ink,
                font,
                onClick,
                fontSize,
                selected,
                selected ? UiFactory.Ink : UiFactory.WithAlpha(UiFactory.Ink, 0.42f),
                TextAnchor.MiddleCenter,
                10);
            ToggleButtonVisual visual = button.gameObject.AddComponent<ToggleButtonVisual>();
            visual.Configure(label, button);
            visual.SetSelected(selected);
            settingsOptionVisuals[name] = visual;
            return button;
        }

        private void TryOpenExitRunConfirm()
        {
            if (screenRoot == null || !InputReady() ||
                screenRoot.Find(SettingsOverlayName) != null ||
                screenRoot.Find(ResetConfirmOverlayName) != null ||
                screenRoot.Find(JobPoolOverlayName) != null ||
                screenRoot.Find(ExitRunConfirmOverlayName) != null)
            {
                return;
            }
            BuildExitRunConfirmOverlay();
            inputUnlockAt = Time.unscaledTime + 0.10f;
        }

        private void CloseExitRunConfirm()
        {
            if (screenRoot == null)
            {
                return;
            }
            Transform overlay = screenRoot.Find(ExitRunConfirmOverlayName);
            if (overlay != null)
            {
                UiFactory.DismissOverlay(overlay.gameObject);
            }
            inputUnlockAt = Time.unscaledTime + 0.18f;
        }

        private void ConfirmExitRun()
        {
            CloseExitRunConfirm();
            if (currentLevel == null)
            {
                ShowTitle();
            }
            else
            {
                ShowCampaign();
            }
        }

        private void BuildExitRunConfirmOverlay()
        {
            RectTransform overlay = UiFactory.Stretch(screenRoot, ExitRunConfirmOverlayName);
            Image scrim = overlay.gameObject.AddComponent<Image>();
            scrim.color = UiFactory.WithAlpha(UiFactory.Night, 0.88f);
            scrim.raycastTarget = true;
            Button scrimButton = overlay.gameObject.AddComponent<Button>();
            scrimButton.targetGraphic = scrim;
            scrimButton.transition = Selectable.Transition.None;
            scrimButton.onClick.AddListener(CloseExitRunConfirm);

            UiFactory.GradientImage(
                overlay,
                "ExitRunConfirmTopGlow",
                0f,
                0f,
                CanvasWidth,
                280f,
                UiFactory.WithAlpha(UiFactory.Crimson, 0.25f),
                UiFactory.WithAlpha(UiFactory.Crimson, 0f),
                false);
            UiFactory.Image(overlay, "ExitRunConfirmRedLine", 0f, 0f, 12f, CanvasHeight, UiFactory.Crimson);

            RectTransform card = UiFactory.CutPanel(
                overlay,
                "ExitRunConfirmCard",
                (CanvasWidth - 680f) * 0.5f,
                245f,
                680f,
                390f,
                UiFactory.Paper,
                UiFactory.Ink,
                4f,
                true,
                12f,
                28);
            RectTransform cardFrame = (RectTransform)card.parent;
            cardFrame.GetComponent<Image>().raycastTarget = true;

            string destination = currentLevel == null ? "首页" : "关卡地图";
            string body = currentLevel == null
                ? "快速面试尚未结算，退出后不会保留本局表现。"
                : "本关尚未结算，退出后需要从关卡地图重新挑战。";
            UiFactory.Image(card, "ExitRunConfirmHeaderRail", 0f, 0f, 10f, 96f, UiFactory.Crimson);
            UiFactory.Text(card, "ExitRunConfirmKicker", "INTERVIEW  //  LEAVE CURRENT SESSION", 34f, 16f, 560f, 20f, 10, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(card, "ExitRunConfirmTitle", "退出本局？", 32f, 38f, 430f, 46f, 30, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Image(card, "ExitRunConfirmRule", 28f, 96f, 624f, 3f, UiFactory.Ink);
            UiFactory.Text(
                card,
                "ExitRunConfirmBody",
                body,
                36f,
                126f,
                608f,
                58f,
                17,
                UiFactory.Ink,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold);
            UiFactory.Text(
                card,
                "ExitRunConfirmDetail",
                "已结算的战役进度、档案与设置不会受影响。\n确认后返回" + destination + "，仍可开启新的面试。",
                36f,
                192f,
                608f,
                62f,
                13,
                UiFactory.InkSoft,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Normal);
            UiFactory.CutButton(
                card,
                "ExitRunConfirmCancel",
                "继续本局",
                36f,
                304f,
                280f,
                50f,
                UiFactory.White,
                UiFactory.Ink,
                font,
                CloseExitRunConfirm,
                14,
                false,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                12);
            UiFactory.CutButton(
                card,
                "ExitRunConfirmSubmit",
                "确认退出",
                354f,
                304f,
                290f,
                50f,
                UiFactory.Crimson,
                UiFactory.White,
                font,
                ConfirmExitRun,
                15,
                true,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                14);
            UiFactory.Reveal(cardFrame, 0.01f, new Vector2(0f, 18f), 0.22f);
        }

        private void TryOpenResetConfirm()
        {
            if (screenRoot == null || !InputReady() ||
                screenRoot.Find(SettingsOverlayName) != null ||
                screenRoot.Find(ResetConfirmOverlayName) != null ||
                screenRoot.Find(JobPoolOverlayName) != null ||
                screenRoot.Find(ExitRunConfirmOverlayName) != null)
            {
                return;
            }
            BuildResetConfirmOverlay();
            inputUnlockAt = Time.unscaledTime + 0.10f;
        }

        private void CloseResetConfirm()
        {
            if (screenRoot == null)
            {
                return;
            }
            Transform overlay = screenRoot.Find(ResetConfirmOverlayName);
            if (overlay != null)
            {
                UiFactory.DismissOverlay(overlay.gameObject);
            }
            inputUnlockAt = Time.unscaledTime + 0.18f;
        }

        private void ConfirmResetProgress()
        {
            CloseResetConfirm();
            ResetProgress();
        }

        private void BuildResetConfirmOverlay()
        {
            RectTransform overlay = UiFactory.Stretch(screenRoot, ResetConfirmOverlayName);
            Image scrim = overlay.gameObject.AddComponent<Image>();
            scrim.color = UiFactory.WithAlpha(UiFactory.Night, 0.88f);
            scrim.raycastTarget = true;
            Button scrimButton = overlay.gameObject.AddComponent<Button>();
            scrimButton.targetGraphic = scrim;
            scrimButton.transition = Selectable.Transition.None;
            scrimButton.onClick.AddListener(CloseResetConfirm);

            UiFactory.GradientImage(
                overlay,
                "ResetConfirmTopGlow",
                0f,
                0f,
                CanvasWidth,
                280f,
                UiFactory.WithAlpha(UiFactory.Crimson, 0.25f),
                UiFactory.WithAlpha(UiFactory.Crimson, 0f),
                false);
            UiFactory.Image(overlay, "ResetConfirmRedLine", 0f, 0f, 12f, CanvasHeight, UiFactory.Crimson);

            RectTransform card = UiFactory.CutPanel(
                overlay,
                "ResetConfirmCard",
                (CanvasWidth - 640f) * 0.5f,
                245f,
                640f,
                390f,
                UiFactory.Paper,
                UiFactory.Ink,
                4f,
                true,
                12f,
                28);
            RectTransform cardFrame = (RectTransform)card.parent;
            cardFrame.GetComponent<Image>().raycastTarget = true;

            UiFactory.Image(card, "ResetConfirmHeaderRail", 0f, 0f, 10f, 96f, UiFactory.Crimson);
            UiFactory.Text(card, "ResetConfirmKicker", "ARCHIVE  //  DESTRUCTIVE ACTION", 34f, 16f, 460f, 20f, 10, UiFactory.RedDark, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Text(card, "ResetConfirmTitle", "重置档案？", 32f, 38f, 430f, 46f, 30, UiFactory.Ink, font, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Image(card, "ResetConfirmRule", 28f, 96f, 584f, 3f, UiFactory.Ink);
            UiFactory.Text(
                card,
                "ResetConfirmBody",
                "将清空 144 关战役进度、单关最佳、已见结局与历史最高录用值。",
                36f,
                126f,
                568f,
                58f,
                17,
                UiFactory.Ink,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Bold);
            UiFactory.Text(
                card,
                "ResetConfirmDetail",
                "音量、画面、分辨率与动画设置会保留。\n确认后立即生效，且无法撤销。",
                36f,
                192f,
                568f,
                62f,
                13,
                UiFactory.InkSoft,
                font,
                TextAnchor.UpperLeft,
                FontStyle.Normal);
            UiFactory.CutButton(
                card,
                "ResetConfirmCancel",
                "取消",
                36f,
                304f,
                250f,
                50f,
                UiFactory.White,
                UiFactory.Ink,
                font,
                CloseResetConfirm,
                14,
                false,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                12);
            UiFactory.CutButton(
                card,
                "ResetConfirmSubmit",
                "确认重置",
                334f,
                304f,
                270f,
                50f,
                UiFactory.Crimson,
                UiFactory.White,
                font,
                ConfirmResetProgress,
                15,
                true,
                UiFactory.Ink,
                TextAnchor.MiddleCenter,
                14);
            UiFactory.Reveal(cardFrame, 0.01f, new Vector2(0f, 18f), 0.22f);
        }
    }
}
