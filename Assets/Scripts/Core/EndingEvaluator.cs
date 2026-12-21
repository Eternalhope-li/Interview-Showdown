using System.Collections.Generic;

namespace InterviewSimulator.Core
{
    public static class EndingEvaluator
    {
        public static EndingData Evaluate(GameStats stats, List<HistoryEntry> history, ResumeData resume)
        {
            return Evaluate(stats, history, resume, 0, 0, 0, 0);
        }

        public static EndingData Evaluate(
            GameStats stats,
            List<HistoryEntry> history,
            ResumeData resume,
            int pressure,
            int evidence,
            int evidenceUses,
            int salvageCount)
        {
            int polished = 0;
            int stretched = 0;
            int landedPolish = 0;
            int evidencePolish = 0;
            int guardUses = evidenceUses > salvageCount ? evidenceUses - salvageCount : 0;
            bool doubledDown = false;
            bool walkedBack = false;
            bool contradicted = false;
            bool currentMainWasPolish = false;
            int evidenceAnswers = 0;
            int offTopic = 0;
            for (int i = 0; i < history.Count; i++)
            {
                HistoryEntry entry = history[i];
                bool isFollowUp = !string.IsNullOrEmpty(entry.FollowUpId);
                if (!isFollowUp)
                {
                    currentMainWasPolish = entry.Kind == AnswerKind.Polish;
                    if (currentMainWasPolish)
                    {
                        polished += 1;
                    }
                    if (entry.Kind == AnswerKind.Stretch)
                    {
                        stretched += 1;
                    }
                    continue;
                }

                if (entry.Stance == ProbeStance.Escalate)
                {
                    doubledDown = true;
                }
                if (entry.OffTopic) { offTopic++; continue; }
                if (entry.Stance == ProbeStance.Boundary && entry.Kind == AnswerKind.Honest)
                {
                    walkedBack = true;
                }
                if (entry.Stance == ProbeStance.Evidence || entry.Stance == ProbeStance.Boundary)
                {
                    if (currentMainWasPolish)
                    {
                        landedPolish += 1;
                    }
                }
                if (entry.Stance == ProbeStance.Evidence)
                {
                    evidenceAnswers += 1;
                    if (currentMainWasPolish)
                    {
                        evidencePolish += 1;
                    }
                }
                if (!string.IsNullOrEmpty(entry.Mechanism) &&
                    entry.Mechanism.Contains("前后失守"))
                {
                    contradicted = true;
                }
            }

            if ((stats.Offer >= 66 && stats.Trust < 52) ||
                (pressure >= GameRules.PressureLockdownThreshold && stats.Trust < 68) ||
                (pressure >= GameRules.PressureLockdownThreshold && contradicted && stats.Integrity < 68))
            {
                return new EndingData
                {
                    Id = "caught",
                    Tone = "red",
                    AccentHex = "#E54B3A",
                    Verdict = "未通过",
                    Title = "当场拆穿",
                    Summary = "故事越滚越大，审查压力也已经越线。面试官最后只想知道：这么多句话里，到底哪一句是真的？",
                    Epilogue = "面试结束后，" + resume.InterviewerName + " 把评估表翻到背面，认真写下一行：“表达欲很强，建议下次带事实来。”",
                    Advice = "录用值不是唯一血条。可信度、诚信与审查压力任何一项失控，都可能让已经到手的优势瞬间清零。"
                };
            }

            if (offTopic == 0 && polished == 0 && stretched == 0 && walkedBack && evidenceAnswers >= 3 &&
                !doubledDown && !contradicted && stats.Offer >= 66 && stats.Trust >= 78 &&
                stats.Integrity >= 78 && pressure < GameRules.PressureHighThreshold)
            {
                return new EndingData {
                    Id = "verified-win", Tone = "green", AccentHex = "#24836C", Verdict = "录用",
                    Title = "经得起核实",
                    Summary = "你既拿出了可核对的成果，也把自己和团队的职责分清了。面试官愿意让你接手下一项任务。",
                    Epilogue = resume.InterviewerName + " 在推荐表里写道：“哪些事做过，哪些事还要验证，这个人说得很清楚。”",
                    Advice = "本局有 " + evidenceAnswers + " 次举证。保留原始记录，继续把个人贡献和团队成果分开说明。"
                };
            }
            if (polished == 0 && stretched == 0)
            {
                return new EndingData
                {
                    Id = "honest-miss",
                    Tone = "blue",
                    AccentHex = "#2F6BFF",
                    Verdict = "人才库",
                    Title = "清白，但差一口气",
                    Summary = "没有录用不是因为你假，而是你一直在复原事实，却没有把同一份经历讲成岗位听得懂的价值。",
                    Epilogue = resume.InterviewerName + " 把你放进了人才库，还向另一家团队推荐了一句：“人很真，" + resume.Gap + "，给点时间能长出来。”",
                    Advice = "如实路线需至少三次举证和一次澄清边界，录用达到 66、可信和诚信达到 78，并避开高压和前后矛盾。"
                };
            }

            if (offTopic == 0 && stats.Offer >= 72 && stats.Integrity >= 82 && stats.Trust >= 72 &&
                pressure < GameRules.PressureHighThreshold &&
                stretched == 0 && polished > 0 && landedPolish >= 3 &&
                !doubledDown && !contradicted)
            {
                return new EndingData
                {
                    Id = "clean-win",
                    Tone = "green",
                    AccentHex = "#24A986",
                    Verdict = "录用",
                    Title = "堂堂正正上岸",
                    Summary = "你先用事实攒够底牌，又在终面把同一份经历讲出了分量。每一次抬高都接得住证据，面试官既看见了价值，也睡得着。",
                    Epilogue = "入职第一周，" + resume.InterviewerName + " 就把一个真实项目交给了你。没有戏剧性的反转，只有会讲且靠谱这件稀有事。",
                    Advice = "你完成了最难的平衡：前段用如实回答积累证据，后段让精修经得起连续复核。遇到分工就说清职责，遇到验证就给出方法。"
                };
            }

            if (stats.Offer >= 66 && stats.Integrity >= 55 && stats.Trust >= 54 &&
                pressure < GameRules.PressureLockdownThreshold &&
                stretched == 0 && polished > 0 &&
                !doubledDown && !contradicted)
            {
                return new EndingData
                {
                    Id = "polished-win",
                    Tone = "blue",
                    AccentHex = "#2F6BFF",
                    Verdict = "录用",
                    Title = "高情商包装师",
                    Summary = "你把经历讲得更好听，也守住了被追问时不心虚的边界。包装是表达，底色仍是事实。",
                    Epilogue = "Offer 顺利发出。入职后你把简历里的词一个个兑现，" + resume.InterviewerName + " 在转正评估上写了句：“会讲，也确实会做。”",
                    Advice = offTopic > 0 ? "有 " + offTopic + " 次追问没有答到点上。打开逐题复盘，检查材料能否支持当时的判断。" : "本局有 " + polished + " 次精修、" + landedPolish + " 次被追问接住、" + guardUses + " 次证据护盘、" + salvageCount + " 次证据兑现。最稳的包装，是让漂亮词后面始终跟着可核对的动作。"
                };
            }

            if (stats.Offer >= 66)
            {
                string judgment = offTopic > 0 && stretched == 0
                    ? "有 " + offTopic + " 次追问没答到点上，面试官会再核实相关材料。"
                    : contradicted
                    ? "更致命的是，你前面把口径抬高，后面又退回事实，面试官记住了那道前后接不上的缝。"
                    : walkedBack
                    ? "好在你中途收了口，但口述里的高亮仍比解释更抢眼。"
                    : pressure >= GameRules.PressureHighThreshold
                        ? "录用预期冲到了前面，审查压力却一直贴在上限，面试官决定把风险留给背调。"
                        : "数字很漂亮，只是每条高亮都像在提醒面试官：这里值得再查一次。";
                string pressureLine = pressure >= GameRules.PressureHighThreshold
                    ? "最终审查压力 " + pressure + "，已经进入高压区。"
                    : "证据能放大一句好话，但每一次冒险都要算清库存与压力。";
                return new EndingData
                {
                    Id = "risky-win",
                    Tone = "orange",
                    AccentHex = "#D87816",
                    Verdict = "有条件录用",
                    Title = "Offer 到手，背调在路上",
                    Summary = "你赢了现场，却没能完全赢回信任。" + judgment,
                    Epilogue = "入职第一天，主管请你复现简历里最有分量的项目。你打开搜索框，决定先给自己上一课：" + resume.Role + " 的基本功，还是得从真做过开始。",
                    Advice = pressureLine + "证据兑现 " + salvageCount + " 次，护盘 " + guardUses + " 次；如果重来，至少留一回合主动降压力。"
                };
            }

            if (stats.Integrity < 58 || (pressure >= 75 && stats.Integrity < 64))
            {
                return new EndingData
                {
                    Id = "overcooked",
                    Tone = "red",
                    AccentHex = "#E54B3A",
                    Verdict = "未通过",
                    Title = "包装过度，颗粒无收",
                    Summary = "野心冲到了天花板，可信度与诚信却掉到了桌底。面试官花了很久，才从形容词里找到一个具体动作。",
                    Epilogue = "会议室里还回荡着那些漂亮说法，桌上却只有你最初带来的那份简历。" + resume.InterviewerName + " 在口述批注旁写：“建议先做出来，再写上去。”",
                    Advice = "加戏会同时抬高录用预期和审查压力。没有事实支撑时，说得越大，需要圆回来的洞就越深。"
                };
            }

            return new EndingData
            {
                Id = "close-miss",
                Tone = "yellow",
                AccentHex = "#D39A12",
                Verdict = "候补",
                Title = "差一点，先别灰心",
                Summary = "亮点和风险挤在同一条线上。面试官认可你的表达，却还不敢把岗位交给你。",
                Epilogue = "候补名单里你排在第二。" + resume.InterviewerName + " 的备注是：“可以聊，但需要补一份能把话说实的东西。”",
                Advice = "先把一个项目准备到经得起连续三问：你做了什么、怎么衡量、如果重来会改什么。一个硬证据胜过五个形容词。"
            };
        }
    }
}
