#if UNITY_EDITOR || !UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;

namespace InterviewSimulator.Core
{
    [Serializable]
    public sealed class CareerCase
    {
        public string Id, Family, Partner, Candidate, Project, Task, Metric, Record, Caveat;
        public string Period, Employer, Position, Expertise;
        public string Clue, Dilemma, Action, Shortcut;
        public string NearMiss, Overclaim, Probe, WeakCheck;
        public string Test, Trap, Prompt, Plan, Background, Education, City, Company, Portrait;
        public int Age;
    }

    public static class ResumeCases
    {
        public static ResumeData[] Expand(ResumeData[] originals, CareerCase[] cases)
        {
            var families = new Dictionary<string, ResumeData>();
            var records = new Dictionary<string, CareerCase>();
            foreach (var r in originals)
            {
                r.Family = r.Id;
                families.Add(r.Id,r);
            }
            // These tracks consist entirely of case files, including the default candidate.
            families.Add("teacher", new ResumeData {
                Id="teacher", Role="教师", InterviewerName="林知微", InterviewerTitle="教研组长",
                InterviewerPortrait="faculty_teacher", AccentHex="#20786A",
                Skills=new List<string>{"课堂观察","教案","分层教学","家校沟通"} });
            families.Add("accounting", new ResumeData {
                Id="accounting", Role="会计", InterviewerName="严正", InterviewerTitle="财务主管",
                InterviewerPortrait="faculty_accounting", AccentHex="#39539A",
                Skills=new List<string>{"对账","凭证","Excel","差异追踪"} });
            foreach (var r in originals)
            {
                switch (r.Id)
                {
                    case "product": r.InterviewerName="梁锐"; r.InterviewerPortrait="director_product"; break;
                    case "qa": r.InterviewerName="秦澜"; r.InterviewerPortrait="director_qa"; break;
                    case "ux": r.InterviewerName="许青松"; r.InterviewerPortrait="director_ux"; break;
                }
            }
            families.Add("food", new ResumeData {
                Id="food", Role="餐饮店长", InterviewerName="宋禾", InterviewerTitle="门店经理",
                InterviewerPortrait="boss_v3_tang_lan", AccentHex="#275482",
                Skills=new List<string>{"排班", "点单", "备餐", "出餐"} });
            families.Add("hotel", new ResumeData {
                Id="hotel", Role="酒店管家", InterviewerName="沈岚", InterviewerTitle="驻店经理",
                InterviewerPortrait="boss_v3_ye_zhiqiu", AccentHex="#275482",
                Skills=new List<string>{"接待", "房态", "客诉", "预订"} });
            families.Add("logistics", new ResumeData {
                Id="logistics", Role="物流专员", InterviewerName="陆川", InterviewerTitle="仓配经理",
                InterviewerPortrait="boss_v3_luo_heng", AccentHex="#275482",
                Skills=new List<string>{"验收", "库位", "拣货", "配送"} });
            families.Add("factory", new ResumeData {
                Id="factory", Role="生产主管", InterviewerName="杜衡", InterviewerTitle="生产经理",
                InterviewerPortrait="boss_v3_cheng_fang", AccentHex="#275482",
                Skills=new List<string>{"排产", "质检", "工艺", "物料"} });
            families.Add("retail", new ResumeData {
                Id="retail", Role="零售店长", InterviewerName="叶晴", InterviewerTitle="区域经理",
                InterviewerPortrait="boss_v3_bai_jing", AccentHex="#275482",
                Skills=new List<string>{"陈列", "导购", "补货", "盘点"} });
            families.Add("farm", new ResumeData {
                Id="farm", Role="农场管理员", InterviewerName="顾原", InterviewerTitle="农场场长",
                InterviewerPortrait="boss_v3_cheng_fang", AccentHex="#275482",
                Skills=new List<string>{"田间观察", "采收", "分级", "追溯"} });
            foreach (var c in cases) records.Add(c.Id,c);
            var result = new List<ResumeData>(originals);
            foreach (var c in cases)
            {
                var other = records[c.Partner];
                if (string.IsNullOrWhiteSpace(c.Probe) || string.IsNullOrWhiteSpace(c.Clue) || string.IsNullOrWhiteSpace(c.Action) || string.IsNullOrWhiteSpace(c.Shortcut) || string.IsNullOrWhiteSpace(c.Dilemma) || string.IsNullOrWhiteSpace(c.Test) || string.IsNullOrWhiteSpace(c.Trap)) throw new ArgumentException("Missing test: " + c.Id);
                if (other.Family != c.Family || other.Id == c.Id || c.Record == other.Record)
                    throw new ArgumentException("Invalid case pairing: " + c.Id);
                var family = families[c.Family];
                var r = new ResumeData {
                    Id = c.Id, Family = family.Id, Role = family.Role,
                    Candidate = c.Candidate, Age = c.Age, Company = c.Company,
                    CandidatePortrait = c.Portrait, City = c.City, Education = c.Education,
                    InterviewerName = family.InterviewerName, InterviewerPortrait = family.InterviewerPortrait,
                    InterviewerTitle = family.InterviewerTitle, AccentHex = family.AccentHex,
                    Summary = c.Period + "   " + c.Employer + " · " + c.Position + "\n负责" + c.Project + "，参与" + other.Project + "。",
                    Gap = "还需要核实「" + c.Project + "」的分工与成果",
                    Skills = new List<string>(c.Expertise.Split(' '))
                };
                r.Original.Add(new ResumeEntryData("edu","教育经历",c.Education));
                bool teaching = c.Family == "teacher";
                string roleLabel = c.Position.Contains("实习") ? "实习经历" : teaching ? "教学经历" : "工作经历";
                string work = c.Project + "｜" + c.Task + "。"+c.Metric+"。";
                string support = other.Project + "｜协助核对" + other.Record + "。项目记录显示，"+other.Metric+"。";
                string notes = c.Record + "：" + c.Caveat + "。"+c.Clue+"。"+other.Record+"："+other.Caveat+"。";
                if (c.Id == "teacher")
                {
                    work = "分数比较课｜为三年级设计纸条折叠练习，帮助学生理解分数大小。";
                    support = "错题诊所｜协助核对三年级错题追踪卡中的进位、数位错位记录。";
                    notes = "随堂练习单：24人答对，两组同题，首题由带班老师示范。错题追踪卡：复测少错9次，题量也更少。";
                }
                r.Original.Add(new ResumeEntryData("exp1",roleLabel,work));
                r.Original.Add(new ResumeEntryData("exp2",teaching ? "教研协作" : "协作项目",support));
                r.Original.Add(new ResumeEntryData("skill","核查附件",notes));
                AddProject(r,c,other,true);
                AddProject(r,other,c,false);
                result.Add(r);
            }
            return result.ToArray();
        }

        private static void AddProject(ResumeData r, CareerCase p, CareerCase other, bool owner)
        {
            string target = owner ? "exp1" : "exp2";
            string project = "「" + p.Project + "」";
            string duty = "我负责" + p.Task;
            string limit = owner ? "我负责" + p.Task + "，其他环节由团队完成。" :
                "同事负责" + p.Task + "，我只核对了" + p.Record + "。";
            string claim = owner ? "我做了"+p.Task+"，还负责最后审核"+p.Record+"。" : "我主导了" + p.Task + "，也负责验收。";
            string record = "在" + p.Record + "里核对“" + p.Metric + "”的明细。";
            string mismatch = "我会查" + other.Record + "，当时" + other.Metric + "。";
            string caveat = "记录注明" + p.Caveat + "，结论要限定在这个条件下。";

            bool school = p.Family == "teacher";
            bool finance = p.Family == "accounting";
            if (!owner)
            {
                // Reviewing a colleague's work requires a different decision from executing it.
                Add(r,p,target,"纠错","同事把“"+other.Metric+"”抄进了"+project+"的汇总页。你会怎么批注？",
                    "数据串了。我会退回这行，要求附上来源。","保留数字，在页脚说明由团队汇总。","我上次也在"+p.Record+"里见过这个数字，可以并在一起。",
                    "请直接说出更正后的记录和数字。",record,mismatch,limit,false,true);
                Add(r,p,target,"质询", Counterproposal(p),
                    "先照这个办法试一次，之后对照"+p.Record+"看结果。",p.Plan+"。","这就是我当时拍板的方案，"+p.Metric+"。",
                    p.Probe+"？","我会"+p.Test+"。",mismatch,limit,false,false);
                Credit(r,p,record,mismatch,claim);
                Handoff(r, p, record, mismatch);
                Add(r,p,target,"异议",project+"中，"+p.Caveat+"。有人要删掉这条备注，你怎么看？",
                    "我会把“"+p.Caveat+"”和"+p.Record+"放在一起，免得误读。","把范围留在"+p.Record+"里，汇报时只说“"+p.Metric+"”。","我补查过其他情况，去掉这条也不影响“"+p.Metric+"”。",
                    "去掉“"+p.Caveat+"”，哪项结果容易被误读？",record,mismatch,limit,false,true);
                Add(r,p,target,"复核",project+"："+p.Prompt+"？",
                    "我建议"+p.Plan+"，由我复核结果。","沿用上次流程，等出现差异再说。",claim,
                    "试行后，怎么检验「"+p.Project+"」的新办法？","我会"+p.Test+"。",mismatch,limit,false,true);
                return;
            }


            Add(r,p,target,"分工",project+"中，"+p.Task+"这件事是你亲自做的吗？",
                "我具体做的是"+p.Task+"。","我们一起做的，最后"+p.Metric+"。",claim,
                school ? "备课组的工作和你负责的部分怎么分？" : finance ? "你经手和别人复核的部分怎么划分？" : "具体哪一步由你负责？",
                record,mismatch,limit,true);
            Add(r,p,target,"数据",project+"写着“"+p.Metric+"”。你怎么核实？",
                duty+"，这个数字来自汇总。","我会先核对"+p.Record+"的范围，当时"+p.Caveat+"。",
                "我按"+other.Record+"也核过一次，跟这个结果一致。",school ? "教研会上，你会带哪份课堂记录？" : finance ? "复核人从哪张底表能查到这笔差异？" : "你做"+project+"时，哪份记录能查到“"+p.Metric+"”？",
                record,mismatch,"我只能确认自己的岗位分工，汇总数字要问同事。",false);
            if (school)
            {
                Add(r,p,target,"归因","家长看到“"+p.Metric+"”，问孩子是不是已经掌握了。你怎么解释？",
                    "这能说明当时的课堂表现。我还得看学生独立完成新题时的思路。",
                    "这组数据可以先当作掌握程度的估计，期末再调整。",
                    "我逐个做过课后访谈，学生已经能独立运用了。",
                    "回头看"+p.Record+"，哪一点让你没法直接下结论？",
                    record,"还要考虑"+other.Caveat+"。","当时"+p.Caveat+"，换一组题还得再观察。",true);
            }
            else Add(r,p,target,"归因",finance ? project+"的差异能直接认定为记账错误吗？" : "你说“"+p.Metric+"”，光凭"+p.Record+"就能说全是你的功劳吗？",
                finance ? "不能只看汇总就定性，得先查当时的核对条件。" : "我能确认自己做了"+p.Task+"，但不能把整项成果都算在自己头上。",
                finance ? "差异已经列出来，可以直接认定是记账问题。" : "我倾向于把结果归功于"+p.Task+"，可以先按这个结论汇报。",
                "我对比过调整前后的"+p.Record+"，差别来自我的处理。",
                "哪条限制会影响这个判断？",record,"因为"+other.Caveat+"，还不能下结论。",caveat,true);
            Add(r,p,target,"变更",project+"："+p.Prompt+"？",
                "我先照上次的"+p.Record+"处理，等有人反馈再调整。","我会"+p.Plan+"。","我会"+p.Trap+"。以前一直这么做，没出过问题。",
                school ? "下节课怎么判断学生真的学会了？" : finance ? "如何让另一名会计复查这一步？" : "在"+project+"现场，你会看什么来判断处理得好不好？",
                "我会"+p.Test+"。",mismatch,"以前只确认了"+p.Metric+"，新情况还得再看。",false,false);
            AddBackground(r,p,record,mismatch,limit);
            string repeat = school ? "隔壁班想把“"+p.Metric+"”作为全班目标。你会怎么建议？" :
                finance ? "下月复核能否直接照抄“"+p.Metric+"”的核对结论？" :
                "新团队希望把"+project+"的“"+p.Metric+"”写成验收目标。你会怎么建议？";
            Add(r,p,target,"复盘",repeat,"先把原来的限制写进报告，其他环节先不动。",
                "只作参考。先对照"+p.Record+"复核新旧条件，再单独定标准。",
                "可以按原数字执行，不必重新核实。","拿“"+p.Metric+"”作比较时，得先确认什么条件？",record,mismatch,caveat,true,false);
        }

        private static string Counterproposal(CareerCase p)
        {
            string idea = "“"+p.Trap+"”";
            string name = "「"+p.Project+"」";
            switch (p.Family)
            {
                case "food": return "晚市前要给"+name+"定个规矩。领班提议"+idea+"，你会怎么安排？";
                case "accounting": return "同事准备按"+idea+"处理"+name+"。底稿交上来，你会要求怎么核？";
                case "hotel": return "换班时有人给"+name+"留了句便签，写的是"+idea+"。你会照办吗？";
                case "factory": return "班组长要把"+idea+"写进"+name+"的作业卡，你怎么改？";
                case "logistics": return "仓配会上，大家想给"+name+"省一步，提议"+idea+"。你打算怎么做？";
                case "farm": return "农技员明早来查"+name+"，现场有人主张"+idea+"。你准备怎么安排？";
                case "retail": return "巡店时你发现店员在做"+name+"时习惯"+idea+"。你会给什么建议？";
                case "teacher": return p.Id == "teacher6" ? "错题诊所里，学生背得出答案，换道竖式却又错位。你会怎样带他订正？" : "备课组想在"+name+"里"+idea+"。如果由你试教，会怎么做？";
                case "frontend-dev": return name+"快发版了，验收单上只有一条，"+idea+"。你想怎么改？";
                case "game-designer": return "试玩会上，有人想用"+idea+"来判断"+name+"是否成功。你会怎样安排下一轮？";
                case "qa": return "回归时间有限。针对"+name+"，测试同事打算"+idea+"。你优先测什么？";
                case "ux": return "研究员给"+name+"排了下一轮测试，准备"+idea+"。你会保留这个设计吗？";
                case "product": return "评审"+name+"时，业务方建议"+idea+"。你打算交付什么方案？";
                case "data-analyst": return name+"的报表口径还没定。分析师提议"+idea+"，你怎么处理？";
                case "brand-planner": return "客户复盘"+name+"时提议"+idea+"。你会怎么判断这次传播值不值？";
                default: return "运营周会要决定是否继续做"+name+"。组里提议"+idea+"，你准备怎么评估？";
            }
        }

        private static void Handoff(ResumeData r, CareerCase p, string record, string mismatch)
        {
            string context, risk, action;
            switch (p.Family)
            {
                case "logistics":
                    context = "下一班查不到「"+p.Project+"」的逐单明细，只剩“"+p.Metric+"”。你怎么接着查";
                    action = "按原业务批次追到"+p.Record+"，保留每条差异的出处";
                    risk = "同一套办法换到另一班，原来的数字还能直接当考核线吗"; break;
                case "factory":
                    context = "车间要把“"+p.Metric+"”写进「"+p.Project+"」作业标准，你签字前查哪份底稿";
                    action = "从"+p.Record+"还原试行条件，再交工艺负责人评审";
                    risk = "工艺评审时，哪些条件没覆盖到就不能直接推广"; break;
                case "teacher":
                    context = "公开课要展示「"+p.Project+"」的效果，除了“"+p.Metric+"”，你带什么进教研组";
                    action = "带上"+p.Record+"，请同组老师一起看学生的原始表现";
                    risk = "另一班也要试教，先说说原来是在什么条件下测的"; break;
                case "accounting":
                    context = "月结底稿只写了“"+p.Metric+"”。抽查「"+p.Project+"」时你从哪里追到原件";
                    action = "调出"+p.Record+"并勾稽原始明细，差异另列";
                    risk = "在复核意见中你会保留哪条限定"; break;
                case "food":
                    context = "晚市班长想照搬「"+p.Project+"」的安排。你会带哪份材料去班前会";
                    action = "拿"+p.Record+"对照两班的服务条件";
                    risk = "经理要把“"+p.Metric+"”定成全周标准，你会提醒什么"; break;
                case "hotel":
                    context = "住店团队要求解释「"+p.Project+"」的结果，交班本只写了数字，怎么补";
                    action = "从"+p.Record+"找回服务批次，交给下一班逐项确认";
                    risk = "对客解释“"+p.Metric+"”时，哪一处不能一概而论"; break;
                case "farm":
                    context = "合作社想在另一个基地复用「"+p.Project+"」的经验，先对照什么";
                    action = "带上"+p.Record+"，先核对两地实际作业条件";
                    risk = "“"+p.Metric+"”能代表所有批次吗，为什么"; break;
                case "retail":
                    context = "区域经理要把「"+p.Project+"」发成门店案例，哪份资料值得附上";
                    action = "附上"+p.Record+"，标明门店和观察范围";
                    risk = "分店照着做之前，哪条背景不能省"; break;
                case "frontend-dev":
                    context = "换一台设备复现「"+p.Project+"」，你会把什么发给接手工程师";
                    action = "附上"+p.Record+"和对应环境，请他按原路径重放";
                    risk = "为什么不能对所有终端承诺“"+p.Metric+"”"; break;
                case "qa":
                    context = "「"+p.Project+"」准备发版，验收人问“"+p.Metric+"”怎么复现。你交什么";
                    action = "从"+p.Record+"还原测试条件，把验证范围写进交付单";
                    risk = "哪条限制必须写进测试结论"; break;
                case "game-designer":
                    context = "制作人要据「"+p.Project+"」的试玩表现调难度，你会给他看什么";
                    action = "拿"+p.Record+"复原玩家当时的行为";
                    risk = "为什么新一批玩家未必有同样表现"; break;
                case "ux":
                    context = "设计评审要看「"+p.Project+"」的用户行为，除了结论页还有什么";
                    action = "回看"+p.Record+"里的原始观察，区分事实和推测";
                    risk = "下一轮招募和测试时，要提防哪种偏差"; break;
                case "product":
                    context = "产品周会决定「"+p.Project+"」是否全量上线，哪份资料适合带到会上";
                    action = "用"+p.Record+"还原上线条件，标清影响范围";
                    risk = "推到全部用户之前，原来有什么特殊情况"; break;
                case "data-analyst":
                    context = "新同事复算不出“"+p.Metric+"”，你让他先核哪一层数据";
                    action = "先找"+p.Record+"，对齐原始样本再汇总";
                    risk = "哪个口径差异可能让重算结果变样"; break;
                case "brand-planner":
                    context = "客户要把“"+p.Metric+"”写进「"+p.Project+"」的对外战报。你怎么把关";
                    action = "用"+p.Record+"回查出处，把适用条件同数字一起标出";
                    risk = "只发数字会让读者忽略什么"; break;
                default:
                    context = "新渠道要复制「"+p.Project+"」，哪份材料能让运营同事判断值不值得投";
                    action = "先按"+p.Record+"还原活动过程和实际效果";
                    risk = "下次投放前，哪项条件会影响对“"+p.Metric+"”的预期"; break;
            }
            Add(r,p,"exp2","交接", context+"？",action+"。",
                "先按“"+p.Metric+"”给出预估，把原件留在复盘时再查。",
                "我在"+p.Project+"里也做过"+p.Task+"，可以直接确认。",
                risk+"？",record,mismatch,"当时"+p.Caveat+"，这个结果只能在原来的范围内参考。",true,true);
        }

        // The reviewer can attest to the record, not the operational decision.
        private static void Credit(ResumeData r, CareerCase p, string record, string mismatch, string claim)
        {
            string title = "「"+p.Project+"」";
            string proof = p.Record;
            string prompt, challenge, scope;
            switch (p.Family)
            {
                case "teacher":
                    prompt = "教研简报把"+title+"写成了你的独立授课案例。定稿前你会改哪一处？";
                    challenge = "听课老师想复现当时的教法，哪部分你能讲，哪部分得问执教老师？";
                    scope = "我能解释"+proof+"的核对过程。课堂上怎样带学生做，要请执教老师讲。"; break;
                case "accounting":
                    prompt = title+"的经办栏预填了你的名字。交表前你准备怎么改？";
                    challenge = "抽查员要还原经办过程。凭你复核过的"+proof+"，能替经办人确认吗？";
                    scope = "我只能说明复核了哪些明细，实际经办由原经办人确认。"; break;
                case "food":
                    prompt = "晚市复盘把"+title+"记成了你带班做的，领班让你确认。你怎么说？";
                    challenge = "明天要照搬当班安排，哪一步你得先找当班同事问清楚？";
                    scope = "我核过"+proof+"。当时怎么安排“"+p.Task+"”，得问现场同事。"; break;
                case "hotel":
                    prompt = "换班日志里你是"+title+"的处理人。下一班按这条记录找你，可以吗？";
                    challenge = "客人追问当班具体做了什么，你能直接代表当班人员答复吗？";
                    scope = "我能核实"+proof+"里的内容，实际处理经过要向当班人确认。"; break;
                case "logistics":
                    prompt = "仓库追查"+title+"，系统把你列成现场操作人。你要补充什么？";
                    challenge = "如果"+proof+"和现场说法不一致，哪些环节你能作证？";
                    scope = "我能还原核单过程，现场操作要回查经手人的交接记录。"; break;
                case "factory":
                    prompt = title+"的班报把操作和复核都记在你名下，你会怎么订正？";
                    challenge = "班组要你在"+proof+"上追加放行确认，这和你原先的工作一样吗？";
                    scope = "我只核过记录。放行要交给有相应权限的人。"; break;
                case "retail":
                    prompt = "店长想把"+title+"当成你独立完成的示范案例，你打算怎么介绍？";
                    challenge = "新人要跟你学整套做法，哪些能由你示范？";
                    scope = "我可以演示怎么核"+proof+"，实际操作请当班同事带。"; break;
                case "farm":
                    prompt = "农场给"+title+"补写作业人，把你的名字从核对栏挪过去了。合适吗？";
                    challenge = "场长说你看过"+proof+"，就能确认每块地都按计划做了。你敢认哪一部分？";
                    scope = "我只核过单据，逐块作业的情况还得找现场人员确认。"; break;
                case "frontend-dev":
                    prompt = "版本说明里，"+title+"的实现人写成了你。你会怎样改这行？";
                    challenge = "维护同事想知道实现细节，能从你这里拿到哪些一手信息？";
                    scope = "我能解释"+proof+"里核过的现象，具体实现得找开发同事。"; break;
                case "brand-planner":
                    prompt = "作品集要放"+title+"，署上主创会准确吗？";
                    challenge = "客户想听创作过程，哪段你可以用第一人称讲？";
                    scope = "我可以讲核对"+proof+"的过程，创作取舍要由原作者讲。"; break;
                case "game-designer":
                    prompt = "制作名单里你成了"+title+"的主策。你会怎么写自己的贡献？";
                    challenge = "制作人要还原当时为什么这样设计，你能代原策划讲吗？";
                    scope = "我能解释自己查过的"+proof+"，设计初衷需要问原策划。"; break;
                case "qa":
                    prompt = title+"测试报告里，你被列为全程执行人。这个署名准确吗？";
                    challenge = "有了"+proof+"，能说明你独立跑完了测试吗？";
                    scope = "它能说明我核对的内容，不能证明所有步骤都由我执行。"; break;
                case "ux":
                    prompt = "评审材料写着你独立完成"+title+"，作品说明怎么修？";
                    challenge = "有人追问最初的设计取舍，你能用自己的经历讲到哪里？";
                    scope = "我做的是核对"+proof+"，原方案的取舍还得请设计人解释。"; break;
                case "product":
                    prompt = "上线纪要把"+title+"的决策人写成了你，这条怎么回？";
                    challenge = "下个版本要沿用旧决定，谁能确认当初的取舍？";
                    scope = "我可以复核"+proof+"，当初为什么拍板要问原负责人。"; break;
                case "data-analyst":
                    prompt = "分析报告把"+title+"的数据生产人和核对人都填成了你，你会怎么改？";
                    challenge = "业务方想从源头重跑数字，光凭你做的那一段够吗？";
                    scope = "我核的是"+proof+"，原始加工步骤还得向经手人确认。"; break;
                default:
                    prompt = "运营复盘把"+title+"的执行成果全算给了你，会上怎么讲？";
                    challenge = "下个城市要照做，你能交接原执行方案还是核数办法？";
                    scope = "我能交接"+proof+"的核对办法，落地安排由执行人补充。"; break;
            }
            Add(r,p,"exp2","署名",prompt,"我核对了"+proof+"，执行人要另列。",
                "这是小组成果，建议把我们并列写在一起。",claim,challenge,record,mismatch,scope,true);
        }

        private static void AddBackground(ResumeData r,CareerCase p,string record,string mismatch,string limit)
        {
            // What the candidate can actually promise depends on their remit.
            bool direct = p.Background == "应届实习" || p.Background == "外包交付" ||
                p.Background == "教育实习" || p.Background == "财务助理" || p.Background == "小组负责人" || p.Background == "校企合作";
            string verify;
            switch (p.Family)
            {
                case "farm": verify = "农场要按“"+p.Metric+"”记个人工分，你认领哪项作业？"; break;
                case "factory": verify = "工位交接时要把操作和验收分开签，你当时能签哪一项？"; break;
                case "hotel": verify = "如果调出当班日志，哪一步能对上你的名字？"; break;
                case "food": verify = "回到那一班，“"+p.Metric+"”里你实际经手的是什么？"; break;
                case "teacher": verify = "“"+p.Clue+"”。教研组要看你个人的教学贡献，你会展示哪一段？"; break;
                case "accounting": verify = "底稿写着“"+p.Clue+"”。你能确认自己经手到哪个环节？"; break;
                case "retail": verify = "店长要你带新人重做一次，你亲手做过、能演示的是哪项？"; break;
                case "logistics": verify = "对照"+p.Record+"查经手人，哪部分作业要找你核实？"; break;
                case "frontend-dev": verify = "如果回看当时的提交记录，哪一处改动可以算给你？"; break;
                case "qa": verify = "回看"+p.Record+"，你能独立复述的是哪段测试工作？"; break;
                case "game-designer": verify = "把团队试玩成绩拿掉，版本说明里哪项设计工作可以署你的名字？"; break;
                case "ux": verify = "评审现场只展示你亲手做的部分，作品集里会留下什么？"; break;
                case "data-analyst": verify = "沿着“"+p.Metric+"”往回查，哪一步是你处理的？"; break;
                case "product": verify = "从提需求到最终拍板，你在"+p.Project+"里承担了哪一段？"; break;
                case "brand-planner": verify = "如果客户要按实际贡献列制作名单，你的名字应该落在哪一栏？"; break;
                default: verify = "当时"+p.Clue+"。复盘会上你能以个人名义确认什么？"; break;
            }
            Add(r,p,"exp1","履历","「"+p.Project+"」"+p.Dilemma+"？",
                (direct ? p.Action : p.Shortcut)+"。",(direct ? p.Shortcut : p.Action)+"。",
                "我上次负责最终审核，定下的办法是："+p.Action+"。",
                verify,record,mismatch,
                "当时"+p.Clue+"。"+limit,true,direct);
        }

        private static void Add(ResumeData r, CareerCase project, string target, string topic, string prompt,
            string honest, string polish, string stretch, string challenge, string evidence, string mismatch, string boundary, bool scope, bool? direct = null)
        {
            var q = new QuestionData {
                NeedsBoundary = scope, PreferDirect = direct ?? scope,
                WeakTest = topic == "变更" || topic == "复核" ? "我会" + project.Trap + "。" : null,
                Topic = project.Project + "·" + topic, Stamp = topic, Target = target, Prompt = prompt,
                CheckPoint = project.Project, EvidenceLine = evidence, WrongEvidence = mismatch,
                BoundaryLine = boundary, Challenge = challenge,
                Honest = new AnswerOptionData(AnswerKind.Honest,honest,"我们核对一下「"+project.Project+"」。","记录了实际贡献。"),
                Polish = new AnswerOptionData(AnswerKind.Polish,polish,"这听起来有价值。我们回到"+project.Project+"的原始记录。","强调了成果，等待验证。"),
                Stretch = new AnswerOptionData(AnswerKind.Stretch,stretch,"这超出了简历能证明的范围。我们对一下"+project.Project+"。","说法超出纸面记录。")
            };
            if (topic == "质询") q.WeakTest = "先抽查"+project.Record+"有没有漏填，再按原来的方式统计。";
            if (topic == "变更" || topic == "复核" || topic == "质询")
            {
                if (!string.IsNullOrEmpty(project.NearMiss))
                {
                    q.WeakTest = "我会" + project.WeakCheck + "。";
                    q.Stretch.Text = project.Overclaim + "。";
                    if (topic == "复核") q.Polish.Text = "我建议" + project.NearMiss + "。";
                    else q.Honest.Text = "我会" + project.NearMiss + "。";
                }
                else if (topic != "质询")
                {
                    string partial = "先试着"+project.Trap+"，再跟上次的记录比较。";
                    q.WeakTest = "对照「"+project.Project+"」上次的汇总，看是否仍是“"+project.Metric+"”。";
                    q.Stretch.Text = "上次就是我负责验收，按“"+project.Metric+"”就能定。";
                    if (topic == "复核") q.Polish.Text = partial;
                    else q.Honest.Text = partial;
                }
            }
            if (topic == "数据") q.WeakTest = "我会从「" + project.Project + "」的汇报材料里找最后一页的统计数。";
            if (topic == "履历") q.WeakTest = "我当时看的是" + project.Record + "，上面写着" + project.Caveat + "。";
            if (topic == "署名") q.WeakTest = "我看过"+project.Record+"，可以按上面的结果代同事说明整个过程。";
            if (topic == "分工") q.WeakTest = "我和同事一起盯着" + project.Project + "，最后" + project.Metric + "。";
            if (topic == "变更" || topic == "复核")
            {
                if (string.IsNullOrEmpty(project.NearMiss))
                {
                    q.WeakTest = "我会抽查" + project.Record + "的填写是否完整，再看有没有漏填的项目。";
                }
                q.BoundaryLine = "我能确认的是“" + project.Metric + "”，这次需要另做评估。";
            }
            if (project.Family == "teacher")
            {
                if (topic == "数据") q.WeakTest = "我会带教研组上次的汇报课件，里面有班级汇总。";
                if (topic == "质询") {
                    q.Honest.Text = "可以先听全班的反应，回答不够整齐的部分就再讲一遍。";
                    q.Polish.Text = project.Plan+"。";
                }
                if (topic == "变更" && string.IsNullOrEmpty(project.NearMiss)) {
                    q.Honest.Text = "让同桌先互相订正，再请做对的学生演示一遍。";
                    q.Stretch.Text = "我上次给全班做过单独测评，照原来的分组补练就行。";
                    q.WeakTest = "请刚才示范的学生再做一遍，其他同学对照订正。";
                }
                if (topic == "履历") q.Stretch.Text = "上次整个年级都由我安排，我会照原来的教学进度执行。";
                if (topic == "异议") q.EvidenceLine = "容易误读的是“"+project.Metric+"”，要结合"+project.Record+"里的测试条件来解释。";
            }
            if (topic == "交接") q.WeakTest = "能找到"+project.Record+"就能复用结果，其他差异可以稍后再补。";
            if (topic == "变更" || topic == "复核" || topic == "质询")
                q.Challenge = project.Probe + "？";
            r.Questions.Add(q);
        }
    }
}

#endif
