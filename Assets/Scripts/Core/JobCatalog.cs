using System;
using System.Collections.Generic;

namespace InterviewSimulator.Core
{
    public sealed class JobDefinition
    {
        public string Title { get; private set; }
        public string Track { get; private set; }
        public string ResumeId { get; private set; }

        public JobDefinition(string title, string track, string resumeId)
        {
            Title = title;
            Track = track;
            ResumeId = resumeId;
        }
    }

    public static class JobCatalog
    {
        public const int TrackCount = 5;
        public const int JobsPerTrack = 12;
        public const int TotalJobs = TrackCount * JobsPerTrack;

        private static readonly string[] TrackTitles =
        {
            "增长与运营",
            "前端与体验",
            "品牌与内容",
            "数据与商业",
            "游戏设计"
        };

        private static readonly string[] ResumeIds =
        {
            "coffee-growth",
            "frontend-dev",
            "brand-planner",
            "data-analyst",
            "game-designer"
        };

        private static readonly string[,] Titles =
        {
            {
                "增长运营",
                "用户运营",
                "活动运营",
                "内容运营",
                "商业化运营",
                "渠道运营",
                "社群运营",
                "产品运营",
                "新媒体运营",
                "电商运营",
                "直播运营",
                "私域运营"
            },
            {
                "前端开发",
                "Web前端工程师",
                "小程序开发工程师",
                "可视化前端工程师",
                "交互前端工程师",
                "前端架构助理",
                "移动端H5工程师",
                "低代码前端工程师",
                "数据可视化工程师",
                "大屏前端工程师",
                "跨端应用工程师",
                "前端工程化工程师"
            },
            {
                "品牌策划",
                "整合营销策划",
                "内容营销策划",
                "社媒策划",
                "活动策划",
                "创意策划",
                "文案策划",
                "广告策划",
                "品牌公关",
                "新媒体策划",
                "电商营销策划",
                "品牌传播专员"
            },
            {
                "数据分析师",
                "商业分析师",
                "BI分析师",
                "用户研究分析师",
                "运营数据分析师",
                "市场分析师",
                "产品数据分析师",
                "增长分析师",
                "电商数据分析师",
                "财务数据分析师",
                "风控数据分析师",
                "数据运营专员"
            },
            {
                "游戏策划",
                "系统策划",
                "玩法策划",
                "关卡策划",
                "数值策划",
                "剧情策划",
                "战斗策划",
                "任务策划",
                "世界观策划",
                "商业化策划",
                "游戏活动策划",
                "资源策划"
            }
        };

        private static readonly JobDefinition[] AllJobs = BuildCatalog();

        public static IReadOnlyList<JobDefinition> All
        {
            get { return AllJobs; }
        }

        public static string GetTrackTitle(int trackIndex)
        {
            if (trackIndex < 0 || trackIndex >= TrackCount)
            {
                throw new ArgumentOutOfRangeException("trackIndex");
            }
            return TrackTitles[trackIndex];
        }

        public static JobDefinition Get(int trackIndex, int jobIndex)
        {
            if (trackIndex < 0 || trackIndex >= TrackCount)
            {
                throw new ArgumentOutOfRangeException("trackIndex");
            }
            if (jobIndex < 0 || jobIndex >= JobsPerTrack)
            {
                throw new ArgumentOutOfRangeException("jobIndex");
            }
            return AllJobs[trackIndex * JobsPerTrack + jobIndex];
        }

        public static JobDefinition GetBySlot(int slot)
        {
            int normalized = PositiveMod(slot, TotalJobs);
            int track = normalized % TrackCount;
            int job = normalized / TrackCount;
            return Get(track, job);
        }

        public static JobDefinition GetForLevel(int zeroBasedIndex)
        {
            if (zeroBasedIndex < 0)
            {
                throw new ArgumentOutOfRangeException("zeroBasedIndex");
            }
            int cycle = zeroBasedIndex / TotalJobs;
            int slot = zeroBasedIndex % TotalJobs;
            int track = slot % TrackCount;
            int job = (slot / TrackCount + cycle + cycle * track) % JobsPerTrack;
            return Get(track, job);
        }

        public static JobDefinition Find(string title)
        {
            if (string.IsNullOrEmpty(title))
            {
                return null;
            }
            for (int i = 0; i < AllJobs.Length; i++)
            {
                if (string.Equals(AllJobs[i].Title, title, StringComparison.Ordinal))
                {
                    return AllJobs[i];
                }
            }
            return null;
        }

        private static JobDefinition[] BuildCatalog()
        {
            JobDefinition[] jobs = new JobDefinition[TotalJobs];
            for (int track = 0; track < TrackCount; track++)
            {
                for (int job = 0; job < JobsPerTrack; job++)
                {
                    jobs[track * JobsPerTrack + job] =
                        new JobDefinition(Titles[track, job], TrackTitles[track], ResumeIds[track]);
                }
            }
            return jobs;
        }

        private static int PositiveMod(int value, int divisor)
        {
            int result = value % divisor;
            return result < 0 ? result + divisor : result;
        }
    }
}
