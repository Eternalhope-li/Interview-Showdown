using InterviewSimulator.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace InterviewSimulator.UI
{
    public sealed partial class InterviewApp
    {
        private string lastPortrait;
        private int panelIndex;

        private void AssignPanel(ResumeData candidate, RunDifficultySettings settings)
        {
            // Keep the specialist for the first visit. Consecutive visits get a different reviewer.
            if (candidate.InterviewerPortrait == lastPortrait)
            {
                var roster = ResumeLibrary.LoadAll();
                ResumeData guest;
                do { guest = roster[(panelIndex++) % 8]; }
                while (guest.InterviewerPortrait == lastPortrait);
                candidate.InterviewerPortrait = guest.InterviewerPortrait;
                candidate.InterviewerName = guest.InterviewerName;
                candidate.InterviewerTitle = "复试评委";
                if (!settings.HasStyleOverride)
                {
                    settings.HasStyleOverride = true;
                    settings.StyleOverride = GameRules.GetInterviewerStyle(guest.Family);
                }
            }
            lastPortrait = candidate.InterviewerPortrait;
        }

        private string draftResume;
        private string pinnedCampaign;
        private string pinnedQuick;
        private readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>> pools =
            new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>();

        private string DrawResume(string family, string pinned)
        {
            if (pinned != null) return pinned;
            System.Collections.Generic.List<string> bag;
            if (!pools.TryGetValue(family, out bag) || bag.Count == 0)
            {
                bag = new System.Collections.Generic.List<string>();
                foreach (var record in ResumeLibrary.ForJob(family)) bag.Add(record.Id);
                pools[family] = bag;
            }
            int i = UnityEngine.Random.Range(0, bag.Count);
            if (bag.Count > 1 && bag[i] == previousResumeId) i = (i+1) % bag.Count;
            string selected = bag[i];
            bag.RemoveAt(i);
            return selected;
        }

        private void ShowOriginal(CoreSnapshot snap)
        {
            if (!InputReady() || screenRoot.Find("OriginalOverlay") != null) return;
            var shade = UiFactory.Stretch(screenRoot,"OriginalOverlay");
            shade.gameObject.AddComponent<Image>().color = UiFactory.WithAlpha(UiFactory.Night,0.9f);
            var sheet = UiFactory.CutPanel(shade,"Record",(CanvasWidth-970)/2,61,970,778,
                UiFactory.Paper,UiFactory.Ink,4,true,10,24);
            Caption(sheet,"原始履历   /   " + snap.Resume.Candidate,34,18,610,66,32,UiFactory.Ink);
            RouteButton(sheet,"Return","回到面试",738,26,180,50,UiFactory.Steel,UiFactory.White,
                delegate { Destroy(shade.gameObject); });
            Caption(sheet,snap.Resume.Role+"    ·    "+snap.Resume.Summary,34,92,895,76,24,UiFactory.InkSoft);
            for(int i=0;i<snap.Resume.Original.Count;i++)
            {
                var item=snap.Resume.Original[i];
                bool focus = item.Id == snap.CurrentQuestion.Target;
                var line = UiFactory.CutPanel(sheet,"Item"+i,34,186+131*i,892,117,
                    focus ? UiFactory.Amber : UiFactory.White,UiFactory.Ink,2,false,0,12);
                Caption(line,item.Label,20,12,146,88,23,UiFactory.Steel);
                Caption(line,item.Text,174,8,691,95,25,UiFactory.Ink);
            }
            Caption(sheet,"岗位技能    "+string.Join("   /   ",snap.Resume.Skills),36,710,880,44,19,UiFactory.InkSoft);
            UiFactory.Reveal(sheet.parent,0,new Vector2(0,-18),0.2f);
        }

        private void ChooseRecord()
        {
            var overlay = screenRoot.Find(JobPoolOverlayName);
            if (overlay == null || overlay.Find("Records") != null) return;
            var shade = UiFactory.Stretch(overlay,"Records");
            shade.gameObject.AddComponent<Image>().color = UiFactory.Night;
            var job = JobCatalog.Get(draftTrack,draftRole);
            var options = ResumeLibrary.ForJob(job.Title);
            float w = Mathf.Min(1250,CanvasWidth-72);
            var page = UiFactory.Place(shade,"Files",(CanvasWidth-w)/2,46,w,812);
            Caption(page,job.Title+"    /    简历库",0,0,w-380,66,33,UiFactory.White);
            RouteButton(page,"Shuffle","随机抽取",w-348,6,168,52,UiFactory.Amber,UiFactory.Ink,
                delegate { draftResume=null; DrawJobs(); });
            RouteButton(page,"Cancel","返回",w-159,6,150,52,UiFactory.White,UiFactory.Ink,
                delegate { Destroy(shade.gameObject); });
            Caption(page,"同一职位，不同履历。选择一份固定练习，或让系统不重复地发放简历。",0,68,w,38,17,UiFactory.Ice);
            float cell=(w-40)/3;
            for(int i=0;i<options.Count;i++)
            {
                var r=options[i];
                var file=UiFactory.CutPanel(page,"File"+i,(cell+20)*(i%3),128+222*(i/3),cell,200,
                    r.Id==draftResume ? UiFactory.Amber : UiFactory.Paper,UiFactory.Ink,3,true,6,20);
                UiFactory.SpriteImage(file,"Head",16,14,64,64,LoadSprite(r.CandidatePortrait),Color.white,true);
                Caption(file,r.Candidate+"   ·   "+r.Age+" 岁",94,12,cell-110,38,21,UiFactory.Ink);
                Caption(file,r.City+"    /    "+r.Company,94,49,cell-110,32,15,UiFactory.Steel);
                Caption(file,r.Summary,18,89,cell-42,68,16,UiFactory.InkSoft,TextAnchor.UpperLeft);
                Caption(file,"选择这份履历    →",18,156,cell-42,30,15,UiFactory.RedDark);
                MakePanelClickable(file,delegate { draftResume=r.Id; DrawJobs(); },true);
            }
            UiFactory.Reveal(page,0,new Vector2(0,-10),0.2f);
        }

        private int routeSelection = -1;
        private int draftTrack;
        private int draftRole;
        private JobDefinition campaignJob;
        private JobDefinition quickJob;
        private bool pickingCampaign;

        private Text Caption(Transform host, string value, float x, float y, float w, float h,
            int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            Text t = UiFactory.Text(host, "Caption", value, x, y, w, h, size, color, font, align, FontStyle.Bold);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(10, size - 4);
            t.resizeTextMaxSize = size;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        private void RouteButton(Transform host, string id, string text, float x, float y, float w, float h,
            Color fill, Color fg, UnityAction action, int size = 16)
        {
            UiFactory.CutButton(host, id, text, x, y, w, h, fill, fg, font, action, size,
                true, UiFactory.Ink, TextAnchor.MiddleCenter, 12);
        }

        private void ShowCampaign()
        {
            StopAllCoroutines();
            transitionBusy = false;
            UiAudioBus.PlayMusic(UiMusicMode.Lobby);
            ClearScreen();
            SetCanvasBackdrop(UiFactory.Night);
            AddEnvelopeArt(canvas.transform, "CampaignStage", interviewBackdropSprite, Color.white);
            UiFactory.Image(screenRoot, "BlueWash", 0, 0, CanvasWidth, 900, UiFactory.WithAlpha(UiFactory.Night, 0.84f));
            int cleared = GetCampaignCleared();
            int next = Mathf.Min(cleared + 1, CampaignRules.TotalLevels - 1);
            int first = selectedCampaignChapter * CampaignRules.LevelsPerChapter;
            if (routeSelection < first || routeSelection >= first + CampaignRules.LevelsPerChapter)
                routeSelection = Mathf.Clamp(next, first, first + CampaignRules.LevelsPerChapter - 1);
            var header = UiFactory.Place(screenRoot, "CampaignHeader", 0, 0, CanvasWidth, 90);
            UiFactory.Image(header, "Stripe", 30, 22, 8, 47, UiFactory.Crimson);
            Caption(header, "职业战役", 54, 12, 220, 62, 36, UiFactory.White);
            Caption(header, "CAREER   /   进度   " + (cleared + 1).ToString("000") + "  /  144", 262, 20, 350, 44, 17, UiFactory.Ice);
            UiFactory.Image(header, "Track", 264, 65, 320, 5, UiFactory.Steel);
            UiFactory.Image(header, "Progress", 264, 65, 320 * CampaignRules.CompletionRatio(cleared + 1), 5, UiFactory.Amber);
            RouteButton(header, "Locate", "定位当前关", CanvasWidth - 494, 22, 164, 46, UiFactory.Amber, UiFactory.Ink,
                delegate { selectedCampaignChapter = next / 12; routeSelection = next; ShowCampaign(); });
            RouteButton(header, "Options", "设置", CanvasWidth - 311, 22, 112, 46, UiFactory.SteelLight, UiFactory.White, TryOpenSettings);
            RouteButton(header, "Home", "返回首页", CanvasWidth - 180, 22, 148, 46, UiFactory.Paper, UiFactory.Ink, ShowTitle);
            var rail = UiFactory.CutPanel(screenRoot, "Chapters", 28, 103, 244, 764, UiFactory.Ink, UiFactory.SteelLight, 2, true, 6, 22);
            Caption(rail, "章节目录    /    12", 18, 9, 210, 48, 18, UiFactory.Amber);
            for (int i = 0; i < CampaignRules.ChapterCount; i++)
            {
                int ch = i;
                bool active = ch == selectedCampaignChapter;
                int completed = CountClearedInChapter(ch, cleared);
                Color tint = active ? UiFactory.Ink : ch * 12 <= next ? UiFactory.White : UiFactory.Hex("#B4C7E7");
                var tab = UiFactory.CutPanel(rail, "Chapter" + ch, 10, 62 + i * 57, 219, 49,
                    active ? UiFactory.Amber : UiFactory.Hex("#243858"), null, 0, false, 0, 10);
                Caption(tab, (ch + 1).ToString("00") + "   " + CampaignRules.GetChapterTitle(ch + 1), 12, 1, 148, 45, 17, tint);
                Caption(tab, completed + "/12", 153, 1, 54, 45, 13, tint, TextAnchor.MiddleRight);
                MakePanelClickable(tab, delegate { selectedCampaignChapter = ch; routeSelection = -1; ShowCampaign(); }, !active);
            }
            float width = CanvasWidth - 696;
            var board = UiFactory.CutPanel(screenRoot, "Route", 290, 103, width, 764,
                UiFactory.Hex("#244978"), UiFactory.Ink, 3, true, 8, 25);
            for (int i = 1; i * 36 < width - 16; i++)
                UiFactory.Image(board, "Grid", i * 36, 12, 1, 728, UiFactory.WithAlpha(UiFactory.Ice, 0.055f));
            for (int i = 1; i <= 20; i++)
                UiFactory.Image(board, "Grid", 12, i * 36, width - 30, 1, UiFactory.WithAlpha(UiFactory.Ice, 0.055f));
            Caption(board, "CHAPTER   " + (selectedCampaignChapter + 1).ToString("00"), 28, 17, 350, 24, 15, UiFactory.Amber);
            Caption(board, CampaignRules.GetChapterTitle(selectedCampaignChapter + 1), 26, 38, width - 245, 60, 36, UiFactory.White);
            Caption(board, "每关 8 问   /   2 次突发审查", width - 270, 42, 235, 47, 15, UiFactory.Ice, TextAnchor.MiddleRight);
            float step = (width - 30) / 3;
            Vector2 prev = Vector2.zero;
            for (int i = 0; i < 12; i++)
            {
                int row = i / 3;
                int col = row % 2 == 0 ? i % 3 : 2 - i % 3;
                Vector2 pos = new Vector2(12 + (col + 0.5f) * step, 174 + row * 148);
                if (i > 0)
                    UiFactory.Image(board, "Link", Mathf.Min(prev.x,pos.x)-4, Mathf.Min(prev.y,pos.y)-4,
                        Mathf.Abs(pos.x-prev.x)+8, Mathf.Abs(pos.y-prev.y)+8,
                        first+i <= next ? UiFactory.Amber : UiFactory.Hex("#607DA3"));
                prev = pos;
            }
            for (int i = 0; i < 12; i++)
            {
                int index = first + i;
                var item = CampaignRules.GetLevel(index);
                int row = i / 3;
                int col = row % 2 == 0 ? i % 3 : 2 - i % 3;
                bool chosen = index == routeSelection;
                bool unlocked = index <= next;
                float w = step - 34;
                Color fill = chosen ? UiFactory.Amber : unlocked ? UiFactory.Paper : UiFactory.Hex("#20375A");
                Color ink = chosen || unlocked ? UiFactory.Ink : UiFactory.Ice;
                var tile = UiFactory.CutPanel(board, "Level" + index, 29 + col * step, 120 + row * 148, w, 108,
                    fill, chosen ? UiFactory.White : UiFactory.Ink, chosen ? 4 : 2, true, 5, 15);
                Caption(tile, (i+1).ToString("00"), 10, 3, 56, 36, 23, ink);
                string state = index <= cleared ? "已完成" : unlocked ? "挑战中" : "未解锁";
                Caption(tile, state, 62, 5, w-82, 30, 13, ink, TextAnchor.MiddleRight);
                Caption(tile, item.Title.Split('·')[1].Trim(), 10, 33, w-22, 37, 22, ink);
                Caption(tile, "难度 " + item.Difficulty + "  /  " + item.ModifierLabel, 11, 69, w-22, 26, 13, ink);
                MakePanelClickable(tile, delegate { routeSelection = index; ShowCampaign(); }, !chosen);
            }
            Caption(board, "按编号依次挑战   ·   选择任意节点可查看面试要求", 25, 696, width - 56, 42, 16, UiFactory.Ice, TextAnchor.MiddleCenter);
            var level = CampaignRules.GetLevel(routeSelection);
            var job = campaignJob ?? JobCatalog.Find(level.JobTitle);
            var resumeInfo = ResumeLibrary.PickForJob(pinnedCampaign ?? ResumeLibrary.ForJob(job.Title)[0].Id, job.Title);
            var details = UiFactory.CutPanel(screenRoot, "Brief", CanvasWidth-390,103,360,764,UiFactory.Paper,UiFactory.Ink,3,true,7,22);
            Caption(details, level.Id + "    /    面试通知", 22,16,310,34,17,UiFactory.RedDark);
            Caption(details, level.Title.Split('·')[1].Trim(),20,51,310,52,34,UiFactory.Ink);
            UiFactory.Image(details,"Rule",22,112,310,2,UiFactory.Ink);
            UiFactory.SpriteImage(details,"Candidate",22,134,88,88,LoadSprite(resumeInfo.CandidatePortrait),Color.white,true);
            Caption(details, pinnedCampaign == null ? "岗位简历  /  "+ResumeLibrary.ForJob(job.Title).Count+" 份" : "已选  /  "+resumeInfo.Candidate,123,132,205,30,15,UiFactory.Steel);
            Caption(details, job.Title,122,162,210,56,23,UiFactory.Ink);
            RouteButton(details,"SwapJob","更换职业   →",22,237,308,47,UiFactory.Steel,UiFactory.White,TryOpenJobPool);
            Caption(details,"本关规则   /   " + level.DifficultyBand,22,312,310,33,16,UiFactory.RedDark);
            Caption(details, level.ModifierLabel,22,350,310,42,24,UiFactory.Ink);
            Caption(details,level.Threat,22,400,306,82,17,UiFactory.InkSoft,TextAnchor.UpperLeft);
            Caption(details,"通关目标   /   获得录用",22,493,310,35,17,UiFactory.Ink);
            Caption(details,"最佳录用值     " + (routeSelection <= cleared ? GetLevelBestOffer(level).ToString() : "—"),22,535,310,36,17,UiFactory.Steel);
            Caption(details,routeSelection > next ? "先通过 " + CampaignRules.GetLevel(routeSelection-1).Id :
                "实际难度浮动一级  ·  开局可查原件",22,601,310,39,15,UiFactory.InkSoft);
            int target = routeSelection;
            bool locked = target > next;
            RouteButton(details,"PlayLevel",locked ? "返回当前关" : target <= cleared ? "重玩本关   →" : "进入面试   →",
                20,655,310,72,locked ? UiFactory.Steel : UiFactory.Crimson,UiFactory.White,
                delegate {
                    if (locked) { selectedCampaignChapter = next/12; routeSelection = next; ShowCampaign(); }
                    else StartCampaignLevelInternal(target);
                },23);
            UiFactory.Reveal(details.parent,0,new Vector2(22,0),0.22f);
            if (UiSettings.MotionScale > 0.7f) StartCoroutine(PulseRoute(board,routeSelection-first,step,stageRevision));
        }

        private System.Collections.IEnumerator PulseRoute(RectTransform board, int cell, float step, int revision)
        {
            int row = cell / 3;
            int col = row % 2 == 0 ? cell % 3 : 2 - cell % 3;
            var light = UiFactory.RadialGlowImage(board,"SelectionGlow",0,0,step+90,210,UiFactory.Amber);
            var rect = light.rectTransform;
            rect.pivot = new Vector2(0.5f,0.5f);
            rect.anchoredPosition = new Vector2(12+(col+0.5f)*step,-174-row*148);
            rect.SetAsFirstSibling();
            while (revision == stageRevision && light != null)
            {
                float t = 0.5f+0.5f*Mathf.Sin(Time.unscaledTime*3f);
                light.color = UiFactory.WithAlpha(UiFactory.Amber,0.24f+0.4f*t);
                rect.localScale = Vector3.one*(1f+0.13f*t);
                yield return null;
            }
        }

        private void ShowRunReview(CoreSnapshot snapshot, int index = 0)
        {
            Transform old = screenRoot.Find("RunReview");
            if (old != null) { old.name = "OldReview"; old.gameObject.SetActive(false); Destroy(old.gameObject); }
            var overlay = UiFactory.Stretch(screenRoot, "RunReview");
            overlay.gameObject.AddComponent<Image>().color = UiFactory.WithAlpha(UiFactory.Night, 0.91f);
            var paper = UiFactory.CutPanel(overlay, "Transcript", (CanvasWidth-1160)/2, 60, 1160, 780,
                UiFactory.Paper, UiFactory.Ink, 4, true, 9, 25);
            Caption(paper, "逐题复盘", 32, 16, 300, 60, 34, UiFactory.Ink);
            Caption(paper, snapshot.Resume.Role + "   /   " + ending.Verdict, 288, 26, 620, 40, 19, UiFactory.Steel);
            RouteButton(paper, "Close", "返回结局", 953, 25, 160, 48, UiFactory.White, UiFactory.Ink,
                delegate { Destroy(overlay.gameObject); });
            for (int i=0;i<snapshot.TotalQuestions;i++)
            {
                int n = i;
                var main = snapshot.History[i*2];
                RouteButton(paper,"Round"+i, (i+1).ToString("00")+"    "+main.Topic, 30, 102+i*80, 252, 62,
                    index==i ? UiFactory.Amber : UiFactory.Steel, index==i ? UiFactory.Ink : UiFactory.White,
                    delegate { ShowRunReview(snapshot,n); }, 18);
            }
            var q = snapshot.ActiveQuestions[index];
            var answer = snapshot.History[index*2];
            var reply = snapshot.History[index*2+1];
            var detail = UiFactory.CutPanel(paper,"ReviewPage",312,100,800,626,UiFactory.White,UiFactory.Ink,2,false,0,12);
            Caption(detail,q.Prompt,24,12,748,86,23,UiFactory.Ink);
            string note = string.IsNullOrEmpty(q.WrongEvidence) ? "" : q.Fits(answer.Kind) ? "    ·    切题" : "    ·    需要修正";
            Caption(detail,"主回答   /   "+GameRules.GetKindLabel(answer.Kind)+note,24,108,740,28,16,UiFactory.RedDark);
            Caption(detail,q.GetOption(answer.Kind).Text,24,139,746,90,18,UiFactory.Ink,TextAnchor.UpperLeft);
            Caption(detail,"追问   /   "+reply.Probe,24,240,750,55,17,UiFactory.Steel);
            Caption(detail,reply.Response,24,300,750,102,18,UiFactory.Ink,TextAnchor.UpperLeft);
            Caption(detail,reply.OffTopic ? "面试官笔记    /    追问未通过" : "面试官笔记",24,408,720,32,16,UiFactory.RedDark);
            Caption(detail,reply.Review,24,440,750,62,17,UiFactory.Ink,TextAnchor.UpperLeft);
            var source = snapshot.Resume.Original.Find(item => item.Id == q.Target);
            if (q.Stamp == "归因" && !string.IsNullOrEmpty(q.WrongEvidence))
                source = snapshot.Resume.Original.Find(item => item.Id == "skill");
            Caption(detail,"原件   /   "+(source==null ? snapshot.Resume.Summary : source.Text),24,504,750,56,15,UiFactory.Steel);
            Caption(detail,FormatDelta(reply.ActualDelta,19),24,561,750,54,20,UiFactory.Ink);
            UiFactory.Reveal(detail.parent,0,new Vector2(14,0),0.18f);
        }

        private void BuildJobPoolOverlay()
        {
            pickingCampaign = screenRoot.Find("CampaignHeader") != null;
            JobDefinition job = pickingCampaign ? campaignJob ?? JobCatalog.Find(CampaignRules.GetLevel(routeSelection).JobTitle) : quickJob;
            draftResume = pickingCampaign ? pinnedCampaign : pinnedQuick;
            draftTrack = draftRole = 0;
            if (job != null)
                for (int i=0;i<JobCatalog.TotalJobs;i++)
                    if (JobCatalog.All[i].Title == job.Title) { draftTrack=i/12; draftRole=i%12; break; }
            DrawJobs();
        }

        private void DrawJobs()
        {
            Transform previous = screenRoot.Find(JobPoolOverlayName);
            if (previous != null) { previous.name = "OldJobs"; previous.gameObject.SetActive(false); Destroy(previous.gameObject); }
            var overlay = UiFactory.Stretch(screenRoot, JobPoolOverlayName);
            overlay.gameObject.AddComponent<Image>().color = UiFactory.WithAlpha(UiFactory.Night,0.88f);
            var card = UiFactory.CutPanel(overlay,"Careers",(CanvasWidth-1280)/2,53,1280,790,UiFactory.Paper,UiFactory.Ink,4,true,10,25);
            if (CanvasWidth < 1320)
            {
                var frame = (RectTransform)card.parent;
                frame.pivot = new Vector2(0.5f,0.5f);
                frame.anchoredPosition = new Vector2(CanvasWidth/2,-450);
                frame.localScale = Vector3.one * ((CanvasWidth-40)/1280f);
            }
            Caption(card,"选择职业",34,20,300,66,38,UiFactory.Ink);
            Caption(card,"16 个行业方向   /   192 个岗位   /   144 份简历",284,36,690,38,18,UiFactory.InkSoft);
            RouteButton(card,"Back","返回   ESC",1082,30,148,46,UiFactory.White,UiFactory.Ink,CloseJobPool);
            for (int i=0;i<JobCatalog.TrackCount;i++)
            {
                int t=i;
                bool selected = i == draftTrack;
                RouteButton(card,"Track"+i,(i+1).ToString("00")+"    "+JobCatalog.GetTrackTitle(i),32,105+41*i,259,36,
                    selected ? UiFactory.Amber : UiFactory.Steel,selected ? UiFactory.Ink : UiFactory.White,
                    delegate { draftTrack=t; draftRole=0; draftResume=null; DrawJobs(); },17);
            }
            var job=JobCatalog.Get(draftTrack,draftRole);
            var files=ResumeLibrary.ForJob(job.Title);
            var info=ResumeLibrary.PickForJob(draftResume ?? files[0].Id,job.Title);
            var panel=UiFactory.CutPanel(card,"Applicant",323,109,908,232,UiFactory.Ink,UiFactory.Ink,2,false,0,22);
            UiFactory.SpriteImage(panel,"Avatar",23,22,180,180,LoadSprite(info.CandidatePortrait),Color.white,true);
            Caption(panel,draftResume==null ? files.Count==1 ? "岗位专属简历   /   "+info.Candidate : "随机简历   /   每局抽取一份" : info.Candidate+"    /    "+info.Company,227,21,414,30,18,UiFactory.Amber);
            RouteButton(panel,"Browse","岗位简历   ·   "+files.Count+" 份",659,25,215,59,UiFactory.Amber,UiFactory.Ink,ChooseRecord,17);
            Caption(panel,job.Title,225,54,420,60,35,UiFactory.White);
            Caption(panel,draftResume==null ? "岗位经历示例    "+info.Summary : info.Summary,227,120,635,76,18,UiFactory.Ice);
            UiFactory.Reveal(panel.parent,0,new Vector2(12,0),0.18f);
            for(int i=0;i<JobCatalog.JobsPerTrack;i++)
            {
                int role=i;
                RouteButton(card,"Role"+i,JobCatalog.Get(draftTrack,i).Title,323+(i%3)*308,366+(i/3)*67,290,52,
                    i==draftRole ? UiFactory.Amber : UiFactory.White,UiFactory.Ink,
                    delegate { draftRole=role; draftResume=null; DrawJobs(); },17);
            }
            RouteButton(card,"Random",pickingCampaign ? "跟随关卡安排" : "随机面试",323,675,288,68,UiFactory.Steel,UiFactory.White,
                delegate { ConfirmJob(null); },19);
            RouteButton(card,"Confirm",pickingCampaign ? "使用这个职业   →" : "开始面试   →",633,675,598,68,
                UiFactory.Crimson,UiFactory.White,delegate { ConfirmJob(job); },23);
        }

        private void ConfirmJob(JobDefinition job)
        {
            if (pickingCampaign) { pinnedCampaign = job == null ? null : draftResume; campaignJob = job; ShowCampaign(); return; }
            pinnedQuick = job == null ? null : draftResume;
            quickJob = job;
            currentLevel = null;
            currentLevelIndex = -1;
            currentRunSeed = MakeRunSeed(0);
            BeginPreparedRun(CampaignRules.CreateQuickSettings(currentRunSeed));
        }
    }
}
