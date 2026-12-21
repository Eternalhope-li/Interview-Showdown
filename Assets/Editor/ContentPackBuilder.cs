using System;
using System.IO;
using System.Security.Cryptography;
using InterviewSimulator.Core;
using InterviewSimulator.UI;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace InterviewSimulator.EditorTools
{
    public sealed class ContentPackBuilder : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;
        const string Output = "Assets/Resources/Protected/Interview.bytes";

        public void OnPreprocessBuild(BuildReport report)
        {
            if (Directory.Exists("Assets/Resources/Data"))
                throw new BuildFailedException("Remove plaintext interview data from Resources.");
            var data = ResumeLibrary.ReadSource();
            var validation = ContentValidator.ValidateProductionContent(data);
            if (!validation.IsValid) throw new BuildFailedException(validation.ToErrorText());
            var drills = ResumeLibrary.ReadDrills();
            foreach (var job in JobCatalog.All)
            {
                foreach (var applicant in ResumeLibrary.ForJob(job.Title))
                {
                    var role = ResumeLibrary.PickForJob(applicant.Id, job.Title);
                    foreach (int seed in new[]{17, 32, 191, 488})
                    {
                        var paper = CampaignRules.BuildQuestionSet(role, seed, 8, "");
                        ResumeLibrary.TailorPaper(role, paper, seed);
                        if (paper.Count != 8 || paper.FindAll(q => q.Stamp == "实务").Count != 3 ||
                            !paper.Exists(q=>q.Target=="exp1") || !paper.Exists(q=>q.Target=="exp2"))
                            throw new BuildFailedException("Invalid paper for " + job.Title);
                        if (paper.Exists(x=>x.Stamp=="履历") && paper.Exists(x=>x.Stamp=="分工"))
                            throw new BuildFailedException("Duplicate ownership question: " + role.Id);
                        var prompts = new System.Collections.Generic.HashSet<string>();
                        foreach (var q in paper.FindAll(x=>x.Stamp=="实务"))
                        {
                            if (!System.Array.Exists(drills[job.Title], d => d.Situation + "？" == q.Prompt) || !prompts.Add(q.Prompt)) throw new BuildFailedException(q.Prompt);
                            foreach (var kind in new[]{AnswerKind.Honest,AnswerKind.Polish,AnswerKind.Stretch})
                            {
                                var copy = q.Clone();
                                string reply="", probe=q.Challenge;
                                JobDrill.Respond(copy,kind,ref reply,ref probe);
                                var answers = new System.Collections.Generic.HashSet<string>();
                                foreach (var option in GameRules.GetFollowUps(kind,InterviewerStyle.Results,copy))
                                    if (!answers.Add(option.Text)) throw new BuildFailedException("Duplicate: "+q.Prompt);
                            }
                        }
                    }
                }
            }
            int total = 0;
            foreach (var owned in drills.Values) total += owned.Length;
            UnityEngine.Debug.Log("Role drills verified: " + total);
            string json = JsonConvert.SerializeObject(new ResumeCollection { Items = data, Drills = drills });
            byte[] pack = ContentPack.Seal(json);
            if (ContentPack.Open(pack) != json) throw new BuildFailedException("Pack round trip failed.");
            foreach (int index in new[] { 0, pack.Length / 2, pack.Length - 1 })
            {
                pack[index] ^= 1;
                try
                {
                    ContentPack.Open(pack);
                    throw new BuildFailedException("Modified interview pack accepted.");
                }
                catch (CryptographicException) { }
                finally { pack[index] ^= 1; }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            File.WriteAllBytes(Output, pack);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (!AssetDatabase.LoadAssetAtPath<UnityEngine.TextAsset>(Output))
                throw new BuildFailedException("Failed to import protected content.");
            UnityEngine.Debug.Log("Protected content verified: " + data.Length + " resumes, 3 tamper checks.");
        }
    }
}
