using System;
using System.Collections.Generic;

namespace InterviewSimulator.Core
{
    public sealed class ContentValidationResult
    {
        private readonly List<string> errors = new List<string>();

        public IReadOnlyList<string> Errors
        {
            get { return errors; }
        }

        public bool IsValid
        {
            get { return errors.Count == 0; }
        }

        internal void Add(string error)
        {
            errors.Add(error);
        }

        public string ToErrorText()
        {
            return string.Join(Environment.NewLine, errors.ToArray());
        }
    }

    public static class ContentValidator
    {
        private const int ProductionResumeCount = JobCatalog.TrackCount * 9;
        private const int ProductionQuestionsPerResume = 12;

        public static ContentValidationResult ValidateProductionContent(IReadOnlyList<ResumeData> resumes)
        {
            return Validate(resumes, ProductionResumeCount, ProductionQuestionsPerResume);
        }

        public static ContentValidationResult Validate(
            IReadOnlyList<ResumeData> resumes,
            int expectedResumeCount,
            int expectedQuestionsPerResume)
        {
            ContentValidationResult result = new ContentValidationResult();
            if (resumes == null)
            {
                result.Add("简历集合为空。");
                return result;
            }
            if (expectedResumeCount > 0 && resumes.Count != expectedResumeCount)
            {
                result.Add("简历数量为 " + resumes.Count + "，预期为 " + expectedResumeCount + "。");
            }

            HashSet<string> resumeIds = new HashSet<string>(StringComparer.Ordinal);
            for (int resumeIndex = 0; resumeIndex < resumes.Count; resumeIndex++)
            {
                ResumeData resume = resumes[resumeIndex];
                string prefix = "简历 [" + resumeIndex + "]";
                if (resume == null)
                {
                    result.Add(prefix + " 为空引用。");
                    continue;
                }
                prefix = "简历 [" + (string.IsNullOrWhiteSpace(resume.Id) ? resumeIndex.ToString() : resume.Id) + "]";
                RequireText(result, prefix + ".Id", resume.Id);
                if (!string.IsNullOrWhiteSpace(resume.Id) && !resumeIds.Add(resume.Id))
                {
                    result.Add(prefix + " 使用了重复 Id：" + resume.Id + "。");
                }
                RequireText(result, prefix + ".Role", resume.Role);
                RequireText(result, prefix + ".Company", resume.Company);
                RequireText(result, prefix + ".Candidate", resume.Candidate);
                RequireText(result, prefix + ".Summary", resume.Summary);
                RequireText(result, prefix + ".Gap", resume.Gap);
                RequireResourceName(result, prefix + ".CandidatePortrait", resume.CandidatePortrait);
                RequireResourceName(result, prefix + ".InterviewerPortrait", resume.InterviewerPortrait);
                RequireText(result, prefix + ".InterviewerName", resume.InterviewerName);
                RequireText(result, prefix + ".InterviewerTitle", resume.InterviewerTitle);
                RequireHexColor(result, prefix + ".AccentHex", resume.AccentHex);

                if (resume.Age < 18 || resume.Age > 70)
                {
                    result.Add(prefix + ".Age 超出合理范围： " + resume.Age + "。");
                }
                if (resume.Skills == null || resume.Skills.Count == 0)
                {
                    result.Add(prefix + ".Skills 不能为空。");
                }
                else
                {
                    for (int skillIndex = 0; skillIndex < resume.Skills.Count; skillIndex++)
                    {
                        RequireText(result, prefix + ".Skills[" + skillIndex + "]", resume.Skills[skillIndex]);
                    }
                }

                HashSet<string> originalIds = ValidateOriginal(result, prefix, resume.Original);
                ValidateQuestions(
                    result,
                    prefix,
                    resume.Questions,
                    expectedQuestionsPerResume,
                    originalIds);
            }
            return result;
        }

        private static HashSet<string> ValidateOriginal(
            ContentValidationResult result,
            string prefix,
            List<ResumeEntryData> original)
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            if (original == null || original.Count < 4)
            {
                result.Add(prefix + ".Original 至少需要 4 条纸面经历。");
                return ids;
            }
            for (int i = 0; i < original.Count; i++)
            {
                ResumeEntryData entry = original[i];
                string entryPrefix = prefix + ".Original[" + i + "]";
                if (entry == null)
                {
                    result.Add(entryPrefix + " 为空引用。");
                    continue;
                }
                RequireText(result, entryPrefix + ".Id", entry.Id);
                if (!string.IsNullOrWhiteSpace(entry.Id) && !ids.Add(entry.Id))
                {
                    result.Add(entryPrefix + " 使用了重复 Id：" + entry.Id + "。");
                }
                RequireText(result, entryPrefix + ".Label", entry.Label);
                RequireText(result, entryPrefix + ".Text", entry.Text);
            }
            return ids;
        }

        private static void ValidateQuestions(
            ContentValidationResult result,
            string resumePrefix,
            List<QuestionData> questions,
            int expectedCount,
            HashSet<string> originalIds)
        {
            if (questions == null)
            {
                result.Add(resumePrefix + ".Questions 为空引用。");
                return;
            }
            if (expectedCount > 0 && questions.Count != expectedCount)
            {
                result.Add(resumePrefix + ".Questions 数量为 " + questions.Count +
                           "，预期为 " + expectedCount + "。");
            }

            HashSet<string> topics = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < questions.Count; i++)
            {
                QuestionData question = questions[i];
                string prefix = resumePrefix + ".Questions[" + i + "]";
                if (question == null)
                {
                    result.Add(prefix + " 为空引用。");
                    continue;
                }
                RequireText(result, prefix + ".Topic", question.Topic);
                if (!string.IsNullOrWhiteSpace(question.Topic) && !topics.Add(question.Topic))
                {
                    result.Add(prefix + " 使用了重复 Topic：" + question.Topic + "。");
                }
                RequireText(result, prefix + ".Stamp", question.Stamp);
                RequireText(result, prefix + ".Prompt", question.Prompt);
                if (question.Target == null || !IsSupportedTarget(question.Target))
                {
                    result.Add(prefix + ".Target 不受支持：" + (question.Target ?? "<null>") + "。");
                }
                else if (question.Target.Length > 0 && !originalIds.Contains(question.Target))
                {
                    result.Add(prefix + ".Target 指向不存在的纸面经历：" + question.Target + "。");
                }

                ValidateOption(result, prefix + ".Honest", question.Honest, AnswerKind.Honest);
                ValidateOption(result, prefix + ".Polish", question.Polish, AnswerKind.Polish);
                ValidateOption(result, prefix + ".Stretch", question.Stretch, AnswerKind.Stretch);
            }
        }

        private static void ValidateOption(
            ContentValidationResult result,
            string prefix,
            AnswerOptionData option,
            AnswerKind expectedKind)
        {
            if (option == null)
            {
                result.Add(prefix + " 为空引用。");
                return;
            }
            if (option.Kind != expectedKind)
            {
                result.Add(prefix + ".Kind 为 " + option.Kind + "，预期为 " + expectedKind + "。");
            }
            RequireText(result, prefix + ".Text", option.Text);
            RequireText(result, prefix + ".Reply", option.Reply);
            RequireText(result, prefix + ".Feedback", option.Feedback);
        }

        private static bool IsSupportedTarget(string target)
        {
            return target == "" || target == "edu" || target == "exp1" ||
                   target == "exp2" || target == "skill";
        }

        private static void RequireText(ContentValidationResult result, string field, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                result.Add(field + " 不能为空。");
            }
        }

        private static void RequireResourceName(ContentValidationResult result, string field, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                result.Add(field + " 不能为空。");
                return;
            }
            if (value.IndexOf('/') >= 0 || value.IndexOf('\\') >= 0 ||
                value.IndexOf("..", StringComparison.Ordinal) >= 0)
            {
                result.Add(field + " 必须是 Resources 内的纯资源名：" + value + "。");
            }
        }

        private static void RequireHexColor(ContentValidationResult result, string field, string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value[0] != '#' || value.Length != 7)
            {
                result.Add(field + " 必须是 #RRGGBB 格式。");
                return;
            }
            for (int i = 1; i < value.Length; i++)
            {
                char c = value[i];
                bool digit = c >= '0' && c <= '9';
                bool lower = c >= 'a' && c <= 'f';
                bool upper = c >= 'A' && c <= 'F';
                if (!digit && !lower && !upper)
                {
                    result.Add(field + " 必须是 #RRGGBB 格式。");
                    return;
                }
            }
        }
    }
}
