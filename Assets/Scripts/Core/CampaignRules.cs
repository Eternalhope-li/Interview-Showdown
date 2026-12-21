using System;
using System.Collections.Generic;

namespace InterviewSimulator.Core
{
    public static class CampaignRules
    {
        public const int ChapterCount = 12;
        public const int LevelsPerChapter = 12;
        public const int TotalLevels = ChapterCount * LevelsPerChapter;
        public const int QuestionsPerLevel = 8;

        private static readonly string[] ChapterTitles =
        {
            "实习试炼",
            "校招初筛",
            "岗位复面",
            "业务深潜",
            "压力面试",
            "证据核查",
            "群面突围",
            "异地终面",
            "风险审查",
            "总监面试",
            "合伙人面",
            "Offer 决战"
        };

        private static readonly string[] StageNames =
        {
            "入场测试",
            "基础核查",
            "经历深挖",
            "案例推演",
            "临场追问",
            "交叉验证",
            "压力回合",
            "风险抉择",
            "即兴拆解",
            "终面复核",
            "条件谈判",
            "最终拍板"
        };

        private static List<CampaignLevelDefinition> campaign;

        public static IReadOnlyList<CampaignLevelDefinition> AllLevels
        {
            get
            {
                if (campaign == null)
                {
                    campaign = BuildCampaign();
                }
                return campaign;
            }
        }

        public static CampaignLevelDefinition GetLevel(int zeroBasedIndex)
        {
            IReadOnlyList<CampaignLevelDefinition> levels = AllLevels;
            if (zeroBasedIndex < 0 || zeroBasedIndex >= levels.Count)
            {
                throw new ArgumentOutOfRangeException("zeroBasedIndex");
            }
            return levels[zeroBasedIndex];
        }

        public static RunDifficultySettings CreateQuickSettings(int seed)
        {
            int tier = 1 + PositiveMod(seed, 3);
            RunDifficultySettings settings =
                CreateDifficultySettings(tier, RunModifier.None, false, InterviewerStyle.Narrative);
            settings.EventSeed = seed;
            JobDefinition job = JobCatalog.GetBySlot(seed);
            settings.JobTitle = job.Title;
            settings.JobTrack = job.Track;
            settings.ResumeId = job.ResumeId;
            return settings;
        }

        public static RunDifficultySettings CreateLevelSettings(
            CampaignLevelDefinition level,
            int seed)
        {
            if (level == null)
            {
                throw new ArgumentNullException("level");
            }

            int roll = PositiveMod(seed, 6);
            int jitter = roll == 0 ? 1 : roll == 1 ? -1 : 0;
            int tier = Clamp(level.Difficulty + jitter, 1, ChapterCount);
            RunDifficultySettings settings = CreateDifficultySettings(
                tier,
                level.Modifier,
                false,
                InterviewerStyle.Narrative);
            settings.EventSeed = seed;
            settings.Threat = level.Threat;
            settings.ModifierLabel = level.ModifierLabel;
            settings.JobTitle = level.JobTitle;
            settings.JobTrack = level.JobTrack;
            settings.ResumeId = level.ResumeId;
            return settings;
        }

        public static RunDifficultySettings CreateDifficultySettings(
            int tier,
            RunModifier modifier,
            bool hasStyleOverride,
            InterviewerStyle styleOverride)
        {
            int clampedTier = Clamp(tier, 1, ChapterCount);
            int step = clampedTier - 1;
            RunDifficultySettings settings = new RunDifficultySettings
            {
                Tier = clampedTier,
                Band = GetDifficultyBand(clampedTier),
                Label = "难度 " + clampedTier.ToString("00") + " · " + GetDifficultyBand(clampedTier),
                Modifier = modifier,
                ModifierLabel = GetModifierLabel(modifier),
                Threat = GetDefaultThreat(modifier),
                StartingOfferBonus = -(step / 2),
                StartingTrustBonus = -(step / 3),
                StartingIntegrityBonus = -(step / 5),
                StartingEvidenceBonus = clampedTier >= 8 ? -1 : 0,
                StartingPressure = Math.Min(24, step * 2),
                PressureRamp = (clampedTier >= 7 ? 1 : 0) + (clampedTier >= 11 ? 1 : 0),
                FinalReviewFloorBonus = step / 3,
                EvidenceBufferPenalty = clampedTier >= 10 ? 1 : 0,
                RecoveryPenalty = clampedTier >= 9 ? 1 : 0,
                HasStyleOverride = hasStyleOverride,
                StyleOverride = styleOverride
            };

            if (modifier == RunModifier.TightEvidence)
            {
                settings.StartingEvidenceBonus -= 1;
                settings.EvidenceBufferPenalty += 1;
                settings.Threat = "证据紧绌";
            }
            else if (modifier == RunModifier.RisingPressure)
            {
                settings.StartingPressure += 8;
                settings.PressureRamp += 1;
                settings.Threat = "压力滚雪球";
            }
            else if (modifier == RunModifier.StrictFinalReview)
            {
                settings.FinalReviewFloorBonus += 8;
                settings.Threat = "终面高压线";
            }
            else if (modifier == RunModifier.SharpFollowUp)
            {
                settings.RecoveryPenalty += 1;
                if (clampedTier >= 4)
                {
                    settings.PressureRamp += 1;
                }
                settings.Threat = "追问不留空档";
            }
            else if (modifier == RunModifier.ResultsStyle)
            {
                settings.HasStyleOverride = true;
                settings.StyleOverride = InterviewerStyle.Results;
                settings.Threat = "结果派突击";
            }
            else if (modifier == RunModifier.EvidenceStyle)
            {
                settings.HasStyleOverride = true;
                settings.StyleOverride = InterviewerStyle.Evidence;
                settings.Threat = "证据派复核";
            }
            else if (modifier == RunModifier.NarrativeStyle)
            {
                settings.HasStyleOverride = true;
                settings.StyleOverride = InterviewerStyle.Narrative;
                settings.Threat = "表达派控场";
            }
            else if (modifier == RunModifier.RiskStyle)
            {
                settings.HasStyleOverride = true;
                settings.StyleOverride = InterviewerStyle.Risk;
                settings.Threat = "风险派盯防";
            }

            settings.StartingPressure = Math.Max(0, settings.StartingPressure);
            settings.EvidenceBufferPenalty = Math.Max(0, settings.EvidenceBufferPenalty);
            settings.RecoveryPenalty = Math.Max(0, settings.RecoveryPenalty);
            return settings;
        }

        public static List<QuestionData> BuildQuestionSet(
            ResumeData resume,
            int seed,
            int count,
            string avoidSignature)
        {
            if (resume == null || resume.Questions == null || resume.Questions.Count == 0)
            {
                throw new ArgumentException("A resume question pool is required.", "resume");
            }

            int targetCount = Clamp(count, 1, resume.Questions.Count);
            List<int> indices = new List<int>(resume.Questions.Count);
            for (int i = 0; i < resume.Questions.Count; i++)
            {
                indices.Add(i);
            }

            List<QuestionData> fallback = null;
            for (int attempt = 0; attempt < 18; attempt++)
            {
                Random random = new Random(unchecked(seed + attempt * 7919 + StableHash(resume.Id)));
                for (int i = indices.Count - 1; i > 0; i--)
                {
                    int swap = random.Next(i + 1);
                    int current = indices[i];
                    indices[i] = indices[swap];
                    indices[swap] = current;
                }

                List<QuestionData> selected = new List<QuestionData>(targetCount);
                for (int i = 0; i < targetCount; i++)
                {
                    selected.Add(resume.Questions[indices[i]]);
                }
                // Dual-project papers always cover both responsibilities and the two distinct records.
                if (targetCount == 8 && !string.IsNullOrEmpty(resume.Questions[0].WrongEvidence))
                {
                    selected.Clear();
                    foreach (string target in new[] { "exp1", "exp2" })
                    {
                        var group = new List<QuestionData>();
                        foreach (int idx in indices)
                            if (resume.Questions[idx].Target == target) group.Add(resume.Questions[idx]);
                        bool primary = target == "exp1";
                        var scenario = group.Find(q => q.Stamp == (primary ? "变更" : "复核"));
                        var scope = group.Find(q => primary ? q.Stamp == "履历" : q.NeedsBoundary);
                        if (scenario == null || scope == null) throw new ArgumentException("Incomplete case: " + resume.Id);
                        group.Remove(scope);
                        group.Remove(scenario);
                        // The rebuttal and the live drill use the same experiment: draw only one.
                        if (!primary)
                        {
                            var rebuttal = group.Find(q => q.Stamp == "质询");
                            if (random.Next(2) == 0) scenario = rebuttal;
                            group.Remove(rebuttal);
                        }
                        selected.Add(scope);
                        selected.Add(scenario);
                        // Avoid two prompts that share the same expected follow-up answer.
                        selected.Add(group[0]);
                        selected.Add(group.Find(q => q != group[0] &&
                            (!q.NeedsBoundary || !group[0].NeedsBoundary || q.BoundaryLine != group[0].BoundaryLine) &&
                            (q.NeedsBoundary || group[0].NeedsBoundary || q.EvidenceLine != group[0].EvidenceLine)));
                    }
                    for (int i = selected.Count - 1; i > 0; i--)
                    {
                        int swap = random.Next(i+1);
                        QuestionData tmp = selected[i];
                        selected[i] = selected[swap];
                        selected[swap] = tmp;
                    }
                    // Keep the shuffled order within each project and alternate their questions.
                    var first = selected.FindAll(q => q.Target == selected[0].Target);
                    var second = selected.FindAll(q => q.Target != selected[0].Target);
                    for (int i = 0; i < first.Count; i++)
                    {
                        selected[2*i] = first[i];
                        selected[2*i+1] = second[i];
                    }
                }
                fallback = selected;
                if (string.IsNullOrEmpty(avoidSignature) ||
                    QuestionSignature(selected) != avoidSignature)
                {
                    return selected;
                }
            }

            if (fallback != null && fallback.Count > 1)
            {
                QuestionData first = fallback[0];
                fallback.RemoveAt(0);
                fallback.Add(first);
            }
            return fallback;
        }

        public static string QuestionSignature(IList<QuestionData> questions)
        {
            if (questions == null || questions.Count == 0)
            {
                return "";
            }
            string[] parts = new string[questions.Count];
            for (int i = 0; i < questions.Count; i++)
            {
                QuestionData question = questions[i];
                parts[i] = question == null
                    ? ""
                    : (question.Topic ?? "") + ":" + (question.Prompt ?? "");
            }
            return string.Join("|", parts);
        }

        public static bool IsPassingEnding(EndingData ending)
        {
            return ending != null &&
                   !string.IsNullOrEmpty(ending.Verdict) &&
                   ending.Verdict.Contains("录用");
        }

        public static float CompletionRatio(int completedLevels)
        {
            return Clamp(completedLevels, 0, TotalLevels) / (float)TotalLevels;
        }

        public static string GetChapterTitle(int oneBasedChapter)
        {
            int chapter = Clamp(oneBasedChapter, 1, ChapterCount) - 1;
            return ChapterTitles[chapter];
        }

        private static List<CampaignLevelDefinition> BuildCampaign()
        {
            List<CampaignLevelDefinition> levels = new List<CampaignLevelDefinition>(TotalLevels);
            for (int index = 0; index < TotalLevels; index++)
            {
                int chapter = index / LevelsPerChapter;
                int levelInChapter = index % LevelsPerChapter;
                int jitterPattern = PositiveMod(index * 17 + chapter * 5 + 3, 6);
                int jitter = jitterPattern == 0 ? 1 : jitterPattern == 1 ? -1 : 0;
                int difficulty = Clamp(chapter + 1 + jitter, 1, ChapterCount);
                RunModifier modifier = (RunModifier)PositiveMod(levelInChapter + chapter * 2, 9);
                string chapterTitle = ChapterTitles[chapter];
                string stageName = StageNames[levelInChapter];
                JobDefinition job = JobCatalog.GetForLevel(index);
                levels.Add(new CampaignLevelDefinition
                {
                    Index = index,
                    Chapter = chapter + 1,
                    LevelInChapter = levelInChapter + 1,
                    Id = "C" + (chapter + 1).ToString("00") + "-L" + (levelInChapter + 1).ToString("00"),
                    ChapterTitle = chapterTitle,
                    Title = chapterTitle + " · " + stageName,
                    Difficulty = difficulty,
                    DifficultyBand = GetDifficultyBand(difficulty),
                    Modifier = modifier,
                    Threat = GetDefaultThreat(modifier),
                    ModifierLabel = GetModifierLabel(modifier),
                    Brief = BuildLevelBrief(chapterTitle, stageName, difficulty, modifier),
                    JobTitle = job.Title,
                    JobTrack = job.Track,
                    ResumeId = job.ResumeId
                });
            }
            return levels;
        }

        private static string BuildLevelBrief(
            string chapterTitle,
            string stageName,
            int difficulty,
            RunModifier modifier)
        {
            return chapterTitle + "第 " + stageName + " 场。难度 " +
                   difficulty.ToString("00") + "，" + GetModifierLabel(modifier) + "。";
        }

        private static string GetDifficultyBand(int tier)
        {
            if (tier >= 10) return "地狱";
            if (tier >= 7) return "高压";
            if (tier >= 4) return "进阶";
            return "常规";
        }

        private static string GetDefaultThreat(RunModifier modifier)
        {
            switch (modifier)
            {
                case RunModifier.TightEvidence:
                    return "证据紧绌";
                case RunModifier.RisingPressure:
                    return "压力滚雪球";
                case RunModifier.StrictFinalReview:
                    return "终面高压线";
                case RunModifier.SharpFollowUp:
                    return "追问不留空档";
                case RunModifier.ResultsStyle:
                    return "结果派突击";
                case RunModifier.EvidenceStyle:
                    return "证据派复核";
                case RunModifier.NarrativeStyle:
                    return "表达派控场";
                case RunModifier.RiskStyle:
                    return "风险派盯防";
                default:
                    return "标准面试";
            }
        }

        private static string GetModifierLabel(RunModifier modifier)
        {
            switch (modifier)
            {
                case RunModifier.TightEvidence:
                    return "开局少 1 份证据，护盘能力下降";
                case RunModifier.RisingPressure:
                    return "开局压力 +8，正向回答压力涨得更快";
                case RunModifier.StrictFinalReview:
                    return "终面四轮审查底线额外 +8";
                case RunModifier.SharpFollowUp:
                    return "降压更弱，进中段后加压更快";
                case RunModifier.ResultsStyle:
                    return "本关面试官切换为结果派";
                case RunModifier.EvidenceStyle:
                    return "本关面试官切换为证据派";
                case RunModifier.NarrativeStyle:
                    return "本关面试官切换为表达派";
                case RunModifier.RiskStyle:
                    return "本关面试官切换为风险派";
                default:
                    return "无附加规则";
            }
        }

        private static int PositiveMod(int value, int divisor)
        {
            int result = value % divisor;
            return result < 0 ? result + divisor : result;
        }

        private static int StableHash(string value)
        {
            unchecked
            {
                int hash = 23;
                if (value != null)
                {
                    for (int i = 0; i < value.Length; i++)
                    {
                        hash = hash * 31 + value[i];
                    }
                }
                return hash;
            }
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return value < minimum ? minimum : value > maximum ? maximum : value;
        }
    }
}
