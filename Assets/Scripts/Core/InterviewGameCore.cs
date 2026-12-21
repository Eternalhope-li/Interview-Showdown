using System;
using System.Collections.Generic;

namespace InterviewSimulator.Core
{
    public sealed class InterviewGameCore
    {
        private readonly List<HistoryEntry> history = new List<HistoryEntry>();
        private readonly List<string> mechanismLog = new List<string>();
        private ResumeData resume;
        private List<QuestionData> activeQuestions = new List<QuestionData>();
        private RunDifficultySettings difficultySettings = new RunDifficultySettings();
        private InterviewerStyle interviewerStyle;
        private GameStats stats = new GameStats(
            GameRules.StartingOffer,
            GameRules.StartingTrust,
            GameRules.StartingIntegrity);
        private int questionIndex;
        private InterviewPhase phase = InterviewPhase.Question;
        private AnswerKind? selectedKind;
        private RoundResult result;
        private int evidence;
        private int pressure;
        private int evidenceUses;
        private int salvageCount;
        private int pressurePenalties;
        private int contradictionCount;
        private int driftCount;
        private int escalationCount;
        private InterviewerFocus interviewerFocus = InterviewerFocus.None;
        private int focusExtraPressureThisRound;
        private bool focusCounteredThisRound;
        private bool focusResultTriggeredThisRound;
        private bool focusStableBonusThisRound;
        private bool focusEvidenceWeakenedThisRound;
        private InterviewEventData activeEvent;
        private int eventOrdinal;
        private bool eventResolved;
        private AnswerKind? eventPriorNarrative;
        private GameStats roundStartStats = new GameStats();
        private int eventStartingPressure;
        private int roundStartPressure;
        private int eventsResolved;
        private int eventSuccesses;
        private InterviewAgendaData activeAgenda;
        private bool agendaConceded;
        private bool agendaResolved;
        private int agendaStartingPressure;
        private int agendaConcessionPressureDelta;
        private bool agendaEvidenceCashedThisRound;
        private int agendasSucceeded;
        private int agendasConceded;
        private List<TempoCardKind> tempoHand = new List<TempoCardKind>();
        private List<TempoCardKind> tempoDrawPile = new List<TempoCardKind>();
        private List<TempoCardKind> tempoDiscardPile = new List<TempoCardKind>();
        private Dictionary<TempoCardKind, int> tempoUseCounts =
            new Dictionary<TempoCardKind, int>();
        private List<TempoCardFamily> rhythmChain = new List<TempoCardFamily>();
        private TempoCardKind activeTempoCard = TempoCardKind.None;
        private bool activeTempoMastered;
        private int focus;
        private int tempoCardUses;
        private int tempoMasteredPlays;
        private int focusGainedThisRound;
        private int rhythmCompleted;
        private int rhythmBroken;
        private int tempoDrawCycle;
        private int tempoOpeningPressureDelta;
        private int tempoOpeningEvidenceGain;
        private int tempoOfferBonusApplications;
        private int tempoPressureSaved;
        private int tempoTrustSaved;
        private int tempoIntegritySaved;
        private int tempoOfferCapped;
        private bool tempoSalvageBonusApplied;

        public void Start(ResumeData nextResume)
        {
            if (nextResume == null)
            {
                throw new ArgumentNullException("nextResume");
            }
            if (nextResume.Questions == null || nextResume.Questions.Count == 0)
            {
                throw new ArgumentException("A resume must contain at least one question.", "nextResume");
            }

            StartRun(nextResume, nextResume.Questions, new RunDifficultySettings());
        }

        public void StartRun(
            ResumeData nextResume,
            IList<QuestionData> nextQuestions,
            RunDifficultySettings settings)
        {
            if (nextResume == null)
            {
                throw new ArgumentNullException("nextResume");
            }
            if (nextQuestions == null || nextQuestions.Count == 0)
            {
                throw new ArgumentException("A run must contain at least one question.", "nextQuestions");
            }

            resume = nextResume;
            difficultySettings = settings == null ? new RunDifficultySettings() : settings;
            activeQuestions = new List<QuestionData>(nextQuestions.Count);
            for (int i = 0; i < nextQuestions.Count; i++)
            {
                QuestionData question = nextQuestions[i];
                if (question == null)
                {
                    throw new ArgumentException("Run questions cannot contain null entries.", "nextQuestions");
                }
                activeQuestions.Add(question.Clone());
            }
            interviewerStyle = difficultySettings.HasStyleOverride
                ? difficultySettings.StyleOverride
                : GameRules.GetInterviewerStyle(nextResume.Family ?? nextResume.Id);
            stats = new GameStats(
                ClampStat(GameRules.StartingOffer + difficultySettings.StartingOfferBonus),
                ClampStat(GameRules.StartingTrust + difficultySettings.StartingTrustBonus),
                ClampStat(GameRules.StartingIntegrity + difficultySettings.StartingIntegrityBonus));
            questionIndex = 0;
            phase = InterviewPhase.Question;
            selectedKind = null;
            result = null;
            evidence = Math.Max(1, Math.Min(
                GameRules.MaxEvidence,
                GameRules.StartingEvidence + difficultySettings.StartingEvidenceBonus));
            pressure = GameRules.ClampPressure(difficultySettings.StartingPressure);
            evidenceUses = 0;
            salvageCount = 0;
            pressurePenalties = 0;
            contradictionCount = 0;
            driftCount = 0;
            escalationCount = 0;
            interviewerFocus = InterviewerFocus.None;
            activeEvent = null;
            eventOrdinal = 0;
            eventResolved = false;
            eventPriorNarrative = null;
            eventsResolved = 0;
            eventSuccesses = 0;
            agendasSucceeded = 0;
            agendasConceded = 0;
            tempoHand.Clear();
            tempoDrawPile.Clear();
            tempoDiscardPile.Clear();
            tempoUseCounts.Clear();
            rhythmChain.Clear();
            activeTempoCard = TempoCardKind.None;
            activeTempoMastered = false;
            focus = GameRules.StartingFocus;
            tempoCardUses = 0;
            tempoMasteredPlays = 0;
            focusGainedThisRound = 0;
            rhythmCompleted = 0;
            rhythmBroken = 0;
            tempoDrawCycle = 0;
            history.Clear();
            mechanismLog.Clear();
            InitializeTempoDeck();
            BeginRoundSetup();
        }

        public bool UseTempoCard(TempoCardKind kind)
        {
            if (phase != InterviewPhase.Question || resume == null ||
                kind == TempoCardKind.None || activeTempoCard != TempoCardKind.None ||
                focus <= 0 || !tempoHand.Contains(kind))
            {
                return false;
            }

            TempoCardData card = GameRules.GetTempoCard(kind);
            if (card == null)
            {
                return false;
            }
            int priorUses;
            tempoUseCounts.TryGetValue(kind, out priorUses);
            activeTempoMastered = GameRules.TempoEffectIsEnhanced(priorUses, false);
            tempoUseCounts[kind] = priorUses + 1;
            activeTempoCard = kind;
            focus -= 1;
            tempoCardUses += 1;
            if (interviewerFocus == InterviewerFocus.Details && kind == TempoCardKind.Portfolio)
            {
                focusCounteredThisRound = true;
            }
            if (kind == TempoCardKind.Water && pressure > 0)
            {
                int relief = activeTempoMastered
                    ? GameRules.MasteredWaterPressureRelief
                    : GameRules.WaterPressureRelief;
                int relieved = Math.Min(relief, pressure);
                pressure -= relieved;
                tempoOpeningPressureDelta = -relieved;
            }
            else if (kind == TempoCardKind.Portfolio && evidence < GameRules.MaxEvidence)
            {
                evidence += 1;
                tempoOpeningEvidenceGain = 1;
            }
            return true;
        }

        public bool ConcedeRoundAgenda()
        {
            if (phase != InterviewPhase.Question ||
                activeAgenda == null ||
                agendaResolved ||
                agendaConceded)
            {
                return false;
            }

            int before = pressure;
            int concessionCost = GameRules.GetAgendaConcessionPressureCost(pressure);
            pressure = GameRules.ClampPressure(
                pressure + concessionCost);
            agendaConcessionPressureDelta = pressure - before;
            agendaConceded = true;
            agendasConceded += 1;
            return true;
        }

        // A history pair belongs to the original question, not to the position of a shuffled card.
        private int PreviousClaim(QuestionData question)
        {
            if (!GameRules.HasPaperAnchor(question)) return -1;
            for (int i = history.Count - 2; i >= 0; i -= 2)
            {
                if (history[i].Target != question.Target) continue;
                var previous = activeQuestions[i / 2];
                if (!string.IsNullOrEmpty(question.CheckPoint) && !string.IsNullOrEmpty(previous.CheckPoint)
                    && question.CheckPoint != previous.CheckPoint) continue;
                return i;
            }
            return -1;
        }

        private static string Excerpt(string words)
        {
            string line = (words ?? "").TrimEnd('。','！','？');
            if (line.Length <= 26) return line;
            int stop = line.LastIndexOfAny(new [] {'，','。','；'}, 25);
            return stop > 11 ? line.Substring(0, stop) : line.Substring(0, 25) + "…";
        }

        private void PrepareProbe(QuestionData q, AnswerKind kind, ref string reply, ref string probe)
        {
            if (q.Stamp == "实务")
            {
                JobDrill.Respond(q,kind,ref reply,ref probe);
                return;
            }
            if (!q.HasRubric) return;
            if (q.Stamp == "署名" || q.Stamp == "履历")
            {
                if (kind == AnswerKind.Stretch)
                    probe = "你把“" + Excerpt(q.GetOption(kind).Text) + "”写进简历，哪部分需要收回？";
                else if (!q.Fits(kind))
                    probe = "你刚才说“" + Excerpt(q.GetOption(kind).Text) + "”。这能代表你个人的贡献吗？";
                q.Challenge = probe;
            }
            int index = PreviousClaim(q);
            if (index < 0)
            {
                if (kind == AnswerKind.Stretch) reply = "你说的这一步，简历上没有写明。";
                else if (!q.Fits(kind)) reply = "先不谈总体结果，我想听你怎么判断。";
                return;
            }
            var claim = history[index];
            var follow = history[index + 1];
            var prior = activeQuestions[index / 2];
            bool corrected = claim.Kind == AnswerKind.Stretch && !follow.OffTopic &&
                (follow.Stance == ProbeStance.Boundary || follow.Stance == ProbeStance.Evidence);
            bool pending = follow.OffTopic || follow.Stance == ProbeStance.Deflect || follow.Stance == ProbeStance.Escalate;
            string when = "第" + (index / 2 + 1) + "轮";
            if (pending && !prior.Reopened && !string.IsNullOrEmpty(prior.WrongEvidence) &&
                !string.IsNullOrEmpty(q.WrongEvidence) && kind != AnswerKind.Stretch)
            {
                // Reopen a missed check once. Bind the visible answers AND the scorer to that check.
                reply = when + "你答的是「" + Excerpt(follow.Response) + "」，这点还没核实。";
                probe = "先补上当时的问题：" + prior.Challenge;
                q.Reopened = true;
                q.NeedsBoundary = prior.NeedsBoundary;
                q.Challenge = prior.Challenge;
                q.EvidenceLine = prior.EvidenceLine;
                q.BoundaryLine = prior.BoundaryLine;
                q.WrongEvidence = prior.WrongEvidence;
                q.WeakTest = !string.IsNullOrEmpty(prior.WeakTest) ? prior.WeakTest :
                    "我先按「" + prior.CheckPoint + "」的整体结果汇报，具体差异等复盘时再补。";
                return;
            }
            if (kind == AnswerKind.Stretch || corrected || pending ||
                (questionIndex < 5 && prior.NeedsBoundary != q.NeedsBoundary))
            {
                string words = corrected || pending ? follow.Response : claim.Response;
                string lead = corrected ? "你修正为" : pending ? "你提到" : "你说过";
                reply = when + lead + "「" + Excerpt(words) + "」。";
                if (kind == AnswerKind.Stretch && prior != null && claim.Kind == AnswerKind.Stretch) probe = "这次你又多认了一步。" + probe;
                else if (corrected && q.NeedsBoundary) probe = "按更正后的分工，" + probe;
            }
        }

        private bool HasMatchingProof(QuestionData question)
        {
            if (!GameRules.HasPaperAnchor(question)) return false;
            if (activeTempoCard == TempoCardKind.Portfolio) return true;
            for (int i = 1; i < history.Count; i++)
            {
                if (!history[i].OffTopic && history[i].Target == question.Target && history[i].Stance == ProbeStance.Evidence &&
                    history[i - 1].Kind == AnswerKind.Honest) return true;
            }
            return false;
        }

        private static int LimitGain(int start, int end)
        {
            int excess = end - Math.Max(start, 80);
            return excess <= 0 ? end : end - excess * 2 / 3;
        }

        private string InterviewerReply(QuestionData q, AnswerKind kind)
        {
            if (string.IsNullOrEmpty(q.WrongEvidence)) return q.GetOption(kind).Reply;
            string subject = "「" + q.CheckPoint + "」";
            if (kind == AnswerKind.Stretch) return "这超出了"+subject+"的记录。请把依据讲清楚。";
            if (resume.Family == "accounting")
            {
                switch (q.Stamp)
                {
                    case "署名": return "经办和复核要分开留痕。";
                    case "履历": return "请对照你当时的职责说明。";
                    case "变更": return "假设我现在来复查这笔业务。";
                    case "交接": return "下一班要接着核对"+subject+"。";
                    case "归因": return "先别急着判断差异原因。";
                    case "质询": return "只看汇总数很容易漏掉异常。";
                    case "异议": return "我要把备注附在对应明细后面。";
                }
            }
            switch (q.Stamp)
            {
                case "署名": return "就说"+subject+"这次。";
                case "履历": return "我们回到你做"+subject+"的那段经历。";
                case "纠错": return "现在请你把这条记录改准确。";
                case "变更": return "假设现在就按你的回答处理。";
                case "复核": return "如果同事按你说的做了呢？";
                case "复盘": return "换一批人，原来的条件还成立吗？";
                case "异议": return "这条备注不能只留在口头。";
                case "交接": return "下一位同事明天接手"+subject+"。";
                case "数据": return "我想知道这个数字是怎么来的。";
                case "分工": return "我关心的是你亲手完成的那部分。";
                case "归因": return "先把事实和推测分开。";
                default: return "请给我一个能检验的替代方案。";
            }
        }

        public bool ChooseAnswer(AnswerKind kind, bool spendEvidence = true)
        {
            if (phase != InterviewPhase.Question || resume == null)
            {
                return false;
            }

            QuestionData question = activeQuestions[questionIndex];
            AnswerOptionData option = question.GetOption(kind);
            bool hasPaperAnchor = GameRules.HasPaperAnchor(question);
            StatDelta mainDelta = GameRules.GetBaseDelta(kind, interviewerStyle);
            // Score content before style. A fluent non-answer cannot outrank a direct answer.
            if (!string.IsNullOrEmpty(question.WrongEvidence) && kind != AnswerKind.Stretch)
            {
                if (!question.Fits(kind))
                {
                    mainDelta.Offer = Math.Min(3, mainDelta.Offer);
                    mainDelta.Trust = Math.Min(1, mainDelta.Trust);
                }
                else if (kind == AnswerKind.Polish) mainDelta.Integrity = 0;
            }
            int mainPressure = GameRules.GetMainPressureDelta(kind, interviewerStyle);
            mainPressure = ApplyTempoPressureAdjustment(mainPressure);
            mainPressure = ApplyInterviewerFocusPressure(mainPressure);
            if (activeTempoCard == TempoCardKind.Rehearse && mainDelta.Offer > 0)
            {
                mainDelta.Offer += ActiveTempoPerResponseBonus();
                tempoOfferBonusApplications += 1;
            }
            int trustSaved = ApplyTempoTrustProtection(mainDelta);
            tempoTrustSaved += trustSaved;
            int integritySaved = ApplyTempoIntegrityProtection(mainDelta);
            tempoIntegritySaved += integritySaved;
            int projectedPressure = GameRules.ClampPressure(pressure + mainPressure);

            bool buffered;
            bool retained = false;
            int evidenceSpent = 0;
            if (spendEvidence)
            {
                mainDelta = ApplyEvidenceBuffer(
                    mainDelta,
                    projectedPressure,
                    out buffered,
                    out evidenceSpent,
                    out bool focusWeakened);
                focusEvidenceWeakenedThisRound |= focusWeakened;
            }
            else
            {
                buffered = false;
                retained = HasNegativeLoss(mainDelta) && evidence > 0;
            }

            stats.Apply(mainDelta);
            selectedKind = kind;
            ApplyPressure(mainPressure);

            int evidenceGain = 0;
            if (kind == AnswerKind.Honest && (string.IsNullOrEmpty(question.WrongEvidence) || question.Fits(kind)) && hasPaperAnchor && evidence < GameRules.MaxEvidence)
            {
                evidence += 1;
                evidenceGain = 1;
            }

            List<string> parts = new List<string>();
            parts.Add(GameRules.GetKindLabel(kind) + "口径");
            if (trustSaved > 0)
            {
                parts.Add("临场牌护可信");
            }
            if (integritySaved > 0)
            {
                parts.Add("临场牌护诚信");
            }
            if (buffered)
            {
                parts.Add("证据护盘 -" + evidenceSpent);
            }
            if (retained)
            {
                parts.Add("保留证据");
            }
            if (evidenceGain > 0)
            {
                parts.Add("证据库存 +1");
            }
            else if (kind == AnswerKind.Honest && !hasPaperAnchor)
            {
                parts.Add("无纸面落点");
            }
            else if (kind == AnswerKind.Honest && evidence >= GameRules.MaxEvidence)
            {
                parts.Add("证据已满");
            }

            string mainMechanism = string.Join(" · ", parts.ToArray());
            string probe = question.Challenge;
            if (string.IsNullOrEmpty(probe)) probe = GameRules.GetProbeQuestion(kind, interviewerStyle);
            string reply = InterviewerReply(question, kind);
            PrepareProbe(question, kind, ref reply, ref probe);
            result = new RoundResult
            {
                Kind = kind,
                Reply = reply,
                Feedback = option.Feedback,
                Delta = mainDelta,
                MainDelta = mainDelta,
                ProbeQuestion = probe,
                MatchedProof = HasMatchingProof(question),
                Mechanism = mainMechanism,
                PressureDelta = mainPressure
            };
            history.Add(new HistoryEntry
            {
                Kind = kind,
                Stance = null,
                Response = option.Text,
                Target = question.Target,
                Topic = question.Topic,
                Annotation = GameRules.GetAnnotation(question, kind),
                FollowUpId = null,
                Delta = mainDelta,
                Mechanism = mainMechanism,
                PressureDelta = mainPressure,
                EvidenceAfter = evidence
            });
            phase = InterviewPhase.FollowUp;
            return true;
        }

        public bool ChooseFollowUp(FollowUpData requested, bool spendEvidence = true)
        {
            if (phase != InterviewPhase.FollowUp || resume == null || result == null || requested == null)
            {
                return false;
            }
            if (result.HasFollowUp)
            {
                return false;
            }

            List<FollowUpData> officialOptions =
                GameRules.GetFollowUps(result.Kind, interviewerStyle, activeQuestions[questionIndex]);
            FollowUpData option = null;
            for (int i = 0; i < officialOptions.Count; i++)
            {
                if (officialOptions[i].Id == requested.Id)
                {
                    option = officialOptions[i];
                    break;
                }
            }
            if (option == null)
            {
                return false;
            }

            QuestionData question = activeQuestions[questionIndex];
            bool hasPaperAnchor = GameRules.HasPaperAnchor(question);
            StatDelta consistencyDelta = GetConsistencyDelta(
                option,
                out string consistencyLabel,
                out int consistencyPressure);
            int totalPressureDelta = option.PressureDelta + consistencyPressure;
            totalPressureDelta = ApplyTempoPressureAdjustment(totalPressureDelta);
            totalPressureDelta = ApplyInterviewerFocusPressure(totalPressureDelta);
            int projectedPressure = GameRules.ClampPressure(pressure + totalPressureDelta);

            List<string> parts = new List<string>();
            parts.Add(GetStanceLabel(option.Stance));

            StatDelta adjusted = CopyDelta(option.Delta);
            StatDelta salvageDelta = new StatDelta(0, 0, 0);
            bool salvage = !question.NeedsBoundary && spendEvidence && result.MatchedProof &&
                (activeEvent == null || activeEvent.Kind != InterviewEventKind.EvidenceFreeze) &&
                GameRules.CanSalvageEvidence(
                result.Kind,
                option.Stance,
                hasPaperAnchor,
                evidence,
                projectedPressure);
            if (salvage)
            {
                evidence -= 1;
                evidenceUses += 1;
                salvageCount += 1;
                agendaEvidenceCashedThisRound = true;
                salvageDelta = GameRules.GetEvidenceSalvageDelta(interviewerStyle);
                parts.Add("证据兑现");
                if (activeTempoCard == TempoCardKind.Portfolio)
                {
                    int portfolioOffer = activeTempoMastered
                        ? GameRules.MasteredPortfolioSalvageOfferBonus
                        : GameRules.PortfolioSalvageOfferBonus;
                    int portfolioTrust = activeTempoMastered
                        ? GameRules.MasteredPortfolioSalvageTrustBonus
                        : GameRules.PortfolioSalvageTrustBonus;
                    salvageDelta = salvageDelta.Add(new StatDelta(
                        portfolioOffer,
                        portfolioTrust,
                        0));
                    tempoSalvageBonusApplied = true;
                    parts.Add("临场牌兑现加成");
                }
                if (interviewerFocus == InterviewerFocus.Details)
                {
                    salvageDelta = salvageDelta.Add(new StatDelta(2, 1, 0));
                    focusResultTriggeredThisRound = true;
                    parts.Add("细节惯性·兑现加成");
                }
            }

            int stepTrustSaved = ApplyTempoTrustProtection(adjusted);
            tempoTrustSaved += stepTrustSaved;
            int stepIntegritySaved = ApplyTempoIntegrityProtection(adjusted);
            tempoIntegritySaved += stepIntegritySaved;
            if (stepTrustSaved > 0)
            {
                parts.Add("临场牌护可信");
            }
            if (stepIntegritySaved > 0)
            {
                parts.Add("临场牌护诚信");
            }
            if (activeTempoCard == TempoCardKind.Rehearse &&
                adjusted.Offer + salvageDelta.Offer > 0)
            {
                adjusted.Offer += ActiveTempoPerResponseBonus();
                tempoOfferBonusApplications += 1;
                parts.Add("临场牌加录用");
            }

            bool buffered;
            bool retained = false;
            int evidenceSpent = 0;
            if (spendEvidence)
            {
                adjusted = ApplyEvidenceBuffer(
                    adjusted,
                    projectedPressure,
                    out buffered,
                    out evidenceSpent,
                    out bool focusWeakened);
                focusEvidenceWeakenedThisRound |= focusWeakened;
            }
            else
            {
                buffered = false;
                retained = HasNegativeLoss(adjusted) && evidence > 0;
            }
            if (buffered)
            {
                parts.Add("证据护盘 -" + evidenceSpent);
            }
            if (retained)
            {
                parts.Add("保留证据");
            }

            int offerPenalty = GameRules.GetPressureOfferPenalty(projectedPressure);
            int positiveOffer = adjusted.Offer + salvageDelta.Offer;
            if (offerPenalty > 0 && positiveOffer > 0)
            {
                int actualPenalty = Math.Min(offerPenalty, positiveOffer);
                adjusted.Offer -= actualPenalty;
                parts.Add("压力折损 -" + actualPenalty);
            }

            bool scopeCheck = question.HasRubric && question.NeedsBoundary;
            bool missed = question.HasRubric && (scopeCheck
                ? option.Stance == ProbeStance.Evidence
                : option.Stance == ProbeStance.Boundary);
            bool badTest = option.Stance == ProbeStance.Deflect && !string.IsNullOrEmpty(question.WeakTest);
            if (question.HasRubric)
            {
                if (!string.IsNullOrEmpty(question.WrongEvidence) && question.Fits(result.Kind))
                {
                    adjusted.Offer += 2;
                    parts.Add("主答切题");
                }
                else if (result.Kind != AnswerKind.Stretch && !string.IsNullOrEmpty(question.WrongEvidence))
                {
                    adjusted.Offer -= 2;
                    parts.Add("主答未解决问题");
                }
                if (missed || badTest)
                {
                    adjusted.Offer = Math.Min(-6, adjusted.Offer);
                    adjusted.Trust = Math.Min(-6, adjusted.Trust);
                    parts.Add(badTest ? "验证方法无效" : "未回答追问");
                }
                else if (scopeCheck && option.Stance == ProbeStance.Boundary)
                {
                    adjusted.Offer += 6;
                    adjusted.Trust += 3;
                    parts.Add("说明边界 · 录用 +6");
                }
            }
            if (!question.HasRubric && option.Stance == ProbeStance.Evidence && history.Count >= 5 &&
                history[history.Count - 2].Stance == ProbeStance.Evidence &&
                history[history.Count - 4].Stance == ProbeStance.Evidence &&
                activeTempoCard != TempoCardKind.Portfolio)
            {
                adjusted.Offer -= 3;
                adjusted.Trust = Math.Min(1,adjusted.Trust);
                parts.Add("连续举证，录用 -3 · 作品牌可抵消");
            }
            bool wrongProject = option.Stance == ProbeStance.Escalate && !string.IsNullOrEmpty(question.WrongEvidence);
            if (wrongProject)
            {
                adjusted.Offer = Math.Min(-3, adjusted.Offer);
                adjusted.Trust = Math.Min(-9, adjusted.Trust);
                parts.Add(question.Stamp == "实务" ? "现场判断失误" : "材料与项目不符");
            }
            bool correction = result.Kind == AnswerKind.Stretch && option.Stance == ProbeStance.Evidence;
            if (correction)
            {
                // Documenting the real work can restore trust, but cannot validate an inflated claim.
                int cost = salvage ? 5 : 12;
                adjusted.Offer -= cost;
                adjusted.Integrity -= salvage ? 2 : 6;
                if (!salvage) adjusted.Trust = Math.Min(0, adjusted.Trust);
                parts.Add(salvage ? "同项佐证，夸大仍扣分" : "夸大未获佐证，录用 -12");
            }
            StatDelta totalFollowDelta = adjusted.Add(consistencyDelta).Add(salvageDelta);
            stats.Apply(totalFollowDelta);
            ApplyPressure(totalPressureDelta);

            int evidenceBeforeGain = evidence;
            bool mainSupportsRefill = result.Kind == AnswerKind.Honest && (string.IsNullOrEmpty(question.WrongEvidence) || question.Fits(result.Kind)) && !missed && !badTest;
            bool refillBlocked = option.EvidenceGain > 0 && hasPaperAnchor && !mainSupportsRefill;
            if (option.EvidenceGain > 0 && hasPaperAnchor && mainSupportsRefill)
            {
                evidence = Math.Min(GameRules.MaxEvidence, evidence + option.EvidenceGain);
            }
            if (evidence > evidenceBeforeGain)
            {
                parts.Add("证据库存 +" + (evidence - evidenceBeforeGain));
            }
            else if (refillBlocked)
            {
                parts.Add(missed || badTest || result.Kind == AnswerKind.Honest ? "偏题不补证据" : "非如实口径 · 本回合不补证据");
            }
            else if (option.EvidenceGain > 0 && !hasPaperAnchor)
            {
                parts.Add("无纸面落点");
            }
            if (!string.IsNullOrEmpty(consistencyLabel))
            {
                parts.Add(consistencyLabel);
            }
            if (option.Stance == ProbeStance.Escalate)
            {
                escalationCount += 1;
            }

            StatDelta pressurePenalty = GameRules.GetPressureRoundPenalty(pressure);
            if (pressurePenalty.Trust < 0 || pressurePenalty.Integrity < 0)
            {
                stats.Apply(pressurePenalty);
                pressurePenalties += 1;
                if (GameRules.GetPressureBand(pressure) == PressureBand.Lockdown)
                {
                    parts.Add("失控警戒：可信 -6 / 诚信 -3");
                }
                else
                {
                    parts.Add("高压追加：可信 -3");
                }
            }

            StatDelta eventDelta = new StatDelta(0, 0, 0);
            int eventPressureDelta = 0;
            if (activeEvent != null && !eventResolved)
            {
                EvaluateActiveEvent(
                    option,
                    out eventDelta,
                    out string eventOutcome,
                    out bool eventSucceeded,
                    out eventPressureDelta);
                stats.Apply(eventDelta);
                pressure = GameRules.ClampPressure(pressure + eventPressureDelta);
                totalFollowDelta = totalFollowDelta.Add(eventDelta);
                eventResolved = true;
                eventsResolved += 1;
                if (eventSucceeded)
                {
                    eventSuccesses += 1;
                }
                parts.Add("突发事件：" + activeEvent.Title + (eventSucceeded ? "兑现" : "失守"));
                result.HasEvent = true;
                result.EventTitle = activeEvent.Title;
                result.EventOutcome = eventOutcome;
                result.EventSucceeded = eventSucceeded;
            }

            result.Delta = result.MainDelta.Add(totalFollowDelta).Add(pressurePenalty);
            int waterOfferCap = activeTempoMastered
                ? GameRules.MasteredWaterOfferCap
                : GameRules.WaterOfferCap;
            if (activeTempoCard == TempoCardKind.Water &&
                result.Delta.Offer > waterOfferCap)
            {
                tempoOfferCapped = result.Delta.Offer - waterOfferCap;
                result.Delta.Offer -= tempoOfferCapped;
                stats.Apply(new StatDelta(-tempoOfferCapped, 0, 0));
            }
            bool cleanLossCheck = result.Delta.Trust >= 0 && result.Delta.Integrity >= 0;
            if (cleanLossCheck && focus < GameRules.MaxFocus)
            {
                focus += 1;
                focusGainedThisRound = 1;
            }
            else
            {
                focusGainedThisRound = 0;
            }

            StatDelta rhythmDelta = new StatDelta(0, 0, 0);
            string rhythmTitle = "";
            string rhythmOutcome = "";
            bool rhythmWasBroken = false;
            if (activeTempoCard != TempoCardKind.None)
            {
                TempoCardData card = GameRules.GetTempoCard(activeTempoCard);
                ApplyTempoRhythm(
                    card.Family,
                    out rhythmDelta,
                    out rhythmTitle,
                    out rhythmOutcome,
                    out rhythmWasBroken);
                if (rhythmDelta.Offer != 0 || rhythmDelta.Trust != 0 || rhythmDelta.Integrity != 0)
                {
                    stats.Apply(rhythmDelta);
                    result.Delta = result.Delta.Add(rhythmDelta);
                }
                if (!string.IsNullOrEmpty(rhythmTitle))
                {
                    parts.Add("牌势·" + rhythmTitle);
                }
            }
            if (activeTempoCard != TempoCardKind.None)
            {
                TempoCardData card = GameRules.GetTempoCard(activeTempoCard);
                parts.Add("临场牌·" + card.Title);
                if (activeTempoMastered)
                {
                    tempoMasteredPlays += 1;
                    parts.Add("熟练牌");
                }
                if (focusGainedThisRound > 0)
                {
                    parts.Add("专注回流 +1");
                }
            }
            else if (focusGainedThisRound > 0)
            {
                parts.Add("专注回流 +1");
            }

            StatDelta agendaDelta = new StatDelta(0, 0, 0);
            int agendaPressureDelta = 0;
            string agendaOutcome = "";
            bool agendaSucceeded = false;
            if (activeAgenda != null && !agendaResolved)
            {
                EvaluateActiveAgenda(
                    option,
                    consistencyLabel,
                    result.Delta,
                    out agendaDelta,
                    out agendaOutcome,
                    out agendaSucceeded,
                    out agendaPressureDelta);
                if (agendaDelta.Offer != 0 ||
                    agendaDelta.Trust != 0 ||
                    agendaDelta.Integrity != 0)
                {
                    stats.Apply(agendaDelta);
                    result.Delta = result.Delta.Add(agendaDelta);
                }
                pressure = GameRules.ClampPressure(pressure + agendaPressureDelta);
                agendaResolved = true;
                if (agendaSucceeded)
                {
                    agendasSucceeded += 1;
                    parts.Add("交锋·" + activeAgenda.Title + "兑现");
                }
                else if (agendaConceded)
                {
                    parts.Add("交锋·暂缓");
                }
                else
                {
                    parts.Add("交锋·" + activeAgenda.Title + "失守");
                }
            }

            string focusMechanism = BuildInterviewerFocusMechanism();
            if (!string.IsNullOrEmpty(focusMechanism))
            {
                parts.Add("追问惯性·" + focusMechanism);
            }
            // Side rewards must never turn an irrelevant response into a trust gain.
            if (missed || badTest || wrongProject)
            {
                int cap = Math.Max(0,roundStartStats.Trust - (wrongProject ? 6 : 2));
                int lost = Math.Max(0, stats.Trust - cap);
                stats.Trust -= lost;
                result.Delta.Trust -= lost;
                totalFollowDelta.Trust -= lost;
            }
            if (question.HasRubric && result.Kind == AnswerKind.Stretch && option.Stance == ProbeStance.Boundary)
            {
                // A retraction limits the loss; it cannot earn a net gain for the inflated claim.
                int offer = Math.Max(0,stats.Offer-roundStartStats.Offer);
                int trust = Math.Max(0,stats.Trust-Math.Max(0,roundStartStats.Trust-2));
                int integrity = Math.Max(0,stats.Integrity-Math.Max(0,roundStartStats.Integrity-2));
                StatDelta cost = new StatDelta(-offer,-trust,-integrity);
                stats.Apply(cost);
                result.Delta = result.Delta.Add(cost);
                totalFollowDelta = totalFollowDelta.Add(cost);
                parts.Add("收回夸大，保留失信记录");
            }
            string mechanism = string.Join(" · ", parts.ToArray());
            result.PressureDelta = pressure - roundStartPressure;
            stats.Offer = LimitGain(roundStartStats.Offer, stats.Offer);
            stats.Trust = LimitGain(roundStartStats.Trust, stats.Trust);
            stats.Integrity = LimitGain(roundStartStats.Integrity, stats.Integrity);
            result.ActualDelta = new StatDelta(stats.Offer - roundStartStats.Offer,
                stats.Trust - roundStartStats.Trust, stats.Integrity - roundStartStats.Integrity);
            string point = string.IsNullOrEmpty(question.CheckPoint) ? question.Topic : question.CheckPoint;
            if (correction)
            {
                option.Feedback = salvage ? "材料证明了参与，但未证明全部功劳。" : "缺少同项佐证，不能用新细节抵消先前的夸大。";
                option.Label = salvage ? "部分核实" : "待核实";
            }
            result.Reaction = wrongProject
                ? "你引用的是另一段经历。可以这样答：" + (scopeCheck ? question.BoundaryLine : question.EvidenceLine)
                : correction
                ? (salvage ? "这份材料能说明你参与了" + point + "，但最初的说法还得打折。"
                           : "你补充了细节，却没有证实刚才关于" + point + "的说法。我会把这处差异留给背调。")
                : option.Stance == ProbeStance.Evidence ? "关于" + point + "，这次有具体的核对方法了。我会按你说的去查。"
                : option.Stance == ProbeStance.Boundary ? "好，" + point + "的责任范围就按你刚才澄清的记录。"
                : option.Stance == ProbeStance.Deflect ? "我们先往下走。" + point + "还缺材料，我会记下来。"
                : "既然你说" + point + "由你拍板，背调时我会向团队核实。";
            if (missed || badTest)
            {
                option.Label = badTest ? "验证偏题" : "没有答到点上";
                option.Feedback = scopeCheck ? "只报结果没有说明边界。" : "需要提供能验证判断的具体方法或材料。";
                result.Reaction = option.Feedback + "参考：" + (scopeCheck ? question.BoundaryLine : question.EvidenceLine);
            }
            else if (scopeCheck && option.Stance == ProbeStance.Boundary)
            {
                result.Reaction = "这次说清了「" + point + "」能确认到哪一步。";
                option.Feedback = "说明了职责或结论的边界。";
            }
            if (!string.IsNullOrEmpty(question.WrongEvidence) && !question.Fits(result.Kind)
                && result.Kind != AnswerKind.Stretch && !missed && !badTest && !wrongProject)
            {
                result.Reaction = "主答还可以更准确：" + question.GetOption(question.PreferDirect ? AnswerKind.Honest : AnswerKind.Polish).Text;
            }
            if (question.HasRubric && result.Kind == AnswerKind.Stretch && option.Stance == ProbeStance.Boundary)
            {
                result.Reaction = "我接受更正。但先前夸大的说法会记入面试记录。";
                option.Feedback = "及时澄清可以止损，不能抵消失信。";
            }
            if (question.Reopened)
            {
                result.Reaction = missed || badTest || wrongProject
                    ? "上次留下的疑问还在。" + (scopeCheck ? question.BoundaryLine : question.EvidenceLine)
                    : "这次补上了「" + point + "」的" + (scopeCheck ? "责任范围。" : "核查依据。");
            }
            if (question.Stamp == "实务")
            {
                if (question.NeedsBoundary)
                    result.Reaction = option.Stance == ProbeStance.Boundary
                        ? "这条记作现场建议。你刚才说过亲自处理，背调时我还会核对。"
                        : "我问的是哪段经历有记录。不能把今天的设想写进履历。";
                else if (!question.Fits(result.Kind))
                    result.Reaction = option.Stance == ProbeStance.Evidence
                        ? "这次调整考虑到了新情况。我会看你接下来能不能做到。"
                        : question.Honest.Reply + "这时更合适的处理是：" + question.EvidenceLine;
                else
                    result.Reaction = option.Stance == ProbeStance.Evidence
                        ? "好，按你说的办。" + question.EvidenceLine
                        : "刚才要核实的是「"+question.Challenge.TrimEnd('？')+"」。可以这样做：" + question.EvidenceLine;
            }
            result.FollowUp = option;
            result.Feedback = option.Feedback;
            result.Mechanism = mechanism;
            result.TempoCard = activeTempoCard;
            result.TempoCardTitle = activeTempoCard == TempoCardKind.None
                ? ""
                : GameRules.GetTempoCard(activeTempoCard).Title;
            result.TempoCardMastered = activeTempoMastered;
            result.RhythmCompleted = rhythmTitle == "完整论证";
            result.RhythmBroken = rhythmWasBroken;
            result.RhythmTitle = rhythmTitle;
            result.RhythmOutcome = rhythmOutcome;
            result.TempoCardOutcome = BuildTempoCardOutcome();
            result.HasInterviewerFocus = interviewerFocus != InterviewerFocus.None;
            result.InterviewerFocusTitle = GameRules.GetInterviewerFocusLabel(interviewerFocus);
            result.InterviewerFocusOutcome = BuildInterviewerFocusOutcome();
            result.InterviewerFocusCountered = focusCounteredThisRound;
            result.FocusGained = focusGainedThisRound;
            result.HasAgenda = activeAgenda != null;
            result.AgendaTitle = activeAgenda == null ? "" : activeAgenda.Title;
            result.AgendaOutcome = agendaOutcome;
            result.AgendaSucceeded = agendaSucceeded;
            result.AgendaConceded = agendaConceded;
            AddMechanism(mechanism);

            history.Add(new HistoryEntry
            {
                Kind = option.ResumeKind,
                Stance = option.Stance,
                Target = question.Target,
                Topic = question.Topic,
                Annotation = option.Annotation,
                OffTopic = missed || badTest || wrongProject,
                FollowUpId = option.Id,
                Response = option.Text,
                ActualDelta = result.ActualDelta,
                Review = result.Reaction,
                Probe = result.ProbeQuestion,
                Delta = totalFollowDelta.Add(pressurePenalty),
                Mechanism = mechanism,
                PressureDelta = totalPressureDelta,
                EvidenceAfter = evidence
            });
            interviewerFocus = GameRules.GetNextInterviewerFocus(option.Stance);
            phase = InterviewPhase.Outcome;
            return true;
        }

        public bool NextQuestion()
        {
            if (phase != InterviewPhase.Outcome || resume == null)
            {
                return false;
            }

            if (questionIndex >= activeQuestions.Count - 1)
            {
                phase = InterviewPhase.Finished;
                return true;
            }

            RecyclePlayedTempoCard();
            questionIndex += 1;
            RefillTempoHand();
            BeginRoundSetup();
            phase = InterviewPhase.Question;
            selectedKind = null;
            result = null;
            return false;
        }

        public EndingData EvaluateEnding()
        {
            if (phase != InterviewPhase.Finished)
            {
                throw new InvalidOperationException("The interview is not finished.");
            }
            return EndingEvaluator.Evaluate(
                stats,
                history,
                resume,
                pressure,
                evidence,
                evidenceUses,
                salvageCount);
        }

        public CoreSnapshot Snapshot()
        {
            AnswerKind? narrativeKind = GetCommittedNarrativeKind();
            int totalQuestions = resume == null ? 0 : activeQuestions.Count;
            bool finalReview = resume != null && GameRules.IsFinalReview(questionIndex, totalQuestions);
            List<QuestionData> capturedQuestions = new List<QuestionData>(activeQuestions.Count);
            for (int i = 0; i < activeQuestions.Count; i++)
            {
                capturedQuestions.Add(activeQuestions[i].Clone());
            }
            CoreSnapshot snapshot = new CoreSnapshot
            {
                Resume = resume,
                ActiveQuestions = capturedQuestions,
                Stats = stats == null ? null : stats.Copy(),
                QuestionIndex = questionIndex,
                Phase = phase,
                SelectedKind = selectedKind,
                Result = result,
                History = new List<HistoryEntry>(history),
                TotalQuestions = totalQuestions,
                InterviewerStyle = interviewerStyle,
                InterviewerStyleLabel = GameRules.GetStyleLabel(interviewerStyle),
                InterviewerStyleHint = GameRules.GetStyleHint(interviewerStyle),
                Evidence = evidence,
                Pressure = pressure,
                PressureBand = GameRules.GetPressureBand(pressure),
                PressureBandLabel = GameRules.GetPressureBandLabel(pressure),
                PressureEffect = GameRules.GetPressureEffect(pressure),
                EvidenceBufferStrength = resume == null ||
                    (activeEvent != null && activeEvent.Kind == InterviewEventKind.EvidenceFreeze)
                    ? 0
                    : Math.Max(
                        0,
                        GameRules.GetEvidenceBufferStrength(pressure, questionIndex, totalQuestions) -
                        difficultySettings.EvidenceBufferPenalty -
                        (interviewerFocus == InterviewerFocus.Details &&
                         activeTempoCard != TempoCardKind.Portfolio ? 1 : 0)),
                IsFinalReview = finalReview,
                FinalReviewStep = GameRules.GetFinalReviewStep(questionIndex, totalQuestions),
                FinalReviewPressureFloor = GetFinalReviewPressureFloor(),
                StageLabel = resume == null ? "" : GameRules.GetStageLabel(questionIndex, totalQuestions),
                FinalReviewEffect = resume == null
                    ? ""
                    : GetFinalReviewEffect(),
                RoundEvidenceRefillBlocked = result != null && result.Kind != AnswerKind.Honest,
                EvidenceUses = evidenceUses,
                SalvageCount = salvageCount,
                PressurePenalties = pressurePenalties,
                ContradictionCount = contradictionCount,
                DriftCount = driftCount,
                EscalationCount = escalationCount,
                NarrativeKind = narrativeKind,
                NarrativeLabel = GameRules.GetNarrativeLabel(narrativeKind),
                ActiveEvent = activeEvent,
                EventOrdinal = eventOrdinal,
                EventsResolved = eventsResolved,
                EventSuccesses = eventSuccesses,
                TempoHand = new List<TempoCardKind>(tempoHand),
                TempoHandUses = BuildTempoHandUses(),
                TempoDrawPile = new List<TempoCardKind>(tempoDrawPile),
                TempoDiscardPile = new List<TempoCardKind>(tempoDiscardPile),
                TempoDeckUses = BuildTempoDeckUses(),
                ActiveTempoCard = activeTempoCard,
                ActiveTempoCardTitle = activeTempoCard == TempoCardKind.None
                    ? ""
                    : GameRules.GetTempoCard(activeTempoCard).Title,
                Focus = focus,
                MaxFocus = GameRules.MaxFocus,
                TempoCardUses = tempoCardUses,
                TempoMasteredPlays = tempoMasteredPlays,
                TempoDrawCount = tempoDrawPile.Count,
                TempoDiscardCount = tempoDiscardPile.Count,
                TempoCycle = tempoDrawCycle,
                FocusGainedThisRound = focusGainedThisRound,
                RhythmChain = new List<TempoCardFamily>(rhythmChain),
                RhythmChainLabel = BuildRhythmChainLabel(),
                RhythmCompleted = rhythmCompleted,
                RhythmBroken = rhythmBroken,
                InterviewerFocus = interviewerFocus,
                InterviewerFocusLabel = GameRules.GetInterviewerFocusLabel(interviewerFocus),
                InterviewerFocusCue = GameRules.GetInterviewerFocusCue(interviewerFocus),
                InterviewerFocusEffect = GameRules.GetInterviewerFocusEffect(interviewerFocus),
                InterviewerOpeningLine = GameRules.GetInterviewerOpeningLine(interviewerFocus),
                ActiveAgenda = activeAgenda,
                AgendaConceded = agendaConceded,
                AgendaConcessionCost = agendaConceded
                    ? agendaConcessionPressureDelta
                    : GameRules.GetAgendaConcessionPressureCost(pressure),
                AgendasSucceeded = agendasSucceeded,
                AgendasConceded = agendasConceded,
                KeyMechanisms = new List<string>(DistinctMechanisms()),
                Difficulty = difficultySettings
            };
            for (int i = 0; i < history.Count; i++)
            {
                if (!string.IsNullOrEmpty(history[i].FollowUpId))
                {
                    continue;
                }
                if (history[i].Kind == AnswerKind.Honest)
                {
                    snapshot.HonestCount += 1;
                }
                else if (history[i].Kind == AnswerKind.Polish)
                {
                    snapshot.PolishCount += 1;
                }
                else
                {
                    snapshot.StretchCount += 1;
                }
            }
            return snapshot;
        }

        private void BeginRoundSetup()
        {
            activeEvent = null;
            eventOrdinal = 0;
            eventResolved = false;
            eventPriorNarrative = null;
            roundStartPressure = pressure;
            activeTempoCard = TempoCardKind.None;
            activeTempoMastered = false;
            focusGainedThisRound = 0;
            tempoOpeningPressureDelta = 0;
            tempoOpeningEvidenceGain = 0;
            tempoOfferBonusApplications = 0;
            tempoPressureSaved = 0;
            tempoTrustSaved = 0;
            tempoIntegritySaved = 0;
            tempoOfferCapped = 0;
            tempoSalvageBonusApplied = false;
            focusExtraPressureThisRound = 0;
            focusCounteredThisRound = false;
            focusResultTriggeredThisRound = false;
            focusStableBonusThisRound = false;
            focusEvidenceWeakenedThisRound = false;
            activeAgenda = null;
            agendaConceded = false;
            agendaResolved = false;
            agendaConcessionPressureDelta = 0;
            agendaEvidenceCashedThisRound = false;

            ApplyFinalReviewPressureFloor();
            InterviewEventKind eventKind = GameRules.GetScheduledEventKind(
                difficultySettings.EventSeed,
                activeQuestions.Count,
                questionIndex,
                out eventOrdinal);
            activeEvent = GameRules.GetInterviewEvent(eventKind);
            eventPriorNarrative = GetCommittedNarrativeKind();
            if (activeEvent != null && activeEvent.Kind == InterviewEventKind.PressureProbe)
            {
                pressure = GameRules.ClampPressure(pressure + 10);

            }

            roundStartStats = stats.Copy();
            eventStartingPressure = pressure;
            agendaStartingPressure = pressure;
            activeAgenda = GameRules.GetRoundAgenda(
                interviewerStyle,
                interviewerFocus,
                eventKind,
                questionIndex,
                activeQuestions.Count);
        }

        private void EvaluateActiveEvent(
            FollowUpData option,
            out StatDelta eventDelta,
            out string outcome,
            out bool succeeded,
            out int eventPressureDelta)
        {
            eventDelta = new StatDelta(0, 0, 0);
            outcome = "";
            succeeded = false;
            eventPressureDelta = 0;
            if (activeEvent == null)
            {
                return;
            }

            QuestionData question = activeQuestions[questionIndex];
            bool relevant = option.Stance == (question.NeedsBoundary ? ProbeStance.Boundary : ProbeStance.Evidence);
            if (question.HasRubric && !relevant &&
                (activeEvent.Kind == InterviewEventKind.DetailCheck || activeEvent.Kind == InterviewEventKind.TrackBack))
            {
                outcome = "追问未核实 · 可信 -3";
                eventDelta = new StatDelta(0,-3,0);
                return;
            }

            switch (activeEvent.Kind)
            {
                case InterviewEventKind.EvidenceFreeze:
                    if (stats.Trust >= roundStartStats.Trust &&
                        stats.Integrity >= roundStartStats.Integrity)
                    {
                        succeeded = true;
                        eventDelta = new StatDelta(6, 4, 0);
                        outcome = "零损失 · 录用 +6 / 可信 +4";
                    }
                    else
                    {
                        eventDelta = new StatDelta(0, 0, -4);
                        outcome = "出现损失 · 诚信 -4";
                    }
                    break;
                case InterviewEventKind.PressureProbe:
                    if (pressure < eventStartingPressure)
                    {
                        succeeded = true;
                        eventDelta = new StatDelta(6, 4, 0);
                        outcome = "压回开场值以下 · 录用 +6 / 可信 +4";
                    }
                    else
                    {
                        eventDelta = new StatDelta(0, -5, 0);
                        eventPressureDelta = 4;
                        outcome = "未能压回 · 可信 -5 / 审查 +4";
                    }
                    break;
                case InterviewEventKind.TrackBack:
                    if (question.HasRubric
                        ? result.Kind != AnswerKind.Stretch && eventPriorNarrative != AnswerKind.Stretch
                        : eventPriorNarrative.HasValue && eventPriorNarrative.Value == option.ResumeKind)
                    {
                        succeeded = true;
                        eventDelta = new StatDelta(0, 6, 0);
                        outcome = "履历核对一致 · 可信 +6";
                    }
                    else
                    {
                        eventDelta = new StatDelta(0, 0, -8);
                        eventPressureDelta = 6;
                        outcome = "口径改变 · 诚信 -8 / 审查 +6";
                    }
                    break;
                case InterviewEventKind.DetailCheck:
                    if (question.HasRubric ? relevant : option.Stance == ProbeStance.Evidence)
                    {
                        succeeded = true;
                        eventDelta = new StatDelta(7, 3, 0);
                        outcome = "细节通过核对 · 录用 +7 / 可信 +3";
                    }
                    else
                    {
                        eventDelta = new StatDelta(0, -3, -3);
                        eventPressureDelta = 6;
                        outcome = "细节未落地 · 可信 -3 / 诚信 -3 / 审查 +6";
                    }
                    break;
                case InterviewEventKind.RiskAudit:
                    if (stats.Trust >= roundStartStats.Trust &&
                        stats.Integrity >= roundStartStats.Integrity)
                    {
                        succeeded = true;
                        eventDelta = new StatDelta(5, 0, 4);
                        outcome = "风险止跌 · 录用 +5 / 诚信 +4";
                    }
                    else
                    {
                        eventDelta = new StatDelta(-5, 0, -6);
                        eventPressureDelta = 5;
                        outcome = "风险失守 · 录用 -5 / 诚信 -6 / 审查 +5";
                    }
                    break;
            }
        }

        private void EvaluateActiveAgenda(
            FollowUpData option,
            string consistencyLabel,
            StatDelta preAgendaDelta,
            out StatDelta agendaDelta,
            out string outcome,
            out bool succeeded,
            out int agendaPressureDelta)
        {
            agendaDelta = new StatDelta(0, 0, 0);
            outcome = "";
            succeeded = false;
            agendaPressureDelta = 0;
            if (activeAgenda == null)
            {
                return;
            }
            if (agendaConceded)
            {
                outcome = "已暂缓 · 审查 +" + agendaConcessionPressureDelta;
                return;
            }

            TempoCardFamily? activeFamily = activeTempoCard == TempoCardKind.None
                ? (TempoCardFamily?)null
                : GameRules.GetTempoCard(activeTempoCard).Family;
            switch (activeAgenda.Kind)
            {
                case InterviewAgendaKind.VerifyDetails:
                    succeeded = agendaEvidenceCashedThisRound ||
                                activeFamily == TempoCardFamily.Proof;
                    break;
                case InterviewAgendaKind.HoldStory:
                    bool stable = !string.IsNullOrEmpty(consistencyLabel) &&
                                  consistencyLabel.StartsWith("口径稳定", StringComparison.Ordinal);
                    bool openedSafely = !eventPriorNarrative.HasValue &&
                                        option.Stance != ProbeStance.Deflect &&
                                        option.Stance != ProbeStance.Escalate;
                    succeeded = stable || openedSafely ||
                                activeFamily == TempoCardFamily.Frame;
                    break;
                case InterviewAgendaKind.BreakRhythm:
                    succeeded = pressure < agendaStartingPressure ||
                                activeFamily == TempoCardFamily.Guard;
                    break;
                case InterviewAgendaKind.ClaimResult:
                    succeeded = preAgendaDelta != null &&
                                preAgendaDelta.Offer >= GameRules.AgendaClaimOfferTarget;
                    break;
            }

            if (succeeded)
            {
                switch (activeAgenda.Kind)
                {
                    case InterviewAgendaKind.VerifyDetails:
                        agendaDelta = new StatDelta(5, 3, 0);
                        break;
                    case InterviewAgendaKind.HoldStory:
                        agendaDelta = new StatDelta(3, 5, 0);
                        break;
                    default:
                        agendaDelta = new StatDelta(0, 5, 2);
                        break;
                }
                outcome = "兑现 · " + activeAgenda.Reward;
                return;
            }

            switch (activeAgenda.Kind)
            {
                case InterviewAgendaKind.VerifyDetails:
                case InterviewAgendaKind.BreakRhythm:
                    agendaPressureDelta = 4;
                    outcome = activeAgenda.Penalty;
                    break;
                case InterviewAgendaKind.HoldStory:
                    agendaDelta = new StatDelta(0, -2, 0);
                    agendaPressureDelta = 3;
                    outcome = activeAgenda.Penalty;
                    break;
                case InterviewAgendaKind.ClaimResult:
                    agendaDelta = new StatDelta(-4, 0, 0);
                    outcome = activeAgenda.Penalty;
                    break;
            }
        }

        private StatDelta ApplyEvidenceBuffer(
            StatDelta incoming,
            int atPressure,
            out bool buffered,
            out int evidenceSpent,
            out bool focusWeakened)
        {
            StatDelta adjusted = CopyDelta(incoming);
            buffered = false;
            evidenceSpent = 0;
            focusWeakened = false;
            int strength = resume == null
                ? 0
                : GameRules.GetEvidenceBufferStrength(atPressure, questionIndex, activeQuestions.Count) -
                  difficultySettings.EvidenceBufferPenalty;
            if (activeEvent != null && activeEvent.Kind == InterviewEventKind.EvidenceFreeze)
            {
                strength = 0;
            }
            bool detailPenalty = false;
            if (interviewerFocus == InterviewerFocus.Details)
            {
                if (activeTempoCard == TempoCardKind.Portfolio)
                {
                    focusCounteredThisRound = true;
                }
                else if (activeEvent == null || activeEvent.Kind != InterviewEventKind.EvidenceFreeze)
                {
                    strength = Math.Max(0, strength - 1);
                    detailPenalty = true;
                }
            }
            strength = Math.Max(0, strength);
            if (strength <= 0 || evidence <= 0 || !HasNegativeLoss(adjusted))
            {
                return adjusted;
            }

            if (adjusted.Trust < 0)
            {
                adjusted.Trust += Math.Min(strength, -adjusted.Trust);
                buffered = true;
            }
            if (adjusted.Integrity < 0)
            {
                adjusted.Integrity += Math.Min(strength, -adjusted.Integrity);
                buffered = true;
            }
            if (buffered)
            {
                evidence -= 1;
                evidenceUses += 1;
                evidenceSpent = 1;
                focusWeakened = detailPenalty;
                focusEvidenceWeakenedThisRound |= detailPenalty;
            }
            return adjusted;
        }

        private StatDelta GetConsistencyDelta(
            FollowUpData option,
            out string label,
            out int consistencyPressure)
        {
            QuestionData current = activeQuestions[questionIndex];
            AnswerKind? previousKind = GetCommittedNarrativeKind();
            if (current.HasRubric)
            {
                var prior = history.FindLast(h => h.Target == current.Target && h.Stance.HasValue);
                previousKind = prior == null ? (AnswerKind?)null : prior.Kind;
                // Moving between detail and summary isn't a contradiction.
                if (previousKind != AnswerKind.Stretch && selectedKind != AnswerKind.Stretch &&
                    option.Stance != ProbeStance.Escalate)
                {
                    if (previousKind.HasValue && option.Stance == (current.NeedsBoundary ? ProbeStance.Boundary : ProbeStance.Evidence))
                    {
                        label = "口径稳定";
                        consistencyPressure = 0;
                        return new StatDelta(0,0,0);
                    }
                    previousKind = null;
                }
            }
            label = null;
            consistencyPressure = 0;
            if (!previousKind.HasValue)
            {
                return new StatDelta(0, 0, 0);
            }

            int previousLevel = GameRules.GetClaimLevel(previousKind.Value);
            int currentLevel = GameRules.GetClaimLevel(option.ResumeKind);
            if (currentLevel < previousLevel && previousLevel >= 1)
            {
                contradictionCount += 1;
                consistencyPressure = 10;
                bool focusPenalty = interviewerFocus == InterviewerFocus.Consistency;
                if (focusPenalty && activeTempoCard == TempoCardKind.Rehearse)
                {
                    focusPenalty = false;
                    focusCounteredThisRound = true;
                }
                if (focusPenalty)
                {
                    consistencyPressure += 3;
                    focusResultTriggeredThisRound = true;
                }
                label = "前后失守";
                return new StatDelta(-2, focusPenalty ? -7 : -5, -2);
            }
            if (currentLevel > previousLevel && currentLevel >= 1)
            {
                driftCount += 1;
                consistencyPressure = 7;
                bool focusPenalty = interviewerFocus == InterviewerFocus.Consistency;
                if (focusPenalty && activeTempoCard == TempoCardKind.Rehearse)
                {
                    focusPenalty = false;
                    focusCounteredThisRound = true;
                }
                if (focusPenalty)
                {
                    consistencyPressure += 3;
                    focusResultTriggeredThisRound = true;
                }
                label = "口径漂移";
                return new StatDelta(0, focusPenalty ? -5 : -3, -3);
            }
            if (currentLevel == previousLevel && currentLevel <= 1 &&
                option.Stance != ProbeStance.Deflect && option.Stance != ProbeStance.Escalate)
            {
                if (interviewerFocus == InterviewerFocus.Consistency)
                {
                    focusStableBonusThisRound = true;
                    focusResultTriggeredThisRound = true;
                    label = "口径稳定 · 惯性加成";
                    return new StatDelta(1, 2, 0);
                }
                label = "口径稳定";
                return new StatDelta(0, 1, 0);
            }
            return new StatDelta(0, 0, 0);
        }

        private AnswerKind? GetCommittedNarrativeKind()
        {
            for (int i = history.Count - 1; i >= 0; i--)
            {
                if (!string.IsNullOrEmpty(history[i].FollowUpId))
                {
                    if (questionIndex < activeQuestions.Count && activeQuestions[questionIndex].HasRubric &&
                        history[i].Target != activeQuestions[questionIndex].Target) continue;
                    return history[i].Kind;
                }
            }
            return null;
        }

        private static bool HasNegativeLoss(StatDelta delta)
        {
            return delta.Trust < 0 || delta.Integrity < 0;
        }

        private int ApplyInterviewerFocusPressure(int delta)
        {
            if (delta <= 0 || interviewerFocus != InterviewerFocus.Pressure)
            {
                return delta;
            }
            if (activeTempoCard != TempoCardKind.None &&
                GameRules.GetTempoCard(activeTempoCard).Family == TempoCardFamily.Guard)
            {
                focusCounteredThisRound = true;
                return delta;
            }
            focusExtraPressureThisRound += 2;
            focusResultTriggeredThisRound = true;
            return delta + 2;
        }

        private string BuildInterviewerFocusMechanism()
        {
            switch (interviewerFocus)
            {
                case InterviewerFocus.Details:
                    if (focusResultTriggeredThisRound)
                    {
                        return "细节兑现加成";
                    }
                    if (focusEvidenceWeakenedThisRound)
                    {
                        return "证据护盘再降 1";
                    }
                    return focusCounteredThisRound ? "作品牌抵消细节审查" : "";
                case InterviewerFocus.Consistency:
                    if (focusResultTriggeredThisRound)
                    {
                        return focusStableBonusThisRound ? "口径稳定加成" : "口径切换加码";
                    }
                    return focusCounteredThisRound ? "预演牌顶住口径审查" : "";
                case InterviewerFocus.Pressure:
                    if (focusExtraPressureThisRound > 0)
                    {
                        return "节奏增压 +" + focusExtraPressureThisRound;
                    }
                    return focusCounteredThisRound ? "稳场牌顶住节奏" : "";
                default:
                    return "";
            }
        }

        private string BuildInterviewerFocusOutcome()
        {
            switch (interviewerFocus)
            {
                case InterviewerFocus.Details:
                    if (focusResultTriggeredThisRound)
                    {
                        return focusCounteredThisRound
                            ? "证据兑现额外 录用+2 / 可信+1；作品牌已抵消护盘折损"
                            : "证据兑现额外 录用+2 / 可信+1";
                    }
                    if (focusEvidenceWeakenedThisRound)
                    {
                        return "证据护盘额外 -1";
                    }
                    return focusCounteredThisRound
                        ? "摊开作品，细节审查的护盘折损被抵消"
                        : "本轮没有消耗证据护盘";
                case InterviewerFocus.Consistency:
                    if (focusResultTriggeredThisRound && focusStableBonusThisRound)
                    {
                        return "口径稳定额外 录用+1 / 可信+1";
                    }
                    if (focusResultTriggeredThisRound)
                    {
                        return "切换口径加码：额外 审查+3 / 可信-2";
                    }
                    return focusCounteredThisRound
                        ? "预演一遍，切换口径的额外代价被抵消"
                        : "本轮没有形成口径变化";
                case InterviewerFocus.Pressure:
                    if (focusExtraPressureThisRound > 0)
                    {
                        return "节奏惯性 · 额外增压 +" + focusExtraPressureThisRound;
                    }
                    return focusCounteredThisRound
                        ? "稳场牌压住节奏，额外增压被抵消"
                        : "本轮没有可乘的增压";
                default:
                    return "";
            }
        }

        private int ApplyTempoPressureAdjustment(int delta)
        {
            if (activeTempoCard != TempoCardKind.Breather || delta <= 0)
            {
                return delta;
            }
            int relief = activeTempoMastered
                ? GameRules.MasteredTempoPressureRelief
                : GameRules.TempoPressureRelief;
            int saved = Math.Min(relief, delta);
            tempoPressureSaved += saved;
            return delta - saved;
        }

        private int ApplyTempoTrustProtection(StatDelta delta)
        {
            if (activeTempoCard != TempoCardKind.Steady || delta == null || delta.Trust >= 0)
            {
                return 0;
            }
            int protection = activeTempoMastered
                ? GameRules.MasteredTempoLossProtection
                : GameRules.TempoLossProtection;
            int saved = Math.Min(protection, -delta.Trust);
            delta.Trust += saved;
            return saved;
        }

        private int ApplyTempoIntegrityProtection(StatDelta delta)
        {
            if (activeTempoCard != TempoCardKind.Composure || delta == null || delta.Integrity >= 0)
            {
                return 0;
            }
            int protection = activeTempoMastered
                ? GameRules.MasteredTempoLossProtection
                : GameRules.TempoLossProtection;
            int saved = Math.Min(protection, -delta.Integrity);
            delta.Integrity += saved;
            return saved;
        }

        private int ActiveTempoPerResponseBonus()
        {
            return activeTempoMastered
                ? GameRules.MasteredTempoPerResponseBonus
                : GameRules.TempoPerResponseBonus;
        }

        private void ApplyTempoRhythm(
            TempoCardFamily family,
            out StatDelta rhythmDelta,
            out string title,
            out string outcome,
            out bool broken)
        {
            rhythmDelta = new StatDelta(0, 0, 0);
            title = "";
            outcome = "";
            broken = false;

            if (rhythmChain.Contains(family))
            {
                broken = rhythmChain.Count > 0;
                if (broken)
                {
                    rhythmBroken += 1;
                }
                rhythmChain.Clear();
                rhythmChain.Add(family);
                if (broken)
                {
                    title = "牌势重排";
                    outcome = "同系相遇，牌势从「" +
                              GameRules.GetTempoFamilyLabel(family) +
                              "」重新起势";
                }
                return;
            }

            rhythmChain.Add(family);
            if (rhythmChain.Count < 3)
            {
                return;
            }

            rhythmCompleted += 1;
            rhythmChain.Clear();
            rhythmDelta = new StatDelta(
                GameRules.RhythmOfferBonus,
                GameRules.RhythmTrustBonus,
                0);
            title = "完整论证";
            if (focus < GameRules.MaxFocus)
            {
                focus += 1;
                outcome = "录用 +" + GameRules.RhythmOfferBonus +
                          " · 可信 +" + GameRules.RhythmTrustBonus +
                          " · 专注 +1";
            }
            else
            {
                outcome = "录用 +" + GameRules.RhythmOfferBonus +
                          " · 可信 +" + GameRules.RhythmTrustBonus;
            }
        }

        private string BuildTempoCardOutcome()
        {
            string masteryPrefix = activeTempoMastered ? "熟练 · " : "";
            switch (activeTempoCard)
            {
                case TempoCardKind.Water:
                    if (tempoOfferCapped > 0)
                    {
                        return masteryPrefix + "审查减免 " + (-tempoOpeningPressureDelta) +
                               " · 录用封顶 -" + tempoOfferCapped;
                    }
                    return masteryPrefix + (tempoOpeningPressureDelta < 0
                        ? "审查减免 " + (-tempoOpeningPressureDelta) + " · 未触及录用上限"
                        : "审查已为 0 · 未触及录用上限");
                case TempoCardKind.Portfolio:
                    string evidenceText = tempoOpeningEvidenceGain > 0 ? "证据 +1" : "证据已满";
                    return masteryPrefix + evidenceText +
                           (tempoSalvageBonusApplied ? " · 兑现加成已生效" : " · 本轮未兑现");
                case TempoCardKind.Rehearse:
                    return masteryPrefix + (tempoOfferBonusApplications > 0
                        ? "正向录用 +" + (tempoOfferBonusApplications * ActiveTempoPerResponseBonus()) +
                          "（" + tempoOfferBonusApplications + " 段）"
                        : "本轮未出现正向录用");
                case TempoCardKind.Breather:
                    return masteryPrefix + (tempoPressureSaved > 0
                        ? "增压减免 " + tempoPressureSaved
                        : "本轮未遇有效增压");
                case TempoCardKind.Composure:
                    return masteryPrefix + (tempoIntegritySaved > 0
                        ? "诚信损失减免 " + tempoIntegritySaved
                        : "本轮诚信未受损");
                case TempoCardKind.Steady:
                    return masteryPrefix + (tempoTrustSaved > 0
                        ? "可信损失减免 " + tempoTrustSaved
                        : "本轮可信未受损");
                default:
                    return "";
            }
        }

        private void InitializeTempoDeck()
        {
            tempoHand = GameRules.GetTempoHand(
                difficultySettings.EventSeed,
                activeQuestions.Count,
                0);
            List<TempoCardKind> remaining = new List<TempoCardKind>();
            List<TempoCardKind> deck = GameRules.GetTempoDeck();
            for (int i = 0; i < deck.Count; i++)
            {
                if (!tempoHand.Contains(deck[i]))
                {
                    remaining.Add(deck[i]);
                }
            }
            tempoDrawPile = GameRules.ShuffleTempoCards(
                difficultySettings.EventSeed + 83,
                remaining);
            tempoDiscardPile.Clear();
        }

        private void RefillTempoHand()
        {
            while (tempoHand.Count < GameRules.TempoHandSize)
            {
                if (tempoDrawPile.Count == 0)
                {
                    if (tempoDiscardPile.Count == 0)
                    {
                        break;
                    }
                    List<TempoCardKind> recycled = new List<TempoCardKind>(tempoDiscardPile);
                    tempoDiscardPile.Clear();
                    tempoDrawCycle += 1;
                    tempoDrawPile = GameRules.ShuffleTempoCards(
                        difficultySettings.EventSeed + 997 * tempoDrawCycle,
                        recycled);
                }
                TempoCardKind next = tempoDrawPile[0];
                tempoDrawPile.RemoveAt(0);
                if (!tempoHand.Contains(next))
                {
                    tempoHand.Add(next);
                }
            }
        }

        private void RecyclePlayedTempoCard()
        {
            if (activeTempoCard == TempoCardKind.None || !tempoHand.Remove(activeTempoCard))
            {
                return;
            }
            if (!tempoDiscardPile.Contains(activeTempoCard))
            {
                tempoDiscardPile.Add(activeTempoCard);
            }
        }

        private List<int> BuildTempoHandUses()
        {
            List<int> uses = new List<int>(tempoHand.Count);
            for (int i = 0; i < tempoHand.Count; i++)
            {
                int count;
                tempoUseCounts.TryGetValue(tempoHand[i], out count);
                uses.Add(count);
            }
            return uses;
        }

        private List<int> BuildTempoDeckUses()
        {
            List<TempoCardKind> deck = GameRules.GetTempoDeck();
            List<int> uses = new List<int>(deck.Count);
            for (int i = 0; i < deck.Count; i++)
            {
                int count;
                tempoUseCounts.TryGetValue(deck[i], out count);
                uses.Add(count);
            }
            return uses;
        }

        private string BuildRhythmChainLabel()
        {
            if (rhythmChain == null || rhythmChain.Count == 0)
            {
                return "尚未起势";
            }
            List<string> parts = new List<string>();
            for (int i = 0; i < rhythmChain.Count; i++)
            {
                parts.Add(GameRules.GetTempoFamilyLabel(rhythmChain[i]));
            }
            return string.Join(" → ", parts.ToArray());
        }

        private static StatDelta CopyDelta(StatDelta delta)
        {
            return new StatDelta(delta.Offer, delta.Trust, delta.Integrity);
        }

        private void ApplyPressure(int delta)
        {
            if (delta > 0)
            {
                delta += difficultySettings.PressureRamp;
            }
            else if (delta < 0)
            {
                delta = Math.Min(0, delta + difficultySettings.RecoveryPenalty);
            }
            pressure = GameRules.ClampPressure(pressure + delta);
        }

        private void ApplyFinalReviewPressureFloor()
        {
            if (resume == null)
            {
                return;
            }
            int floor = GetFinalReviewPressureFloor();
            if (floor > pressure)
            {
                pressure = floor;
            }
        }

        private int GetFinalReviewPressureFloor()
        {
            if (resume == null || activeQuestions.Count == 0)
            {
                return 0;
            }
            int baseline = GameRules.GetFinalReviewPressureFloor(questionIndex, activeQuestions.Count);
            return baseline <= 0 ? 0 : baseline + Math.Max(0, difficultySettings.FinalReviewFloorBonus);
        }

        private string GetFinalReviewEffect()
        {
            string effect = GameRules.GetFinalReviewEffect(questionIndex, activeQuestions.Count);
            if (!string.IsNullOrEmpty(effect) && difficultySettings.FinalReviewFloorBonus > 0)
            {
                effect += " · 关卡底线 +" + difficultySettings.FinalReviewFloorBonus;
            }
            return effect;
        }

        private static int ClampStat(int value)
        {
            return Math.Max(0, Math.Min(100, value));
        }

        private void AddMechanism(string mechanism)
        {
            if (string.IsNullOrEmpty(mechanism))
            {
                return;
            }
            string[] parts = mechanism.Split(new[] { " · " }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                if (!mechanismLog.Contains(parts[i]))
                {
                    mechanismLog.Add(parts[i]);
                }
            }
        }

        private List<string> DistinctMechanisms()
        {
            List<string> keys = new List<string>();
            string[] priority =
            {
                "前后失守", "口径漂移", "证据兑现", "证据护盘 -1", "保留证据",
                "压力折损 -1", "压力折损 -2", "压力折损 -3", "高压追加：可信 -3",
                "失控警戒：可信 -6 / 诚信 -3", "拿证据", "划清边界",
                "模糊带过", "继续放大", "口径稳定", "非如实口径 · 本回合不补证据",
                "无纸面落点"
            };
            for (int i = 0; i < priority.Length; i++)
            {
                bool present = mechanismLog.Contains(priority[i]);
                if (priority[i] == "非如实口径 · 本回合不补证据")
                {
                    present = mechanismLog.Contains("非如实口径") &&
                              mechanismLog.Contains("本回合不补证据");
                }
                if (present)
                {
                    keys.Add(priority[i]);
                }
            }
            for (int i = 0; i < mechanismLog.Count; i++)
            {
                if (mechanismLog[i].StartsWith("突发事件：", StringComparison.Ordinal) &&
                    !keys.Contains(mechanismLog[i]))
                {
                    keys.Add(mechanismLog[i]);
                }
                if ((mechanismLog[i].StartsWith("临场牌·", StringComparison.Ordinal) ||
                     mechanismLog[i].StartsWith("牌势·", StringComparison.Ordinal) ||
                     mechanismLog[i].StartsWith("追问惯性·", StringComparison.Ordinal) ||
                     mechanismLog[i].StartsWith("交锋·", StringComparison.Ordinal) ||
                     mechanismLog[i] == "熟练牌" ||
                     mechanismLog[i] == "专注回流 +1") &&
                    !keys.Contains(mechanismLog[i]))
                {
                    keys.Add(mechanismLog[i]);
                }
            }
            return keys;
        }

        private static string GetStanceLabel(ProbeStance stance)
        {
            switch (stance)
            {
                case ProbeStance.Evidence:
                    return "拿证据";
                case ProbeStance.Boundary:
                    return "划清边界";
                case ProbeStance.Deflect:
                    return "模糊带过";
                default:
                    return "继续放大";
            }
        }
    }
}
