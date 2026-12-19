using System;
using InterviewSimulator.Core;
using UnityEngine;

namespace InterviewSimulator.Persistence
{
    public static class PlayerProfileFileCodec
    {
        [Serializable]
        private sealed class PlayerProfileFileDto
        {
            public int SchemaVersion;
            public string[] SeenEndings;
            public int BestOffer;
            public int CampaignHighestCleared;
            public int CampaignBestOffer;
            public string[] LevelIds;
            public int[] LevelBestOffers;
            public float SettingsMotionScale;
            public float SettingsPerformanceSpeed;
            public int SettingsPerformanceTier;
            public float SettingsSfxVolume;
            public float SettingsMusicVolume;
            public bool SettingsHoverInspectEnabled;
            public bool SettingsFullscreen;
            public int SettingsResolutionWidth;
            public int SettingsResolutionHeight;
        }

        public static bool TryEncode(
            PlayerProfileData profile,
            out string json,
            out string error)
        {
            json = "";
            if (!PlayerProfileRules.TryValidate(profile, out error))
            {
                return false;
            }

            PlayerProfileFileDto file = new PlayerProfileFileDto
            {
                SchemaVersion = profile.SchemaVersion,
                SeenEndings = new string[profile.SeenEndings.Length],
                BestOffer = profile.BestOffer,
                CampaignHighestCleared = profile.CampaignHighestCleared,
                CampaignBestOffer = profile.CampaignBestOffer,
                LevelIds = new string[profile.LevelBests.Length],
                LevelBestOffers = new int[profile.LevelBests.Length],
                SettingsMotionScale = profile.Settings.MotionScale,
                SettingsPerformanceSpeed = profile.Settings.PerformanceSpeed,
                SettingsPerformanceTier = profile.Settings.PerformanceTier,
                SettingsSfxVolume = profile.Settings.SfxVolume,
                SettingsMusicVolume = profile.Settings.MusicVolume,
                SettingsHoverInspectEnabled = profile.Settings.HoverInspectEnabled,
                SettingsFullscreen = profile.Settings.Fullscreen,
                SettingsResolutionWidth = profile.Settings.ResolutionWidth,
                SettingsResolutionHeight = profile.Settings.ResolutionHeight
            };
            Array.Copy(profile.SeenEndings, file.SeenEndings, profile.SeenEndings.Length);
            for (int i = 0; i < profile.LevelBests.Length; i++)
            {
                file.LevelIds[i] = profile.LevelBests[i].LevelId;
                file.LevelBestOffers[i] = profile.LevelBests[i].BestOffer;
            }
            json = JsonUtility.ToJson(file, true);
            return !string.IsNullOrWhiteSpace(json);
        }

        public static bool TryDecode(
            string json,
            out PlayerProfileData profile,
            out string error)
        {
            bool upgraded;
            return TryDecode(json, out profile, out upgraded, out error);
        }

        public static bool TryDecode(
            string json,
            out PlayerProfileData profile,
            out bool upgraded,
            out string error)
        {
            profile = null;
            upgraded = false;
            error = "";
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "档案内容为空。";
                return false;
            }

            PlayerProfileFileDto file;
            try
            {
                file = JsonUtility.FromJson<PlayerProfileFileDto>(json);
            }
            catch (Exception exception)
            {
                error = "JSON 无法解析：" + exception.Message;
                return false;
            }
            if (file == null)
            {
                error = "JSON 没有产生档案对象。";
                return false;
            }

            PlayerProfileData decoded = new PlayerProfileData
            {
                SchemaVersion = file.SchemaVersion,
                SeenEndings = CopyStrings(file.SeenEndings),
                BestOffer = file.BestOffer,
                CampaignHighestCleared = file.CampaignHighestCleared,
                CampaignBestOffer = file.CampaignBestOffer,
                LevelBests = BuildLevelBests(file.LevelIds, file.LevelBestOffers),
                Settings = new PlayerSettingsData
                {
                    MotionScale = file.SettingsMotionScale,
                    PerformanceSpeed = file.SettingsPerformanceSpeed,
                    PerformanceTier = file.SettingsPerformanceTier,
                    SfxVolume = file.SettingsSfxVolume,
                    MusicVolume = file.SettingsMusicVolume,
                    HoverInspectEnabled = file.SettingsHoverInspectEnabled,
                    Fullscreen = file.SettingsFullscreen,
                    ResolutionWidth = file.SettingsResolutionWidth,
                    ResolutionHeight = file.SettingsResolutionHeight
                }
            };
            PlayerProfileData migrated;
            if (!PlayerProfileRules.TryMigrateToCurrent(decoded, out migrated, out error))
            {
                profile = null;
                return false;
            }
            profile = migrated;
            upgraded = file.SchemaVersion != PlayerProfileData.CurrentSchemaVersion;
            return true;
        }

        private static string[] CopyStrings(string[] source)
        {
            if (source == null)
            {
                return null;
            }
            string[] copy = new string[source.Length];
            Array.Copy(source, copy, source.Length);
            return copy;
        }

        private static LevelBestRecord[] BuildLevelBests(string[] levelIds, int[] offers)
        {
            if (levelIds == null || offers == null || levelIds.Length != offers.Length)
            {
                return null;
            }
            LevelBestRecord[] records = new LevelBestRecord[levelIds.Length];
            for (int i = 0; i < records.Length; i++)
            {
                records[i] = new LevelBestRecord(levelIds[i], offers[i]);
            }
            return records;
        }
    }
}
