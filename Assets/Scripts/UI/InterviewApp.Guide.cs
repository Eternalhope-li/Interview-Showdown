using InterviewSimulator.Core;
using UnityEngine;
using UnityEngine.UI;

namespace InterviewSimulator.UI
{
    public sealed partial class InterviewApp
    {
        private const string GuideKey = "Eternalhope.FirstInterview.v1";
        private bool guideActive, requestGuide;
        private int guideSeen;

        private void CloseGuide(bool skip)
        {
            var layer = screenRoot.Find("FirstInterviewGuide");
            if (layer == null) return;
            Destroy(layer.gameObject);
            inputUnlockAt = Time.unscaledTime + 0.16f;
            if (skip || guideSeen == 3)
            {
                guideActive = false;
                PlayerPrefs.SetInt(GuideKey, 1);
                PlayerPrefs.Save();
            }
        }

        private void ShowGuide(CoreSnapshot snap)
        {
            if (!guideActive || snap.QuestionIndex != 0 || snap.CurrentQuestion == null) return;
            int step = snap.Phase == InterviewPhase.Question ? 1 : snap.Phase == InterviewPhase.FollowUp ? 2 : 3;
            if (step <= guideSeen) return;
            guideSeen = step;
            var q = snap.CurrentQuestion;
            var item = snap.Resume.Original.Find(x => x.Id == q.Target);
            string title, action, detail, sample;
            if (step == 1)
            {
                title = "先读题，再从简历找依据";
                sample = item == null ? snap.Resume.Summary : item.Label + "   /   " + item.Text;
                detail = "按 Tab 可查原件。左上角的技巧每轮可选一项，花 1 专注。选好回答后，点击手牌或按 1、2、3 出牌。";
                action = "我来回答";
            }
            else if (step == 2)
            {
                title = "追问会沿用你刚才的回答";
                sample = "你刚才说   /   " + q.GetOption(snap.Result.Kind).Text;
                detail = (q.NeedsBoundary ? "这次要说明你负责到哪一步，或结论适用的范围。" : "这次要给出能核实说法的材料或检查办法。") +
                    "面试官会记住原话。说得太满可以主动更正，别拿另一个项目的数字来证明。";
                action = "接住追问";
            }
            else
            {
                title = "看反馈，准备下一轮";
                sample = "面试官   /   " + snap.Result.Reaction;
                detail = "录用反映岗位匹配度，可信和诚信也会影响结局。审查过高会削弱加分。若本轮可信和诚信都没下降，可恢复 1 专注。";
                action = "查看本轮结算";
            }
            var shade = UiFactory.Stretch(screenRoot, "FirstInterviewGuide");
            shade.gameObject.AddComponent<Image>().color = UiFactory.WithAlpha(UiFactory.Night, 0.74f);
            var card = UiFactory.CutPanel(shade,"GuideSheet",(CanvasWidth-740)/2,224,740,452,
                UiFactory.Paper,UiFactory.Ink,4,true,10,22);
            Caption(card,"新手教学    " + step + " / 3       ·       " + snap.Resume.Role,32,15,660,36,19,UiFactory.Steel);
            Caption(card,title,32,53,660,58,34,UiFactory.Ink);
            var note = UiFactory.CutPanel(card,"GuideNote",32,122,668,106,UiFactory.White,UiFactory.Steel,2,false,0,10);
            Caption(note,sample,16,4,630,94,22,UiFactory.Ink);
            Caption(card,detail,32,236,662,112,22,UiFactory.InkSoft);
            if (step < 3)
                RouteButton(card,"GuideSkip","跳过教学",32,360,180,58,UiFactory.Steel,UiFactory.White,delegate { CloseGuide(true); },20);
            RouteButton(card,"GuideContinue",action,454,360,244,58,UiFactory.Crimson,UiFactory.White,delegate { CloseGuide(false); },22);
        }
    }
}
