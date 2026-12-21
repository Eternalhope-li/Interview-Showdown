using System;
using System.Collections.Generic;

namespace InterviewSimulator.Core
{
    public enum AnswerKind
    {
        Honest,
        Polish,
        Stretch
    }

    public enum InterviewPhase
    {
        Question,
        FollowUp,
        Outcome,
        Finished
    }

    public enum InterviewerStyle
    {
        Results,
        Evidence,
        Narrative,
        Risk
    }

    public enum PressureBand
    {
        Calm,
        Watched,
        High,
        Lockdown
    }

    public enum ProbeStance
    {
        Evidence,
        Boundary,
        Deflect,
        Escalate
    }

    public enum RunModifier
    {
        None,
        TightEvidence,
        RisingPressure,
        StrictFinalReview,
        SharpFollowUp,
        ResultsStyle,
        EvidenceStyle,
        NarrativeStyle,
        RiskStyle
    }

    public enum InterviewEventKind
    {
        None,
        EvidenceFreeze,
        PressureProbe,
        TrackBack,
        DetailCheck,
        RiskAudit
    }

    public enum TempoCardKind
    {
        None,
        Water,
        Portfolio,
        Rehearse,
        Breather,
        Composure,
        Steady
    }

    public enum TempoCardFamily
    {
        Guard,
        Proof,
        Frame
    }

    public enum InterviewerFocus
    {
        None,
        Details,
        Consistency,
        Pressure
    }

    public enum InterviewAgendaKind
    {
        None,
        VerifyDetails,
        HoldStory,
        BreakRhythm,
        ClaimResult
    }

    [Serializable]
    public sealed class StatDelta
    {
        public int Offer;
        public int Trust;
        public int Integrity;

        public StatDelta() { }

        public StatDelta(int offer, int trust, int integrity)
        {
            Offer = offer;
            Trust = trust;
            Integrity = integrity;
        }

        public StatDelta Add(StatDelta other)
        {
            return new StatDelta(Offer + other.Offer, Trust + other.Trust, Integrity + other.Integrity);
        }
    }

    [Serializable]
    public sealed class GameStats
    {
        public int Offer;
        public int Trust;
        public int Integrity;

        public GameStats() { }

        public GameStats(int offer, int trust, int integrity)
        {
            Offer = offer;
            Trust = trust;
            Integrity = integrity;
        }

        public GameStats Copy()
        {
            return new GameStats(Offer, Trust, Integrity);
        }

        public void Apply(StatDelta delta)
        {
            Offer = Clamp(Offer + delta.Offer);
            Trust = Clamp(Trust + delta.Trust);
            Integrity = Clamp(Integrity + delta.Integrity);
        }

        private static int Clamp(int value)
        {
            return Math.Max(0, Math.Min(100, value));
        }
    }

    [Serializable]
    public sealed class ResumeEntryData
    {
        public string Id;
        public string Label;
        public string Text;

        public ResumeEntryData(string id, string label, string text)
        {
            Id = id;
            Label = label;
            Text = text;
        }
    }

    [Serializable]
    public sealed class AnswerOptionData
    {
        public AnswerKind Kind;
        public string Text;
        public string Reply;
        public string Feedback;

        public AnswerOptionData(AnswerKind kind, string text, string reply, string feedback)
        {
            Kind = kind;
            Text = text;
            Reply = reply;
            Feedback = feedback;
        }

        public AnswerOptionData Clone()
        {
            return new AnswerOptionData(Kind, Text, Reply, Feedback);
        }
    }

    [Serializable]
    public sealed class QuestionData
    {
        public string Topic;
        public string Stamp;
        public string CheckPoint;
        public string EvidenceLine;
        public string WrongEvidence;
        public string BoundaryLine;
        public bool Reopened;
        public bool NeedsBoundary;
        public bool PreferDirect;
        public string WeakTest;
        public bool HasRubric { get { return !string.IsNullOrEmpty(Challenge) && !string.IsNullOrEmpty(EvidenceLine); } }
        public bool Fits(AnswerKind kind)
        {
            if (!HasRubric || kind == AnswerKind.Stretch) return false;
            return kind == ((!string.IsNullOrEmpty(WrongEvidence) ? PreferDirect : NeedsBoundary)
                ? AnswerKind.Honest : AnswerKind.Polish);
        }
        public string Challenge;
        public string Target;
        public string Prompt;
        public AnswerOptionData Honest;
        public AnswerOptionData Polish;
        public AnswerOptionData Stretch;

        public AnswerOptionData GetOption(AnswerKind kind)
        {
            switch (kind)
            {
                case AnswerKind.Honest:
                    return Honest;
                case AnswerKind.Polish:
                    return Polish;
                default:
                    return Stretch;
            }
        }

        public QuestionData Clone()
        {
            return new QuestionData
            {
                Topic = Topic,
                Stamp = Stamp,
                CheckPoint = CheckPoint,
                EvidenceLine = EvidenceLine,
                WrongEvidence = WrongEvidence,
                BoundaryLine = BoundaryLine,
                Reopened = Reopened, NeedsBoundary = NeedsBoundary, PreferDirect = PreferDirect, WeakTest = WeakTest,
                Challenge = Challenge,
                Target = Target,
                Prompt = Prompt,
                Honest = Honest == null ? null : Honest.Clone(),
                Polish = Polish == null ? null : Polish.Clone(),
                Stretch = Stretch == null ? null : Stretch.Clone()
            };
        }
    }

    [Serializable]
    public sealed class CampaignLevelDefinition
    {
        public int Index;
        public int Chapter;
        public int LevelInChapter;
        public string Id;
        public string ChapterTitle;
        public string Title;
        public int Difficulty;
        public string DifficultyBand;
        public RunModifier Modifier;
        public string Threat;
        public string ModifierLabel;
        public string Brief;
        public string JobTitle;
        public string JobTrack;
        public string ResumeId;
    }

    [Serializable]
    public sealed class RunDifficultySettings
    {
        public int Tier = 1;
        public int EventSeed = 1;
        public string Label = "常规审查";
        public string Band = "常规";
        public string Threat = "标准面试";
        public string ModifierLabel = "无附加规则";
        public RunModifier Modifier = RunModifier.None;
        public int StartingOfferBonus;
        public int StartingTrustBonus;
        public int StartingIntegrityBonus;
        public int StartingEvidenceBonus;
        public int StartingPressure;
        public int PressureRamp;
        public int FinalReviewFloorBonus;
        public int EvidenceBufferPenalty;
        public int RecoveryPenalty;
        public bool HasStyleOverride;
        public InterviewerStyle StyleOverride;
        public string JobTitle = "";
        public string JobTrack = "";
        public string ResumeId = "";
    }

    [Serializable]
    public sealed class InterviewEventData
    {
        public InterviewEventKind Kind;
        public string Id;
        public string Title;
        public string Rule;
    }

    [Serializable]
    public sealed class InterviewAgendaData
    {
        public InterviewAgendaKind Kind;
        public string Id;
        public string Title;
        public string Cue;
        public string Condition;
        public string Reward;
        public string Penalty;
    }

    [Serializable]
    public sealed class TempoCardData
    {
        public TempoCardKind Kind;
        public TempoCardFamily Family;
        public string Id;
        public string Title;
        public string Glyph;
        public string FamilyLabel;
        public string FamilyGlyph;
        public string Rule;
        public string MasteryRule;
    }

    [Serializable]
    public sealed class FollowUpData
    {
        public string Id;
        public string Label;
        public string Text;
        public string Feedback;
        public string Annotation;
        public StatDelta Delta;
        public int EvidenceGain;
        public int PressureDelta;
        public ProbeStance Stance;
        public AnswerKind ResumeKind;

        public FollowUpData(
            string id,
            string label,
            string text,
            string feedback,
            string annotation,
            StatDelta delta,
            AnswerKind resumeKind,
            ProbeStance stance,
            int evidenceGain,
            int pressureDelta)
        {
            Id = id;
            Label = label;
            Text = text;
            Feedback = feedback;
            Annotation = annotation;
            Delta = delta;
            ResumeKind = resumeKind;
            Stance = stance;
            EvidenceGain = evidenceGain;
            PressureDelta = pressureDelta;
        }
    }

    [Serializable]
    public sealed class ResumeData
    {
        public string Family;
        public string Id;
        public string Role;
        public string Company;
        public string Candidate;
        public int Age;
        public string City;
        public string Education;
        public string Summary;
        public string Gap;
        public string CandidatePortrait;
        public string InterviewerPortrait;
        public string InterviewerName;
        public string InterviewerTitle;
        public string AccentHex;
        public List<string> Skills = new List<string>();
        public List<ResumeEntryData> Original = new List<ResumeEntryData>();
        public List<QuestionData> Questions = new List<QuestionData>();
    }

    [Serializable]
    public sealed class HistoryEntry
    {
        public AnswerKind Kind;
        public ProbeStance? Stance;
        public string Target;
        public string Topic;
        public string Annotation;
        public bool OffTopic;
        public string FollowUpId;
        public StatDelta ActualDelta;
        public string Response;
        public string Review;
        public string Probe;
        public StatDelta Delta;
        public string Mechanism;
        public int PressureDelta;
        public int EvidenceAfter;
    }

    [Serializable]
    public sealed class RoundResult
    {
        public AnswerKind Kind;
        public string Reply;
        public string Feedback;
        public StatDelta Delta;
        public StatDelta MainDelta;
        public FollowUpData FollowUp;
        public string ProbeQuestion;
        public string Reaction;
        public bool MatchedProof;
        public StatDelta ActualDelta;
        public string Mechanism;
        public string AdjustmentLabel;
        public int PressureDelta;
        public bool HasEvent;
        public string EventTitle;
        public string EventOutcome;
        public bool EventSucceeded;
        public TempoCardKind TempoCard;
        public string TempoCardTitle;
        public string TempoCardOutcome;
        public bool TempoCardMastered;
        public bool RhythmCompleted;
        public bool RhythmBroken;
        public string RhythmTitle;
        public string RhythmOutcome;
        public bool HasInterviewerFocus;
        public string InterviewerFocusTitle;
        public string InterviewerFocusOutcome;
        public bool InterviewerFocusCountered;
        public int FocusGained;
        public bool HasAgenda;
        public string AgendaTitle;
        public string AgendaOutcome;
        public bool AgendaSucceeded;
        public bool AgendaConceded;
        public bool HasTempoCard
        {
            get { return TempoCard != TempoCardKind.None; }
        }
        public bool HasFollowUp
        {
            get { return FollowUp != null; }
        }
    }

    [Serializable]
    public sealed class EndingData
    {
        public string Id;
        public string Tone;
        public string Verdict;
        public string Title;
        public string Summary;
        public string Epilogue;
        public string Advice;
        public string AccentHex;
    }

    public sealed class CoreSnapshot
    {
        public ResumeData Resume;
        public List<QuestionData> ActiveQuestions;
        public GameStats Stats;
        public int QuestionIndex;
        public InterviewPhase Phase;
        public AnswerKind? SelectedKind;
        public RoundResult Result;
        public List<HistoryEntry> History;
        public int TotalQuestions;
        public int HonestCount;
        public int PolishCount;
        public int StretchCount;
        public InterviewerStyle InterviewerStyle;
        public string InterviewerStyleLabel;
        public string InterviewerStyleHint;
        public int Evidence;
        public int Pressure;
        public PressureBand PressureBand;
        public string PressureBandLabel;
        public string PressureEffect;
        public int EvidenceBufferStrength;
        public bool IsFinalReview;
        public int FinalReviewStep;
        public int FinalReviewPressureFloor;
        public string StageLabel;
        public string FinalReviewEffect;
        public bool RoundEvidenceRefillBlocked;
        public int EvidenceUses;
        public int SalvageCount;
        public int PressurePenalties;
        public int ContradictionCount;
        public int DriftCount;
        public int EscalationCount;
        public AnswerKind? NarrativeKind;
        public string NarrativeLabel;
        public InterviewEventData ActiveEvent;
        public int EventOrdinal;
        public int EventsResolved;
        public int EventSuccesses;
        public List<TempoCardKind> TempoHand;
        public List<int> TempoHandUses;
        public List<TempoCardKind> TempoDrawPile;
        public List<TempoCardKind> TempoDiscardPile;
        public List<int> TempoDeckUses;
        public TempoCardKind ActiveTempoCard;
        public string ActiveTempoCardTitle;
        public int Focus;
        public int MaxFocus;
        public int TempoCardUses;
        public int TempoMasteredPlays;
        public int TempoDrawCount;
        public int TempoDiscardCount;
        public int TempoCycle;
        public int FocusGainedThisRound;
        public List<TempoCardFamily> RhythmChain;
        public string RhythmChainLabel;
        public int RhythmCompleted;
        public int RhythmBroken;
        public InterviewerFocus InterviewerFocus;
        public string InterviewerFocusLabel;
        public string InterviewerFocusCue;
        public string InterviewerFocusEffect;
        public string InterviewerOpeningLine;
        public InterviewAgendaData ActiveAgenda;
        public bool AgendaConceded;
        public int AgendaConcessionCost;
        public int AgendasSucceeded;
        public int AgendasConceded;
        public List<string> KeyMechanisms;
        public RunDifficultySettings Difficulty;

        public QuestionData CurrentQuestion
        {
            get
            {
                if (ActiveQuestions == null || QuestionIndex < 0 || QuestionIndex >= ActiveQuestions.Count)
                {
                    return null;
                }
                return ActiveQuestions[QuestionIndex];
            }
        }

        public bool MechanismContains(string token)
        {
            if (KeyMechanisms == null)
            {
                return false;
            }
            for (int i = 0; i < KeyMechanisms.Count; i++)
            {
                if (KeyMechanisms[i] == token)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
