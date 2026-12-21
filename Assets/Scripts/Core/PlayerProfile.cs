using System;

namespace InterviewSimulator.Core
{
    [Serializable]
    public sealed class PlayerSettingsData
    {
        public float MotionScale = 1f;
        public float PerformanceSpeed = 1f;
        public int PerformanceTier = 1;
        public float SfxVolume = 0.75f;
        public float MusicVolume = 0.55f;
        public bool HoverInspectEnabled = true;
        public bool Fullscreen;
        public int ResolutionWidth = DisplayResolutionOptions.DefaultWidth;
        public int ResolutionHeight = DisplayResolutionOptions.DefaultHeight;
    }

    [Serializable]
    public sealed class LevelBestRecord
    {
        public string LevelId;
        public int BestOffer;

        public LevelBestRecord() { }

        public LevelBestRecord(string levelId, int bestOffer)
        {
            LevelId = levelId;
            BestOffer = bestOffer;
        }
    }

    [Serializable]
    public sealed class PlayerProfileData
    {
        public const int CurrentSchemaVersion = 2;

        public int SchemaVersion = CurrentSchemaVersion;
        public string[] SeenEndings = new string[0];
        public int BestOffer;
        public int CampaignHighestCleared = -1;
        public int CampaignBestOffer;
        public LevelBestRecord[] LevelBests = new LevelBestRecord[0];
        public PlayerSettingsData Settings = new PlayerSettingsData();
    }

    public sealed class LegacyProfileSnapshot
    {
        public bool HasAnyData;
        public string SeenEndings = "";
        public bool HasBestOffer;
        public int BestOffer;
        public bool HasCampaignHighestCleared;
        public int CampaignHighestCleared;
        public bool HasCampaignBestOffer;
        public int CampaignBestOffer;
        public LevelBestRecord[] LevelBests = new LevelBestRecord[0];
        public bool HasSettings;
        public PlayerSettingsData Settings = new PlayerSettingsData();
    }

    public static class PlayerProfileRules
    {
        private static readonly string[] ValidEndingIds =
        {
            "caught",
            "honest-miss",
            "verified-win",
            "clean-win",
            "polished-win",
            "risky-win",
            "overcooked",
            "close-miss"
        };

        public static PlayerProfileData CreateDefault()
        {
            PlayerProfileData profile = new PlayerProfileData
            {
                SchemaVersion = PlayerProfileData.CurrentSchemaVersion,
                SeenEndings = new string[0],
                BestOffer = 0,
                CampaignHighestCleared = -1,
                CampaignBestOffer = 0,
                LevelBests = new LevelBestRecord[CampaignRules.TotalLevels],
                Settings = new PlayerSettingsData()
            };
            for (int i = 0; i < CampaignRules.TotalLevels; i++)
            {
                profile.LevelBests[i] = new LevelBestRecord(CampaignRules.GetLevel(i).Id, 0);
            }
            return profile;
        }

        public static bool TryValidate(PlayerProfileData profile, out string error)
        {
            if (profile == null)
            {
                error = "档案对象为空。";
                return false;
            }
            if (profile.SchemaVersion != PlayerProfileData.CurrentSchemaVersion)
            {
                error = "不支持的档案版本：" + profile.SchemaVersion + "。";
                return false;
            }
            if (!IsScore(profile.BestOffer) || !IsScore(profile.CampaignBestOffer))
            {
                error = "历史最高录用值超出 0-100。";
                return false;
            }
            if (profile.CampaignHighestCleared < -1 ||
                profile.CampaignHighestCleared >= CampaignRules.TotalLevels)
            {
                error = "战役进度超出有效范围。";
                return false;
            }
            if (profile.SeenEndings == null)
            {
                error = "已见结局列表为空引用。";
                return false;
            }
            bool[] seenFlags = new bool[ValidEndingIds.Length];
            for (int i = 0; i < profile.SeenEndings.Length; i++)
            {
                int endingIndex = IndexOfEnding(profile.SeenEndings[i]);
                if (endingIndex < 0)
                {
                    error = "已见结局包含未知标识：" + profile.SeenEndings[i] + "。";
                    return false;
                }
                if (seenFlags[endingIndex])
                {
                    error = "已见结局包含重复标识：" + profile.SeenEndings[i] + "。";
                    return false;
                }
                seenFlags[endingIndex] = true;
            }
            if (profile.LevelBests == null ||
                profile.LevelBests.Length != CampaignRules.TotalLevels)
            {
                error = "关卡最佳记录数量与战役关卡数量不一致。";
                return false;
            }
            for (int i = 0; i < CampaignRules.TotalLevels; i++)
            {
                LevelBestRecord record = profile.LevelBests[i];
                string expectedId = CampaignRules.GetLevel(i).Id;
                if (record == null || record.LevelId != expectedId || !IsScore(record.BestOffer))
                {
                    error = "关卡最佳记录无效：" + expectedId + "。";
                    return false;
                }
            }
            if (!IsValidSettings(profile.Settings))
            {
                error = "设置数据超出允许范围。";
                return false;
            }

            error = "";
            return true;
        }

        public static bool TryMigrateToCurrent(
            PlayerProfileData profile,
            out PlayerProfileData migrated,
            out string error)
        {
            migrated = null;
            if (profile == null)
            {
                error = "档案对象为空。";
                return false;
            }
            if (profile.SchemaVersion == PlayerProfileData.CurrentSchemaVersion)
            {
                if (!TryValidate(profile, out error))
                {
                    return false;
                }
                migrated = profile;
                return true;
            }
            if (profile.SchemaVersion == 1)
            {
                if (profile.Settings == null)
                {
                    error = "设置数据为空引用。";
                    return false;
                }
                if (profile.Settings.ResolutionWidth == 0 && profile.Settings.ResolutionHeight == 0)
                {
                    profile.Settings.ResolutionWidth = DisplayResolutionOptions.DefaultWidth;
                    profile.Settings.ResolutionHeight = DisplayResolutionOptions.DefaultHeight;
                }
                profile.SchemaVersion = PlayerProfileData.CurrentSchemaVersion;
                if (!TryValidate(profile, out error))
                {
                    return false;
                }
                migrated = profile;
                return true;
            }
            error = "不支持的档案版本：" + profile.SchemaVersion + "。";
            return false;
        }

        public static PlayerProfileData FromLegacy(LegacyProfileSnapshot legacy)
        {
            PlayerProfileData profile = CreateDefault();
            if (legacy == null || !legacy.HasAnyData)
            {
                return profile;
            }

            string raw = legacy.SeenEndings ?? "";
            string[] parts = raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            bool[] seenFlags = new bool[ValidEndingIds.Length];
            int seenCount = 0;
            string[] seen = new string[ValidEndingIds.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                string id = parts[i].Trim();
                int index = IndexOfEnding(id);
                if (index < 0 || seenFlags[index])
                {
                    continue;
                }
                seenFlags[index] = true;
                seen[seenCount++] = id;
            }
            profile.SeenEndings = new string[seenCount];
            Array.Copy(seen, profile.SeenEndings, seenCount);

            if (legacy.HasBestOffer)
            {
                profile.BestOffer = ClampScore(legacy.BestOffer);
            }
            if (legacy.HasCampaignHighestCleared)
            {
                profile.CampaignHighestCleared = Clamp(
                    legacy.CampaignHighestCleared,
                    -1,
                    CampaignRules.TotalLevels - 1);
            }
            if (legacy.HasCampaignBestOffer)
            {
                profile.CampaignBestOffer = ClampScore(legacy.CampaignBestOffer);
            }
            if (legacy.LevelBests != null)
            {
                for (int i = 0; i < legacy.LevelBests.Length; i++)
                {
                    LevelBestRecord source = legacy.LevelBests[i];
                    if (source == null)
                    {
                        continue;
                    }
                    int levelIndex = IndexOfLevel(source.LevelId);
                    if (levelIndex >= 0)
                    {
                        profile.LevelBests[levelIndex].BestOffer =
                            Math.Max(profile.LevelBests[levelIndex].BestOffer, ClampScore(source.BestOffer));
                    }
                }
            }
            if (legacy.HasSettings && legacy.Settings != null)
            {
                profile.Settings = CopyLegacySettings(legacy.Settings);
            }
            return profile;
        }

        public static bool RecordEnding(
            PlayerProfileData profile,
            string endingId,
            int offer,
            string campaignLevelId,
            bool campaignPassed)
        {
            if (profile == null || !IsKnownEnding(endingId) || !IsScore(offer))
            {
                return false;
            }
            int campaignLevelIndex = campaignPassed ? IndexOfLevel(campaignLevelId) : -1;
            if (campaignPassed && campaignLevelIndex < 0)
            {
                return false;
            }

            int endingIndex = IndexOfEnding(endingId);
            bool alreadySeen = false;
            string[] current = profile.SeenEndings ?? new string[0];
            for (int i = 0; i < current.Length; i++)
            {
                if (current[i] == endingId)
                {
                    alreadySeen = true;
                    break;
                }
            }
            if (!alreadySeen)
            {
                string[] updated = new string[current.Length + 1];
                Array.Copy(current, updated, current.Length);
                updated[current.Length] = endingId;
                profile.SeenEndings = updated;
            }
            profile.BestOffer = Math.Max(profile.BestOffer, offer);

            if (campaignPassed)
            {
                profile.CampaignHighestCleared =
                    Math.Max(profile.CampaignHighestCleared, campaignLevelIndex);
                if (profile.LevelBests == null || profile.LevelBests.Length != CampaignRules.TotalLevels)
                {
                    ResetLevelBests(profile);
                }
                profile.LevelBests[campaignLevelIndex].BestOffer =
                    Math.Max(profile.LevelBests[campaignLevelIndex].BestOffer, offer);
                profile.CampaignBestOffer = Math.Max(profile.CampaignBestOffer, offer);
            }
            return endingIndex >= 0;
        }

        public static void ResetProgress(PlayerProfileData profile)
        {
            if (profile == null)
            {
                return;
            }
            profile.SeenEndings = new string[0];
            profile.BestOffer = 0;
            profile.CampaignHighestCleared = -1;
            profile.CampaignBestOffer = 0;
            ResetLevelBests(profile);
        }

        public static int GetLevelBest(PlayerProfileData profile, string levelId)
        {
            if (profile == null || profile.LevelBests == null)
            {
                return 0;
            }
            for (int i = 0; i < profile.LevelBests.Length; i++)
            {
                LevelBestRecord record = profile.LevelBests[i];
                if (record != null && record.LevelId == levelId)
                {
                    return record.BestOffer;
                }
            }
            return 0;
        }

        private static void ResetLevelBests(PlayerProfileData profile)
        {
            profile.LevelBests = CreateDefault().LevelBests;
        }

        private static PlayerSettingsData CopyLegacySettings(PlayerSettingsData source)
        {
            return new PlayerSettingsData
            {
                MotionScale = ClampFloat(source.MotionScale, 0.5f, 1.2f, 1f),
                PerformanceSpeed = ClampFloat(source.PerformanceSpeed, 0.7f, 1.4f, 1f),
                PerformanceTier = Clamp(source.PerformanceTier, 0, 2),
                SfxVolume = ClampFloat(source.SfxVolume, 0f, 1f, 0.75f),
                MusicVolume = ClampFloat(source.MusicVolume, 0f, 1f, 0.55f),
                HoverInspectEnabled = source.HoverInspectEnabled,
                Fullscreen = source.Fullscreen,
                ResolutionWidth = DisplayResolutionOptions.DefaultWidth,
                ResolutionHeight = DisplayResolutionOptions.DefaultHeight
            };
        }

        private static bool IsValidSettings(PlayerSettingsData settings)
        {
            if (settings == null)
            {
                return false;
            }
            return IsInRange(settings.MotionScale, 0.5f, 1.2f) &&
                   IsInRange(settings.PerformanceSpeed, 0.7f, 1.4f) &&
                   settings.PerformanceTier >= 0 && settings.PerformanceTier <= 2 &&
                   IsInRange(settings.SfxVolume, 0f, 1f) &&
                   IsInRange(settings.MusicVolume, 0f, 1f) &&
                   DisplayResolutionOptions.IsSupported(
                       settings.ResolutionWidth,
                       settings.ResolutionHeight);
        }

        private static bool IsKnownEnding(string endingId)
        {
            return IndexOfEnding(endingId) >= 0;
        }

        private static int IndexOfEnding(string endingId)
        {
            for (int i = 0; i < ValidEndingIds.Length; i++)
            {
                if (ValidEndingIds[i] == endingId)
                {
                    return i;
                }
            }
            return -1;
        }

        private static int IndexOfLevel(string levelId)
        {
            if (string.IsNullOrEmpty(levelId))
            {
                return -1;
            }
            for (int i = 0; i < CampaignRules.TotalLevels; i++)
            {
                if (CampaignRules.GetLevel(i).Id == levelId)
                {
                    return i;
                }
            }
            return -1;
        }

        private static bool IsScore(int value)
        {
            return value >= 0 && value <= 100;
        }

        private static int ClampScore(int value)
        {
            return Clamp(value, 0, 100);
        }

        private static bool IsInRange(float value, float minimum, float maximum)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) &&
                   value >= minimum && value <= maximum;
        }

        private static float ClampFloat(float value, float minimum, float maximum, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }
            return value < minimum ? minimum : value > maximum ? maximum : value;
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return value < minimum ? minimum : value > maximum ? maximum : value;
        }
    }
}
