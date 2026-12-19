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
    }

    public static class ResumeLibrary
    {
        private static List<ResumeData> cached;

        public static IReadOnlyList<ResumeData> LoadAll()
        {
            if (cached != null)
            {
                return cached;
            }

            TextAsset asset = Resources.Load<TextAsset>("Data/resumes");
            if (asset == null)
            {
                throw new InvalidOperationException("Missing Resources/Data/resumes.json.");
            }

            ResumeData[] resumes = ParseResumes(asset.text);
            if (resumes == null || resumes.Length == 0)
            {
                throw new InvalidOperationException("Resources/Data/resumes.json contains no resumes.");
            }

            ContentValidationResult validation = ContentValidator.ValidateProductionContent(resumes);
            if (!validation.IsValid)
            {
                throw new InvalidOperationException(
                    "Resources/Data/resumes.json failed content validation:" +
                    Environment.NewLine +
                    validation.ToErrorText());
            }

            cached = new List<ResumeData>(resumes);
            return cached;
        }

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
                source = resumes[0];
            }

            string appliedRole = string.IsNullOrEmpty(jobTitle) ? source.Role : jobTitle;
            return new ResumeData
            {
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
