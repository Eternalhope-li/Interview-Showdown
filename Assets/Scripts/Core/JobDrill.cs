using System;
using System.Collections.Generic;

namespace InterviewSimulator.Core
{
    [Serializable]
    public sealed class JobDrill
    {
        public string Situation, Action, Alternative, Probe, Check, Proxy;

        public string Twist, Reserve;


        public bool Valid()
        {
            var seen = new HashSet<string>();
            foreach (var line in new[]{Situation, Action, Alternative, Probe, Check, Proxy})
                if (string.IsNullOrWhiteSpace(line) || !seen.Add(line)) return false;
            return (Twist == null && Reserve == null) ||
                (!string.IsNullOrWhiteSpace(Twist) && !string.IsNullOrWhiteSpace(Reserve));
        }

        private QuestionData Make(ResumeData resume, Random rng, int slot)
        {
            bool direct = rng.Next(2) == 0;
            var entry = resume.Original.Find(e => e.Id == (slot == 1 ? "exp2" : "exp1"));
            string example = entry.Text.Split('｜')[0];
            if (example.Length > 14) example = resume.Role + "的项目";
            string fallback = new[]{
                "我会按「"+example+"」的结果先定目标。",
                "先用「"+example+"」当时的汇总数做参照。",
                "我会沿用「"+example+"」的评估条件。"
            }[slot];
            string[] claims = {"上次我就是这么解决的，", "我带队试过，最有效的是", "我经手过同类问题，通常会"};
            string reserve = Reserve ?? ("先" + Proxy + "再做决定");
            string outcome = Twist == null ? "" : Twist + "。";
            return new QuestionData {
                Stamp = "实务", Topic = resume.Role + "·" + Situation.Split('，')[0], CheckPoint = resume.Role, Target = "",
                Prompt = Situation + "？", PreferDirect = direct,
                Challenge = Probe + "？", EvidenceLine = Check + "。", WeakTest = Proxy + "。",
                WrongEvidence = fallback, BoundaryLine = reserve + "。",
                Honest = new AnswerOptionData(AnswerKind.Honest, (direct ? Action : Alternative) + "。", outcome, "现场处理"),
                Polish = new AnswerOptionData(AnswerKind.Polish, (direct ? Alternative : Action) + "。", outcome, "现场处理"),
                Stretch = new AnswerOptionData(AnswerKind.Stretch, claims[slot] + reserve + "。",
                    "你在「"+example+"」里也做过这件事？", "材料不足以确认这段经验。")
            };
        }

        public static void Respond(QuestionData q, AnswerKind kind, ref string reply, ref string probe)
        {
            reply = q.GetOption(kind).Reply;
            if (kind == AnswerKind.Stretch)
            {
                string method = q.BoundaryLine.TrimEnd('。');
                q.NeedsBoundary = true;
                q.BoundaryLine = "我把经历和建议混在一起了。“" + method + "”只是这次的设想。";
                probe = "“" + method + "”这一步，简历能证明你做过吗？";
            }
            else if (string.IsNullOrEmpty(reply))
            {
                // These drills challenge the actual choice with a second decision.
                reply = "按你的方案，先“" + q.GetOption(kind).Text.TrimEnd('。') + "”。";
                q.BoundaryLine = "我会先按“" + q.GetOption(kind).Text.TrimEnd('。') + "”执行，等结果出来再评估。";
                q.WrongEvidence = q.GetOption(q.PreferDirect ? AnswerKind.Polish : AnswerKind.Honest).Text;
                probe = q.Challenge;
            }
            else if (!q.Fits(kind))
            {
                // A new fact undermines the first choice. Score a revised action, not the later audit.
                q.EvidenceLine = q.GetOption(q.PreferDirect ? AnswerKind.Honest : AnswerKind.Polish).Text;
                probe = "现在还打算“" + q.GetOption(kind).Text.TrimEnd('。') + "”吗？下一步怎么做？";
            }
            else
            {
                q.WrongEvidence = q.GetOption(q.PreferDirect ? AnswerKind.Polish : AnswerKind.Honest).Text;
            }
            q.Challenge = probe;
        }

        private static int Priority(QuestionData q)
        {
            switch (q.Stamp)
            {
                case "变更": case "质询": case "复核": return 4;
                case "履历": case "交接": case "数据": return 3;
                case "分工": return -1; // 履历 already asks what the applicant personally did.
                case "署名": case "异议": return 2;
                case "归因": return 1;
                default: return 0;
            }
        }

        public static void Insert(ResumeData resume, List<QuestionData> paper, int seed, JobDrill[] bank)
        {
            if (paper.Count != 8 || bank.Length < 3) throw new ArgumentException("Expected eight rounds and three role drills.");
            var rng = new Random(seed);
            var cases = (JobDrill[])bank.Clone();
            // Protect both resume projects, including when a base resume also contains skills.
            while (paper.Count > 5)
            {
                int drop = -1;
                int score = int.MaxValue;
                for (int i=0; i<paper.Count; i++)
                {
                    var item = paper[i];
                    int count = paper.FindAll(other => other.Target == item.Target).Count;
                    bool project = item.Target == "exp1" || item.Target == "exp2";
                    if (project && count <= 2) continue;
                    int rank = Priority(item) * 4 - count + (project ? 2 : 0);
                    if (rank < score) { score = rank; drop = i; }
                }
                paper.RemoveAt(drop);
            }
            // Keep the two projects alternating after pruning, without changing the source paper.
            var first = paper.FindAll(q => q.Target == "exp1");
            var second = paper.FindAll(q => q.Target == "exp2");
            if (first.Count + second.Count == 5 && Math.Abs(first.Count-second.Count) == 1)
            {
                var majority = first.Count == 3 ? first : second;
                var minority = first.Count == 3 ? second : first;
                for (int i=0; i<5; i++)
                    paper[i] = (i%2 == 0 ? majority : minority)[i/2];
            }
            // Leave at least one resume question between practical rounds.
            int gap = rng.Next(4);
            for (int i=0; i<3; i++)
            {
                int j = rng.Next(i,cases.Length);
                var chosen = cases[j];
                cases[j] = cases[i];
                paper.Insert(1 + 2*i + (i >= gap ? 1 : 0), chosen.Make(resume,rng,i));
            }
        }
    }
}
