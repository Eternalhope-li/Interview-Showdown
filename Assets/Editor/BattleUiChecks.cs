using InterviewSimulator.Core;
using System;
using System.Reflection;
using InterviewSimulator.UI;
using UnityEditor;
using UnityEngine;

namespace InterviewSimulator.EditorTools
{
    public static class BattleUiChecks
    {
        [MenuItem("Interview Simulator/Check battle UI")]
        public static void Run()
        {
            int comparisons = 0;
            int runs = 0;
            for (int track=0; track<JobCatalog.TrackCount; track++)
            {
                var family = ResumeLibrary.Family(JobCatalog.Get(track,0).ResumeId);
                Require(family.Count==9,"Expected nine candidates per track");
                foreach (var resume in family)
                {
                    foreach (var q in resume.Questions)
                    {
                        Require(!string.IsNullOrEmpty(q.Challenge) && !string.IsNullOrEmpty(q.EvidenceLine),q.Topic);
                        if (string.IsNullOrEmpty(q.WrongEvidence)) continue;
                        int correctTrust=0;
                        foreach (string id in new[]{q.NeedsBoundary ? "boundary" : "evidence","escalate",q.NeedsBoundary ? "evidence" : "boundary","deflect"})
                        {
                            var game = new InterviewGameCore();
                            game.StartRun(resume,new[]{q},new RunDifficultySettings());
                            Require(game.ChooseAnswer(AnswerKind.Honest),q.Topic);
                            var step=game.Snapshot();
                            var choice=GameRules.GetFollowUps(AnswerKind.Honest,step.InterviewerStyle,step.CurrentQuestion).Find(o=>o.Id==id);
                            Require(choice.Text==(id=="evidence"?q.EvidenceLine:id=="boundary"?q.BoundaryLine:id=="escalate"?q.WrongEvidence:q.WeakTest??choice.Text),q.Topic);
                            Require(game.ChooseFollowUp(choice),q.Topic);
                            var finish=game.Snapshot();
                            bool matched = id==(q.NeedsBoundary?"boundary":"evidence");
                            if(matched) correctTrust=finish.Stats.Trust;
                            else if(id!="deflect" || q.WeakTest!=null)
                                Require(finish.Stats.Trust<correctTrust && finish.History[1].OffTopic,q.Topic+" "+id);
                        }
                        comparisons++;
                    }
                    for (int seed=0;seed<12;seed++)
                    {
                        var paper=CampaignRules.BuildQuestionSet(resume,seed,8,"");
                        Require(paper.Count==8,"Paper size");
                        if (!string.IsNullOrEmpty(paper[0].WrongEvidence))
                            Require(paper.Exists(q=>q.Stamp=="履历") && paper.Exists(q=>q.Stamp=="变更") && paper.Exists(q=>q.Stamp=="复核" || q.Stamp=="质询") && paper.FindAll(q=>q.Target=="exp1").Count==4,"Uneven project mix");
                        var prompts = new System.Collections.Generic.HashSet<string>();
                        foreach(var q in paper) Require(prompts.Add(q.Challenge), "Duplicate probe: "+q.Topic);
                        var game=new InterviewGameCore();
                        game.StartRun(resume,paper,CampaignRules.CreateLevelSettings(CampaignRules.GetLevel(seed*12),seed));
                        for (int i=0;i<8;i++)
                        {
                            var before=game.Snapshot();
                            var kind=(AnswerKind)((i+seed)%3);
                            Require(game.ChooseAnswer(kind),"main");
                            var choices=GameRules.GetFollowUps(kind,before.InterviewerStyle,before.CurrentQuestion);
                            Require(game.ChooseFollowUp(choices[(i+seed)%4]),"reply");
                            var turn=game.Snapshot();
                            var d=turn.Result.ActualDelta;
                            Require(before.Stats.Offer+d.Offer==turn.Stats.Offer && before.Stats.Trust+d.Trust==turn.Stats.Trust &&
                                before.Stats.Integrity+d.Integrity==turn.Stats.Integrity,"incorrect receipt");
                            Require(game.NextQuestion()==(i==7),"round flow");
                        }
                        Require(game.EvaluateEnding()!=null && game.Snapshot().History.Count==16,"missing ending");
                        runs++;
                    }
                }
            }
            Debug.Log("CAREER TESTS OK runs="+runs+" comparisons="+comparisons);
            bool inspect = UiSettings.HoverInspectEnabled;
            int tier = UiSettings.PerformanceTier;
            GameObject root = new GameObject("BattleCheck", typeof(RectTransform));
            root.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                RectTransform surface = (RectTransform)root.transform;
                RectTransform target = UiFactory.Place(surface, "Card", 0, 0, 220, 300);
                HoverPreviewRelay relay = target.gameObject.AddComponent<HoverPreviewRelay>();
                relay.PreviewRoot = UiFactory.Place(surface, "Inspect", 0, 0, 336, 392);
                relay.PreviewGroup = relay.PreviewRoot.gameObject.AddComponent<CanvasGroup>();
                relay.PreviewGroup.alpha = 0;
                int builds = 0;
                relay.BuildContent = delegate { builds++; };
                UiSettings.HoverInspectEnabled = false;
                relay.OnPointerEnter(null);
                Require(builds == 0, "Disabled inspection built a preview");
                UiSettings.HoverInspectEnabled = true;
                relay.OnPointerEnter(null);
                relay.OnPointerDown(null);
                Require(builds == 1 && relay.PreviewGroup.alpha > 0, "Preview should build once");
                relay.HideForDrag();
                Require(relay.PreviewGroup.alpha == 0, "Dragging must hide the preview");
                relay.ResumeAfterDrag();
                Require(builds == 1 && relay.PreviewGroup.alpha > 0, "Preview was not reused");

                UiSettings.PerformanceTier = 0;
                BattleCardDragHandler drag = target.gameObject.AddComponent<BattleCardDragHandler>();
                drag.Configure(target, surface, null, null, null, null, null, null, 0);
                const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                Type type = typeof(BattleCardDragHandler);
                type.GetMethod("BuildGhosts", flags).Invoke(drag, null);
                MethodInfo spawn = type.GetMethod("SpawnGhost", flags);
                for (int i = 0; i < 5; i++)
                {
                    spawn.Invoke(drag, null);
                }
                Require((int)type.GetField("ghostCursor", flags).GetValue(drag) == 5,
                    "Low quality trail stopped emitting");
                Require((int)type.GetField("activeGhostCount", flags).GetValue(drag) == 2,
                    "Low quality trail exceeded its two-image budget");
                Debug.Log("BATTLE UI CHECKS OK");
            }
            finally
            {
                UiSettings.HoverInspectEnabled = inspect;
                UiSettings.PerformanceTier = tier;
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
