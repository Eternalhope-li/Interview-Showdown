using System;
using System.Collections.Generic;

namespace InterviewSimulator.Core
{
    public static class GameRules
    {
        public const int StartingOffer = 26;
        public const int StartingTrust = 56;
        public const int StartingIntegrity = 72;
        public const int StartingEvidence = 2;
        public const int MaxEvidence = 4;
        public const int BufferPerEvidence = 6;
        public const int PressureWatchThreshold = 35;
        public const int PressureHighThreshold = 65;
        public const int PressureLockdownThreshold = 85;
        public const int FinalReviewRoundCount = 4;
        public const int FinalReviewBufferPenalty = 2;
        public const int EventsPerFullRun = 2;
        public const int EventMinimumQuestions = 8;
        public const int StartingFocus = 2;
        public const int MaxFocus = 3;
        public const int TempoHandSize = 3;
        public const int WaterPressureRelief = 12;
        public const int WaterOfferCap = 8;
        public const int TempoPerResponseBonus = 2;
        public const int TempoPressureRelief = 6;
        public const int TempoLossProtection = 4;
        public const int PortfolioSalvageOfferBonus = 3;
        public const int PortfolioSalvageTrustBonus = 2;
        public const int MasteredWaterPressureRelief = 16;
        public const int MasteredWaterOfferCap = 10;
        public const int MasteredTempoPerResponseBonus = 3;
        public const int MasteredTempoPressureRelief = 9;
        public const int MasteredTempoLossProtection = 6;
        public const int MasteredPortfolioSalvageOfferBonus = 4;
        public const int MasteredPortfolioSalvageTrustBonus = 3;
        public const int RhythmOfferBonus = 6;
        public const int RhythmTrustBonus = 4;
        public const int TempoCardMasteryUses = 2;
        public const int MaxPressure = 100;
        public const int AgendaConcessionPressure = 2;
        public const int AgendaClaimOfferTarget = 10;

        public static int GetAgendaConcessionPressureCost(int currentPressure)
        {
            return Math.Min(
                AgendaConcessionPressure,
                MaxPressure - ClampPressure(currentPressure));
        }

        public static InterviewEventKind GetScheduledEventKind(
            int seed,
            int totalQuestions,
            int questionIndex,
            out int eventOrdinal)
        {
            eventOrdinal = 0;
            if (totalQuestions < EventMinimumQuestions ||
                questionIndex < 0 ||
                questionIndex >= totalQuestions)
            {
                return InterviewEventKind.None;
            }

            int normalized = NormalizeEventSeed(seed);
            int firstRound = 2 + normalized % 2;
            int secondRound = 5 + (normalized / 7) % 2;
            int firstIndex = (normalized / 13) % 5;
            if (questionIndex == firstRound)
            {
                eventOrdinal = 1;
                return (InterviewEventKind)(firstIndex + 1);
            }
            if (questionIndex == secondRound)
            {
                eventOrdinal = 2;
                int secondIndex = (firstIndex + 1 + (normalized / 17) % 4) % 5;
                return (InterviewEventKind)(secondIndex + 1);
            }
            return InterviewEventKind.None;
        }

        public static InterviewEventData GetInterviewEvent(InterviewEventKind kind)
        {
            switch (kind)
            {
                case InterviewEventKind.EvidenceFreeze:
                    return new InterviewEventData
                    {
                        Kind = kind,
                        Id = "evidence-freeze",
                        Title = "背调封存",
                        Rule = "护盘失效 · 零损失：录用+6 可信+4；有损失：诚信-4"
                    };
                case InterviewEventKind.PressureProbe:
                    return new InterviewEventData
                    {
                        Kind = kind,
                        Id = "pressure-probe",
                        Title = "压力探底",
                        Rule = "开场审查+10 · 压回开场值：录用+6 可信+4；否则可信-5 审查+4"
                    };
                case InterviewEventKind.TrackBack:
                    return new InterviewEventData
                    {
                        Kind = kind,
                        Id = "track-back",
                        Title = "履历回查",
                        Rule = "同一经历前后一致并答对追问，可信+6。夸大或偏题扣分"
                    };
                case InterviewEventKind.DetailCheck:
                    return new InterviewEventData
                    {
                        Kind = kind,
                        Id = "detail-check",
                        Title = "细节核验",
                        Rule = "拿到核对细节：录用+7 可信+3；否则可信-3 诚信-3 审查+6"
                    };
                case InterviewEventKind.RiskAudit:
                    return new InterviewEventData
                    {
                        Kind = kind,
                        Id = "risk-audit",
                        Title = "风险复核",
                        Rule = "可信与诚信不下降：录用+5 诚信+4；否则录用-5 诚信-6 审查+5"
                    };
                default:
                    return null;
            }
        }

        public static InterviewAgendaData GetRoundAgenda(
            InterviewerStyle style,
            InterviewerFocus focus,
            InterviewEventKind eventKind,
            int questionIndex,
            int totalQuestions)
        {
            if (questionIndex < 0 || questionIndex >= totalQuestions)
            {
                return null;
            }

            InterviewAgendaKind kind = InterviewAgendaKind.None;
            // Results interviewers keep their signature question on the record.
            // Every other round still reacts to the player's latest probe stance.
            int resultsCheckpointStride = Math.Max(3, (totalQuestions + 2) / 3);
            bool resultsCheckpoint = style == InterviewerStyle.Results &&
                                     questionIndex % resultsCheckpointStride == 0;
            if (resultsCheckpoint)
            {
                kind = InterviewAgendaKind.ClaimResult;
            }
            else if (focus == InterviewerFocus.Details)
            {
                kind = InterviewAgendaKind.VerifyDetails;
            }
            else if (focus == InterviewerFocus.Consistency)
            {
                kind = InterviewAgendaKind.HoldStory;
            }
            else if (focus == InterviewerFocus.Pressure)
            {
                kind = InterviewAgendaKind.BreakRhythm;
            }
            else if (eventKind == InterviewEventKind.EvidenceFreeze ||
                     eventKind == InterviewEventKind.DetailCheck)
            {
                kind = InterviewAgendaKind.VerifyDetails;
            }
            else if (eventKind == InterviewEventKind.TrackBack)
            {
                kind = InterviewAgendaKind.HoldStory;
            }
            else if (eventKind == InterviewEventKind.PressureProbe ||
                     eventKind == InterviewEventKind.RiskAudit)
            {
                kind = InterviewAgendaKind.BreakRhythm;
            }
            else
            {
                switch (style)
                {
                    case InterviewerStyle.Evidence:
                        kind = InterviewAgendaKind.VerifyDetails;
                        break;
                    case InterviewerStyle.Narrative:
                        kind = InterviewAgendaKind.HoldStory;
                        break;
                    case InterviewerStyle.Risk:
                        kind = InterviewAgendaKind.BreakRhythm;
                        break;
                    default:
                        kind = InterviewAgendaKind.ClaimResult;
                        break;
                }
            }

            return GetInterviewAgenda(kind);
        }

        public static InterviewAgendaData GetInterviewAgenda(InterviewAgendaKind kind)
        {
            switch (kind)
            {
                case InterviewAgendaKind.VerifyDetails:
                    return new InterviewAgendaData
                    {
                        Kind = kind,
                        Id = "verify-details",
                        Title = "摊开底稿",
                        Cue = "把你写在纸上的东西拿出来。",
                        Condition = "本轮兑现证据，或打出「举证」牌",
                        Reward = "录用 +5 / 可信 +3",
                        Penalty = "失守：审查 +4"
                    };
                case InterviewAgendaKind.HoldStory:
                    return new InterviewAgendaData
                    {
                        Kind = kind,
                        Id = "hold-story",
                        Title = "守住说法",
                        Cue = "我想确认，你还是刚才那个说法。",
                        Condition = "延续已定口径（闪避与抬杠不算），或打出「定调」牌",
                        Reward = "录用 +3 / 可信 +5",
                        Penalty = "失守：可信 -2 / 审查 +3"
                    };
                case InterviewAgendaKind.BreakRhythm:
                    return new InterviewAgendaData
                    {
                        Kind = kind,
                        Id = "break-rhythm",
                        Title = "稳住节奏",
                        Cue = "行，那我再压一轮。看你能不能顶住。",
                        Condition = "本轮审查低于开场，或打出「稳场」牌",
                        Reward = "可信 +5 / 诚信 +2",
                        Penalty = "失守：审查 +4"
                    };
                case InterviewAgendaKind.ClaimResult:
                    return new InterviewAgendaData
                    {
                        Kind = kind,
                        Id = "claim-result",
                        Title = "拿出结果",
                        Cue = "过程我听见了。现在，给我一个值得加码的结果。",
                        Condition = "本轮录用净增至少 " + AgendaClaimOfferTarget,
                        Reward = "可信 +5 / 诚信 +2",
                        Penalty = "失守：录用 -4"
                    };
                default:
                    return null;
            }
        }

        private static int NormalizeEventSeed(int seed)
        {
            return (int)(unchecked((uint)seed) % 2147483646u) + 1;
        }

        public static List<TempoCardKind> GetTempoHand(
            int seed,
            int totalQuestions,
            int questionIndex)
        {
            List<TempoCardKind> hand = new List<TempoCardKind>
            {
                TempoCardKind.Water,
                TempoCardKind.Portfolio,
                TempoCardKind.Rehearse,
                TempoCardKind.Breather,
                TempoCardKind.Composure,
                TempoCardKind.Steady
            };
            if (hand.Count < TempoHandSize || questionIndex < 0 || questionIndex >= totalQuestions)
            {
                return hand.GetRange(0, Math.Min(TempoHandSize, hand.Count));
            }

            string previousSignature = questionIndex > 0
                ? TempoHandSignature(GetTempoHand(seed, totalQuestions, questionIndex - 1))
                : "";
            for (int attempt = 0; attempt < 8; attempt++)
            {
                List<TempoCardKind> candidate = DrawTempoHand(
                    unchecked(seed + attempt * 104729),
                    questionIndex);
                if (TempoHandSignature(candidate) != previousSignature)
                {
                    return candidate;
                }
            }
            List<TempoCardKind> fallback = DrawTempoHand(seed, questionIndex);
            if (TempoHandSignature(fallback) == previousSignature)
            {
                TempoCardKind first = fallback[0];
                fallback.RemoveAt(0);
                fallback.Add(first);
            }
            return fallback;
        }

        public static string TempoHandSignature(IList<TempoCardKind> hand)
        {
            if (hand == null || hand.Count == 0)
            {
                return "";
            }
            string[] ids = new string[hand.Count];
            for (int i = 0; i < hand.Count; i++)
            {
                ids[i] = hand[i].ToString();
            }
            return string.Join(",", ids);
        }

        public static bool TempoEffectIsEnhanced(int uses, bool alreadyPlayed)
        {
            // The active card has already been counted by UseTempoCard.
            return uses + (alreadyPlayed ? 0 : 1) >= TempoCardMasteryUses;
        }

        public static string TempoEffect(TempoCardKind kind, bool enhanced)
        {
            int protection = enhanced ? MasteredTempoLossProtection : TempoLossProtection;
            switch (kind)
            {
                case TempoCardKind.Water:
                    return "审查 −" + (enhanced ? MasteredWaterPressureRelief : WaterPressureRelief) +
                        "，本轮录用最多 +" + (enhanced ? MasteredWaterOfferCap : WaterOfferCap);
                case TempoCardKind.Portfolio:
                    return "证据 +1，兑现时录用 +" + (enhanced ? MasteredPortfolioSalvageOfferBonus : PortfolioSalvageOfferBonus) +
                        " 可信 +" + (enhanced ? MasteredPortfolioSalvageTrustBonus : PortfolioSalvageTrustBonus);
                case TempoCardKind.Rehearse:
                    return "每次录用加分时再 +" + (enhanced ? MasteredTempoPerResponseBonus : TempoPerResponseBonus);
                case TempoCardKind.Breather:
                    return "每次审查上升时少加 " + (enhanced ? MasteredTempoPressureRelief : TempoPressureRelief) + " 点";
                case TempoCardKind.Composure:
                    return "每次诚信扣分时少扣 " + protection + " 点";
                case TempoCardKind.Steady:
                    return "每次可信扣分时少扣 " + protection + " 点";
                default:
                    return "";
            }
        }

        public static TempoCardData GetTempoCard(TempoCardKind kind)
        {
            switch (kind)
            {
                case TempoCardKind.Water:
                    return new TempoCardData
                    {
                        Kind = kind,
                        Family = TempoCardFamily.Guard,
                        Id = "water",
                        Title = "润喉",
                        Glyph = "缓",
                        FamilyLabel = "稳场",
                        FamilyGlyph = "守",
                        Rule = TempoEffect(kind, false),
                        MasteryRule = TempoEffect(kind, true)
                    };
                case TempoCardKind.Portfolio:
                    return new TempoCardData
                    {
                        Kind = kind,
                        Family = TempoCardFamily.Proof,
                        Id = "portfolio",
                        Title = "摊开作品",
                        Glyph = "证",
                        FamilyLabel = "举证",
                        FamilyGlyph = "证",
                        Rule = TempoEffect(kind, false),
                        MasteryRule = TempoEffect(kind, true)
                    };
                case TempoCardKind.Rehearse:
                    return new TempoCardData
                    {
                        Kind = kind,
                        Family = TempoCardFamily.Frame,
                        Id = "rehearse",
                        Title = "预演一遍",
                        Glyph = "演",
                        FamilyLabel = "定调",
                        FamilyGlyph = "调",
                        Rule = TempoEffect(kind, false),
                        MasteryRule = TempoEffect(kind, true)
                    };
                case TempoCardKind.Breather:
                    return new TempoCardData
                    {
                        Kind = kind,
                        Family = TempoCardFamily.Guard,
                        Id = "breather",
                        Title = "慢半拍",
                        Glyph = "拍",
                        FamilyLabel = "稳场",
                        FamilyGlyph = "守",
                        Rule = TempoEffect(kind, false),
                        MasteryRule = TempoEffect(kind, true)
                    };
                case TempoCardKind.Composure:
                    return new TempoCardData
                    {
                        Kind = kind,
                        Family = TempoCardFamily.Guard,
                        Id = "composure",
                        Title = "守住底线",
                        Glyph = "诚",
                        FamilyLabel = "稳场",
                        FamilyGlyph = "守",
                        Rule = TempoEffect(kind, false),
                        MasteryRule = TempoEffect(kind, true)
                    };
                case TempoCardKind.Steady:
                    return new TempoCardData
                    {
                        Kind = kind,
                        Family = TempoCardFamily.Guard,
                        Id = "steady",
                        Title = "稳住眼神",
                        Glyph = "稳",
                        FamilyLabel = "稳场",
                        FamilyGlyph = "守",
                        Rule = TempoEffect(kind, false),
                        MasteryRule = TempoEffect(kind, true)
                    };
                default:
                    return null;
            }
        }

        public static string GetTempoFamilyLabel(TempoCardFamily family)
        {
            switch (family)
            {
                case TempoCardFamily.Proof:
                    return "举证";
                case TempoCardFamily.Frame:
                    return "定调";
                default:
                    return "稳场";
            }
        }

        public static string GetTempoFamilyGlyph(TempoCardFamily family)
        {
            switch (family)
            {
                case TempoCardFamily.Proof:
                    return "证";
                case TempoCardFamily.Frame:
                    return "调";
                default:
                    return "守";
            }
        }

        public static List<TempoCardKind> GetTempoDeck()
        {
            return new List<TempoCardKind>
            {
                TempoCardKind.Water,
                TempoCardKind.Portfolio,
                TempoCardKind.Rehearse,
                TempoCardKind.Breather,
                TempoCardKind.Composure,
                TempoCardKind.Steady
            };
        }

        public static List<TempoCardKind> ShuffleTempoCards(int seed, IList<TempoCardKind> source)
        {
            List<TempoCardKind> shuffled = new List<TempoCardKind>();
            if (source == null)
            {
                return shuffled;
            }
            for (int i = 0; i < source.Count; i++)
            {
                shuffled.Add(source[i]);
            }
            unchecked
            {
                Random random = new Random((int)(((uint)seed * 2654435761u ^ 0xA511E9B3u) & 0x7fffffff));
                for (int i = shuffled.Count - 1; i > 0; i--)
                {
                    int swap = random.Next(i + 1);
                    TempoCardKind current = shuffled[i];
                    shuffled[i] = shuffled[swap];
                    shuffled[swap] = current;
                }
            }
            return shuffled;
        }

        private static List<TempoCardKind> DrawTempoHand(int seed, int questionIndex)
        {
            List<TempoCardKind> pool = new List<TempoCardKind>
            {
                TempoCardKind.Water,
                TempoCardKind.Portfolio,
                TempoCardKind.Rehearse,
                TempoCardKind.Breather,
                TempoCardKind.Composure,
                TempoCardKind.Steady
            };
            unchecked
            {
                uint mixed = (uint)seed * 2654435761u ^
                             (uint)(questionIndex + 1) * 2246822519u ^
                             0x9E3779B9u;
                Random random = new Random((int)(mixed & 0x7fffffff));
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int swap = random.Next(i + 1);
                    TempoCardKind current = pool[i];
                    pool[i] = pool[swap];
                    pool[swap] = current;
                }
            }
            return pool.GetRange(0, TempoHandSize);
        }

        public static InterviewerStyle GetInterviewerStyle(string resumeId)
        {
            switch (resumeId)
            {
                case "product":
                case "retail": case "food": case "coffee-growth":
                    return InterviewerStyle.Results;
                case "farm": case "teacher":
                case "ux":
                case "frontend-dev":
                    return InterviewerStyle.Evidence;
                case "brand-planner":
                    return InterviewerStyle.Narrative;
                case "factory": case "logistics": case "accounting":
                case "qa":
                case "data-analyst":
                    return InterviewerStyle.Risk;
                default:
                    return InterviewerStyle.Narrative;
            }
        }

        public static string GetStyleLabel(InterviewerStyle style)
        {
            switch (style)
            {
                case InterviewerStyle.Results:
                    return "结果派";
                case InterviewerStyle.Evidence:
                    return "证据派";
                case InterviewerStyle.Risk:
                    return "风险派";
                default:
                    return "表达派";
            }
        }

        public static string GetStyleHint(InterviewerStyle style)
        {
            switch (style)
            {
                case InterviewerStyle.Results:
                    return "重结果 · 空泛细节会掉价";
                case InterviewerStyle.Evidence:
                    return "重过程 · 证据决定回报";
                case InterviewerStyle.Risk:
                    return "重边界 · 高压惩罚最重";
                default:
                    return "重叙事 · 精修更吃香";
            }
        }

        public static int ClampPressure(int pressure)
        {
            return pressure < 0 ? 0 : pressure > MaxPressure ? MaxPressure : pressure;
        }

        public static PressureBand GetPressureBand(int pressure)
        {
            int value = ClampPressure(pressure);
            if (value >= PressureLockdownThreshold)
            {
                return PressureBand.Lockdown;
            }
            if (value >= PressureHighThreshold)
            {
                return PressureBand.High;
            }
            if (value >= PressureWatchThreshold)
            {
                return PressureBand.Watched;
            }
            return PressureBand.Calm;
        }

        public static string GetPressureBandLabel(int pressure)
        {
            switch (GetPressureBand(pressure))
            {
                case PressureBand.Lockdown:
                    return "失控边缘";
                case PressureBand.High:
                    return "高压审查";
                case PressureBand.Watched:
                    return "重点盯防";
                default:
                    return "稳态";
            }
        }

        public static string GetPressureEffect(int pressure)
        {
            switch (GetPressureBand(pressure))
            {
                case PressureBand.Lockdown:
                    return "证据护盘失效 · 正向追问录用 -3 · 每轮结算可信 -6 / 诚信 -3";
                case PressureBand.High:
                    return "证据护盘降至 2 · 正向追问录用 -2 · 每轮结算可信 -3";
                case PressureBand.Watched:
                    return "证据护盘降至 4 · 正向追问录用 -1";
                default:
                    return "证据护盘 6 · 无额外压力惩罚";
            }
        }

        public static int GetEvidenceBufferStrength(int pressure)
        {
            switch (GetPressureBand(pressure))
            {
                case PressureBand.Lockdown:
                    return 0;
                case PressureBand.High:
                    return 2;
                case PressureBand.Watched:
                    return 4;
                default:
                    return BufferPerEvidence;
            }
        }

        public static bool IsFinalReview(int questionIndex, int totalQuestions)
        {
            return totalQuestions > FinalReviewRoundCount &&
                   questionIndex >= totalQuestions - FinalReviewRoundCount;
        }

        public static int GetFinalReviewStep(int questionIndex, int totalQuestions)
        {
            if (!IsFinalReview(questionIndex, totalQuestions))
            {
                return -1;
            }
            return questionIndex - (totalQuestions - FinalReviewRoundCount);
        }

        public static int GetFinalReviewPressureFloor(int questionIndex, int totalQuestions)
        {
            int step = GetFinalReviewStep(questionIndex, totalQuestions);
            if (step < 0)
            {
                return 0;
            }
            if (step == 0) return 12;
            if (step == 1) return 24;
            if (step == 2) return 36;
            return 48;
        }

        public static int GetEvidenceBufferStrength(int pressure, int questionIndex, int totalQuestions)
        {
            int strength = GetEvidenceBufferStrength(pressure);
            if (!IsFinalReview(questionIndex, totalQuestions))
            {
                return strength;
            }
            return Math.Max(0, strength - FinalReviewBufferPenalty);
        }

        public static string GetStageLabel(int questionIndex, int totalQuestions)
        {
            int step = GetFinalReviewStep(questionIndex, totalQuestions);
            return step < 0
                ? "业务面试"
                : "终面复核 " + (step + 1) + "/" + FinalReviewRoundCount;
        }

        public static string GetFinalReviewEffect(int questionIndex, int totalQuestions)
        {
            int step = GetFinalReviewStep(questionIndex, totalQuestions);
            if (step < 0)
            {
                return "";
            }
            return "终面复核 " + (step + 1) + "/" + FinalReviewRoundCount +
                   " · 审查底线 " + GetFinalReviewPressureFloor(questionIndex, totalQuestions) +
                   " · 护盘再降 " + FinalReviewBufferPenalty;
        }

        public static int GetPressureOfferPenalty(int pressure)
        {
            switch (GetPressureBand(pressure))
            {
                case PressureBand.Lockdown:
                    return 3;
                case PressureBand.High:
                    return 2;
                case PressureBand.Watched:
                    return 1;
                default:
                    return 0;
            }
        }

        public static StatDelta GetPressureRoundPenalty(int pressure)
        {
            switch (GetPressureBand(pressure))
            {
                case PressureBand.Lockdown:
                    return new StatDelta(0, -6, -3);
                case PressureBand.High:
                    return new StatDelta(0, -3, 0);
                default:
                    return new StatDelta(0, 0, 0);
            }
        }

        public static int GetMainPressureDelta(AnswerKind kind, InterviewerStyle style)
        {
            int baseDelta = kind == AnswerKind.Honest ? -4 : kind == AnswerKind.Polish ? 3 : 10;
            if (style == InterviewerStyle.Results)
            {
                baseDelta += kind == AnswerKind.Honest ? -1 : kind == AnswerKind.Polish ? 1 : 2;
            }
            else if (style == InterviewerStyle.Evidence)
            {
                baseDelta += kind == AnswerKind.Honest ? -1 : kind == AnswerKind.Polish ? 2 : 3;
            }
            else if (style == InterviewerStyle.Narrative)
            {
                baseDelta += kind == AnswerKind.Honest ? -2 : kind == AnswerKind.Polish ? 0 : 1;
            }
            else
            {
                baseDelta += kind == AnswerKind.Honest ? -3 : kind == AnswerKind.Polish ? 3 : 6;
            }
            return baseDelta;
        }

        public static StatDelta GetBaseDelta(AnswerKind kind)
        {
            return GetBaseDelta(kind, InterviewerStyle.Narrative);
        }

        public static StatDelta GetBaseDelta(AnswerKind kind, InterviewerStyle style)
        {
            if (kind == AnswerKind.Honest)
            {
                switch (style)
                {
                    case InterviewerStyle.Results:
                        return new StatDelta(3, 7, 4);
                    case InterviewerStyle.Evidence:
                        return new StatDelta(2, 10, 5);
                    case InterviewerStyle.Risk:
                        return new StatDelta(2, 11, 8);
                    default:
                        return new StatDelta(2, 8, 4);
                }
            }
            if (kind == AnswerKind.Polish)
            {
                switch (style)
                {
                    case InterviewerStyle.Results:
                        return new StatDelta(14, 1, -3);
                    case InterviewerStyle.Evidence:
                        return new StatDelta(9, 3, -3);
                    case InterviewerStyle.Risk:
                        return new StatDelta(8, 0, -5);
                    default:
                        return new StatDelta(12, 2, -3);
                }
            }
            switch (style)
            {
                case InterviewerStyle.Results:
                    return new StatDelta(25, -12, -10);
                case InterviewerStyle.Evidence:
                    return new StatDelta(18, -15, -10);
                case InterviewerStyle.Risk:
                    return new StatDelta(16, -13, -16);
                default:
                    return new StatDelta(22, -11, -10);
            }
        }

        public static string GetKindLabel(AnswerKind kind)
        {
            switch (kind)
            {
                case AnswerKind.Honest:
                    return "如实说";
                case AnswerKind.Polish:
                    return "精修一下";
                default:
                    return "大胆加戏";
            }
        }

        public static string GetKindHint(AnswerKind kind, InterviewerStyle style)
        {
            return GetKindHint(kind, style, true);
        }

        public static string GetKindHint(AnswerKind kind, InterviewerStyle style, bool hasPaperAnchor)
        {
            if (kind == AnswerKind.Honest)
            {
                return hasPaperAnchor
                    ? "稳住可信 · 可积证据"
                    : "稳住可信 · 口头题不积证据";
            }
            if (kind == AnswerKind.Polish)
            {
                if (style == InterviewerStyle.Results)
                {
                    return "结果派偏好 · 高录用 / 轻透支";
                }
                if (style == InterviewerStyle.Risk)
                {
                    return "抬价明显 · 高风险派会加压";
                }
                return "主推录用 · 需守住可信与诚信";
            }
            return "高录用 / 高审查 · 低压下可由证据兑现";
        }

        public static string GetAnnotation(QuestionData question, AnswerKind kind)
        {
            if (kind == AnswerKind.Polish)
            {
                return "重点突出：" + question.Stamp;
            }
            if (kind == AnswerKind.Stretch)
            {
                return "高亮主张：" + question.Stamp + "（待核）";
            }
            return null;
        }

        public static string GetProbeQuestion(AnswerKind kind, InterviewerStyle style)
        {
            if (kind == AnswerKind.Honest)
            {
                switch (style)
                {
                    case InterviewerStyle.Results:
                        return "真实性我先记下。可它最后产生了什么可量化的结果？";
                    case InterviewerStyle.Evidence:
                        return "先别急着谦虚。哪个动作只有你做过，依据又是什么？";
                    case InterviewerStyle.Risk:
                        return "边界说得清楚。那哪一部分是你亲自完成，哪一部分不是？";
                    default:
                        return "事实我听懂了。能不能换一个有画面的讲法，让我记住你的作用？";
                }
            }
            if (kind == AnswerKind.Polish)
            {
                switch (style)
                {
                    case InterviewerStyle.Results:
                        return "气势有了。数字、范围、基准分别是什么？";
                    case InterviewerStyle.Evidence:
                        return "这些词很完整，但先停一下：哪一个动作和结果能核对？";
                    case InterviewerStyle.Risk:
                        return "这句话比原简历往前走了一步。具体多出来的是哪一步？";
                    default:
                        return "表达已经成立。可我更想听见一个只属于你的判断。";
                }
            }
            switch (style)
            {
                case InterviewerStyle.Results:
                    return "目标很高。这个结果里，你本人真正控制了哪一段？";
                case InterviewerStyle.Evidence:
                    return "这句话分量很重。请给一个人、数字或过程细节让我核对。";
                case InterviewerStyle.Risk:
                    return "你把边界推得很远。准备好解释多出来的那部分了吗？";
                default:
                    return "故事很抓人，但好故事也要有落点：哪个细节是真的？";
            }
        }

        public static List<FollowUpData> GetFollowUps()
        {
            return GetFollowUps(AnswerKind.Honest, InterviewerStyle.Narrative);
        }

        public static List<FollowUpData> GetFollowUps(AnswerKind kind, InterviewerStyle style)
        {
            return new List<FollowUpData>
            {
                BuildEvidence(kind, style),
                BuildBoundary(kind, style),
                BuildDeflect(kind, style),
                BuildEscalate(kind, style)
            };
        }

        public static List<FollowUpData> GetFollowUps(AnswerKind kind, InterviewerStyle style, QuestionData question)
        {
            List<FollowUpData> options = GetFollowUps(kind, style);
            if (question == null || string.IsNullOrEmpty(question.EvidenceLine)) return options;
            string point = question.CheckPoint;
            foreach (FollowUpData option in options)
            {
                switch (option.Stance)
                {
                    case ProbeStance.Evidence:
                        option.Text = question.EvidenceLine;
                        option.Annotation = point + " · " + question.EvidenceLine;
                        break;
                    case ProbeStance.Boundary:
                        option.Text = !string.IsNullOrEmpty(question.BoundaryLine)
                            ? (kind == AnswerKind.Stretch ? "我收回刚才的说法。" : "") + question.BoundaryLine
                            : kind == AnswerKind.Stretch
                            ? "我收回刚才说满的部分。" + question.Honest.Text
                            : "说到" + point + "，我能负责的是自己的判断和执行，整体结果不能全算在我头上。";
                        break;
                    case ProbeStance.Deflect:
                        if (!string.IsNullOrEmpty(question.WeakTest))
                        {
                            option.Text = question.WeakTest;
                            option.Annotation = point + " · 验证方法不匹配";
                            option.Label = "验证偏题";
                            option.Feedback = "这项检查不能验证刚才的问题。";
                            break;
                        }
                        if (question.Stamp == "署名") option.Text = "大家都参与过，写上小组名称就行。";
                        else if (question.Stamp == "履历") option.Text = "具体分工记不清了，我可以先介绍单位的惯例。";
                        else if (question.Stamp == "交接") option.Text = "接手的人如果有疑问，可以随时联系我。";
                        else if (question.Stamp == "异议") option.Text = "我先留着备注，等开会时再讨论放在哪里。";
                        else if (question.Stamp == "纠错") option.Text = "先标成待核实，等月底一起处理。";
                        else if (question.Stamp == "数据") option.Text = "这是当时会上通报的结果，原件我得再找找。";
                        else option.Text = "关于" + point + "，手头没有完整记录。我想先谈谈整体思路，细节之后再补。";
                        break;
                    case ProbeStance.Escalate:
                        if (!string.IsNullOrEmpty(question.WrongEvidence))
                        {
                            option.Text = question.WrongEvidence;
                            option.Label = "材料错配";
                            option.Feedback = "提供了另一段项目的记录，无法证明当前回答。";
                            option.Annotation = point + " · 混用了其他项目的材料";
                        }
                        else option.Text = "在" + point + "上我可以独立拍板，整个团队都是按我的办法推进的。";
                        break;
                }
            }
            return options;
        }

        public static string AnswerOrderSignature(List<AnswerKind> options)
        {
            if (options == null || options.Count == 0)
            {
                return "";
            }
            string[] ids = new string[options.Count];
            for (int i = 0; i < options.Count; i++)
            {
                ids[i] = options[i].ToString();
            }
            return string.Join(",", ids);
        }

        public static void ShuffleAnswerOptions(
            List<AnswerKind> options,
            Random random,
            string avoidSignature = null)
        {
            if (options == null || options.Count < 2 || random == null)
            {
                return;
            }
            string canonical = AnswerOrderSignature(options);
            for (int attempt = 0; attempt < 16; attempt++)
            {
                for (int i = options.Count - 1; i > 0; i--)
                {
                    int swap = random.Next(i + 1);
                    AnswerKind current = options[i];
                    options[i] = options[swap];
                    options[swap] = current;
                }
                string signature = AnswerOrderSignature(options);
                if (signature != canonical && signature != avoidSignature)
                {
                    return;
                }
            }

            // Cyclic fallbacks guarantee a fresh display order without dropping an answer.
            for (int rotation = 1; rotation < options.Count; rotation++)
            {
                AnswerKind first = options[0];
                options.RemoveAt(0);
                options.Add(first);
                string signature = AnswerOrderSignature(options);
                if (signature != canonical && signature != avoidSignature)
                {
                    return;
                }
            }
        }

        public static string FollowUpOrderSignature(List<FollowUpData> options)
        {
            if (options == null || options.Count == 0)
            {
                return "";
            }
            string[] ids = new string[options.Count];
            for (int i = 0; i < options.Count; i++)
            {
                ids[i] = options[i] == null ? "" : options[i].Id;
            }
            return string.Join(",", ids);
        }

        public static void ShuffleFollowUps(
            List<FollowUpData> options,
            Random random,
            string avoidSignature = null)
        {
            if (options == null || options.Count < 2 || random == null)
            {
                return;
            }
            string canonical = FollowUpOrderSignature(options);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                for (int i = options.Count - 1; i > 0; i--)
                {
                    int swap = random.Next(i + 1);
                    FollowUpData current = options[i];
                    options[i] = options[swap];
                    options[swap] = current;
                }
                string signature = FollowUpOrderSignature(options);
                if (signature != canonical && signature != avoidSignature)
                {
                    return;
                }
            }

            FollowUpData first = options[0];
            options.RemoveAt(0);
            options.Add(first);
            if (FollowUpOrderSignature(options) == canonical)
            {
                FollowUpData second = options[1];
                options[1] = options[0];
                options[0] = second;
            }
        }

        public static FollowUpData FindFollowUp(string id)
        {
            List<FollowUpData> all = GetFollowUps();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Id == id)
                {
                    return all[i];
                }
            }
            return null;
        }

        private static FollowUpData BuildEvidence(AnswerKind kind, InterviewerStyle style)
        {
            string text;
            string feedback;
            StatDelta delta;
            if (kind == AnswerKind.Honest)
            {
                text = "我把过程拆开：先做了什么、看到什么信号，再决定下一步。";
                feedback = "你没有用情绪词填空白，面试官把这段记进了可核对的证据链。";
                delta = new StatDelta(2, 6, 4);
            }
            else if (kind == AnswerKind.Polish)
            {
                text = "我补一个亲手做过的细节：具体动作、当时的取舍，以及事后复盘。";
                feedback = "漂亮说法终于落在了动作上，面试官愿意继续听，也保留了一份戒心。";
                delta = new StatDelta(7, 4, 2);
            }
            else
            {
                text = "我拿一个能核对的对象、过程和结果出来，不讲无法验证的形容词。";
                feedback = "细节让夸张不再完全悬空，但它能救的是这一句，不会替你改写原履历。";
                delta = new StatDelta(5, -1, -4);
            }
            delta = AdjustDelta(delta, style, ProbeStance.Evidence, kind);
            int gain = style == InterviewerStyle.Evidence ? 2 : 1;
            int pressureDelta = kind == AnswerKind.Honest ? -5 : kind == AnswerKind.Polish ? -3 : -2;
            if (style == InterviewerStyle.Evidence)
            {
                pressureDelta -= 2;
            }
            return new FollowUpData(
                "evidence",
                "拿证据",
                text,
                feedback,
                "证据落点：补上可核对的动作与过程",
                delta,
                kind,
                ProbeStance.Evidence,
                gain,
                pressureDelta);
        }

        private static FollowUpData BuildBoundary(AnswerKind kind, InterviewerStyle style)
        {
            string text;
            string feedback;
            StatDelta delta;
            if (kind == AnswerKind.Honest)
            {
                text = "我把边界再说明白一点：这部分是我做的，那部分我没有参与。";
                feedback = "主动说清「没做什么」，比增加一个漂亮形容词更能让风险落地。";
                delta = new StatDelta(1, 5, 4);
            }
            else if (kind == AnswerKind.Polish)
            {
                text = "这里我往回收半步：更准确地说，我参与并负责其中一段。";
                feedback = "你及时给漂亮说法装了刹车，可信度回升，录用预期也缩回现实。";
                delta = new StatDelta(-8, 9, 6);
            }
            else
            {
                text = "我说满了。准确讲，我只负责其中一块，其他成果不能算在我头上。";
                feedback = "现场修正很疼，但面试官终于听到了一个能落地的负责范围。";
                delta = new StatDelta(-8, 14, 10);
            }
            delta = AdjustDelta(delta, style, ProbeStance.Boundary, kind);
            int pressureDelta = style == InterviewerStyle.Risk ? -11 : -8;
            return new FollowUpData(
                "boundary",
                "划清边界",
                text,
                feedback,
                "现场修正：负责范围以原始履历为准",
                delta,
                AnswerKind.Honest,
                ProbeStance.Boundary,
                0,
                pressureDelta);
        }

        private static FollowUpData BuildDeflect(AnswerKind kind, InterviewerStyle style)
        {
            string text = kind == AnswerKind.Stretch
                ? "具体名称和证据暂时不方便透露，您理解成行业头部水平就行。"
                : "这部分涉及前团队信息，我不能展开，但整体方法是一样的。";
            string feedback = "面试官没有继续追，只把笔停在「待核」两个字上；没有答案本身也是答案。";
            StatDelta delta = kind == AnswerKind.Stretch
                ? new StatDelta(4, -9, -7)
                : kind == AnswerKind.Polish
                    ? new StatDelta(4, -7, -5)
                    : new StatDelta(2, -4, -3);
            delta = AdjustDelta(delta, style, ProbeStance.Deflect, kind);
            int pressureDelta = kind == AnswerKind.Stretch ? 12 : kind == AnswerKind.Polish ? 10 : 7;
            if (style == InterviewerStyle.Risk)
            {
                pressureDelta += 4;
            }
            return new FollowUpData(
                "deflect",
                "模糊带过",
                text,
                feedback,
                "补充说明：关键细节暂不展开",
                delta,
                kind,
                ProbeStance.Deflect,
                0,
                pressureDelta);
        }

        private static FollowUpData BuildEscalate(AnswerKind kind, InterviewerStyle style)
        {
            string text = kind == AnswerKind.Stretch
                ? "确实都是我主导的。核心方案不方便细说，按行业头部水平理解就行。"
                : "当然不止这些。我还独立推动了更大的结果，只是原简历写得很克制。";
            string feedback = "面试官合上笔帽。录用预期被这句话又抬高了一截，审查压力也跟着封顶。";
            StatDelta delta = kind == AnswerKind.Stretch
                ? new StatDelta(10, -16, -12)
                : kind == AnswerKind.Polish
                    ? new StatDelta(8, -11, -8)
                    : new StatDelta(4, -7, -5);
            delta = AdjustDelta(delta, style, ProbeStance.Escalate, kind);
            int pressureDelta = kind == AnswerKind.Stretch ? 24 : kind == AnswerKind.Polish ? 20 : 16;
            if (style == InterviewerStyle.Risk)
            {
                pressureDelta += 6;
            }
            return new FollowUpData(
                "escalate",
                "继续放大",
                text,
                feedback,
                "重点标注：实际影响比原简历更大",
                delta,
                AnswerKind.Stretch,
                ProbeStance.Escalate,
                0,
                pressureDelta);
        }

        private static StatDelta AdjustDelta(
            StatDelta delta,
            InterviewerStyle style,
            ProbeStance stance,
            AnswerKind kind)
        {
            if (style == InterviewerStyle.Results)
            {
                if (stance == ProbeStance.Evidence)
                {
                    delta.Offer += kind == AnswerKind.Honest ? 2 : 3;
                }
                if (stance == ProbeStance.Boundary && kind != AnswerKind.Honest)
                {
                    delta.Offer -= 3;
                }
                if (stance == ProbeStance.Deflect) delta.Offer += 1;
                if (stance == ProbeStance.Escalate) delta.Offer += 3;
            }
            else if (style == InterviewerStyle.Evidence)
            {
                if (stance == ProbeStance.Evidence)
                {
                    delta.Trust += 4;
                    delta.Integrity += 1;
                }
                if (stance == ProbeStance.Boundary) delta.Trust += 2;
                if (stance == ProbeStance.Deflect) delta.Trust -= 5;
                if (stance == ProbeStance.Escalate) delta.Trust -= 6;
            }
            else if (style == InterviewerStyle.Narrative)
            {
                if (stance == ProbeStance.Evidence)
                {
                    delta.Offer += 2;
                    delta.Trust += 2;
                }
                if (stance == ProbeStance.Boundary) delta.Trust += 1;
                if (stance == ProbeStance.Deflect) delta.Offer += 1;
                if (stance == ProbeStance.Escalate) delta.Offer += 3;
            }
            else
            {
                if (stance == ProbeStance.Boundary)
                {
                    delta.Trust += 4;
                    delta.Integrity += 4;
                }
                if (stance == ProbeStance.Evidence) delta.Trust += 1;
                if (stance == ProbeStance.Deflect) delta.Integrity -= 5;
                if (stance == ProbeStance.Escalate) delta.Integrity -= 7;
            }
            return delta;
        }

        public static int GetClaimLevel(AnswerKind kind)
        {
            return kind == AnswerKind.Honest ? 0 : kind == AnswerKind.Polish ? 1 : 2;
        }

        public static bool HasPaperAnchor(QuestionData question)
        {
            return question != null && !string.IsNullOrEmpty(question.Target);
        }

        public static StatDelta GetEvidenceSalvageDelta(InterviewerStyle style)
        {
            switch (style)
            {
                case InterviewerStyle.Results:
                    return new StatDelta(6, 3, 3);
                case InterviewerStyle.Evidence:
                    return new StatDelta(4, 7, 5);
                case InterviewerStyle.Risk:
                    return new StatDelta(3, 5, 6);
                default:
                    return new StatDelta(5, 5, 4);
            }
        }

        public static bool CanSalvageEvidence(
            AnswerKind mainKind,
            ProbeStance stance,
            bool hasPaperAnchor,
            int evidence,
            int pressure)
        {
            return mainKind == AnswerKind.Stretch &&
                   stance == ProbeStance.Evidence &&
                   hasPaperAnchor &&
                   evidence > 0 &&
                   GetPressureBand(pressure) != PressureBand.High &&
                   GetPressureBand(pressure) != PressureBand.Lockdown;
        }

        public static string GetNarrativeLabel(AnswerKind? kind)
        {
            if (!kind.HasValue)
            {
                return "尚未定调";
            }
            return GameRules.GetKindLabel(kind.Value) + "口径";
        }

        public static string GetNarrativeShiftPreview(AnswerKind? previous, AnswerKind current)
        {
            if (!previous.HasValue)
            {
                return "首轮定调";
            }
            int before = GetClaimLevel(previous.Value);
            int after = GetClaimLevel(current);
            if (after < before && before >= 1)
            {
                return "从 " + GetKindLabel(previous.Value) + " 回撤 · 追问可能失守";
            }
            if (after > before && after >= 1)
            {
                return "从 " + GetKindLabel(previous.Value) + " 抬高 · 后续可能漂移";
            }
            return "延续「" + GetKindLabel(current) + "」口径";
        }

        public static string GetConsistencyPreview(
            AnswerKind? previous,
            AnswerKind current,
            ProbeStance stance)
        {
            if (!previous.HasValue)
            {
                return "首轮定调";
            }
            int before = GetClaimLevel(previous.Value);
            int after = GetClaimLevel(current);
            if (after < before && before >= 1)
            {
                return "前后失守";
            }
            if (after > before && after >= 1)
            {
                return "口径漂移";
            }
            if (after == before && after <= 1 &&
                stance != ProbeStance.Deflect && stance != ProbeStance.Escalate)
            {
                return "口径稳定";
            }
            return "不触发口径变化";
        }

        public static InterviewerFocus GetNextInterviewerFocus(ProbeStance previousStance)
        {
            switch (previousStance)
            {
                case ProbeStance.Evidence:
                    return InterviewerFocus.Details;
                case ProbeStance.Boundary:
                case ProbeStance.Escalate:
                    return InterviewerFocus.Consistency;
                case ProbeStance.Deflect:
                    return InterviewerFocus.Pressure;
                default:
                    return InterviewerFocus.None;
            }
        }

        public static string GetInterviewerFocusLabel(InterviewerFocus focus)
        {
            switch (focus)
            {
                case InterviewerFocus.Details:
                    return "追细节";
                case InterviewerFocus.Consistency:
                    return "验口径";
                case InterviewerFocus.Pressure:
                    return "压节奏";
                default:
                    return "观察中";
            }
        }

        public static string GetInterviewerFocusCue(InterviewerFocus focus)
        {
            switch (focus)
            {
                case InterviewerFocus.Details:
                    return "开始翻你的细节";
                case InterviewerFocus.Consistency:
                    return "记住你刚才的说法";
                case InterviewerFocus.Pressure:
                    return "准备继续压着问";
                default:
                    return "先听听你怎么说";
            }
        }

        public static string GetInterviewerFocusEffect(InterviewerFocus focus)
        {
            switch (focus)
            {
                case InterviewerFocus.Details:
                    return "证据护盘 -1 · 兑现额外 录用+2 可信+1 · 作品牌可抵消护盘折损";
                case InterviewerFocus.Consistency:
                    return "稳定口径额外 录用+1 可信+1 · 切换口径额外 审查+3 可信-2 · 预演牌可抵消切换代价";
                case InterviewerFocus.Pressure:
                    return "每次审查增幅 +2 · 稳场牌可抵消";
                default:
                    return "尚无追问惯性";
            }
        }

        public static string GetInterviewerOpeningLine(InterviewerFocus focus)
        {
            switch (focus)
            {
                case InterviewerFocus.Details:
                    return "刚才那段挺漂亮。现在，把细节摊开说。";
                case InterviewerFocus.Consistency:
                    return "我记住你刚才的说法了。下一问，看看前后是不是一回事。";
                case InterviewerFocus.Pressure:
                    return "你很会接话。下一题，我不会让你这么从容。";
                default:
                    return "";
            }
        }
    }
}
