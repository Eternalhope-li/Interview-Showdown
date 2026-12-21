using System;
using System.Collections.Generic;
using InterviewSimulator.Core;
using Newtonsoft.Json;
using UnityEngine;

namespace InterviewSimulator.UI
{
    [Serializable]
    public sealed class ResumeCollection
    {
        public ResumeData[] Items;
        public Dictionary<string, JobDrill[]> Drills;
    }

    public static class ResumeLibrary
    {
        private static List<ResumeData> cached;
        private static Dictionary<string, JobDrill[]> drills;

        public static IReadOnlyList<ResumeData> LoadAll()
        {
            if (cached != null)
            {
                return cached;
            }

#if UNITY_EDITOR
            ResumeData[] resumes = ReadSource();
            drills = ReadDrills();
#else
            TextAsset bundle = Resources.Load<TextAsset>("Protected/Interview");
            if (bundle == null) throw new InvalidOperationException("Missing interview content.");
            ResumeData[] resumes;
            try
            {
                var collection = JsonConvert.DeserializeObject<ResumeCollection>(ContentPack.Open(bundle.bytes));
                resumes = collection.Items;
                drills = collection.Drills;
            }
            finally { Resources.UnloadAsset(bundle); }
#endif
            ContentValidationResult validation = ContentValidator.ValidateProductionContent(resumes);
            if (!validation.IsValid)
            {
                throw new InvalidOperationException(
                    "Interview data failed content validation:" +
                    Environment.NewLine +
                    validation.ToErrorText());
            }

            cached = new List<ResumeData>(resumes);
            return cached;
        }

#if UNITY_EDITOR
        public static Dictionary<string, JobDrill[]> ReadDrills()
        {
            var bank = JsonConvert.DeserializeObject<Dictionary<string, JobDrill[]>>(
                System.IO.File.ReadAllText("Assets/InterviewContent/drills.json"));
            var unique = new HashSet<string>();
            int roles = 0;
            foreach (var job in JobCatalog.All)
            {
                roles++;
                JobDrill[] owned;
                if (!bank.TryGetValue(job.Title, out owned) || owned == null || owned.Length < 3)
                    throw new InvalidOperationException("Missing dedicated exercises: " + job.Title);
                foreach (var item in owned)
                    if (item == null || !item.Valid() || !unique.Add(item.Situation.Trim().TrimEnd('？','?')))
                        throw new InvalidOperationException("Incomplete or duplicate drill: " + job.Title);
            }
            if (roles != bank.Count) throw new InvalidOperationException("Unassigned exercises");
            return bank;
        }

        public static ResumeData[] ReadSource()
        {
            var originals = ParseResumes(System.IO.File.ReadAllText("Assets/InterviewContent/resumes.json"));
            var cases = JsonConvert.DeserializeObject<CareerCase[]>(System.IO.File.ReadAllText("Assets/InterviewContent/cases.json"));
            return ResumeCases.Expand(originals, cases);
        }
#endif

        private static ResumeData[] ParseResumes(string json)
        {
            try
            {
                ResumeCollection parsed =
                    JsonConvert.DeserializeObject<ResumeCollection>(json);
                if (parsed != null && parsed.Items != null && parsed.Items.Length > 0)
                {
                    return parsed.Items;
                }
            }
            catch (JsonException)
            {
                // Fall through to the Unity-compatible parsers below.
            }

            ResumeCollection collection = JsonUtility.FromJson<ResumeCollection>(json);
            if (collection != null && collection.Items != null && collection.Items.Length > 0)
            {
                return collection.Items;
            }

            // Some Player builds do not populate the wrapper type consistently.
            // Parse each entry directly as a ResumeData so the packaged JSON still works.
            List<ResumeData> fallback = new List<ResumeData>();
            int key = json.IndexOf("\"Items\"", StringComparison.Ordinal);
            if (key < 0)
            {
                return fallback.ToArray();
            }

            int cursor = key + "\"Items\"".Length;
            while (cursor < json.Length && char.IsWhiteSpace(json[cursor]))
            {
                cursor++;
            }
            if (cursor >= json.Length || json[cursor] != ':')
            {
                return fallback.ToArray();
            }
            cursor++;
            while (cursor < json.Length && char.IsWhiteSpace(json[cursor]))
            {
                cursor++;
            }
            if (cursor >= json.Length || json[cursor] != '[')
            {
                return fallback.ToArray();
            }
            cursor++;

            while (cursor < json.Length)
            {
                while (cursor < json.Length &&
                       (char.IsWhiteSpace(json[cursor]) || json[cursor] == ','))
                {
                    cursor++;
                }
                if (cursor >= json.Length || json[cursor] == ']')
                {
                    break;
                }
                if (json[cursor] != '{')
                {
                    return fallback.ToArray();
                }

                int itemStart = cursor;
                int objectDepth = 0;
                bool inString = false;
                bool escaped = false;
                for (; cursor < json.Length; cursor++)
                {
                    char current = json[cursor];
                    if (inString)
                    {
                        if (escaped)
                        {
                            escaped = false;
                        }
                        else if (current == '\\')
                        {
                            escaped = true;
                        }
                        else if (current == '"')
                        {
                            inString = false;
                        }
                        continue;
                    }

                    if (current == '"')
                    {
                        inString = true;
                    }
                    else if (current == '{')
                    {
                        objectDepth++;
                    }
                    else if (current == '}')
                    {
                        objectDepth--;
                        if (objectDepth == 0)
                        {
                            cursor++;
                            string itemJson = json.Substring(itemStart, cursor - itemStart);
                            ResumeData resume = JsonUtility.FromJson<ResumeData>(itemJson);
                            if (resume != null)
                            {
                                fallback.Add(resume);
                            }
                            break;
                        }
                    }
                }
            }

            return fallback.ToArray();
        }

        public static ResumeData PickRandom(string previousId)
        {
            IReadOnlyList<ResumeData> resumes = LoadAll();
            if (resumes.Count == 1)
            {
                return resumes[0];
            }

            int index = UnityEngine.Random.Range(0, resumes.Count);
            ResumeData picked = resumes[index];
            if (picked.Id == previousId)
            {
                picked = resumes[(index + 1 + UnityEngine.Random.Range(0, resumes.Count - 1)) % resumes.Count];
            }
            return picked;
        }

        public static List<ResumeData> Family(string family)
        {
            var pool = new List<ResumeData>();
            foreach (var item in LoadAll())
                if (item.Family == family) pool.Add(item);
            return pool;
        }

        // Indices refer to the nine files of each industry, in content order.
        private static readonly string[] Specialties = {
            "* 368 125 268 47 15 38 347 68 247 5 378",
            "* 123 7 4 25 36 578 36 4 46 78 36",
            "* 124 38 16 24 135 38 14 37 68 56 127",
            "* 146 137 24 237 58 24 45 16 6 56 37",
            "* 238 124 16 237 5 67 15 58 23 347 28",
            "* 123 246 357 26 24 58 137 67 24 138 267",
            "* 147 357 18 47 16 47 56 238 23 47 58",
            "* 135 47 18 35 25 36 48 24 17 36 48",
            "* 046 1548 06 2 3 578 246 48 056 123 57",
            "* 04 35 2 035 024 15 3 5 7 6 8",
            "* 012 12 1 02 34 4 5 6 258 7 8",
            "* 0 1 2 34 45 5 6 7 8 8 036",
            "* 0 1 2 3 4 5 6 7 8 234 12",
            "* 0 1 2 3 4 5 6 7 8 016 23",
            "* 0 1 2 3 4 5 6 7 8 136 023",
            "* 0 1 2 3 4 5 6 7 018 145 8"
        };

        public static List<ResumeData> ForJob(string title)
        {
            for (int i=0; i<JobCatalog.TotalJobs; i++)
            {
                var job = JobCatalog.All[i];
                if (job.Title != title) continue;
                var all = Family(job.ResumeId);
                string filter = Specialties[i / JobCatalog.JobsPerTrack].Split(' ')[i % JobCatalog.JobsPerTrack];
                if (filter == "*") return all;
                var result = new List<ResumeData>();
                foreach (char index in filter) result.Add(all[index-'0']);
                return result;
            }
            throw new ArgumentException("Unknown job: " + title);
        }

        public static void TailorPaper(ResumeData resume, List<QuestionData> paper, int seed)
        {
            JobDrill[] drill;
            if (drills == null || !drills.TryGetValue(resume.Role, out drill))
                throw new InvalidOperationException("No role exercise for " + resume.Role);
            JobDrill.Insert(resume, paper, seed, drill);
        }

        public static ResumeData PickForJob(string resumeId, string jobTitle)
        {
            IReadOnlyList<ResumeData> resumes = LoadAll();
            ResumeData source = null;
            for (int i = 0; i < resumes.Count; i++)
            {
                if (string.Equals(resumes[i].Id, resumeId, StringComparison.Ordinal))
                {
                    source = resumes[i];
                    break;
                }
            }
            if (source == null)
            {
                throw new ArgumentException("Unknown resume: " + resumeId);
            }

            string appliedRole = string.IsNullOrEmpty(jobTitle) ? source.Role : jobTitle;
            return new ResumeData
            {
                Family = source.Family,
                Id = source.Id,
                Role = appliedRole,
                Company = source.Company,
                Candidate = source.Candidate,
                Age = source.Age,
                City = source.City,
                Education = source.Education,
                Summary = source.Summary,
                Gap = source.Gap,
                CandidatePortrait = source.CandidatePortrait,
                InterviewerPortrait = source.InterviewerPortrait,
                InterviewerName = source.InterviewerName,
                InterviewerTitle = source.InterviewerTitle,
                AccentHex = source.AccentHex,
                Skills = source.Skills,
                Original = source.Original,
                Questions = source.Questions
            };
        }
    }
}
