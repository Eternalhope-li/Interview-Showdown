using System;
using System.Collections.Generic;

namespace InterviewSimulator.Core
{
    public static class CoreSmokeTests
    {
        private static void CheckRecall()
        {
            var resume = BuildResume("coffee-growth");
            for (int i = 0; i < 2; i++)
            {
                var q = resume.Questions[i];
                q.Target = "exp1";
                q.CheckPoint = "入库上架";
                q.Challenge = "核对" + i;
                q.EvidenceLine = "扫码" + i;
                q.BoundaryLine = "仅常温区";
                q.PreferDirect = true;
                q.WeakTest = "只看总数" + i;
                q.WrongEvidence = "库位调整表";
            }
            var game = new InterviewGameCore();
            game.Start(resume);
            game.ChooseAnswer(AnswerKind.Honest);
            var opts = GameRules.GetFollowUps(AnswerKind.Honest, InterviewerStyle.Results, game.Snapshot().CurrentQuestion);
            Assert(game.ChooseFollowUp(opts.Find(o => o.Stance == ProbeStance.Escalate)), "wrong project recorded");
            game.NextQuestion();
            game.ChooseAnswer(AnswerKind.Honest);
            var reopened = game.Snapshot().CurrentQuestion;
            Assert(reopened.Reopened && reopened.Challenge == "核对0" && reopened.WeakTest == "只看总数0", "restore prior rubric without duplicating wrong evidence");
            Assert(!resume.Questions[1].Reopened && resume.Questions[1].Challenge == "核对1", "recall does not overwrite source");
            game.Start(resume);
            Assert(!game.Snapshot().CurrentQuestion.Reopened, "fresh interview");
        }

        public static string Run()
        {
            CheckRecall();
            Assert(EndingId(70, 40, 60, AnswerKind.Stretch, ProbeStance.Escalate, 20) == "caught",
                "caught by low trust");
            Assert(EndingId(75, 67, 70, AnswerKind.Honest, ProbeStance.Evidence, 88) == "caught",
                "lockdown pressure can trigger caught ending");
            Assert(EndingId(75, 80, 85, AnswerKind.Polish, ProbeStance.Evidence, 20) == "clean-win",
                "clean-win requires supported polish");
            Assert(EndingId(70, 70, 60, AnswerKind.Polish, ProbeStance.Evidence, 0) == "polished-win",
                "polished-win route");
            Assert(EndingId(70, 60, 50, AnswerKind.Polish, ProbeStance.Escalate, 20) == "risky-win",
                "risky-win route");
            Assert(EndingId(60, 80, 85, AnswerKind.Honest, ProbeStance.Evidence, 0) == "honest-miss",
                "honest-miss route");
            Assert(EndingId(60, 60, 50, AnswerKind.Polish, ProbeStance.Deflect, 20) == "overcooked",
                "overcooked route");
            Assert(EndingId(60, 60, 60, AnswerKind.Polish, ProbeStance.Evidence, 0) == "close-miss",
                "close-miss route");

            Assert(GameRules.GetInterviewerStyle("coffee-growth") == InterviewerStyle.Results, "results interviewer");
            Assert(GameRules.GetInterviewerStyle("frontend-dev") == InterviewerStyle.Evidence, "evidence interviewer");
            Assert(GameRules.GetInterviewerStyle("brand-planner") == InterviewerStyle.Narrative, "narrative interviewer");
            Assert(GameRules.GetInterviewerStyle("data-analyst") == InterviewerStyle.Risk, "risk interviewer");
            Assert(GameRules.GetBaseDelta(AnswerKind.Polish, InterviewerStyle.Results).Offer >
                   GameRules.GetBaseDelta(AnswerKind.Polish, InterviewerStyle.Evidence).Offer,
                "interviewer style changes scoring");
            List<AnswerKind> answerOrder = new List<AnswerKind>
            {
                AnswerKind.Honest,
                AnswerKind.Polish,
                AnswerKind.Stretch
            };
            string canonicalAnswers = GameRules.AnswerOrderSignature(answerOrder);
            GameRules.ShuffleAnswerOptions(answerOrder, new Random(31));
            string shuffledAnswers = GameRules.AnswerOrderSignature(answerOrder);
            Assert(shuffledAnswers != canonicalAnswers, "spoken answers are shuffled before display");
            Assert(new HashSet<AnswerKind>(answerOrder).Count == 3, "answer shuffle keeps every version exactly once");
            List<AnswerKind> avoidAnswerRepeat = new List<AnswerKind>
            {
                AnswerKind.Honest,
                AnswerKind.Polish,
                AnswerKind.Stretch
            };
            GameRules.ShuffleAnswerOptions(avoidAnswerRepeat, new Random(31), shuffledAnswers);
            Assert(GameRules.AnswerOrderSignature(avoidAnswerRepeat) != shuffledAnswers,
                "next question avoids repeating the previous spoken-answer order");
            Assert(GameRules.GetFollowUps(AnswerKind.Polish, InterviewerStyle.Evidence).Count == 4,
                "four contextual responses");
            List<FollowUpData> shuffled = GameRules.GetFollowUps(AnswerKind.Polish, InterviewerStyle.Evidence);
            string canonicalOrder = GameRules.FollowUpOrderSignature(shuffled);
            GameRules.ShuffleFollowUps(shuffled, new Random(17));
            string shuffledOrder = GameRules.FollowUpOrderSignature(shuffled);
            Assert(shuffled.Count == 4 && shuffledOrder != canonicalOrder,
                "follow-up choices are shuffled before display");
            HashSet<string> shuffledIds = new HashSet<string>();
            for (int i = 0; i < shuffled.Count; i++)
            {
                shuffledIds.Add(shuffled[i].Id);
            }
            Assert(shuffledIds.Count == 4, "shuffle keeps every response exactly once");
            List<FollowUpData> avoidRepeat = GameRules.GetFollowUps(AnswerKind.Polish, InterviewerStyle.Evidence);
            GameRules.ShuffleFollowUps(avoidRepeat, new Random(17), shuffledOrder);
            Assert(GameRules.FollowUpOrderSignature(avoidRepeat) != shuffledOrder,
                "next follow-up avoids repeating the previous order");

            Assert(GameRules.GetEvidenceBufferStrength(20) == 6, "calm evidence buffer is full");
            Assert(GameRules.GetEvidenceBufferStrength(40) == 4, "watched pressure weakens evidence");
            Assert(GameRules.GetEvidenceBufferStrength(70) == 2, "high pressure sharply weakens evidence");
            Assert(GameRules.GetEvidenceBufferStrength(90) == 0, "lockdown disables evidence buffer");
            Assert(!GameRules.IsFinalReview(3, 8) &&
                   GameRules.IsFinalReview(4, 8) &&
                   GameRules.GetFinalReviewStep(4, 8) == 0,
                "final review begins at round five");
            Assert(GameRules.GetFinalReviewPressureFloor(4, 8) == 12 &&
                   GameRules.GetFinalReviewPressureFloor(5, 8) == 24 &&
                   GameRules.GetFinalReviewPressureFloor(6, 8) == 36 &&
                   GameRules.GetFinalReviewPressureFloor(7, 8) == 48,
                "final review floors escalate across four rounds");
            Assert(GameRules.GetStageLabel(3, 8) == "业务面试" &&
                   GameRules.GetStageLabel(4, 8) == "终面复核 1/4" &&
                   GameRules.GetStageLabel(7, 8) == "终面复核 4/4",
                "stage labels expose final review depth");
            Assert(GameRules.GetEvidenceBufferStrength(20, 3, 8) == 6 &&
                   GameRules.GetEvidenceBufferStrength(20, 4, 8) == 4 &&
                   GameRules.GetEvidenceBufferStrength(40, 7, 8) == 2,
                "final review weakens evidence buffer by two");
            Assert(GameRules.GetPressureOfferPenalty(20) == 0 &&
                   GameRules.GetPressureOfferPenalty(40) == 1 &&
                   GameRules.GetPressureOfferPenalty(70) == 2 &&
                   GameRules.GetPressureOfferPenalty(90) == 3,
                "pressure reduces follow-up offer yield");
            Assert(GameRules.GetPressureRoundPenalty(70).Trust == -3 &&
                   GameRules.GetPressureRoundPenalty(90).Trust == -6 &&
                   GameRules.GetPressureRoundPenalty(90).Integrity == -3,
                "high pressure has round-end penalties");

            InterviewGameCore core = new InterviewGameCore();
            core.Start(BuildResume("smoke-test"));

            CoreSnapshot initial = core.Snapshot();
            Assert(initial.Phase == InterviewPhase.Question, "starts at question");
            Assert(initial.Stats.Offer == 26 && initial.Stats.Trust == 56 && initial.Stats.Integrity == 72,
                "starting stats");
            Assert(initial.Evidence == 2 && initial.Pressure == 0, "starting evidence and pressure");
            Assert(initial.PressureBand == PressureBand.Calm && initial.EvidenceBufferStrength == 6,
                "starting pressure rules are exposed");
            Assert(initial.NarrativeLabel == "尚未定调", "opening narrative is not precommitted");
            Assert(initial.ActiveAgenda != null &&
                   initial.ActiveAgenda.Kind == InterviewAgendaKind.HoldStory &&
                   initial.ActiveAgenda.Condition.Contains("延续已定口径") &&
                   initial.ActiveAgenda.Reward.Contains("可信 +5") &&
                   initial.ActiveAgenda.Penalty.Contains("审查 +3"),
                "round agenda is visible with its condition, reward and failure cost before play");
            Assert(!core.NextQuestion(), "cannot skip question");

            Assert(core.ChooseAnswer(AnswerKind.Honest), "accepts honest answer");
            CoreSnapshot afterHonest = core.Snapshot();
            Assert(afterHonest.Phase == InterviewPhase.FollowUp, "every answer enters audit follow-up");
            Assert(afterHonest.Stats.Offer == 28 && afterHonest.Stats.Trust == 64 &&
                   afterHonest.Stats.Integrity == 76, "narrative honest deltas");
            Assert(afterHonest.Pressure == 0, "honest answer cools initial pressure");
            Assert(afterHonest.Evidence == 2, "intro question has no paper anchor and yields no evidence");
            Assert(afterHonest.Result.Mechanism.Contains("无纸面落点"),
                "missing paper anchor is explained");
            Assert(!core.NextQuestion(), "cannot skip follow-up");
            Assert(!core.ChooseFollowUp(new FollowUpData(
                "forged", "伪造", "x", "x", "x", new StatDelta(100, 100, 100),
                AnswerKind.Honest, ProbeStance.Evidence, 99, 0)), "rejects unknown follow-up id");

            FollowUpData honestEvidence = Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative);
            Assert(core.ChooseFollowUp(honestEvidence), "accepts contextual evidence response");
            CoreSnapshot afterFirstRound = core.Snapshot();
            Assert(afterFirstRound.Phase == InterviewPhase.Outcome, "follow-up resolves to outcome");
            Assert(!core.ChooseFollowUp(honestEvidence), "follow-up is guarded after resolution");
            Assert(afterFirstRound.Stats.Offer == 35 && afterFirstRound.Stats.Trust == 77 &&
                   afterFirstRound.Stats.Integrity == 80, "first evidence follow-up reward");
            Assert(afterFirstRound.Result.HasAgenda &&
                   afterFirstRound.Result.AgendaTitle == "守住说法" &&
                   afterFirstRound.Result.AgendaSucceeded &&
                   afterFirstRound.AgendasSucceeded == 1,
                "opening agenda pays when the candidate sets a stable narrative");
            Assert(afterFirstRound.Evidence == 2, "evidence response cannot mint evidence without a resume target");
            Assert(afterFirstRound.Result.Mechanism.Contains("无纸面落点"),
                "blocked evidence gain is surfaced in outcome");
            Assert(afterFirstRound.NarrativeKind == AnswerKind.Honest &&
                   afterFirstRound.NarrativeLabel == "如实说口径",
                "committed narrative is exposed after the round");
            Assert(!core.NextQuestion(), "advances without finishing after first round");
            Assert(core.Snapshot().QuestionIndex == 1, "question index advances");

            InterviewGameCore guardCore = new InterviewGameCore();
            guardCore.Start(BuildResume("smoke-test"));
            Assert(guardCore.ChooseAnswer(AnswerKind.Polish, false), "accepts polish with evidence held");
            CoreSnapshot held = guardCore.Snapshot();
            Assert(held.Evidence == 2 && held.EvidenceUses == 0, "held evidence is not auto-consumed");
            Assert(held.Stats.Integrity == 69 && held.Result.Mechanism.Contains("保留证据"),
                "holding evidence accepts the full cost and explains it");
            Assert(held.Pressure == 3, "polish raises pressure");

            InterviewGameCore driftCore = new InterviewGameCore();
            driftCore.Start(BuildResume("smoke-test"));
            driftCore.ChooseAnswer(AnswerKind.Honest);
            driftCore.ChooseFollowUp(Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative));
            driftCore.NextQuestion();
            driftCore.ChooseAnswer(AnswerKind.Polish);
            driftCore.ChooseFollowUp(Find("evidence", AnswerKind.Polish, InterviewerStyle.Narrative));
            Assert(driftCore.Snapshot().DriftCount == 1, "raising the narrative between rounds is drift");
            Assert(driftCore.Snapshot().MechanismContains("口径漂移"), "drift is named in mechanisms");
            driftCore.NextQuestion();
            driftCore.ChooseAnswer(AnswerKind.Honest);
            driftCore.ChooseFollowUp(Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative));
            Assert(driftCore.Snapshot().ContradictionCount == 1,
                "walking a raised claim back on a later round is detected");
            Assert(driftCore.Snapshot().MechanismContains("前后失守"),
                "contradiction label is shown");

            InterviewGameCore salvageCore = new InterviewGameCore();
            ResumeData salvageCorePaper = BuildResume("smoke-test");
            salvageCorePaper.Questions[0].Target = "exp1";
            salvageCore.Start(salvageCorePaper);
            salvageCore.ChooseAnswer(AnswerKind.Honest);
            salvageCore.ChooseFollowUp(Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative));
            salvageCore.NextQuestion();
            Assert(salvageCore.ChooseAnswer(AnswerKind.Stretch, true), "stretch can spend evidence");
            Assert(salvageCore.Snapshot().Evidence == 3, "main stretch consumes one evidence guard");
            Assert(salvageCore.ChooseFollowUp(
                    Find("evidence", AnswerKind.Stretch, InterviewerStyle.Narrative), true),
                "strong evidence can be cashed in after a stretch");
            CoreSnapshot afterSalvage = salvageCore.Snapshot();
            Assert(afterSalvage.SalvageCount == 1 && afterSalvage.EvidenceUses == 3,
                "salvage and guard are tracked separately");
            Assert(afterSalvage.EvidenceUses - afterSalvage.SalvageCount == 2,
                "guard count excludes the evidence spent on salvage");
            Assert(afterSalvage.MechanismContains("证据兑现"),
                "salvage is named in mechanisms");
            Assert(afterSalvage.MechanismContains("口径漂移"),
                "stretch salvage still pays the narrative drift cost");
            Assert(afterSalvage.Evidence == 1 && afterSalvage.Result.MatchedProof &&
                   afterSalvage.Stats.Offer >= 61 &&
                   afterSalvage.Stats.Trust >= 70 &&
                   afterSalvage.Stats.Integrity >= 68,
                "salvage charges one proof after guard and discounts an inflated claim");
            Assert(!afterSalvage.MechanismContains("证据库存 +1"),
                "stretch evidence response cannot refill while salvaging");

            InterviewGameCore pressureCore = new InterviewGameCore();
            pressureCore.Start(BuildResume("data-analyst"));
            pressureCore.ChooseAnswer(AnswerKind.Stretch, false);
            pressureCore.ChooseFollowUp(Find("deflect", AnswerKind.Stretch, InterviewerStyle.Risk), false);
            pressureCore.NextQuestion();
            Assert(pressureCore.ChooseAnswer(AnswerKind.Stretch, false), "risk route takes second stretch");
            Assert(pressureCore.ChooseFollowUp(
                    Find("escalate", AnswerKind.Stretch, InterviewerStyle.Risk), false),
                "risk route escalates into high pressure");
            CoreSnapshot highPressure = pressureCore.Snapshot();
            Assert(highPressure.Pressure >= 65 && highPressure.PressureBand != PressureBand.Calm &&
                   highPressure.PressureBand != PressureBand.Watched,
                "pressure reaches a hard mechanical band");
            Assert(highPressure.PressurePenalties == 1 &&
                   (highPressure.Result.Mechanism.Contains("高压追加") ||
                    highPressure.Result.Mechanism.Contains("失控警戒")),
                "high pressure applies an immediate round penalty; pressure=" +
                highPressure.Pressure + ", penalties=" + highPressure.PressurePenalties +
                ", mechanism=" + highPressure.Result.Mechanism);
            Assert(highPressure.EvidenceBufferStrength <= 2,
                "high pressure exposes a reduced evidence guard");

            InterviewGameCore refillCore = new InterviewGameCore();
            refillCore.Start(BuildResume("smoke-test"));
            refillCore.ChooseAnswer(AnswerKind.Honest, false);
            refillCore.ChooseFollowUp(Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            refillCore.NextQuestion();
            refillCore.ChooseAnswer(AnswerKind.Honest, false);
            Assert(refillCore.Snapshot().Evidence == 3,
                "anchored honest main answer adds one evidence");
            refillCore.ChooseFollowUp(Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            Assert(refillCore.Snapshot().Evidence == 4,
                "honest evidence follow-up can refill an anchored paper target");
            refillCore.NextQuestion();
            refillCore.ChooseAnswer(AnswerKind.Polish, false);
            refillCore.ChooseFollowUp(Find("evidence", AnswerKind.Polish, InterviewerStyle.Narrative), false);
            CoreSnapshot blockedRefill = refillCore.Snapshot();
            Assert(blockedRefill.Evidence == 4 &&
                   blockedRefill.RoundEvidenceRefillBlocked &&
                   blockedRefill.MechanismContains("非如实口径 · 本回合不补证据"),
                "polished evidence follow-up cannot refill evidence");

            InterviewGameCore reviewCore = new InterviewGameCore();
            ResumeData reviewResume = BuildResume("smoke-test");
            reviewCore.Start(reviewResume);
            int[] floors = { 0, 0, 0, 0, 12, 24, 36, 48 };
            for (int i = 0; i < reviewResume.Questions.Count; i++)
            {
                CoreSnapshot reviewSnapshot = reviewCore.Snapshot();
                int expectedPressure = floors[i];
                if (reviewSnapshot.ActiveEvent != null &&
                    reviewSnapshot.ActiveEvent.Kind == InterviewEventKind.PressureProbe)
                {
                    expectedPressure += 10;
                }
                Assert(reviewSnapshot.Pressure >= expectedPressure,
                    "final review pressure floor applies each late round without erasing carried scrutiny; actual=" +
                    reviewSnapshot.Pressure + ", expected at least=" + expectedPressure);
                if (i < 4)
                {
                    Assert(!reviewSnapshot.IsFinalReview && reviewSnapshot.StageLabel == "业务面试",
                        "opening rounds stay in business interview");
                }
                else
                {
                    Assert(reviewSnapshot.IsFinalReview &&
                           reviewSnapshot.StageLabel == "终面复核 " + (i - 3) + "/4" &&
                           reviewSnapshot.FinalReviewEffect.Contains("审查底线 " + floors[i]),
                        "late rounds surface final review stage and floor");
                }
                reviewCore.ChooseAnswer(AnswerKind.Honest, false);
                reviewCore.ChooseFollowUp(Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
                reviewCore.NextQuestion();
            }

            InterviewGameCore honestCore = new InterviewGameCore();
            ResumeData cleanResume = BuildResume("smoke-test");
            honestCore.Start(cleanResume);
            for (int i = 0; i < cleanResume.Questions.Count; i++)
            {
                honestCore.ChooseAnswer(AnswerKind.Honest);
                honestCore.ChooseFollowUp(Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative));
                honestCore.NextQuestion();
            }
            Assert(honestCore.EvaluateEnding().Id == "honest-miss",
                "eight honest evidence rounds stay truthful but miss the offer");
            Assert(honestCore.Snapshot().Evidence == GameRules.MaxEvidence,
                "anchored honest rounds fill evidence to the cap");
            Assert(honestCore.Snapshot().Pressure < GameRules.PressureHighThreshold,
                "honest answers stay below high pressure despite late-review floors");

            InterviewGameCore polishedCore = new InterviewGameCore();
            ResumeData polishResume = BuildResume("smoke-test");
            polishedCore.Start(polishResume);
            for (int i = 0; i < polishResume.Questions.Count; i++)
            {
                polishedCore.ChooseAnswer(AnswerKind.Polish);
                polishedCore.ChooseFollowUp(Find("evidence", AnswerKind.Polish, InterviewerStyle.Narrative));
                polishedCore.NextQuestion();
            }
            Assert(polishedCore.Snapshot().Phase == InterviewPhase.Finished, "eight polished rounds finish");
            Assert(polishedCore.EvaluateEnding().Id != "clean-win",
                "spamming polish plus evidence cannot earn the clean ending");
            Assert(polishedCore.Snapshot().PolishCount == 8 &&
                   polishedCore.Snapshot().Pressure >= 48,
                "all-polish route hits late-review scrutiny");

            InterviewGameCore cleanCore = new InterviewGameCore();
            ResumeData cleanRouteResume = BuildResume("smoke-test");
            cleanCore.Start(cleanRouteResume);
            for (int i = 0; i < cleanRouteResume.Questions.Count; i++)
            {
                AnswerKind kind = i < 4 ? AnswerKind.Honest : AnswerKind.Polish;
                cleanCore.ChooseAnswer(kind, true);
                cleanCore.ChooseFollowUp(
                    Find("evidence", kind, InterviewerStyle.Narrative),
                    true);
                cleanCore.NextQuestion();
            }
            Assert(cleanCore.EvaluateEnding().Id == "clean-win",
                "honest evidence opening then supported late polish earns clean-win");
            Assert(cleanCore.Snapshot().PolishCount == 4 &&
                   cleanCore.Snapshot().EvidenceUses >= 1,
                "clean route uses evidence and lands four polished rounds");

            HashSet<int> scheduledEventRounds = new HashSet<int>();
            HashSet<InterviewEventKind> scheduledEventKinds = new HashSet<InterviewEventKind>();
            for (int seed = 1; seed <= 120; seed++)
            {
                int events = 0;
                int previousRound = -1;
                int previousOrdinal = 0;
                for (int round = 0; round < 8; round++)
                {
                    int ordinal;
                    InterviewEventKind kind = GameRules.GetScheduledEventKind(seed, 8, round, out ordinal);
                    int repeatedOrdinal;
                    InterviewEventKind repeatedKind = GameRules.GetScheduledEventKind(seed, 8, round, out repeatedOrdinal);
                    Assert(kind == repeatedKind && ordinal == repeatedOrdinal,
                        "event schedule is deterministic for a run seed");
                    if (kind == InterviewEventKind.None)
                    {
                        continue;
                    }
                    events += 1;
                    scheduledEventRounds.Add(round);
                    scheduledEventKinds.Add(kind);
                    Assert(ordinal == previousOrdinal + 1 && round > previousRound,
                        "two events arrive in order on separate rounds");
                    previousRound = round;
                    previousOrdinal = ordinal;
                }
                Assert(events == GameRules.EventsPerFullRun,
                    "every full run schedules exactly two surprise audits");
            }
            Assert(scheduledEventRounds.SetEquals(new[] { 2, 3, 5, 6 }),
                "surprise audits vary between early and late slots");
            Assert(scheduledEventKinds.Count == 5,
                "full runs draw from all five audit event types");

            InterviewEventData freezeEvent = GameRules.GetInterviewEvent(InterviewEventKind.EvidenceFreeze);
            Assert(freezeEvent != null && !string.IsNullOrEmpty(freezeEvent.Rule) &&
                   GameRules.GetInterviewEvent(InterviewEventKind.None) == null,
                "audit events expose explicit rules and no-event is null");

            InterviewGameCore freezeCore = new InterviewGameCore();
            ResumeData eventResume = BuildResume("event-smoke");
            RunDifficultySettings freezeSettings = EventSettings(
                FindFirstEventSeed(InterviewEventKind.EvidenceFreeze));
            freezeCore.StartRun(eventResume, eventResume.Questions, freezeSettings);
            AdvanceToFirstEvent(freezeCore);
            CoreSnapshot freezeStart = freezeCore.Snapshot();
            Assert(freezeStart.ActiveEvent != null &&
                   freezeStart.ActiveEvent.Kind == InterviewEventKind.EvidenceFreeze &&
                   freezeStart.EventOrdinal == 1 &&
                   freezeStart.EvidenceBufferStrength == 0,
                "backdoor freeze is active and visibly seals evidence protection");
            Assert(freezeCore.ChooseAnswer(AnswerKind.Stretch, true),
                "event round accepts a high-risk main answer");
            CoreSnapshot freezeMain = freezeCore.Snapshot();
            Assert(freezeMain.Evidence == freezeStart.Evidence && freezeMain.EvidenceUses == 0 &&
                   !freezeMain.Result.Mechanism.Contains("证据护盘"),
                "backdoor freeze prevents an automatic evidence guard spend");
            Assert(freezeCore.ChooseFollowUp(
                    Find("evidence", AnswerKind.Stretch, InterviewerStyle.Narrative), false),
                "event round resolves its audit follow-up");
            CoreSnapshot freezeDone = freezeCore.Snapshot();
            Assert(freezeDone.Result.HasEvent &&
                   !freezeDone.Result.EventSucceeded &&
                   freezeDone.Result.EventOutcome.Contains("诚信 -4") &&
                   freezeDone.MechanismContains("突发事件：背调封存失守") &&
                   freezeDone.EventsResolved == 1,
                "a lossy round fails the backdoor freeze and records its consequence");

            InterviewGameCore pressureEventCore = new InterviewGameCore();
            RunDifficultySettings pressureEventSettings = EventSettings(
                FindFirstEventSeed(InterviewEventKind.PressureProbe));
            pressureEventCore.StartRun(eventResume, eventResume.Questions, pressureEventSettings);
            AdvanceToFirstEvent(pressureEventCore);
            Assert(pressureEventCore.Snapshot().Pressure >= 10,
                "pressure probe adds ten pressure on top of any carried scrutiny; actual=" +
                pressureEventCore.Snapshot().Pressure);
            pressureEventCore.ChooseAnswer(AnswerKind.Honest, false);
            pressureEventCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            CoreSnapshot pressureEventDone = pressureEventCore.Snapshot();
            Assert(pressureEventDone.Result.EventSucceeded &&
                   pressureEventDone.Pressure < 10 &&
                   pressureEventDone.Result.EventOutcome.Contains("录用 +6"),
                "cooling pressure below the probe starting point earns the event reward");

            InterviewEventKind[] supportedSuccessEvents =
            {
                InterviewEventKind.TrackBack,
                InterviewEventKind.DetailCheck,
                InterviewEventKind.RiskAudit
            };
            for (int i = 0; i < supportedSuccessEvents.Length; i++)
            {
                InterviewGameCore successCore = new InterviewGameCore();
                RunDifficultySettings successSettings = EventSettings(FindFirstEventSeed(supportedSuccessEvents[i]));
                successCore.StartRun(eventResume, eventResume.Questions, successSettings);
                AdvanceToFirstEvent(successCore);
                Assert(successCore.Snapshot().ActiveEvent.Kind == supportedSuccessEvents[i],
                    "requested event kind is active");
                successCore.ChooseAnswer(AnswerKind.Honest, false);
                successCore.ChooseFollowUp(
                    Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
                CoreSnapshot successDone = successCore.Snapshot();
                Assert(successDone.Result.HasEvent && successDone.Result.EventSucceeded &&
                       successDone.EventSuccesses == 1,
                    "consistent evidence response satisfies " + supportedSuccessEvents[i]);
            }

            InterviewGameCore trackBackFailureCore = new InterviewGameCore();
            RunDifficultySettings trackBackFailureSettings = EventSettings(
                FindFirstEventSeed(InterviewEventKind.TrackBack));
            trackBackFailureCore.StartRun(eventResume, eventResume.Questions, trackBackFailureSettings);
            AdvanceToFirstEvent(trackBackFailureCore);
            trackBackFailureCore.ChooseAnswer(AnswerKind.Stretch, false);
            trackBackFailureCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            CoreSnapshot trackBackFailureDone = trackBackFailureCore.Snapshot();
            Assert(trackBackFailureDone.Result.HasEvent &&
                   !trackBackFailureDone.Result.EventSucceeded &&
                   trackBackFailureDone.Result.EventOutcome.Contains("诚信 -8") &&
                   trackBackFailureDone.MechanismContains("突发事件：履历回查失守") &&
                   trackBackFailureDone.Pressure >= 6,
                "changing the committed narrative fails the replay audit and raises pressure");

            IReadOnlyList<CampaignLevelDefinition> campaignLevels = CampaignRules.AllLevels;
            Assert(campaignLevels.Count == 144, "campaign contains 144 levels");
            HashSet<string> campaignIds = new HashSet<string>();
            HashSet<RunModifier> campaignModifiers = new HashSet<RunModifier>();
            double[] chapterDifficulty = new double[CampaignRules.ChapterCount];
            for (int i = 0; i < campaignLevels.Count; i++)
            {
                CampaignLevelDefinition level = campaignLevels[i];
                Assert(level.Index == i, "campaign level index is sequential");
                Assert(level.Chapter == i / 12 + 1 && level.LevelInChapter == i % 12 + 1,
                    "campaign levels are distributed as twelve chapters of twelve");
                Assert(!string.IsNullOrEmpty(level.Id) && campaignIds.Add(level.Id),
                    "campaign level ids are stable and unique");
                Assert(level.Difficulty >= 1 && level.Difficulty <= 12,
                    "campaign difficulty stays in its one-to-twelve band");
                campaignModifiers.Add(level.Modifier);
                chapterDifficulty[level.Chapter - 1] += level.Difficulty;
            }
            for (int i = 0; i < chapterDifficulty.Length; i++)
            {
                chapterDifficulty[i] /= CampaignRules.LevelsPerChapter;
                if (i > 0)
                {
                    Assert(chapterDifficulty[i] >= chapterDifficulty[i - 1],
                        "campaign chapter difficulty never walks backwards");
                }
            }
            Assert(chapterDifficulty[11] > chapterDifficulty[0] + 8.0,
                "late campaign chapters are substantially harder than opening chapters");
            Assert(campaignModifiers.Count >= 8, "campaign mixes multiple live rule modifiers");

            CampaignLevelDefinition jitterLevel = CampaignRules.GetLevel(30);
            HashSet<int> jitteredTiers = new HashSet<int>();
            for (int seed = 0; seed < 12; seed++)
            {
                RunDifficultySettings firstRoll = CampaignRules.CreateLevelSettings(jitterLevel, seed);
                RunDifficultySettings secondRoll = CampaignRules.CreateLevelSettings(jitterLevel, seed);
                Assert(firstRoll.Tier == secondRoll.Tier &&
                       firstRoll.StartingPressure == secondRoll.StartingPressure &&
                       firstRoll.Threat == secondRoll.Threat,
                    "same campaign seed creates the same run difficulty");
                jitteredTiers.Add(firstRoll.Tier);
            }
            Assert(jitteredTiers.Count >= 2, "campaign level difficulty jitters between runs");

            RunDifficultySettings lowDifficulty =
                CampaignRules.CreateDifficultySettings(1, RunModifier.None, false, InterviewerStyle.Narrative);
            RunDifficultySettings highDifficulty =
                CampaignRules.CreateDifficultySettings(12, RunModifier.None, false, InterviewerStyle.Narrative);
            Assert(lowDifficulty.StartingOfferBonus == 0 &&
                   lowDifficulty.StartingPressure == 0 &&
                   lowDifficulty.FinalReviewFloorBonus == 0,
                "opening difficulty preserves the baseline interview");
            Assert(highDifficulty.StartingOfferBonus == -5 &&
                   highDifficulty.StartingTrustBonus == -3 &&
                   highDifficulty.StartingIntegrityBonus == -2 &&
                   highDifficulty.StartingEvidenceBonus == -1 &&
                   highDifficulty.StartingPressure == 22 &&
                   highDifficulty.PressureRamp == 2 &&
                   highDifficulty.FinalReviewFloorBonus == 3,
                "high difficulty changes resources, pressure ramp and final-review floor");
            Assert(highDifficulty.EvidenceBufferPenalty == 1 && highDifficulty.RecoveryPenalty == 1,
                "high difficulty weakens evidence protection and recovery");

            RunDifficultySettings tightSettings =
                CampaignRules.CreateDifficultySettings(5, RunModifier.TightEvidence, false, InterviewerStyle.Narrative);
            RunDifficultySettings risingSettings =
                CampaignRules.CreateDifficultySettings(5, RunModifier.RisingPressure, false, InterviewerStyle.Narrative);
            RunDifficultySettings strictSettings =
                CampaignRules.CreateDifficultySettings(5, RunModifier.StrictFinalReview, false, InterviewerStyle.Narrative);
            RunDifficultySettings resultsSettings =
                CampaignRules.CreateDifficultySettings(5, RunModifier.ResultsStyle, false, InterviewerStyle.Narrative);
            Assert(tightSettings.StartingEvidenceBonus == -1 && tightSettings.EvidenceBufferPenalty == 1,
                "tight-evidence modifier removes an opening guard");
            Assert(risingSettings.StartingPressure == 16 && risingSettings.PressureRamp == 1,
                "rising-pressure modifier starts hot and escalates faster");
            Assert(strictSettings.FinalReviewFloorBonus == 9,
                "strict-final modifier raises every late-review floor");
            Assert(resultsSettings.HasStyleOverride && resultsSettings.StyleOverride == InterviewerStyle.Results,
                "interviewer-style modifier overrides the resume style");

            ResumeData poolResume = BuildResume("campaign-pool", 12);
            List<QuestionData> poolFirst = CampaignRules.BuildQuestionSet(poolResume, 20261218, 8, "");
            List<QuestionData> poolRepeated = CampaignRules.BuildQuestionSet(poolResume, 20261218, 8, "");
            Assert(poolFirst.Count == 8, "campaign draws eight questions from a twelve-question pool");
            Assert(CampaignRules.QuestionSignature(poolFirst) == CampaignRules.QuestionSignature(poolRepeated),
                "same random seed returns the same paper");
            HashSet<string> poolTopics = new HashSet<string>();
            for (int i = 0; i < poolFirst.Count; i++)
            {
                Assert(poolTopics.Add(poolFirst[i].Topic), "campaign question draw has no duplicates");
                Assert(poolResume.Questions.Contains(poolFirst[i]), "campaign question draw comes from the resume pool");
            }
            string firstSignature = CampaignRules.QuestionSignature(poolFirst);
            List<QuestionData> poolAvoided = CampaignRules.BuildQuestionSet(poolResume, 20261218, 8, firstSignature);
            Assert(CampaignRules.QuestionSignature(poolAvoided) != firstSignature,
                "next paper avoids repeating the previous paper signature");
            HashSet<string> seedSignatures = new HashSet<string>();
            for (int seed = 1; seed <= 20; seed++)
            {
                seedSignatures.Add(CampaignRules.QuestionSignature(
                    CampaignRules.BuildQuestionSet(poolResume, seed, 8, "")));
            }
            Assert(seedSignatures.Count >= 8, "seeded draws explore multiple distinct papers");

            InterviewGameCore cloneCore = new InterviewGameCore();
            cloneCore.StartRun(poolResume, poolFirst, highDifficulty);
            CoreSnapshot clonedStart = cloneCore.Snapshot();
            Assert(clonedStart.ActiveQuestions.Count == 8 &&
                   clonedStart.TotalQuestions == 8 &&
                   !ReferenceEquals(clonedStart.CurrentQuestion, poolFirst[0]),
                "StartRun clones its active question set");
            clonedStart.ActiveQuestions[0].Prompt = "snapshot mutation";
            clonedStart.CurrentQuestion.Topic = "snapshot topic mutation";
            Assert(cloneCore.Snapshot().CurrentQuestion.Prompt != "snapshot mutation" &&
                   cloneCore.Snapshot().CurrentQuestion.Topic != "snapshot topic mutation" &&
                   poolFirst[0].Prompt != "snapshot mutation" &&
                   poolFirst[0].Topic != "snapshot topic mutation",
                "snapshot mutations cannot corrupt the running paper or source pool");

            CoreSnapshot hardStart = cloneCore.Snapshot();
            Assert(hardStart.Stats.Offer == GameRules.StartingOffer - 5 &&
                   hardStart.Stats.Trust == GameRules.StartingTrust - 3 &&
                   hardStart.Stats.Integrity == GameRules.StartingIntegrity - 2 &&
                   hardStart.Evidence == GameRules.StartingEvidence - 1 &&
                   hardStart.Pressure == 22,
                "StartRun applies the difficulty opening state");
            for (int i = 0; i < 4; i++)
            {
                Assert(cloneCore.ChooseAnswer(AnswerKind.Honest, false),
                    "high-difficulty rehearsal accepts an opening answer");
                Assert(cloneCore.ChooseFollowUp(Find("boundary", AnswerKind.Honest, InterviewerStyle.Narrative), false),
                    "high-difficulty rehearsal resolves with a boundary");
                cloneCore.NextQuestion();
            }
            CoreSnapshot hardFinalReview = cloneCore.Snapshot();
            Assert(hardFinalReview.QuestionIndex == 4 &&
                   hardFinalReview.IsFinalReview &&
                   hardFinalReview.FinalReviewPressureFloor == 15 &&
                   hardFinalReview.Pressure >= 15 &&
                   hardFinalReview.FinalReviewEffect.Contains("关卡底线 +3"),
                "difficulty bonus raises the real final-review pressure floor");

            List<TempoCardKind> tempoHand = GameRules.GetTempoHand(4242, 8, 0);
            List<TempoCardKind> tempoHandRepeat = GameRules.GetTempoHand(4242, 8, 0);
            List<TempoCardKind> tempoHandNext = GameRules.GetTempoHand(4242, 8, 1);
            Assert(tempoHand.Count == GameRules.TempoHandSize &&
                   new HashSet<TempoCardKind>(tempoHand).Count == GameRules.TempoHandSize,
                "tempo hand offers three distinct cards");
            Assert(GameRules.TempoHandSignature(tempoHand) == GameRules.TempoHandSignature(tempoHandRepeat),
                "tempo hand is reproducible for a fixed run seed");
            Assert(GameRules.TempoHandSignature(tempoHand) != GameRules.TempoHandSignature(tempoHandNext),
                "tempo hand changes between rounds");
            Assert(GameRules.GetTempoCard(TempoCardKind.Water).Rule.Contains("审查 −12，本轮录用最多 +8") &&
                   GameRules.GetTempoCard(TempoCardKind.Portfolio).Rule.Contains("证据 +1") &&
                   GameRules.GetTempoCard(TempoCardKind.Rehearse).Rule.Contains("录用加分时再 +2") &&
                   GameRules.GetTempoCard(TempoCardKind.Breather).Rule.Contains("审查上升时少加 6 点") &&
                   GameRules.GetTempoCard(TempoCardKind.Composure).Rule.Contains("诚信扣分时少扣 4 点") &&
                   GameRules.GetTempoCard(TempoCardKind.Steady).Rule.Contains("可信扣分时少扣 4 点"),
                "all six tempo cards expose their real rule");

            int portfolioSeed = FindTempoSeed(TempoCardKind.Portfolio, 0);
            InterviewGameCore tempoBaseline = StartTempoCore(portfolioSeed, 0, true);
            Assert(tempoBaseline.ChooseAnswer(AnswerKind.Stretch, false),
                "tempo baseline accepts stretch answer");
            Assert(tempoBaseline.ChooseFollowUp(
                    Find("evidence", AnswerKind.Stretch, InterviewerStyle.Narrative), true),
                "tempo baseline resolves evidence salvage");
            CoreSnapshot portfolioBaseline = tempoBaseline.Snapshot();

            InterviewGameCore portfolioCore = StartTempoCore(portfolioSeed, 0, true);
            CoreSnapshot initialTempo = portfolioCore.Snapshot();
            Assert(initialTempo.Focus == GameRules.StartingFocus &&
                   initialTempo.TempoHand.Contains(TempoCardKind.Portfolio),
                "run opens with focus and a seeded tempo hand");
            Assert(!portfolioCore.ChooseFollowUp(
                    Find("evidence", AnswerKind.Stretch, InterviewerStyle.Narrative), false),
                "tempo card cannot bypass the main answer");
            Assert(portfolioCore.UseTempoCard(TempoCardKind.Portfolio),
                "a card in hand can be used before answering");
            Assert(!portfolioCore.UseTempoCard(TempoCardKind.Portfolio),
                "only one tempo card can be used per round");
            Assert(portfolioCore.ChooseAnswer(AnswerKind.Stretch, false),
                "portfolio answer is accepted");
            Assert(!portfolioCore.UseTempoCard(TempoCardKind.Rehearse),
                "tempo cards lock once the follow-up begins");
            Assert(portfolioCore.ChooseFollowUp(
                    Find("evidence", AnswerKind.Stretch, InterviewerStyle.Narrative), true),
                "portfolio round resolves with evidence salvage");
            CoreSnapshot portfolioResult = portfolioCore.Snapshot();
            Assert(portfolioBaseline.SalvageCount == 0 && !portfolioBaseline.Result.MatchedProof &&
                   portfolioResult.SalvageCount == 1 && portfolioResult.Result.MatchedProof &&
                   portfolioResult.Evidence == portfolioBaseline.Evidence &&
                   portfolioResult.Result.TempoCard == TempoCardKind.Portfolio &&
                   portfolioResult.Result.TempoCardOutcome.Contains("兑现加成"),
                "portfolio adds one evidence and boosts evidence salvage (got evidence " +
                portfolioResult.Evidence + " vs " + portfolioBaseline.Evidence +
                ", outcome " + portfolioResult.Result.TempoCardOutcome + ")");
            Assert(portfolioResult.Stats.Offer >= portfolioBaseline.Stats.Offer + 7 +
                       GameRules.PortfolioSalvageOfferBonus &&
                   portfolioResult.Stats.Trust >= portfolioBaseline.Stats.Trust +
                       GameRules.PortfolioSalvageTrustBonus,
                "portfolio salvage bonus is applied to final stats");

            int rehearseSeed = FindTempoSeed(TempoCardKind.Rehearse, 0);
            InterviewGameCore rehearseBaseline = StartTempoCore(rehearseSeed, 0);
            rehearseBaseline.ChooseAnswer(AnswerKind.Honest, false);
            rehearseBaseline.ChooseFollowUp(
                Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            CoreSnapshot baselineRehearsal = rehearseBaseline.Snapshot();
            InterviewGameCore rehearseCore = StartTempoCore(rehearseSeed, 0);
            Assert(rehearseCore.UseTempoCard(TempoCardKind.Rehearse) &&
                   rehearseCore.ChooseAnswer(AnswerKind.Honest, false) &&
                   rehearseCore.ChooseFollowUp(
                       Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false),
                "rehearsal card resolves a clean round");
            CoreSnapshot rehearsalResult = rehearseCore.Snapshot();
            Assert(rehearsalResult.Stats.Offer == baselineRehearsal.Stats.Offer + 4 &&
                   rehearsalResult.Result.TempoCardOutcome.Contains("正向录用 +4"),
                "rehearsal adds two offer to each of the two replies");
            Assert(rehearsalResult.Focus == GameRules.StartingFocus &&
                   rehearsalResult.Result.FocusGained == 1,
                "a zero-loss round refunds the spent focus");

            int breatherSeed = FindTempoSeed(TempoCardKind.Breather, 0);
            InterviewGameCore breatherBaseline = StartTempoCore(breatherSeed, 0);
            breatherBaseline.ChooseAnswer(AnswerKind.Stretch, false);
            breatherBaseline.ChooseFollowUp(
                Find("deflect", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            InterviewGameCore breatherCore = StartTempoCore(breatherSeed, 0);
            breatherCore.UseTempoCard(TempoCardKind.Breather);
            breatherCore.ChooseAnswer(AnswerKind.Stretch, false);
            breatherCore.ChooseFollowUp(
                Find("deflect", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            CoreSnapshot breatherResult = breatherCore.Snapshot();
            Assert(breatherBaseline.Snapshot().Pressure - breatherResult.Pressure ==
                   GameRules.TempoPressureRelief * 2 &&
                   breatherResult.Result.TempoCardOutcome.Contains("增压减免 12"),
                "breather reduces both positive pressure increases by six");

            int waterSeed = FindTempoSeed(TempoCardKind.Water, 0);
            InterviewGameCore waterCore = StartTempoCore(waterSeed, 50);
            Assert(waterCore.UseTempoCard(TempoCardKind.Water),
                "water card can be used under pressure");
            CoreSnapshot waterOpened = waterCore.Snapshot();
            Assert(waterOpened.Pressure == 50 - GameRules.WaterPressureRelief &&
                   waterOpened.Evidence == GameRules.StartingEvidence,
                "water immediately lowers pressure without changing evidence");
            waterCore.ChooseAnswer(AnswerKind.Stretch, false);
            waterCore.ChooseFollowUp(
                Find("escalate", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            CoreSnapshot waterResult = waterCore.Snapshot();
            Assert(waterResult.Result.Delta.Offer == GameRules.WaterOfferCap &&
                   waterResult.Result.TempoCardOutcome.Contains("录用封顶"),
                "water caps total offer gain at eight for the round");
            Assert(waterResult.Focus == GameRules.StartingFocus - 1 &&
                   waterResult.Result.FocusGained == 0,
                "a loss round does not refund the spent focus");

            int composureSeed = FindTempoSeed(TempoCardKind.Composure, 0);
            InterviewGameCore composureBaseline = StartTempoCore(composureSeed, 0);
            composureBaseline.ChooseAnswer(AnswerKind.Stretch, false);
            composureBaseline.ChooseFollowUp(
                Find("deflect", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            InterviewGameCore composureCore = StartTempoCore(composureSeed, 0);
            composureCore.UseTempoCard(TempoCardKind.Composure);
            composureCore.ChooseAnswer(AnswerKind.Stretch, false);
            composureCore.ChooseFollowUp(
                Find("deflect", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            Assert(composureCore.Snapshot().Result.Delta.Integrity ==
                   composureBaseline.Snapshot().Result.Delta.Integrity + 8,
                "composure protects four integrity on each answer");

            int steadySeed = FindTempoSeed(TempoCardKind.Steady, 0);
            InterviewGameCore steadyBaseline = StartTempoCore(steadySeed, 0);
            steadyBaseline.ChooseAnswer(AnswerKind.Stretch, false);
            steadyBaseline.ChooseFollowUp(
                Find("deflect", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            InterviewGameCore steadyCore = StartTempoCore(steadySeed, 0);
            steadyCore.UseTempoCard(TempoCardKind.Steady);
            steadyCore.ChooseAnswer(AnswerKind.Stretch, false);
            steadyCore.ChooseFollowUp(
                Find("deflect", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            Assert(steadyCore.Snapshot().Result.Delta.Trust ==
                   steadyBaseline.Snapshot().Result.Delta.Trust + 8,
                "steady protects four trust on each answer");

            int cycleSeed = FindTempoSeed(TempoCardKind.Water, 0);
            InterviewGameCore cycleCore = StartTempoCore(cycleSeed, 0);
            List<TempoCardKind> openingHand = new List<TempoCardKind>(cycleCore.Snapshot().TempoHand);
            TempoCardKind openingPlay = openingHand[0];
            Assert(cycleCore.UseTempoCard(openingPlay), "first deck card can be played");
            cycleCore.ChooseAnswer(AnswerKind.Honest, false);
            cycleCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            cycleCore.NextQuestion();
            CoreSnapshot cycled = cycleCore.Snapshot();
            Assert(cycled.TempoHand.Count == GameRules.TempoHandSize,
                "tempo deck refills back to three cards");
            Assert(cycled.TempoDrawCount == 2 && cycled.TempoDiscardCount == 1,
                "tempo snapshot exposes draw and discard counts after refill");
            Assert(cycled.TempoDrawPile.Count == cycled.TempoDrawCount &&
                   cycled.TempoDiscardPile.Count == cycled.TempoDiscardCount &&
                   cycled.TempoDiscardPile.Contains(openingPlay),
                "tempo snapshot exposes consistent draw and discard zones for the deck archive");
            Assert(cycled.TempoDeckUses.Count == GameRules.GetTempoDeck().Count &&
                   cycled.TempoDeckUses[GameRules.GetTempoDeck().IndexOf(openingPlay)] == 1,
                "tempo snapshot tracks mastery progress for every card in the six-card deck");
            Assert(!cycled.TempoHand.Contains(openingPlay),
                "a played tempo card enters the discard cycle");
            Assert(cycled.TempoHand.Contains(openingHand[1]) &&
                   cycled.TempoHand.Contains(openingHand[2]),
                "unplayed tempo cards stay in hand across rounds");

            int rhythmSeed = FindTempoSeedPair(
                TempoCardKind.Rehearse,
                TempoCardKind.Portfolio);
            InterviewGameCore rhythmCore = StartTempoCore(rhythmSeed, 0);
            Assert(rhythmCore.UseTempoCard(TempoCardKind.Rehearse),
                "frame card starts the rhythm chain");
            rhythmCore.ChooseAnswer(AnswerKind.Honest, false);
            rhythmCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            Assert(rhythmCore.Snapshot().RhythmChain.Contains(TempoCardFamily.Frame) &&
                   rhythmCore.Snapshot().RhythmChain.Count == 1,
                "frame card is recorded in rhythm chain");
            rhythmCore.NextQuestion();
            Assert(rhythmCore.UseTempoCard(TempoCardKind.Portfolio),
                "retained proof card can extend the chain");
            rhythmCore.ChooseAnswer(AnswerKind.Honest, false);
            rhythmCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            rhythmCore.NextQuestion();
            TempoCardKind closingFamily = rhythmCore.Snapshot().TempoHand[0];
            Assert(GameRules.GetTempoCard(closingFamily).Family == TempoCardFamily.Guard,
                "third distinct family is available to close the chain");
            Assert(rhythmCore.UseTempoCard(closingFamily), "guard card closes the chain");
            rhythmCore.ChooseAnswer(AnswerKind.Honest, false);
            rhythmCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            CoreSnapshot completedRhythm = rhythmCore.Snapshot();
            Assert(completedRhythm.Result.RhythmCompleted &&
                   completedRhythm.RhythmCompleted == 1 &&
                   completedRhythm.Result.RhythmOutcome.Contains("录用 +6") &&
                   completedRhythm.Result.RhythmOutcome.Contains("可信 +4"),
                "guard, proof and frame complete a full-argument rhythm reward");
            Assert(completedRhythm.MechanismContains("牌势·完整论证") &&
                   completedRhythm.RhythmChain.Count == 0,
                "completed rhythm is explained and the next chain starts clean");

            InterviewGameCore masteryCore = StartTempoCore(
                FindTempoSeed(TempoCardKind.Composure, 0),
                0);
            bool composurePlayedOnce = false;
            bool replayedComposure = false;
            Assert(!GameRules.TempoEffectIsEnhanced(0, false) &&
                   !GameRules.TempoEffectIsEnhanced(1, true) &&
                   GameRules.TempoEffectIsEnhanced(1, false) &&
                   GameRules.TempoEffectIsEnhanced(2, true), "preview and active mastery timing");
            foreach (TempoCardKind id in GameRules.GetTempoDeck())
            {
                var skill = GameRules.GetTempoCard(id);
                Assert(skill.Rule != skill.MasteryRule && !skill.Rule.Contains("\n") && !skill.MasteryRule.Contains("\n"),
                       "tempo tray shows one complete effect");
            }
            for (int guard = 0; guard < 8 && !replayedComposure; guard++)
            {
                CoreSnapshot beforeTurn = masteryCore.Snapshot();
                bool composureInHand = beforeTurn.TempoHand.Contains(TempoCardKind.Composure);
                if (composureInHand && composurePlayedOnce)
                {
                    Assert(masteryCore.UseTempoCard(TempoCardKind.Composure),
                        "cycled composure card can be played a second time");
                    masteryCore.ChooseAnswer(AnswerKind.Honest, false);
                    masteryCore.ChooseFollowUp(
                        Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
                    CoreSnapshot mastered = masteryCore.Snapshot();
                    Assert(mastered.Result.TempoCardMastered &&
                           mastered.TempoMasteredPlays >= 1 &&
                           mastered.Result.TempoCardOutcome.Contains("熟练") &&
                           mastered.Result.Delta.Integrity >= 0,
                        "second play upgrades composure into a mastered card");
                    Assert(mastered.TempoDeckUses[GameRules.GetTempoDeck().IndexOf(TempoCardKind.Composure)] ==
                           GameRules.TempoCardMasteryUses,
                        "deck archive progress reaches mastered after the second play");
                    replayedComposure = true;
                    break;
                }
                TempoCardKind play = composureInHand
                    ? TempoCardKind.Composure
                    : beforeTurn.TempoHand[0];
                Assert(masteryCore.UseTempoCard(play), "deck cycle plays one card per round");
                composurePlayedOnce |= play == TempoCardKind.Composure;
                masteryCore.ChooseAnswer(AnswerKind.Honest, false);
                masteryCore.ChooseFollowUp(
                    Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
                Assert(!masteryCore.NextQuestion(), "deck cycle advances toward the next round");
            }
            CoreSnapshot masteryEnd = masteryCore.Snapshot();
            Assert(replayedComposure,
                "six-card tempo deck cycles within an eight-round run; hand=" +
                GameRules.TempoHandSignature(masteryEnd.TempoHand) +
                ", question=" + masteryEnd.QuestionIndex);

            Assert(GameRules.GetNextInterviewerFocus(ProbeStance.Evidence) ==
                   InterviewerFocus.Details &&
                   GameRules.GetNextInterviewerFocus(ProbeStance.Boundary) ==
                   InterviewerFocus.Consistency &&
                   GameRules.GetNextInterviewerFocus(ProbeStance.Deflect) ==
                   InterviewerFocus.Pressure,
                "resolved follow-up stances create three readable interviewer focuses");

            InterviewGameCore detailsCore = new InterviewGameCore();
            detailsCore.Start(BuildResume("focus-details"));
            detailsCore.ChooseAnswer(AnswerKind.Honest, false);
            detailsCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            detailsCore.NextQuestion();
            CoreSnapshot detailsOpened = detailsCore.Snapshot();
            Assert(detailsOpened.InterviewerFocus == InterviewerFocus.Details &&
                   detailsOpened.InterviewerFocusLabel == "追细节" &&
                   !string.IsNullOrEmpty(detailsOpened.InterviewerOpeningLine) &&
                   detailsOpened.EvidenceBufferStrength == 5,
                "details focus weakens the next evidence guard and exposes a character cue");

            InterviewGameCore portfolioFocusCore = StartTempoCore(
                FindTempoSeed(TempoCardKind.Portfolio, 0),
                0);
            portfolioFocusCore.ChooseAnswer(AnswerKind.Honest, false);
            portfolioFocusCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            portfolioFocusCore.NextQuestion();
            Assert(portfolioFocusCore.Snapshot().InterviewerFocus == InterviewerFocus.Details &&
                   portfolioFocusCore.UseTempoCard(TempoCardKind.Portfolio),
                "portfolio card can answer details focus next round");
            Assert(portfolioFocusCore.Snapshot().EvidenceBufferStrength == 6,
                "portfolio card cancels the details-focus guard penalty");

            InterviewGameCore detailSalvageFocusCore = new InterviewGameCore();
            ResumeData detailSalvageFocusCorePaper = BuildResume("focus-details-salvage");
            detailSalvageFocusCorePaper.Questions[0].Target = "exp1";
            detailSalvageFocusCore.Start(detailSalvageFocusCorePaper);
            detailSalvageFocusCore.ChooseAnswer(AnswerKind.Honest, false);
            detailSalvageFocusCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            detailSalvageFocusCore.NextQuestion();
            Assert(detailSalvageFocusCore.ChooseAnswer(AnswerKind.Stretch, true) &&
                   detailSalvageFocusCore.ChooseFollowUp(
                       Find("evidence", AnswerKind.Stretch, InterviewerStyle.Narrative), true),
                "details focus still permits evidence salvage");
            CoreSnapshot detailSalvage = detailSalvageFocusCore.Snapshot();
            Assert(detailSalvage.Result.InterviewerFocusTitle == "追细节" &&
                   detailSalvage.Result.InterviewerFocusOutcome.Contains("额外 录用+2") &&
                   detailSalvage.MechanismContains("追问惯性·细节兑现加成"),
                "details focus pays a visible bonus when evidence is cashed in");
            Assert(detailSalvage.Result.AgendaSucceeded &&
                   detailSalvage.Result.AgendaTitle == "摊开底稿" &&
                   detailSalvage.MechanismContains("交锋·摊开底稿兑现"),
                "details agenda can be fulfilled by cashing evidence instead of playing a card; title=" +
                detailSalvage.Result.AgendaTitle + ", outcome=" + detailSalvage.Result.AgendaOutcome +
                ", mechanism=" + detailSalvage.Result.Mechanism);

            InterviewGameCore consistencyFocusCore = new InterviewGameCore();
            consistencyFocusCore.Start(BuildResume("focus-consistency"));
            consistencyFocusCore.ChooseAnswer(AnswerKind.Honest, false);
            consistencyFocusCore.ChooseFollowUp(
                Find("boundary", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            consistencyFocusCore.NextQuestion();
            Assert(consistencyFocusCore.Snapshot().InterviewerFocus == InterviewerFocus.Consistency,
                "a boundary answer makes the interviewer verify consistency next");
            consistencyFocusCore.ChooseAnswer(AnswerKind.Polish, false);
            consistencyFocusCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Polish, InterviewerStyle.Narrative), false);
            CoreSnapshot consistencySwitched = consistencyFocusCore.Snapshot();
            Assert(consistencySwitched.Result.InterviewerFocusTitle == "验口径" &&
                   consistencySwitched.Result.InterviewerFocusOutcome.Contains("额外 审查+3") &&
                   consistencySwitched.MechanismContains("追问惯性·口径切换加码"),
                "consistency focus makes a narrative switch cost extra scrutiny");
            Assert(!consistencySwitched.Result.AgendaSucceeded &&
                   consistencySwitched.Result.AgendaOutcome.Contains("可信 -2") &&
                   consistencySwitched.MechanismContains("交锋·守住说法失守"),
                "a narrative switch breaks the consistency agenda unless a frame card counters it");

            InterviewGameCore rehearseFocusCore = StartTempoCore(
                FindTempoSeed(TempoCardKind.Rehearse, 0),
                0);
            rehearseFocusCore.ChooseAnswer(AnswerKind.Honest, false);
            rehearseFocusCore.ChooseFollowUp(
                Find("boundary", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            rehearseFocusCore.NextQuestion();
            Assert(rehearseFocusCore.Snapshot().InterviewerFocus == InterviewerFocus.Consistency &&
                   rehearseFocusCore.UseTempoCard(TempoCardKind.Rehearse),
                "rehearse card can be played against consistency focus");
            rehearseFocusCore.ChooseAnswer(AnswerKind.Polish, false);
            rehearseFocusCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Polish, InterviewerStyle.Narrative), false);
            Assert(rehearseFocusCore.Snapshot().Result.InterviewerFocusCountered &&
                   rehearseFocusCore.Snapshot().Result.InterviewerFocusOutcome.Contains("抵消"),
                "rehearse card cancels the extra cost of switching narrative under focus");

            InterviewGameCore pressureFocusCore = new InterviewGameCore();
            pressureFocusCore.Start(BuildResume("focus-pressure"));
            pressureFocusCore.ChooseAnswer(AnswerKind.Stretch, false);
            pressureFocusCore.ChooseFollowUp(
                Find("deflect", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            pressureFocusCore.NextQuestion();
            Assert(pressureFocusCore.Snapshot().InterviewerFocus == InterviewerFocus.Pressure,
                "a deflected probe makes the interviewer lean into pace next");
            pressureFocusCore.ChooseAnswer(AnswerKind.Stretch, false);
            pressureFocusCore.ChooseFollowUp(
                Find("deflect", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            CoreSnapshot pressuredAgain = pressureFocusCore.Snapshot();
            Assert(pressuredAgain.Result.InterviewerFocusOutcome.Contains("额外增压 +4") &&
                   pressuredAgain.Pressure > GameRules.PressureWatchThreshold,
                "pressure focus adds two scrutiny to each positive pressure step");

            InterviewGameCore guardedPressureCore = StartTempoCore(
                FindTempoSeed(TempoCardKind.Water, 0),
                0);
            guardedPressureCore.ChooseAnswer(AnswerKind.Stretch, false);
            guardedPressureCore.ChooseFollowUp(
                Find("deflect", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            guardedPressureCore.NextQuestion();
            Assert(guardedPressureCore.Snapshot().InterviewerFocus == InterviewerFocus.Pressure &&
                   guardedPressureCore.UseTempoCard(TempoCardKind.Water),
                "guard card can be played against pressure focus");
            guardedPressureCore.ChooseAnswer(AnswerKind.Stretch, false);
            guardedPressureCore.ChooseFollowUp(
                Find("deflect", AnswerKind.Stretch, InterviewerStyle.Narrative), false);
            Assert(guardedPressureCore.Snapshot().Result.InterviewerFocusCountered &&
                   guardedPressureCore.Snapshot().Result.InterviewerFocusOutcome.Contains("抵消"),
                "a guard-family tempo card cancels both focus pressure additions");
            Assert(guardedPressureCore.Snapshot().Result.AgendaSucceeded &&
                   guardedPressureCore.Snapshot().Result.AgendaTitle == "稳住节奏" &&
                   guardedPressureCore.Snapshot().MechanismContains("交锋·稳住节奏兑现"),
                "a guard card fulfills the pressure agenda even when the round cannot cool below its start");

            InterviewGameCore concessionCore = new InterviewGameCore();
            concessionCore.Start(BuildResume("agenda-concession"));
            int concessionStartPressure = concessionCore.Snapshot().Pressure;
            Assert(GameRules.GetAgendaConcessionPressureCost(concessionStartPressure) ==
                   GameRules.AgendaConcessionPressure &&
                   GameRules.GetAgendaConcessionPressureCost(99) == 1 &&
                   GameRules.GetAgendaConcessionPressureCost(100) == 0,
                "agenda concession previews the pressure actually charged at the pressure ceiling");
            Assert(concessionCore.ConcedeRoundAgenda() &&
                   concessionCore.Snapshot().AgendaConceded &&
                   concessionCore.Snapshot().Pressure ==
                   concessionStartPressure + GameRules.AgendaConcessionPressure &&
                   concessionCore.Snapshot().AgendasConceded == 1,
                "candidate can concede the public agenda before answering for a smaller pressure cost");
            Assert(!concessionCore.ConcedeRoundAgenda(),
                "a conceded agenda cannot be taken back in the same round");
            concessionCore.ChooseAnswer(AnswerKind.Honest, false);
            concessionCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false);
            CoreSnapshot conceded = concessionCore.Snapshot();
            Assert(conceded.Result.AgendaConceded &&
                   !conceded.Result.AgendaSucceeded &&
                   conceded.Result.AgendaOutcome.Contains("已暂缓") &&
                   conceded.Stats.Offer == 32 && conceded.Stats.Trust == 72 &&
                   conceded.MechanismContains("交锋·暂缓"),
                "conceding skips both agenda reward and its failure penalty");

            RunDifficultySettings agendaResultsSettings = CampaignRules.CreateDifficultySettings(
                1,
                RunModifier.None,
                true,
                InterviewerStyle.Results);
            agendaResultsSettings.EventSeed = 1;
            ResumeData resultsResume = BuildResume("agenda-results");
            InterviewGameCore resultsAgendaCore = new InterviewGameCore();
            resultsAgendaCore.StartRun(resultsResume, resultsResume.Questions, agendaResultsSettings);
            Assert(resultsAgendaCore.Snapshot().ActiveAgenda.Kind ==
                   InterviewAgendaKind.ClaimResult,
                "results-focused opening asks for a measurable claim");
            Assert(GameRules.GetRoundAgenda(
                       InterviewerStyle.Results,
                       InterviewerFocus.Details,
                       InterviewEventKind.None,
                       3,
                       8).Kind == InterviewAgendaKind.ClaimResult &&
                   GameRules.GetRoundAgenda(
                       InterviewerStyle.Results,
                       InterviewerFocus.Details,
                       InterviewEventKind.None,
                       4,
                       8).Kind == InterviewAgendaKind.VerifyDetails,
                "results interviewer alternates signature claim checkpoints with focus-reactive agendas");
            resultsAgendaCore.ChooseAnswer(AnswerKind.Honest, false);
            resultsAgendaCore.ChooseFollowUp(
                Find("evidence", AnswerKind.Honest, InterviewerStyle.Results), false);
            CoreSnapshot failedClaim = resultsAgendaCore.Snapshot();
            Assert(!failedClaim.Result.AgendaSucceeded &&
                   failedClaim.Result.AgendaOutcome.Contains("录用 -4") &&
                   failedClaim.MechanismContains("交锋·拿出结果失守"),
                "claim-result agenda fails visibly when the round does not add ten offer points; outcome=" +
                failedClaim.Result.AgendaOutcome + ", delta=" + failedClaim.Result.Delta.Offer +
                ", mechanism=" + failedClaim.Result.Mechanism);

            Assert(CampaignRules.IsPassingEnding(new EndingData { Verdict = "录用" }),
                "regular offer is a campaign clear");
            Assert(CampaignRules.IsPassingEnding(new EndingData { Verdict = "有条件录用" }),
                "conditional offer is also a campaign clear");
            Assert(!CampaignRules.IsPassingEnding(new EndingData { Verdict = "候补" }),
                "waitlist is not a campaign clear");
            Assert(!CampaignRules.IsPassingEnding(null), "missing ending is not a campaign clear");
            Assert(CampaignRules.CompletionRatio(0) == 0f &&
                   Math.Abs(CampaignRules.CompletionRatio(72) - 0.5f) < 0.0001f &&
                   CampaignRules.CompletionRatio(999) == 1f,
                "campaign completion ratio is bounded and uses all 144 levels");
            Assert(CampaignRules.GetChapterTitle(1) == "实习试炼" &&
                   CampaignRules.GetChapterTitle(12) == "Offer 决战",
                "campaign chapter titles are stable");

            List<HistoryEntry> grounded = new List<HistoryEntry>();
            for (int i=0;i<4;i++)
            {
                grounded.Add(new HistoryEntry { Kind = AnswerKind.Honest });
                grounded.Add(new HistoryEntry { Kind = AnswerKind.Honest, FollowUpId = i == 3 ? "boundary" : "evidence",
                    Stance = i == 3 ? ProbeStance.Boundary : ProbeStance.Evidence });
            }
            Assert(EndingEvaluator.Evaluate(new GameStats(72,85,88),grounded,cleanResume).Id == "verified-win",
                "grounded answers plus scope clarification can win");
            return "CORE TESTS OK: 8 endings, 8-round final review, pressure escalation, evidence economy, evidence salvage, narrative drift, style scoring, three full routes, five surprise-audit events, persistent six-card tempo deck, three-family rhythm chains, second-play mastery, public round agendas with concession choices, focus economy, 144-level campaign, seeded 8-of-12 draws, difficulty modifiers and progress rules.";
        }

        private static InterviewGameCore StartTempoCore(
            int seed,
            int startingPressure,
            bool anchorFirstQuestion = false)
        {
            ResumeData resume = BuildResume("tempo-test");
            if (anchorFirstQuestion)
            {
                resume.Questions[0].Target = "exp1";
            }
            RunDifficultySettings settings = EventSettings(seed);
            settings.StartingPressure = startingPressure;
            InterviewGameCore core = new InterviewGameCore();
            core.StartRun(resume, resume.Questions, settings);
            return core;
        }

        private static int FindTempoSeed(TempoCardKind kind, int round)
        {
            for (int seed = 1; seed <= 200000; seed++)
            {
                List<TempoCardKind> hand = GameRules.GetTempoHand(seed, 8, round);
                if (hand.Contains(kind))
                {
                    return seed;
                }
            }
            throw new InvalidOperationException("No tempo seed found for " + kind);
        }

        private static int FindTempoSeedPair(TempoCardKind first, TempoCardKind second)
        {
            for (int seed = 1; seed <= 200000; seed++)
            {
                List<TempoCardKind> hand = GameRules.GetTempoHand(seed, 8, 0);
                if (hand.Contains(first) && hand.Contains(second))
                {
                    return seed;
                }
            }
            throw new InvalidOperationException("No tempo seed found for " + first + " / " + second);
        }

        private static RunDifficultySettings EventSettings(int eventSeed)
        {
            RunDifficultySettings settings = CampaignRules.CreateDifficultySettings(
                1,
                RunModifier.None,
                false,
                InterviewerStyle.Narrative);
            settings.EventSeed = eventSeed;
            return settings;
        }

        private static int FindFirstEventSeed(InterviewEventKind kind)
        {
            for (int seed = 1; seed <= 5000; seed++)
            {
                for (int round = 0; round < 8; round++)
                {
                    int ordinal;
                    InterviewEventKind scheduled =
                        GameRules.GetScheduledEventKind(seed, 8, round, out ordinal);
                    if (scheduled == kind && ordinal == 1)
                    {
                        return seed;
                    }
                }
            }
            throw new InvalidOperationException("No event seed found for " + kind);
        }

        private static void AdvanceToFirstEvent(InterviewGameCore core)
        {
            int guard = 0;
            while (core.Snapshot().ActiveEvent == null && guard < 8)
            {
                Assert(core.ChooseAnswer(AnswerKind.Honest, false),
                    "pre-event round accepts main answer");
                Assert(core.ChooseFollowUp(
                        Find("evidence", AnswerKind.Honest, InterviewerStyle.Narrative), false),
                    "pre-event round resolves follow-up");
                Assert(!core.NextQuestion(), "pre-event round advances toward the first event");
                guard += 1;
            }
            Assert(guard < 8 && core.Snapshot().ActiveEvent != null,
                "first event arrives before the end of a full run");
        }

        private static FollowUpData Find(string id, AnswerKind kind, InterviewerStyle style)
        {
            List<FollowUpData> options = GameRules.GetFollowUps(kind, style);
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i].Id == id)
                {
                    return options[i];
                }
            }
            throw new InvalidOperationException("Missing follow-up: " + id);
        }

        private static string EndingId(
            int offer,
            int trust,
            int integrity,
            AnswerKind mainKind,
            ProbeStance stance,
            int pressure)
        {
            List<HistoryEntry> history = new List<HistoryEntry>
            {
                new HistoryEntry
                {
                    Kind = mainKind,
                    Stance = null,
                    FollowUpId = null,
                    Delta = new StatDelta(0, 0, 0),
                    Mechanism = mainKind + "口径"
                },
                new HistoryEntry
                {
                    Kind = stance == ProbeStance.Escalate
                        ? AnswerKind.Stretch
                        : stance == ProbeStance.Deflect && mainKind == AnswerKind.Stretch
                            ? AnswerKind.Stretch
                            : stance == ProbeStance.Evidence || stance == ProbeStance.Boundary
                                ? mainKind
                                : mainKind,
                    Stance = stance,
                    FollowUpId = stance.ToString().ToLowerInvariant(),
                    Delta = new StatDelta(0, 0, 0),
                    Mechanism = ""
                }
            };

            ResumeData resume = new ResumeData
            {
                InterviewerName = "测试面试官",
                Gap = "缺少项目证据",
                Role = "测试岗位"
            };
            if (mainKind == AnswerKind.Polish &&
                (stance == ProbeStance.Evidence || stance == ProbeStance.Boundary))
            {
                for (int i = 0; i < 2; i++)
                {
                    history.Add(new HistoryEntry
                    {
                        Kind = AnswerKind.Polish,
                        Stance = null,
                        FollowUpId = null,
                        Delta = new StatDelta(0, 0, 0),
                        Mechanism = "精修口径"
                    });
                    history.Add(new HistoryEntry
                    {
                        Kind = AnswerKind.Polish,
                        Stance = stance,
                        FollowUpId = stance.ToString().ToLowerInvariant(),
                        Delta = new StatDelta(0, 0, 0),
                        Mechanism = ""
                    });
                }
            }
            return EndingEvaluator.Evaluate(
                new GameStats(offer, trust, integrity),
                history,
                resume,
                pressure,
                2,
                0,
                0).Id;
        }

        private static ResumeData BuildResume(string id, int questionCount = 8)
        {
            ResumeData resume = new ResumeData
            {
                Id = id,
                Role = "测试岗位",
                Company = "测试公司",
                Candidate = "测试候选人",
                InterviewerName = "测试面试官",
                Gap = "缺少项目证据"
            };

            string[] targets = { "", "exp1", "exp2", "skill", "exp2", "exp1", "skill", "" };
            for (int i = 0; i < questionCount; i++)
            {
                resume.Questions.Add(new QuestionData
                {
                    Topic = "测试问题" + i,
                    Stamp = "测试标签",
                    Target = targets[i % targets.Length],
                    Prompt = "测试题目" + i,
                    Honest = new AnswerOptionData(AnswerKind.Honest, "如实", "回复", "反馈"),
                    Polish = new AnswerOptionData(AnswerKind.Polish, "精修", "回复", "反馈"),
                    Stretch = new AnswerOptionData(AnswerKind.Stretch, "加戏", "回复", "反馈")
                });
            }

            return resume;
        }

        private static void Assert(bool condition, string name)
        {
            if (!condition)
            {
                throw new InvalidOperationException("Core smoke test failed: " + name);
            }
        }
    }
}
