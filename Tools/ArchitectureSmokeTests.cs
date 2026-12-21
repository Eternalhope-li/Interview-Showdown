using System;
using System.Collections.Generic;

namespace InterviewSimulator.Core
{
    public static class ArchitectureSmokeTests
    {
        public static string Run()
        {
            TestProfileDefaultsAndEndingProgress();
            TestCampaignProgressAndReset();
            TestLegacyMigration();
            TestResolutionPresetsAndSchemaMigration();
            TestProfileRejectsInvalidShapes();
            TestJobCatalogAndCampaignRoles();
            TestContentValidatorAcceptsValidFixture();
            TestContentValidatorRejectsBrokenContent();
            return "Architecture smoke tests passed: profile rules, legacy migration, validation and content checks.";
        }

        private static void TestProfileDefaultsAndEndingProgress()
        {
            PlayerProfileData profile = PlayerProfileRules.CreateDefault();
            string error;
            Assert(PlayerProfileRules.TryValidate(profile, out error),
                "default profile validates: " + error);
            Assert(profile.CampaignHighestCleared == -1 &&
                   profile.LevelBests.Length == CampaignRules.TotalLevels,
                "default profile starts a fresh 144-level campaign");
            Assert(profile.Settings.ResolutionWidth == DisplayResolutionOptions.DefaultWidth &&
                   profile.Settings.ResolutionHeight == DisplayResolutionOptions.DefaultHeight,
                "default profile starts with the 1440x900 window preset");

            Assert(PlayerProfileRules.RecordEnding(profile, "polished-win", 68, "", false),
                "known ending records");
            Assert(PlayerProfileRules.RecordEnding(profile, "polished-win", 55, "", false),
                "duplicate ending records without adding a second entry");
            Assert(profile.SeenEndings.Length == 1 &&
                   profile.SeenEndings[0] == "polished-win" &&
                   profile.BestOffer == 68,
                "ending list is deduplicated and best offer keeps the maximum");
            Assert(!PlayerProfileRules.RecordEnding(profile, "not-an-ending", 90, "", false),
                "unknown ending is rejected");
            Assert(profile.BestOffer == 68 && profile.SeenEndings.Length == 1,
                "rejected ending leaves profile untouched");
            Assert(PlayerProfileRules.TryValidate(profile, out error),
                "profile remains valid after ending updates: " + error);
        }

        private static void TestCampaignProgressAndReset()
        {
            PlayerProfileData profile = PlayerProfileRules.CreateDefault();
            profile.Settings.MusicVolume = 0.2f;
            string error;
            Assert(PlayerProfileRules.RecordEnding(profile, "clean-win", 70, "C01-L01", true),
                "campaign level records");
            Assert(PlayerProfileRules.RecordEnding(profile, "clean-win", 80, "C01-L02", true),
                "second campaign level records");
            Assert(profile.CampaignHighestCleared == 1 &&
                   profile.CampaignBestOffer == 80 &&
                   PlayerProfileRules.GetLevelBest(profile, "C01-L01") == 70 &&
                   PlayerProfileRules.GetLevelBest(profile, "C01-L02") == 80,
                "campaign progression and per-level best values are stored");
            Assert(!PlayerProfileRules.RecordEnding(profile, "clean-win", 99, "C99-L99", true),
                "invalid campaign level is rejected");
            Assert(profile.CampaignHighestCleared == 1 &&
                   profile.CampaignBestOffer == 80,
                "invalid campaign result does not partially mutate the profile");
            Assert(PlayerProfileRules.TryValidate(profile, out error),
                "profile remains valid after campaign updates: " + error);

            PlayerProfileRules.ResetProgress(profile);
            Assert(profile.SeenEndings.Length == 0 &&
                   profile.BestOffer == 0 &&
                   profile.CampaignHighestCleared == -1 &&
                   profile.CampaignBestOffer == 0 &&
                   PlayerProfileRules.GetLevelBest(profile, "C01-L02") == 0,
                "reset clears all long-term progress");
            Assert(Math.Abs(profile.Settings.MusicVolume - 0.2f) < 0.001f,
                "reset preserves player settings");
            Assert(PlayerProfileRules.TryValidate(profile, out error),
                "profile validates after reset: " + error);
        }

        private static void TestLegacyMigration()
        {
            LegacyProfileSnapshot legacy = new LegacyProfileSnapshot
            {
                HasAnyData = true,
                SeenEndings = "caught,bogus,caught,clean-win",
                HasBestOffer = true,
                BestOffer = 120,
                HasCampaignHighestCleared = true,
                CampaignHighestCleared = 999,
                HasCampaignBestOffer = true,
                CampaignBestOffer = -9,
                LevelBests = new[]
                {
                    new LevelBestRecord("C01-L01", 88),
                    new LevelBestRecord("invalid", 99)
                },
                HasSettings = true,
                Settings = new PlayerSettingsData
                {
                    MotionScale = 0.1f,
                    PerformanceSpeed = float.PositiveInfinity,
                    PerformanceTier = 99,
                    SfxVolume = 2f,
                    MusicVolume = -1f,
                    HoverInspectEnabled = false,
                    Fullscreen = true
                }
            };

            PlayerProfileData profile = PlayerProfileRules.FromLegacy(legacy);
            string error;
            Assert(PlayerProfileRules.TryValidate(profile, out error),
                "sanitized legacy profile validates: " + error);
            Assert(profile.SeenEndings.Length == 2 &&
                   profile.BestOffer == 100 &&
                   profile.CampaignHighestCleared == CampaignRules.TotalLevels - 1 &&
                   profile.CampaignBestOffer == 0 &&
                   PlayerProfileRules.GetLevelBest(profile, "C01-L01") == 88,
                "legacy progress is migrated without duplicates or overflow");
            Assert(Math.Abs(profile.Settings.MotionScale - 0.5f) < 0.001f &&
                   Math.Abs(profile.Settings.PerformanceSpeed - 1f) < 0.001f &&
                   profile.Settings.PerformanceTier == 2 &&
                   Math.Abs(profile.Settings.SfxVolume - 1f) < 0.001f &&
                   Math.Abs(profile.Settings.MusicVolume) < 0.001f &&
                   !profile.Settings.HoverInspectEnabled &&
                   profile.Settings.Fullscreen &&
                   profile.Settings.ResolutionWidth == DisplayResolutionOptions.DefaultWidth &&
                   profile.Settings.ResolutionHeight == DisplayResolutionOptions.DefaultHeight,
                "legacy settings are clamped or fall back safely");
        }

        private static void TestResolutionPresetsAndSchemaMigration()
        {
            Assert(DisplayResolutionOptions.Count == 4,
                "four display presets are available for desktop and Steam Deck sizes");
            int width;
            int height;
            Assert(DisplayResolutionOptions.TryGet(1, out width, out height) &&
                   width == 1280 && height == 800,
                "1280x800 Steam Deck preset is available");
            Assert(DisplayResolutionOptions.IsSupported(1920, 1080) &&
                   !DisplayResolutionOptions.IsSupported(1600, 900),
                "only curated display presets are accepted");

            PlayerProfileData versionOne = PlayerProfileRules.CreateDefault();
            versionOne.SchemaVersion = 1;
            versionOne.Settings.ResolutionWidth = 0;
            versionOne.Settings.ResolutionHeight = 0;
            PlayerProfileData migrated;
            string error;
            Assert(PlayerProfileRules.TryMigrateToCurrent(versionOne, out migrated, out error),
                "v1 profile upgrades to current schema: " + error);
            Assert(migrated.SchemaVersion == PlayerProfileData.CurrentSchemaVersion &&
                   migrated.Settings.ResolutionWidth == DisplayResolutionOptions.DefaultWidth &&
                   migrated.Settings.ResolutionHeight == DisplayResolutionOptions.DefaultHeight,
                "v1 profile gains the default window preset without losing settings");
        }

        private static void TestProfileRejectsInvalidShapes()
        {
            PlayerProfileData profile = PlayerProfileRules.CreateDefault();
            profile.SchemaVersion = 99;
            string error;
            Assert(!PlayerProfileRules.TryValidate(profile, out error),
                "future or unknown schema is rejected");

            profile = PlayerProfileRules.CreateDefault();
            profile.SeenEndings = new[] { "caught", "caught" };
            Assert(!PlayerProfileRules.TryValidate(profile, out error),
                "duplicate endings in a saved file are rejected");

            profile = PlayerProfileRules.CreateDefault();
            profile.Settings = null;
            Assert(!PlayerProfileRules.TryValidate(profile, out error),
                "missing settings object is rejected");

            profile = PlayerProfileRules.CreateDefault();
            profile.LevelBests = new LevelBestRecord[0];
            Assert(!PlayerProfileRules.TryValidate(profile, out error),
                "incomplete campaign records are rejected");

            profile = PlayerProfileRules.CreateDefault();
            profile.Settings.ResolutionWidth = 1600;
            profile.Settings.ResolutionHeight = 900;
            Assert(!PlayerProfileRules.TryValidate(profile, out error),
                "unsupported window resolution is rejected");
        }

        private static void TestJobCatalogAndCampaignRoles()
        {
            Assert(JobCatalog.TotalJobs == 192 && JobCatalog.All.Count == 192,
                "job catalog exposes 192 playable directions");
            HashSet<string> titles = new HashSet<string>();
            HashSet<string> resumeIds = new HashSet<string>
            {
                "coffee-growth",
                "frontend-dev",
                "brand-planner",
                "data-analyst",
                "game-designer", "product", "qa", "ux", "teacher", "accounting", "food", "hotel", "logistics", "factory", "retail", "farm"
            };
            for (int track = 0; track < JobCatalog.TrackCount; track++)
            {
                Assert(!string.IsNullOrEmpty(JobCatalog.GetTrackTitle(track)),
                    "every job track has a visible title");
                for (int job = 0; job < JobCatalog.JobsPerTrack; job++)
                {
                    JobDefinition definition = JobCatalog.Get(track, job);
                    Assert(titles.Add(definition.Title),
                        "job titles are unique: " + definition.Title);
                    Assert(resumeIds.Contains(definition.ResumeId),
                        "job maps to an existing resume family: " + definition.Title);
                }
            }

            HashSet<string> campaignTitles = new HashSet<string>();
            for (int index = 0; index < CampaignRules.TotalLevels; index++)
            {
                CampaignLevelDefinition level = CampaignRules.GetLevel(index);
                Assert(!string.IsNullOrEmpty(level.JobTitle) &&
                       !string.IsNullOrEmpty(level.JobTrack) &&
                       resumeIds.Contains(level.ResumeId),
                    "campaign level carries a playable job and matching resume family");
                campaignTitles.Add(level.JobTitle);
            }
            Assert(campaignTitles.Count == CampaignRules.TotalLevels,
                "144 different jobs appear across the campaign");

            foreach (string family in resumeIds)
            {
                int quickCount = 0, levelCount = 0;
                for (int slot=0; slot<JobCatalog.TotalJobs; slot++)
                    if (JobCatalog.GetBySlot(slot).ResumeId == family) quickCount++;
                for (int level=0; level<CampaignRules.TotalLevels; level++)
                    if (CampaignRules.GetLevel(level).ResumeId == family) levelCount++;
                Assert(quickCount == 12 && levelCount == 9, "Unequal industry weight: " + family);
            }
            for (int seed = -2; seed < 40; seed++)
            {
                RunDifficultySettings quick = CampaignRules.CreateQuickSettings(seed);
                JobDefinition expected = JobCatalog.GetBySlot(seed);
                Assert(quick.JobTitle == expected.Title &&
                       quick.JobTrack == expected.Track &&
                       quick.ResumeId == expected.ResumeId,
                    "quick interview selects a valid job and matching resume family");
            }
        }

        private static void TestContentValidatorAcceptsValidFixture()
        {
            ContentValidationResult result = ContentValidator.Validate(
                new List<ResumeData> { BuildValidResume("valid-resume") },
                1,
                1);
            Assert(result.IsValid, "valid content fixture passes: " + result.ToErrorText());
        }

        private static void TestContentValidatorRejectsBrokenContent()
        {
            ResumeData duplicateTopics = BuildValidResume("duplicate-topics");
            duplicateTopics.Questions.Add(duplicateTopics.Questions[0].Clone());
            ContentValidationResult result = ContentValidator.Validate(
                new List<ResumeData> { duplicateTopics },
                1,
                1);
            Assert(!result.IsValid && result.ToErrorText().Contains("重复 Topic"),
                "duplicate question topics are reported with context");

            ResumeData brokenOption = BuildValidResume("broken-option");
            brokenOption.Questions[0].Polish.Kind = AnswerKind.Honest;
            brokenOption.Questions[0].Honest.Text = "";
            result = ContentValidator.Validate(
                new List<ResumeData> { brokenOption },
                1,
                1);
            Assert(!result.IsValid &&
                   result.ToErrorText().Contains("Polish.Kind") &&
                   result.ToErrorText().Contains("Honest.Text"),
                "wrong enum wiring and empty option text are detected");

            ResumeData brokenTarget = BuildValidResume("broken-target");
            brokenTarget.Questions[0].Target = "missing-entry";
            result = ContentValidator.Validate(
                new List<ResumeData> { brokenTarget },
                1,
                1);
            Assert(!result.IsValid && result.ToErrorText().Contains("Target 不受支持"),
                "question targets must use a supported paper-entry slot");

            ResumeData first = BuildValidResume("same-id");
            ResumeData second = BuildValidResume("same-id");
            result = ContentValidator.Validate(
                new List<ResumeData> { first, second },
                2,
                1);
            Assert(!result.IsValid && result.ToErrorText().Contains("重复 Id"),
                "duplicate resume identifiers are detected");
        }

        private static ResumeData BuildValidResume(string id)
        {
            return new ResumeData
            {
                Id = id,
                Role = "测试岗位",
                Company = "测试公司",
                Candidate = "测试候选人",
                Age = 26,
                Summary = "负责过真实项目并积累了可核对的成果。",
                Gap = "缺少更大规模项目的经验。",
                CandidatePortrait = "candidate_test",
                InterviewerPortrait = "boss_test",
                InterviewerName = "测试面试官",
                InterviewerTitle = "业务负责人",
                AccentHex = "#2F6BFF",
                Skills = new List<string> { "测试技能" },
                Original = new List<ResumeEntryData>
                {
                    new ResumeEntryData("edu", "教育经历", "完成相关课程与项目。"),
                    new ResumeEntryData("exp1", "工作经历", "参与需求分析与交付。"),
                    new ResumeEntryData("exp2", "项目经历", "负责项目设计与复盘。"),
                    new ResumeEntryData("skill", "技能", "熟悉测试工具与协作流程。")
                },
                Questions = new List<QuestionData>
                {
                    new QuestionData
                    {
                        Topic = "测试问题",
                        Stamp = "经历核验",
                        Target = "exp1",
                        Prompt = "请说明你在这段经历中的具体职责。",
                        Honest = new AnswerOptionData(
                            AnswerKind.Honest, "我负责需求梳理和交付。", "请继续说明。", "反馈"),
                        Polish = new AnswerOptionData(
                            AnswerKind.Polish, "我推动了需求到交付的闭环。", "证据在哪里？", "反馈"),
                        Stretch = new AnswerOptionData(
                            AnswerKind.Stretch, "我独自负责了整个部门。", "具体规模是多少？", "反馈")
                    }
                }
            };
        }

        private static void Assert(bool condition, string name)
        {
            if (!condition)
            {
                throw new InvalidOperationException("Architecture smoke test failed: " + name);
            }
        }
    }
}
