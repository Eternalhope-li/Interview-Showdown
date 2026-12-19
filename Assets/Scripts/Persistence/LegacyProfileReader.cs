using System.Collections.Generic;
using InterviewSimulator.Core;
using UnityEngine;

namespace InterviewSimulator.Persistence
{
    public static class LegacyProfileReader
    {
        private const string SeenKey = "InterviewSimulator.SeenEndings";
        private const string BestOfferKey = "InterviewSimulator.BestOffer";
        private const string CampaignClearedKey = "InterviewSimulator.Campaign.HighestCleared";
        private const string CampaignBestOfferKey = "InterviewSimulator.Campaign.BestOffer";
        private const string CampaignLevelBestPrefix = "InterviewSimulator.Campaign.LevelBest.";
        private const string SettingsMotionKey = "InterviewSimulator.Settings.Motion";
        private const string SettingsSpeedKey = "InterviewSimulator.Settings.Speed";
        private const string SettingsQualityKey = "InterviewSimulator.Settings.Quality";
        private const string SettingsVolumeKey = "InterviewSimulator.Settings.Volume";
        private const string SettingsMusicVolumeKey = "InterviewSimulator.Settings.MusicVolume";
        private const string SettingsInspectKey = "InterviewSimulator.Settings.Inspect";
        private const string SettingsFullscreenKey = "InterviewSimulator.Settings.Fullscreen";

        private static readonly string[] AllKeys = BuildAllKeys();

        public static LegacyProfileSnapshot Read()
        {
            LegacyProfileSnapshot snapshot = new LegacyProfileSnapshot
            {
                Settings = new PlayerSettingsData
                {
                    Fullscreen = Screen.fullScreen
                }
            };
            bool hasData = false;

            snapshot.SeenEndings = PlayerPrefs.GetString(SeenKey, "");
            hasData |= PlayerPrefs.HasKey(SeenKey);
            snapshot.HasBestOffer = PlayerPrefs.HasKey(BestOfferKey);
            if (snapshot.HasBestOffer)
            {
                snapshot.BestOffer = PlayerPrefs.GetInt(BestOfferKey, 0);
                hasData = true;
            }
            snapshot.HasCampaignHighestCleared = PlayerPrefs.HasKey(CampaignClearedKey);
            if (snapshot.HasCampaignHighestCleared)
            {
                snapshot.CampaignHighestCleared = PlayerPrefs.GetInt(CampaignClearedKey, -1);
                hasData = true;
            }
            snapshot.HasCampaignBestOffer = PlayerPrefs.HasKey(CampaignBestOfferKey);
            if (snapshot.HasCampaignBestOffer)
            {
                snapshot.CampaignBestOffer = PlayerPrefs.GetInt(CampaignBestOfferKey, 0);
                hasData = true;
            }

            List<LevelBestRecord> levelBests = new List<LevelBestRecord>();
            for (int i = 0; i < CampaignRules.TotalLevels; i++)
            {
                string key = CampaignLevelBestPrefix + CampaignRules.GetLevel(i).Id;
                if (PlayerPrefs.HasKey(key))
                {
                    levelBests.Add(new LevelBestRecord(
                        CampaignRules.GetLevel(i).Id,
                        PlayerPrefs.GetInt(key, 0)));
                    hasData = true;
                }
            }
            snapshot.LevelBests = levelBests.ToArray();

            bool hasSettings = false;
            if (PlayerPrefs.HasKey(SettingsMotionKey))
            {
                snapshot.Settings.MotionScale = PlayerPrefs.GetFloat(SettingsMotionKey, 1f);
                hasSettings = true;
            }
            if (PlayerPrefs.HasKey(SettingsSpeedKey))
            {
                snapshot.Settings.PerformanceSpeed = PlayerPrefs.GetFloat(SettingsSpeedKey, 1f);
                hasSettings = true;
            }
            if (PlayerPrefs.HasKey(SettingsQualityKey))
            {
                snapshot.Settings.PerformanceTier = PlayerPrefs.GetInt(SettingsQualityKey, 1);
                hasSettings = true;
            }
            if (PlayerPrefs.HasKey(SettingsVolumeKey))
            {
                snapshot.Settings.SfxVolume = PlayerPrefs.GetFloat(SettingsVolumeKey, 0.75f);
                hasSettings = true;
            }
            if (PlayerPrefs.HasKey(SettingsMusicVolumeKey))
            {
                snapshot.Settings.MusicVolume = PlayerPrefs.GetFloat(SettingsMusicVolumeKey, 0.55f);
                hasSettings = true;
            }
            if (PlayerPrefs.HasKey(SettingsInspectKey))
            {
                snapshot.Settings.HoverInspectEnabled = PlayerPrefs.GetInt(SettingsInspectKey, 1) == 1;
                hasSettings = true;
            }
            if (PlayerPrefs.HasKey(SettingsFullscreenKey))
            {
                snapshot.Settings.Fullscreen = PlayerPrefs.GetInt(SettingsFullscreenKey, 0) == 1;
                hasSettings = true;
            }
            snapshot.HasSettings = hasSettings;
            snapshot.HasAnyData = hasData || hasSettings;
            return snapshot;
        }

        public static void ClearAfterSuccessfulMigration()
        {
            for (int i = 0; i < AllKeys.Length; i++)
            {
                PlayerPrefs.DeleteKey(AllKeys[i]);
            }
            PlayerPrefs.Save();
        }

        private static string[] BuildAllKeys()
        {
            List<string> keys = new List<string>
            {
                SeenKey,
                BestOfferKey,
                CampaignClearedKey,
                CampaignBestOfferKey,
                SettingsMotionKey,
                SettingsSpeedKey,
                SettingsQualityKey,
                SettingsVolumeKey,
                SettingsMusicVolumeKey,
                SettingsInspectKey,
                SettingsFullscreenKey
            };
            for (int i = 0; i < CampaignRules.TotalLevels; i++)
            {
                keys.Add(CampaignLevelBestPrefix + CampaignRules.GetLevel(i).Id);
            }
            return keys.ToArray();
        }
    }
}
