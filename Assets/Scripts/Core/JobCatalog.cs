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
        public const int TrackCount = 16;
        public const int JobsPerTrack = 12;
        public const int TotalJobs = TrackCount * JobsPerTrack;

        private static readonly string[] TrackTitles =
        {
            "增长与运营",
            "前端与体验",
            "品牌与内容",
            "数据与商业",
            "游戏设计",
            "产品与策略",
            "测试与质量",
            "用户体验",
            "教师与教育",
            "会计与财务",
            "餐饮与门店", "酒店与住宿", "物流与仓储", "制造与生产", "零售与商超", "农业与种植"
        };

        private static readonly string[] ResumeIds =
        {
            "coffee-growth",
            "frontend-dev",
            "brand-planner",
            "data-analyst",
            "game-designer",
            "product",
            "qa",
            "ux",
            "teacher",
            "accounting",
            "food", "hotel", "logistics", "factory", "retail", "farm"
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
            },
            {
                "产品经理",
                "产品助理",
                "B端产品经理",
                "C端产品经理",
                "平台产品经理",
                "工具产品经理",
                "产品策划",
                "商业产品经理",
                "产品分析师",
                "SaaS产品经理",
                "交易产品经理",
                "产品规划师"
            },
            {
                "测试工程师",
                "软件测试",
                "功能测试",
                "接口测试",
                "自动化测试",
                "移动测试",
                "测试开发",
                "质量工程师",
                "支付测试",
                "电商测试",
                "客户端测试",
                "测试分析师"
            },
            {
                "交互设计师",
                "UX设计师",
                "UI设计师",
                "用户研究员",
                "体验设计师",
                "服务设计师",
                "移动端设计师",
                "设计系统专员",
                "信息架构师",
                "可用性研究员",
                "产品设计师",
                "原型设计师"
            },
            {
                "教师","小学教师","语文教师","数学教师","英语教师","科学教师",
                "班主任","助教","阅读指导教师","教研员","课程教师","社团指导教师"
            },
            {
                "会计","出纳","往来会计","费用会计","总账会计","财务助理",
                "成本会计","应收会计","应付会计","预算专员","资产会计","薪酬会计"
            },
            { "餐饮店长", "值班经理", "前厅主管", "排队专员", "餐厅领班", "外卖主管", "配餐员", "传菜主管", "备餐组长", "餐饮督导", "点餐员", "菜单专员" },
            { "酒店管家", "前台接待", "预订专员", "礼宾员", "客房主管", "楼层领班", "布草管理员", "宾客关系专员", "会务管家", "收益助理", "夜审员", "酒店值班经理" },
            { "物流专员", "收货员", "入库员", "库位管理员", "拣货员", "复核员", "包装员", "运输调度", "配送专员", "逆向物流专员", "仓库主管", "库存专员" },
            { "生产主管", "生产计划员", "物料员", "工序协调员", "装配员", "首件检验员", "质检员", "设备统计员", "工艺助理", "精益专员", "生产文员", "车间领班" },
            { "零售店长", "导购员", "陈列师", "理货员", "补货员", "收银员", "会员专员", "售后专员", "盘点员", "采购助理", "门店督导", "柜组主管" },
            { "农场管理员", "育苗员", "种植技术员", "灌溉管理员", "农情观察员", "田间记录员", "采收主管", "分级员", "农产品品控员", "农场调度员", "农事专员", "温室管理员" }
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
