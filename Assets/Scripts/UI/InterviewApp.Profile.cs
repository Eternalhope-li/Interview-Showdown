using System.Collections.Generic;
using InterviewSimulator.Core;
using InterviewSimulator.Persistence;
using UnityEngine;

namespace InterviewSimulator.UI
{
    public sealed partial class InterviewApp
    {
        private PlayerProfileStore profileStore;
        private bool legacyKeysPendingCleanup;

        private PlayerProfileData Profile
        {
            get { return profileStore.Profile; }
        }

        private void InitializeProfileStore()
        {
            profileStore = new PlayerProfileStore();
            LegacyProfileSnapshot legacy = LegacyProfileReader.Read();
            legacyKeysPendingCleanup = legacy.HasAnyData;
            PlayerProfileLoadOutcome outcome = profileStore.LoadOrMigrate(legacy);
            if (outcome == PlayerProfileLoadOutcome.MigratedLegacy)
            {
                ClearLegacyKeys();
            }
            else if (outcome == PlayerProfileLoadOutcome.RecoveredBackup ||
                     outcome == PlayerProfileLoadOutcome.RecoveredDefaults ||
                     outcome == PlayerProfileLoadOutcome.MigrationNotSaved)
            {
                Debug.LogWarning("玩家档案加载状态：" + outcome + "，路径：" + profileStore.ProfilePath);
            }
        }

        private bool PersistProfile()
        {
            bool saved = profileStore.Save();
            if (saved)
            {
                ClearLegacyKeys();
            }
            return saved;
        }

        private void ClearLegacyKeys()
        {
            if (!legacyKeysPendingCleanup)
            {
                return;
            }
            LegacyProfileReader.ClearAfterSuccessfulMigration();
            legacyKeysPendingCleanup = false;
        }

        private void ResetProgress()
        {
            PlayerProfileRules.ResetProgress(Profile);
            bool saved = profileStore.Save();
            if (saved)
            {
                ClearLegacyKeys();
            }
            currentLevelIndex = -1;
            currentLevel = null;
            currentRunPassed = false;
            selectedCampaignChapter = 0;
            lastPaperSignatures.Clear();
            ShowTitle();
        }

        private void LoadSettings()
        {
            PlayerSettingsData settings = Profile.Settings;
            UiSettings.MotionScale = Mathf.Clamp(settings.MotionScale, 0.5f, 1.2f);
            UiSettings.PerformanceSpeed = Mathf.Clamp(settings.PerformanceSpeed, 0.7f, 1.4f);
            UiSettings.PerformanceTier = Mathf.Clamp(settings.PerformanceTier, 0, 2);
            UiSettings.SfxVolume = Mathf.Clamp01(settings.SfxVolume);
            UiSettings.MusicVolume = Mathf.Clamp01(settings.MusicVolume);
            UiSettings.HoverInspectEnabled = settings.HoverInspectEnabled;
            UiSettings.Fullscreen = settings.Fullscreen;
            if (DisplayResolutionOptions.IsSupported(
                    settings.ResolutionWidth,
                    settings.ResolutionHeight))
            {
                UiSettings.ResolutionWidth = settings.ResolutionWidth;
                UiSettings.ResolutionHeight = settings.ResolutionHeight;
            }
            else
            {
                UiSettings.ResolutionWidth = DisplayResolutionOptions.DefaultWidth;
                UiSettings.ResolutionHeight = DisplayResolutionOptions.DefaultHeight;
            }
        }

        private void SaveSettings()
        {
            Profile.Settings = new PlayerSettingsData
            {
                MotionScale = UiSettings.MotionScale,
                PerformanceSpeed = UiSettings.PerformanceSpeed,
                PerformanceTier = UiSettings.PerformanceTier,
                SfxVolume = UiSettings.SfxVolume,
                MusicVolume = UiSettings.MusicVolume,
                HoverInspectEnabled = UiSettings.HoverInspectEnabled,
                Fullscreen = UiSettings.Fullscreen,
                ResolutionWidth = UiSettings.ResolutionWidth,
                ResolutionHeight = UiSettings.ResolutionHeight
            };
            PersistProfile();
        }

        private int GetCampaignCleared()
        {
            return Mathf.Clamp(
                Profile.CampaignHighestCleared,
                -1,
                CampaignRules.TotalLevels - 1);
        }

        private int GetLevelBestOffer(CampaignLevelDefinition level)
        {
            return level == null ? 0 : PlayerProfileRules.GetLevelBest(Profile, level.Id);
        }

        private List<string> GetSeenEndings()
        {
            string[] seen = Profile.SeenEndings ?? new string[0];
            return new List<string>(seen);
        }

        private void RecordEnding(EndingData endingData, int offer)
        {
            bool campaignPassed = currentLevel != null && currentLevelIndex >= 0 && currentRunPassed;
            string levelId = campaignPassed ? currentLevel.Id : "";
            if (!PlayerProfileRules.RecordEnding(Profile, endingData.Id, offer, levelId, campaignPassed))
            {
                Debug.LogError("结局记录数据无效，未写入档案：" + endingData.Id + " / " + offer);
                return;
            }
            if (profileStore.Save())
            {
                ClearLegacyKeys();
            }
        }
    }
}
